param([string] $LegacySetup, [string] $HighSetup, [string] $AccountsFile)
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "Invoke-AcceptanceCommon.ps1")
Ensure-AcceptanceCiLogDir | Out-Null
$log1 = Join-Path (Ensure-AcceptanceCiLogDir) "acceptance-setup-sp-legacy-fresh-low.log"
$r1 = Start-CheckpointServerSetup -LegLabel "sp-legacy-fresh-low" -Exe $LegacySetup -ArgumentList @(
    "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/ACCOUNTS=$AccountsFile", "/LOG=`"$log1`""
) -LogPath $log1
if ($r1.ExitCode -ne 0) { throw "SP-LegacyUninstallFreshDefault: legacy install exit $($r1.ExitCode)" }
$unins = Get-ChildItem "C:\Program Files\Checkpoint\Server\unins*.exe" | Select-Object -First 1
$proc = Start-Process -FilePath $unins.FullName -ArgumentList @("/VERYSILENT", "/SUPPRESSMSGBOXES") -Wait -PassThru
if ($proc.ExitCode -ne 0) { throw "SP-LegacyUninstallFreshDefault: uninstall exit $($proc.ExitCode)" }
$before = Get-ChildItem -LiteralPath "C:\ProgramData\Checkpoint\pgdata" -Recurse -File | Measure-Object | Select-Object -ExpandProperty Count
$log2 = Join-Path (Ensure-AcceptanceCiLogDir) "acceptance-setup-sp-legacy-fresh-high.log"
$r2 = Start-CheckpointServerSetup -LegLabel "sp-legacy-fresh-high" -Exe $HighSetup -ArgumentList @(
    "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/ACCOUNTS=$AccountsFile", "/LOG=`"$log2`""
) -LogPath $log2
if ($r2.ExitCode -ne 0) { throw "SP-LegacyUninstallFreshDefault: fresh exit $($r2.ExitCode)" }
if (-not (Test-Path -LiteralPath "C:\Checkpoint\pgdata\PG_VERSION")) { throw "SP-LegacyUninstallFreshDefault: new pgdata missing" }
$after = Get-ChildItem -LiteralPath "C:\ProgramData\Checkpoint\pgdata" -Recurse -File | Measure-Object | Select-Object -ExpandProperty Count
if ($before -ne $after) { throw "SP-LegacyUninstallFreshDefault: ProgramData pgdata changed" }
Write-Host "SP-LegacyUninstallFreshDefault: ok"
