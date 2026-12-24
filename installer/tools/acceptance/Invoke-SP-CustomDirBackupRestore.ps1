param([string] $ServerSetup, [string] $AccountsFile)
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "Invoke-AcceptanceCommon.ps1")
Ensure-AcceptanceCiLogDir | Out-Null
$custom = "C:\Checkpoint Custom Path & Test (x86)"
$log = Join-Path (Ensure-AcceptanceCiLogDir) "acceptance-setup-sp-backup.log"
$r = Start-CheckpointServerSetup -LegLabel "sp-backup" -Exe $ServerSetup -ArgumentList @(
    "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/DIR=`"$custom`"", "/ACCOUNTS=$AccountsFile", "/LOG=`"$log`""
) -LogPath $log
if ($r.ExitCode -ne 0) { throw "SP-CustomDir-BackupRestore: install exit $($r.ExitCode)" }
$task = Get-ScheduledTask -TaskName CheckpointDailyBackup
$action = $task.Actions | Select-Object -First 1
if ($action.Arguments -notmatch [regex]::Escape((Join-Path $custom "tools\backup-daily.ps1"))) { throw "SP-CustomDir-BackupRestore: task path $($action.Arguments)" }
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $custom "tools\backup-daily.ps1")
if ($LASTEXITCODE -ne 0) { throw "SP-CustomDir-BackupRestore: backup-daily exit $LASTEXITCODE" }
$dump = Get-ChildItem -LiteralPath (Join-Path $custom "backups") -Filter "checkpoint-*.dump" | Select-Object -First 1
if (-not $dump) { throw "SP-CustomDir-BackupRestore: dump missing" }
if (Test-Path -LiteralPath "C:\ProgramData\Checkpoint\backups") { throw "SP-CustomDir-BackupRestore: ProgramData backups created" }
Write-Host "SP-CustomDir-BackupRestore: ok"
