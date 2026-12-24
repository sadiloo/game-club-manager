param(
    [string] $ServerSetup,
    [string] $AccountsFile,
    [string] $DefaultPinsFile = (Join-Path $PSScriptRoot "..\..\ci\default-pins-silent.json")
)

$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "Invoke-AcceptanceCommon.ps1")

$serverExe = (Join-Path (Get-AcceptanceInstallLayout).ServerDir "GameClub.Server.exe")
$acc = Get-Content -LiteralPath $AccountsFile -Raw | ConvertFrom-Json
$operatorUser = [string]$acc.operatorUser

$json = Get-InstallerServerJson
$cs = [string]$json.ConnectionStrings.Default
$m = [regex]::Match($cs, 'Password=([^;]+)')
$env:PGPASSWORD = $m.Groups[1].Value

$psi = New-Object System.Diagnostics.ProcessStartInfo
$psi.FileName = $serverExe
$psi.Arguments = "--hash-pin"
$psi.RedirectStandardInput = $true
$psi.RedirectStandardOutput = $true
$psi.UseShellExecute = $false
$psi.CreateNoWindow = $true
$proc = [System.Diagnostics.Process]::Start($psi)
$proc.StandardInput.Write("1111")
$proc.StandardInput.Close()
$hash1111 = $proc.StandardOutput.ReadToEnd().Trim()
$proc.WaitForExit()
if ($proc.ExitCode -ne 0) { throw "B-13: hash-pin failed" }

$psql = Get-InstallerPsqlExecutable
$oldEap = $ErrorActionPreference
$ErrorActionPreference = 'Continue'
try {
    $null = & $psql -h 127.0.0.1 -p 5433 -U postgres -d checkpoint -c "UPDATE operator_users SET ""PinHash""='$hash1111' WHERE ""Username""='$operatorUser';" 2>&1
} finally {
    $ErrorActionPreference = $oldEap
}
if ($LASTEXITCODE -ne 0) { throw "B-13: psql pin update failed" }

$check = & $serverExe --check-default-pins 2>&1 | Out-String
if ($LASTEXITCODE -ne 0) { throw "B-13: --check-default-pins failed exit ${LASTEXITCODE}: $check" }
if ($check -notmatch [regex]::Escape($operatorUser)) {
    throw "B-13: expected $operatorUser in --check-default-pins; got: $check"
}

if (-not (Test-Path -LiteralPath $DefaultPinsFile)) {
    throw "B-13: DefaultPinsFile missing: $DefaultPinsFile"
}

$fromVer = (Get-Item -LiteralPath (Join-Path (Get-AcceptanceInstallLayout).ServerDir "GameClub.Server.exe")).VersionInfo.ProductVersion
$env:CHECKPOINT_UPGRADE_FROM = $fromVer
Ensure-AcceptanceCiLogDir | Out-Null
$b13Log = "$env:TEMP\checkpoint-ci-logs\acceptance-setup-b13-pins.log"
if (Test-Path -LiteralPath $b13Log) { Remove-Item -LiteralPath $b13Log -Force }
$procSetup = Start-CheckpointServerSetup -LegLabel "b13-default-pins" -Exe $ServerSetup -ArgumentList @(
    "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/SKIPSESSIONCHECK=1",
    "/DEFAULTPINS=$DefaultPinsFile", "/LOG=`"$b13Log`""
) -LogPath $b13Log
if ($procSetup.ExitCode -ne 0) { throw "B-13: upgrade exit $($procSetup.ExitCode)" }

$checkAfter = & $serverExe --check-default-pins 2>&1 | Out-String
if ($LASTEXITCODE -ne 0) { throw "B-13: --check-default-pins after upgrade failed exit ${LASTEXITCODE}: $checkAfter" }
if ($checkAfter.Trim()) {
    throw "B-13: default pins remain: $checkAfter"
}

$base = (Get-InstallerLiveServerBaseUrl).TrimEnd('/')
$replacement = (Get-Content -LiteralPath $DefaultPinsFile -Raw | ConvertFrom-Json)[0].pin
$loginBody = @{ Username = $operatorUser; Pin = $replacement } | ConvertTo-Json
try {
    Invoke-RestMethod -Uri "$base/api/operator/auth/login" -Method POST -Body $loginBody -ContentType "application/json" | Out-Null
} catch {
    throw "B-13: login with replacement pin failed: $_"
}

$badBody = @{ Username = $operatorUser; Pin = "1111" } | ConvertTo-Json
try {
    Invoke-RestMethod -Uri "$base/api/operator/auth/login" -Method POST -Body $badBody -ContentType "application/json" | Out-Null
    throw "B-13: old pin 1111 must not work"
} catch {
    $status = $null
    if ($_.Exception.Response) { $status = $_.Exception.Response.StatusCode.value__ }
    if ($status -ne 401) {
        throw "B-13: old pin 1111 must not work (expected 401); got status=$status"
    }
}

Write-Host "B-13: ok"
