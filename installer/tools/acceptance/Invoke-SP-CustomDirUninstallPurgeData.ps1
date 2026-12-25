param([string] $ServerSetup, [string] $AccountsFile)
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "Invoke-AcceptanceCommon.ps1")
Ensure-AcceptanceCiLogDir | Out-Null
$custom = "C:\Checkpoint Custom Path & Test (x86)"
$secondary = "C:\CheckpointSecondaryKeep"
New-Item -ItemType Directory -Force -Path $secondary | Out-Null
Set-Content -LiteralPath (Join-Path $secondary "keep.txt") -Value "keep"
$log = Join-Path (Ensure-AcceptanceCiLogDir) "acceptance-setup-sp-un-purge.log"
$r = Start-CheckpointServerSetup -LegLabel "sp-un-purge" -Exe $ServerSetup -ArgumentList @(
    "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/DIR=`"$custom`"", "/ACCOUNTS=$AccountsFile", "/LOG=`"$log`""
) -LogPath $log
if ($r.ExitCode -ne 0) { throw "SP-CustomDir-UninstallPurgeData: install exit $($r.ExitCode)" }
$unins = Get-ChildItem (Join-Path $custom "unins*.exe") | Select-Object -First 1
$proc = Start-Process -FilePath $unins.FullName -ArgumentList @("/VERYSILENT", "/SUPPRESSMSGBOXES", "/PURGEDATA") -Wait -PassThru
if ($proc.ExitCode -ne 0) { throw "SP-CustomDir-UninstallPurgeData: uninstall exit $($proc.ExitCode)" }
foreach ($p in @("pgdata", "config", "backups", "logs")) {
    if (Test-Path -LiteralPath (Join-Path $custom $p)) { throw "SP-CustomDir-UninstallPurgeData: $p remains" }
}
if (-not (Test-Path -LiteralPath (Join-Path $secondary "keep.txt"))) { throw "SP-CustomDir-UninstallPurgeData: secondary deleted" }
Write-Host "SP-CustomDir-UninstallPurgeData: ok"
