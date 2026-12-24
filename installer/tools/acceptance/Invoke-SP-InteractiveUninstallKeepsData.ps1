param([string] $ServerSetup, [string] $AccountsFile)
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "Invoke-AcceptanceCommon.ps1")
Ensure-AcceptanceCiLogDir | Out-Null
$custom = "C:\Checkpoint"
$log = Join-Path (Ensure-AcceptanceCiLogDir) "acceptance-setup-sp-un-ui.log"
$r = Start-CheckpointServerSetup -LegLabel "sp-un-ui" -Exe $ServerSetup -ArgumentList @(
    "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/ACCOUNTS=$AccountsFile", "/LOG=`"$log`""
) -LogPath $log
if ($r.ExitCode -ne 0) { throw "SP-InteractiveUninstallKeepsData: install exit $($r.ExitCode)" }
$unins = Get-ChildItem (Join-Path $custom "unins*.exe") | Select-Object -First 1
$proc = Start-Process -FilePath $unins.FullName -PassThru
$wshell = New-Object -ComObject WScript.Shell
$deadline = [datetime]::UtcNow.AddMinutes(3)
while ((-not $proc.HasExited) -and ([datetime]::UtcNow -lt $deadline)) {
    $wshell.AppActivate($proc.Id) | Out-Null
    $wshell.SendKeys("{ENTER}")
    Start-Sleep -Milliseconds 800
}
if (-not $proc.HasExited) { throw "SP-InteractiveUninstallKeepsData: uninstaller still running" }
foreach ($p in @("pgdata", "config", "backups", "logs")) {
    if (-not (Test-Path -LiteralPath (Join-Path $custom $p))) { throw "SP-InteractiveUninstallKeepsData: $p removed by default Enter" }
}
Write-Host "SP-InteractiveUninstallKeepsData: ok"
