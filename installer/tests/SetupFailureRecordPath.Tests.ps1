$ErrorActionPreference = "Stop"
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
Import-Module (Join-Path $root "installer/tools/CheckpointInstall.Common.psm1") -Force

$work = Join-Path ([IO.Path]::GetTempPath()) ("ckpt-failini-" + [guid]::NewGuid().ToString("N"))
$programData = Join-Path $work "ProgramData"
$unified = Join-Path $work "CheckpointUnified"
$legacyServer = Join-Path $work "ProgramFiles\Checkpoint\Server"
New-Item -ItemType Directory -Force -Path $programData, (Join-Path $unified "config"), (Join-Path $unified "logs"), $legacyServer | Out-Null
Set-Content -LiteralPath (Join-Path $legacyServer "GameClub.Server.exe") -Value "stub" -Encoding ASCII

$oldProgramData = $env:ProgramData
$env:ProgramData = $programData
try {
    if (Test-Path -LiteralPath (Join-Path $unified "config\install-layout.json")) {
        throw "SetupFailureRecordPath: unified fixture must start with no install-layout.json"
    }

    Write-CheckpointSetupFailureRecord -Phase "accounts" -InstallerExitCode 132 -Message "CHECKPOINT_ACCOUNTS_INVALID" -InstallDir $unified
    $unifiedIni = Join-Path $unified "logs\checkpoint-setup-failure.ini"
    $programDataIni = Join-Path $programData "Checkpoint\logs\checkpoint-setup-failure.ini"
    if (-not (Test-Path -LiteralPath $unifiedIni)) {
        throw "SetupFailureRecordPath: fresh unified install wrote no failure ini at $unifiedIni"
    }
    if (Test-Path -LiteralPath $programDataIni) {
        throw "SetupFailureRecordPath: fresh unified install wrote failure ini under ProgramData"
    }
    $unifiedText = Get-Content -LiteralPath $unifiedIni -Raw
    if ($unifiedText -notmatch "(?m)^installerExitCode=132\r?$") { throw "SetupFailureRecordPath: unified exit code missing" }
    if ($unifiedText -notmatch "(?m)^phase=accounts\r?$") { throw "SetupFailureRecordPath: unified phase missing" }
    if ($unifiedText -notmatch "(?m)^message=CHECKPOINT_ACCOUNTS_INVALID\r?$") { throw "SetupFailureRecordPath: unified reason missing" }
    $resolvedUnified = Get-CheckpointSetupFailureIniPath -InstallDir $unified
    if ($resolvedUnified -ne $unifiedIni) { throw "SetupFailureRecordPath: unified path $resolvedUnified" }

    Clear-CheckpointSetupFailureRecord -InstallDir $unified
    if (Test-Path -LiteralPath $unifiedIni) {
        throw "SetupFailureRecordPath: clear left the unified failure ini"
    }

    Write-CheckpointSetupFailureRecord -Phase "accounts" -InstallerExitCode 132 -Message "CHECKPOINT_ACCOUNTS_INVALID" -InstallDir $legacyServer
    if (-not (Test-Path -LiteralPath $programDataIni)) {
        throw "SetupFailureRecordPath: legacy install wrote no failure ini at $programDataIni"
    }
    if (Test-Path -LiteralPath (Join-Path $legacyServer "logs\checkpoint-setup-failure.ini")) {
        throw "SetupFailureRecordPath: legacy install wrote failure ini under the server dir"
    }
    $legacyText = Get-Content -LiteralPath $programDataIni -Raw
    if ($legacyText -notmatch "(?m)^installerExitCode=132\r?$") { throw "SetupFailureRecordPath: legacy exit code missing" }
    if ($legacyText -notmatch "(?m)^phase=accounts\r?$") { throw "SetupFailureRecordPath: legacy phase missing" }
    if ($legacyText -notmatch "(?m)^message=CHECKPOINT_ACCOUNTS_INVALID\r?$") { throw "SetupFailureRecordPath: legacy reason missing" }
    $resolvedLegacy = Get-CheckpointSetupFailureIniPath -InstallDir $legacyServer
    if ($resolvedLegacy -ne $programDataIni) { throw "SetupFailureRecordPath: legacy path $resolvedLegacy" }

    Clear-CheckpointSetupFailureRecord -InstallDir $legacyServer
    if (Test-Path -LiteralPath $programDataIni) {
        throw "SetupFailureRecordPath: clear left the legacy failure ini"
    }

    Write-Host "SetupFailureRecordPath: ok"
}
finally {
    $env:ProgramData = $oldProgramData
    if (Test-Path -LiteralPath $work) { Remove-Item -LiteralPath $work -Recurse -Force }
}
