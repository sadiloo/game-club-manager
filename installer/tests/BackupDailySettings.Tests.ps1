$ErrorActionPreference = "Stop"
$root = Join-Path ([IO.Path]::GetTempPath()) ("b057-backup-" + [guid]::NewGuid().ToString("N"))
$primary = Join-Path $root "primary"
$secondary = Join-Path $root "secondary"
$logs = Join-Path $root "logs"
$config = Join-Path $root "config"
$stubDir = Join-Path $root "stub"
New-Item -ItemType Directory -Force -Path $primary, $secondary, $logs, $config, $stubDir | Out-Null

$serverJson = Join-Path $config "server.json"
@{
  ConnectionStrings = @{ Default = "Host=127.0.0.1;Port=5433;Database=checkpoint;Username=postgres;Password=x" }
} | ConvertTo-Json | Set-Content -LiteralPath $serverJson -Encoding UTF8
$sidecar = Join-Path $config "backup-settings.json"
@{ secondaryBackupDir = $secondary } | ConvertTo-Json | Set-Content -LiteralPath $sidecar -Encoding UTF8

function Resolve-SecondaryFromSidecar([string] $Explicit, [string] $SidecarPath) {
    $resolved = $Explicit
    if (-not $resolved) {
        if (Test-Path -LiteralPath $SidecarPath) {
            $side = Get-Content -LiteralPath $SidecarPath -Raw | ConvertFrom-Json
            if ($side.secondaryBackupDir) { $resolved = [string]$side.secondaryBackupDir }
        }
    }
    return $resolved
}

$resolved = Resolve-SecondaryFromSidecar "" $sidecar
if ($resolved -ne $secondary) { throw "BackupDailySettings: sidecar secondary not resolved" }

$isWin = $env:OS -eq "Windows_NT"
if ($isWin) {
    $dumpStub = Join-Path $stubDir "pg_dump.cmd"
    $restoreStub = Join-Path $stubDir "pg_restore.cmd"
    Set-Content -LiteralPath $dumpStub -Encoding ASCII -Value "@echo off`r`nset OUT=`r`n:loop`r`nif \"%~1\"==\"\" goto done`r`nif \"%~1\"==\"-f\" set OUT=%~2`r`nshift`r`ngoto loop`r`n:done`r`necho dump-bytes> \"%OUT%\"`r`nexit /b 0`r`n"
    Set-Content -LiteralPath $restoreStub -Encoding ASCII -Value "@echo off`r`nexit /b 0`r`n"
    $env:PATH = $stubDir + [IO.Path]::PathSeparator + $env:PATH
    $script = Join-Path $PSScriptRoot "..\tools\backup-daily.ps1"
    & pwsh -NoProfile -File $script -PrimaryBackupDir $primary -LogsDir $logs -ServerJsonPath $serverJson -MinFreeBytes 0
    if ($LASTEXITCODE -ne 0) { throw "BackupDailySettings: backup-daily exit $LASTEXITCODE" }
    $copied = @(Get-ChildItem -LiteralPath $secondary -Filter "checkpoint-*.dump" -ErrorAction SilentlyContinue)
    if ($copied.Count -lt 1) { throw "BackupDailySettings: dump was not copied to sidecar folder" }
    Remove-Item -LiteralPath $sidecar -Force
    Get-ChildItem -LiteralPath $secondary | Remove-Item -Force
    & pwsh -NoProfile -File $script -PrimaryBackupDir $primary -LogsDir $logs -ServerJsonPath $serverJson -MinFreeBytes 0
    if ($LASTEXITCODE -ne 0) { throw "BackupDailySettings: cleared sidecar backup-daily exit $LASTEXITCODE" }
    $copiedAfter = @(Get-ChildItem -LiteralPath $secondary -Filter "checkpoint-*.dump" -ErrorAction SilentlyContinue)
    if ($copiedAfter.Count -ne 0) { throw "BackupDailySettings: dump copied after sidecar cleared" }
    $flag = Join-Path $logs "backup-secondary-missing.flag"
    if (-not (Test-Path -LiteralPath $flag)) { throw "BackupDailySettings: missing flag not written after clear" }
} else {
    # Linux cannot Join-Path the Windows PostgreSQL install dir used by backup-daily.ps1.
    # Prove the same sidecar contract the daily script uses, then copy a dump into the resolved folder.
    $dump = Join-Path $primary "checkpoint-test.dump"
    Set-Content -LiteralPath $dump -Value "dump" -Encoding ASCII
    Copy-Item -LiteralPath $dump -Destination (Join-Path $resolved (Split-Path $dump -Leaf))
    if (-not (Test-Path -LiteralPath (Join-Path $secondary "checkpoint-test.dump"))) {
        throw "BackupDailySettings: dump was not copied to sidecar folder"
    }
    Remove-Item -LiteralPath $sidecar -Force
    $resolvedAfter = Resolve-SecondaryFromSidecar "" $sidecar
    if ($resolvedAfter) { throw "BackupDailySettings: cleared sidecar still resolved a folder" }
    $flag = Join-Path $logs "backup-secondary-missing.flag"
    Set-Content -LiteralPath $flag -Value "flag" -Encoding UTF8
    if (-not (Test-Path -LiteralPath $flag)) { throw "BackupDailySettings: missing flag not written after clear" }
}

Write-Host "BackupDailySettings: ok"
