param([string] $LowSetup, [string] $HighSetup, [string] $AccountsFile, [string] $LogsDir)
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "Invoke-AcceptanceCommon.ps1")
Ensure-AcceptanceCiLogDir | Out-Null
$custom = "C:\Checkpoint Custom Path & Test (x86)"
$log1 = Join-Path (Ensure-AcceptanceCiLogDir) "acceptance-setup-sp-custom-up-low.log"
$r1 = Start-CheckpointServerSetup -LegLabel "sp-custom-up-low" -Exe $LowSetup -ArgumentList @(
    "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/DIR=`"$custom`"", "/ACCOUNTS=$AccountsFile", "/LOG=`"$log1`""
) -LogPath $log1
if ($r1.ExitCode -ne 0) { throw "SP-SilentCustomDir-Upgrade: low exit $($r1.ExitCode)" }
$logBad = Join-Path (Ensure-AcceptanceCiLogDir) "acceptance-setup-sp-custom-up-bad.log"
$bad = Start-CheckpointServerSetup -LegLabel "sp-custom-up-bad" -Exe $HighSetup -ArgumentList @(
    "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/DIR=`"C:\Checkpoint`"", "/ACCOUNTS=$AccountsFile", "/SKIPSESSIONCHECK=1", "/LOG=`"$logBad`""
) -LogPath $logBad -ExpectExitCode 146
if ($bad.ExitCode -ne 146) { throw "SP-SilentCustomDir-Upgrade: expected 146 got $($bad.ExitCode)" }
if ((Get-AcceptanceInstallLayout).InstallRoot -ne $custom) { throw "SP-SilentCustomDir-Upgrade: relocated" }
$log2 = Join-Path (Ensure-AcceptanceCiLogDir) "acceptance-setup-sp-custom-up-high.log"
$r2 = Start-CheckpointServerSetup -LegLabel "sp-custom-up-high" -Exe $HighSetup -ArgumentList @(
    "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/DIR=`"$custom\`"", "/ACCOUNTS=$AccountsFile", "/SKIPSESSIONCHECK=1", "/LOG=`"$log2`""
) -LogPath $log2
if ($r2.ExitCode -ne 0) { throw "SP-SilentCustomDir-Upgrade: high exit $($r2.ExitCode)" }
if ((Get-AcceptanceInstallLayout).InstallRoot -ne $custom) { throw "SP-SilentCustomDir-Upgrade: path changed" }
Assert-InstallerServerServicesRunning
Write-Host "SP-SilentCustomDir-Upgrade: ok"
