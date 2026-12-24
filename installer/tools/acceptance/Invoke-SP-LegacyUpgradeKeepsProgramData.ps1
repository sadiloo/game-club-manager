param([string] $LegacySetup, [string] $HighSetup, [string] $AccountsFile)
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "Invoke-AcceptanceCommon.ps1")
Ensure-AcceptanceCiLogDir | Out-Null
$log1 = Join-Path (Ensure-AcceptanceCiLogDir) "acceptance-setup-sp-legacy-low.log"
$r1 = Start-CheckpointServerSetup -LegLabel "sp-legacy-low" -Exe $LegacySetup -ArgumentList @(
    "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/ACCOUNTS=$AccountsFile", "/LOG=`"$log1`""
) -LogPath $log1
if ($r1.ExitCode -ne 0) { throw "SP-LegacyUpgradeKeepsProgramData: legacy install exit $($r1.ExitCode)" }
if (-not (Test-Path -LiteralPath "C:\ProgramData\Checkpoint\pgdata\PG_VERSION")) { throw "SP-LegacyUpgradeKeepsProgramData: legacy pgdata missing" }
$before = Get-InstallerDbCounts
$log2 = Join-Path (Ensure-AcceptanceCiLogDir) "acceptance-setup-sp-legacy-up.log"
$r2 = Start-CheckpointServerSetup -LegLabel "sp-legacy-up" -Exe $HighSetup -ArgumentList @(
    "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/ACCOUNTS=$AccountsFile", "/SKIPSESSIONCHECK=1", "/LOG=`"$log2`""
) -LogPath $log2
if ($r2.ExitCode -ne 0) { throw "SP-LegacyUpgradeKeepsProgramData: upgrade exit $($r2.ExitCode)" }
if (-not (Test-Path -LiteralPath "C:\Program Files\Checkpoint\Server\GameClub.Server.exe")) { throw "SP-LegacyUpgradeKeepsProgramData: nested or missing legacy exe" }
if (Test-Path -LiteralPath "C:\Program Files\Checkpoint\Server\Server\GameClub.Server.exe") { throw "SP-LegacyUpgradeKeepsProgramData: nested Server\\Server" }
if (-not (Test-Path -LiteralPath "C:\ProgramData\Checkpoint\pgdata\PG_VERSION")) { throw "SP-LegacyUpgradeKeepsProgramData: ProgramData pgdata lost" }
$after = Get-InstallerDbCounts
if ($before.Customers -ne $after.Customers) { throw "SP-LegacyUpgradeKeepsProgramData: row counts changed" }
Assert-InstallerServerServicesRunning
Write-Host "SP-LegacyUpgradeKeepsProgramData: ok"
