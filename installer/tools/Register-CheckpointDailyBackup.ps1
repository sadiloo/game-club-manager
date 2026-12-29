# Register CheckpointDailyBackup at 09:00 Asia/Tehran (B-3).
param(
    [string] $BackupScriptPath,
    [string] $SecondaryBackupDir = "",
    [ValidateSet("Stop", "WarnUpgrade")][string] $FailureMode = "Stop",
    [string] $LogsDir = "",
    [string] $InstallDir = "",
    [string] $InstallPhase = "",
    [switch] $InternalTestPreflightThrow
)

$ErrorActionPreference = "Stop"
Import-Module (Join-Path $PSScriptRoot "CheckpointInstall.Common.psm1") -Force
. (Join-Path $PSScriptRoot "checkpoint-setup-exit-codes.ps1")

if ([string]::IsNullOrWhiteSpace($BackupScriptPath)) {
    $BackupScriptPath = Join-Path $PSScriptRoot "backup-daily.ps1"
}
$layout = Get-CheckpointInstallLayout -ToolsRoot $PSScriptRoot -InstallDir $InstallDir
if ([string]::IsNullOrWhiteSpace($LogsDir)) {
    $LogsDir = Join-Path $layout.DataRoot "logs"
}
$installRoot = $layout.InstallRoot

try {
    $result = Invoke-CheckpointRegisterDailyBackup `
        -BackupScriptPath $BackupScriptPath `
        -SecondaryBackupDir $SecondaryBackupDir `
        -LogsDir $LogsDir `
        -InstallRoot $installRoot `
        -FailureMode $FailureMode `
        -InstallPhase $InstallPhase `
        -InternalTestPreflightThrow:$InternalTestPreflightThrow
    if ($result.Success) {
        Write-Host "Register-CheckpointDailyBackup: task=CheckpointDailyBackup tehran=09:00"
        exit 0
    }
    if ($FailureMode -eq "WarnUpgrade") {
        Write-Host "Register-CheckpointDailyBackup: warn task=CheckpointDailyBackup failure suppressed"
        exit 0
    }
    exit [int]$script:CheckpointSetupExitFailBackup
} catch {
    if ($FailureMode -eq "WarnUpgrade") {
        Write-Host "Register-CheckpointDailyBackup: warn unexpected $($_.Exception.Message)"
        exit 0
    }
    throw
}
