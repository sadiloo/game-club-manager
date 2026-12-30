# Checkpoint daily backup (B-3). Dumps are kept forever; this script only writes new ones.
param(
    [string] $PrimaryBackupDir = "C:\ProgramData\Checkpoint\backups",
    [string] $SecondaryBackupDir = "",
    [string] $LogsDir = "C:\ProgramData\Checkpoint\logs",
    [string] $ServerJsonPath = "$env:ProgramData\Checkpoint\config\server.json",
    [long] $MinFreeBytes = 5368709120,
    [switch] $ResolveSecondaryOnly,
    [string] $MigrateFromTaskArguments
)

$ErrorActionPreference = "Stop"
Import-Module (Join-Path $PSScriptRoot "CheckpointInstall.Common.psm1") -Force
$layout = Get-CheckpointInstallLayout -ToolsRoot $PSScriptRoot
if (-not $PSBoundParameters.ContainsKey("PrimaryBackupDir")) { $PrimaryBackupDir = Join-Path $layout.DataRoot "backups" }
if (-not $PSBoundParameters.ContainsKey("LogsDir")) { $LogsDir = Join-Path $layout.DataRoot "logs" }
if (-not $PSBoundParameters.ContainsKey("ServerJsonPath")) { $ServerJsonPath = Join-Path $layout.DataRoot "config\server.json" }
. (Join-Path $PSScriptRoot "CheckpointDbConfig.ps1")

function Get-CheckpointBackupSidecarPath([string] $ServerJsonPath) {
    return (Join-Path (Split-Path -Parent $ServerJsonPath) "backup-settings.json")
}

function Get-CheckpointSecondaryFromTaskArguments([string] $Arguments) {
    if ([string]::IsNullOrWhiteSpace($Arguments)) { return "" }
    if ($Arguments -match '-SecondaryBackupDir\s+"([^"]*)"') { return [string]$Matches[1] }
    if ($Arguments -match "-SecondaryBackupDir\s+'([^']*)'") { return [string]$Matches[1] }
    if ($Arguments -match '-SecondaryBackupDir\s+(\S+)') { return [string]$Matches[1] }
    return ""
}

function Resolve-CheckpointSecondaryBackupDir([string] $Explicit, [string] $ServerJsonPath) {
    $sidecar = Get-CheckpointBackupSidecarPath $ServerJsonPath
    if (Test-Path -LiteralPath $sidecar) {
        $side = Get-Content -LiteralPath $sidecar -Raw | ConvertFrom-Json
        if ($null -eq $side.secondaryBackupDir) { return "" }
        return [string]$side.secondaryBackupDir
    }
    return $Explicit
}

function Write-CheckpointBackupSidecar([string] $ServerJsonPath, [string] $Secondary) {
    $sidecar = Get-CheckpointBackupSidecarPath $ServerJsonPath
    $dir = Split-Path -Parent $sidecar
    if (-not (Test-Path -LiteralPath $dir)) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }
    $json = @{ secondaryBackupDir = $Secondary } | ConvertTo-Json
    Set-Content -LiteralPath $sidecar -Value $json -Encoding UTF8
}

if ($PSBoundParameters.ContainsKey("MigrateFromTaskArguments")) {
    $sidecar = Get-CheckpointBackupSidecarPath $ServerJsonPath
    if (-not (Test-Path -LiteralPath $sidecar)) {
        $legacy = Get-CheckpointSecondaryFromTaskArguments $MigrateFromTaskArguments
        Write-CheckpointBackupSidecar $ServerJsonPath $legacy
    }
    if ($ResolveSecondaryOnly) {
        Write-Output (Resolve-CheckpointSecondaryBackupDir $SecondaryBackupDir $ServerJsonPath)
        exit 0
    }
}

if ($ResolveSecondaryOnly) {
    Write-Output (Resolve-CheckpointSecondaryBackupDir $SecondaryBackupDir $ServerJsonPath)
    exit 0
}

