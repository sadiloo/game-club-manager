param([string] $ServerSetup, [string] $AccountsFile)
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "Invoke-AcceptanceCommon.ps1")
Ensure-AcceptanceCiLogDir | Out-Null
$custom = "C:\Checkpoint Custom Path & Test (x86)"
$log = Join-Path (Ensure-AcceptanceCiLogDir) "acceptance-setup-sp-un-keep.log"
$r = Start-CheckpointServerSetup -LegLabel "sp-un-keep" -Exe $ServerSetup -ArgumentList @(
    "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/DIR=`"$custom`"", "/ACCOUNTS=$AccountsFile", "/LOG=`"$log`""
) -LogPath $log
if ($r.ExitCode -ne 0) { throw "SP-CustomDir-UninstallKeepsData: install exit $($r.ExitCode)" }
$unins = Get-ChildItem (Join-Path $custom "unins*.exe") | Select-Object -First 1
$proc = Start-Process -FilePath $unins.FullName -ArgumentList @("/VERYSILENT", "/SUPPRESSMSGBOXES") -Wait -PassThru
if ($proc.ExitCode -ne 0) { throw "SP-CustomDir-UninstallKeepsData: uninstall exit $($proc.ExitCode)" }
foreach ($p in @("pgdata", "config", "backups", "logs")) {
    if (-not (Test-Path -LiteralPath (Join-Path $custom $p))) { throw "SP-CustomDir-UninstallKeepsData: $p removed" }
}
if (Test-Path -LiteralPath (Join-Path $custom "Server\GameClub.Server.exe")) { throw "SP-CustomDir-UninstallKeepsData: binaries remain" }
Write-Host "SP-CustomDir-UninstallKeepsData: ok"
