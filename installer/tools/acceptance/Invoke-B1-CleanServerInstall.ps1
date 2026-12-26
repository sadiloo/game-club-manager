param(
    [string] $ServerSetup,
    [string] $AccountsFile,
    [string] $LogsDir
)

$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "Invoke-AcceptanceCommon.ps1")
New-Item -ItemType Directory -Force -Path $LogsDir | Out-Null
Ensure-AcceptanceCiLogDir | Out-Null
$installLog = Join-Path $LogsDir "b1-server-install.log"

Write-Host "B-1: silent server install"
$legLog = "$env:TEMP\checkpoint-ci-logs\acceptance-setup-b1-clean.log"
if (Test-Path -LiteralPath $legLog) { Remove-Item -LiteralPath $legLog -Force }
$result = Start-CheckpointServerSetup -LegLabel "b1-clean" -Exe $ServerSetup -ArgumentList @(
    "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/LOG=`"$legLog`"",
    "/ACCOUNTS=$AccountsFile", "/TASKS=desktopicon"
) -LogPath $legLog
if ($result.ExitCode -ne 0) {
    throw "B-1: server setup exit $($result.ExitCode)"
}
Copy-Item -LiteralPath $legLog -Destination $installLog -Force
Assert-InnoSetupLogNoFailedRuns -LogPath $legLog
Assert-InstallerServerServicesRunning
Wait-InstallerServerApiPort
Assert-InstallerServerHealthOk

$config = (Join-Path (Get-AcceptanceInstallLayout).DataRoot "config\server.json")
$raw = Get-Content -LiteralPath $config -Raw
foreach ($pin in @("5678", "8765", "4321", "1234", "1111")) {
    if ($raw -match $pin) {
        throw "B-1: plaintext pin found in server.json"
    }
}
$log = Get-Content -LiteralPath $installLog -Raw
foreach ($pin in @("5678", "8765", "4321")) {
    if ($log -match $pin) {
        throw "B-1: pin found in install log"
    }
}
if ($log -match "CHECKPOINT_ACCOUNTS_INVALID") {
    throw "B-1: CHECKPOINT_ACCOUNTS_INVALID must not appear on successful install (grep negative control)"
}

$base = (Get-InstallerLiveServerBaseUrl).TrimEnd("/")
$acc = Get-Content -LiteralPath $AccountsFile -Raw | ConvertFrom-Json
$jsonCfg = Get-InstallerServerJson
if (@($jsonCfg.InitialUsers).Count -ne 3) {
    throw "B-1: expected 3 InitialUsers; got $(@($jsonCfg.InitialUsers).Count)"
}

function Assert-LoginFails401([string]$User, [string]$Pin) {
    $body = @{ Username = $User; Pin = $Pin } | ConvertTo-Json
    try {
        Invoke-RestMethod -Method Post -Uri "$base/api/operator/auth/login" -Body $body -ContentType "application/json" -ErrorAction Stop
        throw "B-1: $User/$Pin must be 401"
    } catch {
        if ($_.Exception.Response.StatusCode.value__ -ne 401) { throw }
    }
}

Assert-LoginFails401 -User "manager" -Pin "1234"
Assert-LoginFails401 -User "operator" -Pin "1111"
$goodBody = @{ Username = $acc.manager1User; Pin = $acc.manager1Pin } | ConvertTo-Json
$user = Invoke-RestMethod -Method Post -Uri "$base/api/operator/auth/login" -Body $goodBody -ContentType "application/json"
if (-not $user.username) { throw "B-1: manager login failed" }

$headers = Get-InstallerApiHeaders
$ratesResp = Invoke-RestMethod -Method Get -Uri "$base/api/rates" -Headers $headers
$lines = @($ratesResp.lines)
$ps5Line = $lines | Where-Object { $_.groupId -eq "ps5" -and $_.playMode -eq "Offline" -and $_.playerCount -eq 1 -and -not $_.isSpecialBand } | Select-Object -First 1
if (-not $ps5Line) { throw "B-1: ps5 offline 1-player rate line missing" }
if ([int]$ps5Line.hourlyToman -ne 110000) { throw "B-1: ps5 offline 1-player rate expected 110000; got $($ps5Line.hourlyToman)" }

$layout = Get-AcceptanceInstallLayout
$shellExe = $layout.ShellExe
# R10e leg audit: GameClub.Shell is published into stage-shell and installed to {app}\Shell.
if (-not (Test-Path -LiteralPath $shellExe)) {
    throw "B-1: $shellExe missing from the installed payload (ci-installer publishes GameClub.Shell into stage-shell)"
}
$serverShell = Join-Path $layout.ServerDir "GameClub.Shell.exe"
if (Test-Path -LiteralPath $serverShell) {
    throw "B-1: $serverShell must not exist; Shell payload belongs in $($layout.ShellDir)"
}
$acl = icacls $shellExe 2>&1 | Out-String
if ($LASTEXITCODE -ne 0) { throw "B-1: icacls $shellExe failed exit ${LASTEXITCODE}: $acl" }
if ($acl -notmatch "Administrators") { throw "B-1: shell exe ACL unexpected" }
Write-Host "B-1: shell exe ACL ok"

$desktopLnk = "C:\Users\Public\Desktop\چک‌پوینت — پیشخوان.lnk"
if (-not (Test-Path -LiteralPath $desktopLnk)) {
    throw "B-1: desktop shortcut missing at $desktopLnk"
}
$tempLnk = Join-Path $env:TEMP ("ckpt-b1-shortcut-" + [guid]::NewGuid().ToString("N") + ".lnk")
try {
    [System.IO.File]::Copy($desktopLnk, $tempLnk, $true)
    $shellCom = New-Object -ComObject WScript.Shell
    $shortcut = $shellCom.CreateShortcut($tempLnk)
    $rawTarget = [string]$shortcut.TargetPath
    if ([string]::IsNullOrWhiteSpace($rawTarget)) {
        throw "B-1: desktop shortcut TargetPath empty"
    }
    $shortcutTarget = [IO.Path]::GetFullPath($rawTarget)
    $wantTarget = [IO.Path]::GetFullPath($shellExe)
    if ($shortcutTarget -ne $wantTarget) {
        throw "B-1: desktop shortcut target '$shortcutTarget' want '$wantTarget'"
    }
} finally {
    if ([System.IO.File]::Exists($tempLnk)) {
        [System.IO.File]::Delete($tempLnk)
    }
}
Write-Host "B-1: desktop shortcut ok"

$shellProc = Start-Process -FilePath $shellExe -PassThru
Start-Sleep -Seconds 4
if ($shellProc.HasExited) {
    throw "B-1: GameClub.Shell exited immediately exit=$($shellProc.ExitCode)"
}
$shellLogDir = Join-Path $env:LOCALAPPDATA "Checkpoint\Shell\logs"
if (Test-Path -LiteralPath $shellLogDir) {
    Get-ChildItem -LiteralPath $shellLogDir -Filter "shell-*.log" -File -ErrorAction SilentlyContinue | ForEach-Object {
        $rawLog = Get-Content -LiteralPath $_.FullName -Raw -ErrorAction SilentlyContinue
        if ($rawLog -and $rawLog -match "UNHANDLED_EXCEPTION") {
            throw "B-1: Shell log $($_.FullName) contains an unhandled exception"
        }
    }
}
if (-not $shellProc.HasExited) {
    Stop-Process -Id $shellProc.Id -Force -ErrorAction SilentlyContinue
    $null = $shellProc.WaitForExit(10000)
}
Get-Process -Name "GameClub.Shell" -ErrorAction SilentlyContinue | ForEach-Object {
    Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue
}
Write-Host "B-1: shell launch ok"

Assert-CheckpointDisplayIcon -AppId "{8E5E6B2E-6B6D-4F5B-9D9A-4F4E7F8F6B6D}" -ExpectedPath (Join-Path $layout.ToolsDir "checkpoint-app.ico") -Label "B-1"

Write-Host "B-1: ok"