$logPath = Join-Path $LogsDir "backup.log"
$secondaryMissingFlag = Join-Path $LogsDir "backup-secondary-missing.flag"
$lowDiskFlag = Join-Path $LogsDir "backup-low-disk.flag"
function Write-BackupLog([string]$line) {
    if (-not (Test-Path -LiteralPath $LogsDir)) {
        New-Item -ItemType Directory -Force -Path $LogsDir | Out-Null
    }
    Add-Content -LiteralPath $logPath -Value "$(Get-Date -Format o) $line"
}

try {
    # R10f item 10 (rr4): the flags below live in $LogsDir; create it first so a missing logs folder cannot turn the
    # low-disk warning into a Set-Content failure.
    if (-not (Test-Path -LiteralPath $LogsDir)) {
        New-Item -ItemType Directory -Force -Path $LogsDir | Out-Null
    }
    if (-not (Test-Path -LiteralPath $PrimaryBackupDir)) {
        New-Item -ItemType Directory -Force -Path $PrimaryBackupDir | Out-Null
    }

    $driveRoot = [System.IO.Path]::GetPathRoot((Resolve-Path -LiteralPath $PrimaryBackupDir).Path)
    if ($driveRoot) {
        $drive = New-Object System.IO.DriveInfo($driveRoot)
        if ($drive.AvailableFreeSpace -lt $MinFreeBytes) {
            Set-Content -LiteralPath $lowDiskFlag -Value "فضای آزاد دیسک پشتیبان کمتر از ۵ گیگابایت است." -Encoding UTF8
            Write-BackupLog "low disk flag written freeBytes=$($drive.AvailableFreeSpace)"
        } elseif (Test-Path -LiteralPath $lowDiskFlag) {
            Remove-CheckpointFileSafe -Path $lowDiskFlag
        }
    }

    $cfg = Read-CheckpointServerJsonConfig -ServerJsonPath $ServerJsonPath
    $stamp = Get-Date -Format "yyyyMMdd-HHmmss.fff"
    $dump = Get-CheckpointNewDumpPath -Directory $PrimaryBackupDir -Stem "checkpoint-$stamp"

    $env:PGPASSWORD = $cfg.Password
    $pgDump = Get-CheckpointPgExecutable -Name "pg_dump"
    $run = Invoke-CheckpointPgDumpNewFile -PgDump $pgDump -OutFile $dump -Label "backup-daily" `
        -PgArgs @("-Fc", "-h", $cfg.Host, "-p", $cfg.Port, "-U", $cfg.Username, "-d", $cfg.Database) `
        -Log { param([string]$line) Write-BackupLog $line }
    if ($run.ExitCode -ne 0) {
        throw "pg_dump failed with exit code $($run.ExitCode)"
    }
    if ($run.Empty) {
        throw "Dump file is empty: $dump"
    }

    Test-PostgresDumpReadable -DumpPath $dump

    $SecondaryBackupDir = Resolve-CheckpointSecondaryBackupDir $SecondaryBackupDir $ServerJsonPath

    if ($SecondaryBackupDir) {
        if (-not (Test-Path -LiteralPath $SecondaryBackupDir)) {
            Set-Content -LiteralPath $secondaryMissingFlag -Value "پوشهٔ دوم پشتیبان در زمان اجرا در دسترس نیست." -Encoding UTF8
            Write-BackupLog "secondary missing at runtime dir=$SecondaryBackupDir"
            throw "Secondary backup folder missing: $SecondaryBackupDir"
        }
        Copy-Item -LiteralPath $dump -Destination (Join-Path $SecondaryBackupDir (Split-Path $dump -Leaf))
        if (Test-Path -LiteralPath $secondaryMissingFlag) {
            Remove-CheckpointFileSafe -Path $secondaryMissingFlag
        }
    } elseif (-not (Test-Path -LiteralPath $secondaryMissingFlag)) {
        Set-Content -LiteralPath $secondaryMissingFlag -Value "پوشهٔ دوم پشتیبان انتخاب نشده است." -Encoding UTF8
    }

    Write-BackupLog "backup ok $dump"
}
catch {
    Write-BackupLog "backup error $($_.Exception.Message)"
    throw
}
finally {
    Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
}
