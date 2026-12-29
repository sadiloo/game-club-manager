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

function Complete-RegisterCheckpointDailyBackup([int] $ExitCode) {
    $global:CheckpointRegisterScriptExitCode = $ExitCode
    foreach ($frame in (Get-PSCallStack)) {
        if ($frame.ScriptName -match 'server-postinstall\.ps1$') { return }
    }
    exit $ExitCode
}

$global:CheckpointRegisterScriptExitCode = 0
$global:CheckpointRegisterDailyBackupSucceeded = $false

if ([string]::IsNullOrWhiteSpace($BackupScriptPath)) {
    $BackupScriptPath = Join-Path $PSScriptRoot "backup-daily.ps1"
}
$layout = Get-CheckpointInstallLayout -ToolsRoot $PSScriptRoot -InstallDir $InstallDir
if ([string]::IsNullOrWhiteSpace($LogsDir)) {
    $LogsDir = Join-Path $layout.DataRoot "logs"
}
$installRoot = $layout.InstallRoot

function Test-RegisterInvokeSucceeded([object] $Result) {
    if ($global:CheckpointRegisterDailyBackupSucceeded -eq $true) { return $true }
    return ($null -ne $Result) -and ($Result.Success -eq $true)
}

try {
    $result = Invoke-CheckpointRegisterDailyBackup `
        -BackupScriptPath $BackupScriptPath `
        -SecondaryBackupDir $SecondaryBackupDir `
        -LogsDir $LogsDir `
        -InstallRoot $installRoot `
        -FailureMode $FailureMode `
        -InstallPhase $InstallPhase `
        -InternalTestPreflightThrow:$InternalTestPreflightThrow
    if (Test-RegisterInvokeSucceeded $result) {
        $global:CheckpointRegisterDailyBackupSucceeded = $true
        Write-Host "Register-CheckpointDailyBackup: task=CheckpointDailyBackup tehran=09:00"
        Complete-RegisterCheckpointDailyBackup 0
        return
    }
    if ($FailureMode -eq "WarnUpgrade") {
        Write-Host "Register-CheckpointDailyBackup: warn task=CheckpointDailyBackup failure suppressed"
        Complete-RegisterCheckpointDailyBackup 0
        return
    }
    Complete-RegisterCheckpointDailyBackup ([int]$script:CheckpointSetupExitFailBackup)
    return
} catch {
    if ($FailureMode -eq "WarnUpgrade") {
        Write-Host "Register-CheckpointDailyBackup: warn unexpected $($_.Exception.Message)"
        Complete-RegisterCheckpointDailyBackup 0
        return
    }
    if (Test-RegisterInvokeSucceeded $null) {
        Write-Host "Register-CheckpointDailyBackup: task=CheckpointDailyBackup tehran=09:00"
        Complete-RegisterCheckpointDailyBackup 0
        return
    }
    Complete-RegisterCheckpointDailyBackup ([int]$script:CheckpointSetupExitFailBackup)
    return
}
