param(
    [string] $ServerSetup,
    [string] $LogsDir
)

$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "Invoke-AcceptanceCommon.ps1")
New-Item -ItemType Directory -Force -Path $LogsDir | Out-Null
Ensure-AcceptanceCiLogDir | Out-Null

$legLog = "$env:TEMP\checkpoint-ci-logs\acceptance-setup-b057-silent-zerouser.log"
if (Test-Path -LiteralPath $legLog) { Remove-Item -LiteralPath $legLog -Force }
$result = Start-CheckpointServerSetup -LegLabel "b057-silent-zerouser" -Exe $ServerSetup -ArgumentList @(
    "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/LOG=`"$legLog`""
) -LogPath $legLog
if ($result.ExitCode -ne 0) { throw "B057-silent: setup exit $($result.ExitCode)" }
Assert-InstallerServerServicesRunning
Wait-InstallerServerApiPort

$json = Get-InstallerServerJson
$initial = @($json.InitialUsers)
if ($initial.Count -ne 0 -and -not ($null -eq $json.InitialUsers)) {
    if ($initial.Count -gt 0) { throw "B057-silent: expected empty InitialUsers; got $($initial.Count)" }
}

$base = (Get-InstallerLiveServerBaseUrl).TrimEnd("/")
$status = Invoke-RestMethod -Method Get -Uri "$base/api/operator/setup/status"
$props = @($status.PSObject.Properties.Name)
if ($props.Count -ne 2 -or ($props -notcontains "needsSetup") -or ($props -notcontains "canSetupHere")) {
    throw "B057-silent: status fields [$($props -join ',')] "
}
if (-not $status.needsSetup) { throw "B057-silent: needsSetup must be true" }
if (-not $status.canSetupHere) { throw "B057-silent: canSetupHere must be true on the server" }

$setupBody = @{
    users = @(
        @{ username = "mgrone"; pin = "5678"; pinConfirm = "5678"; role = "Manager" },
        @{ username = "oper1"; pin = "4321"; pinConfirm = "4321"; role = "Operator" }
    )
} | ConvertTo-Json -Depth 5
$created = Invoke-RestMethod -Method Post -Uri "$base/api/operator/setup" -Body $setupBody -ContentType "application/json"
if ([int]$created.created -ne 2) { throw "B057-silent: setup created $($created.created)" }

$login = Invoke-RestMethod -Method Post -Uri "$base/api/operator/auth/login" -Body (@{ username = "mgrone"; pin = "5678" } | ConvertTo-Json) -ContentType "application/json"
if (-not $login.username) { throw "B057-silent: manager login failed" }

Write-Host "B057-silent: ok"
