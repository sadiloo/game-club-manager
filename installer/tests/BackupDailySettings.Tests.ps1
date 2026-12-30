$ErrorActionPreference = "Stop"
$root = Join-Path ([IO.Path]::GetTempPath()) ("b057-backup-" + [guid]::NewGuid().ToString("N"))
$primary = Join-Path $root "primary"
$legacy = Join-Path $root "legacy"
$fresh = Join-Path $root "fresh"
$logs = Join-Path $root "logs"
$config = Join-Path $root "config"
New-Item -ItemType Directory -Force -Path $primary, $legacy, $fresh, $logs, $config | Out-Null

$serverJson = Join-Path $config "server.json"
@{
  ConnectionStrings = @{ Default = "Host=127.0.0.1;Port=5433;Database=checkpoint;Username=postgres;Password=x" }
} | ConvertTo-Json | Set-Content -LiteralPath $serverJson -Encoding UTF8
$sidecar = Join-Path $config "backup-settings.json"
$script = Join-Path $PSScriptRoot "..\tools\backup-daily.ps1"

function Invoke-Resolve([string] $Explicit) {
    $out = & $script -ResolveSecondaryOnly -SecondaryBackupDir $Explicit -ServerJsonPath $serverJson -PrimaryBackupDir $primary -LogsDir $logs
    if ($LASTEXITCODE -ne 0) { throw "BackupDailySettings: resolve exit $LASTEXITCODE" }
    return ([string]$out).Trim()
}

# (a) sidecar path overrides a legacy -SecondaryBackupDir argument
@{ secondaryBackupDir = $fresh } | ConvertTo-Json | Set-Content -LiteralPath $sidecar -Encoding UTF8
$resolved = Invoke-Resolve $legacy
if ($resolved -ne $fresh) { throw "BackupDailySettings: sidecar did not override legacy argument; got '$resolved'" }

# (b) empty or null sidecar clears the secondary folder even when the legacy argument is present
@{ secondaryBackupDir = "" } | ConvertTo-Json | Set-Content -LiteralPath $sidecar -Encoding UTF8
$cleared = Invoke-Resolve $legacy
if ($cleared) { throw "BackupDailySettings: empty sidecar did not clear legacy argument; got '$cleared'" }
Set-Content -LiteralPath $sidecar -Value '{"secondaryBackupDir":null}' -Encoding UTF8
$clearedNull = Invoke-Resolve $legacy
if ($clearedNull) { throw "BackupDailySettings: null sidecar did not clear legacy argument; got '$clearedNull'" }

# (c) upgrade migration seeds the sidecar from the legacy task argument when no setting is stored yet
Remove-Item -LiteralPath $sidecar -Force
$migrated = & $script -MigrateFromTaskArguments ("-NoProfile -File backup-daily.ps1 -SecondaryBackupDir `"$legacy`"") -ResolveSecondaryOnly -ServerJsonPath $serverJson -PrimaryBackupDir $primary -LogsDir $logs
if ($LASTEXITCODE -ne 0) { throw "BackupDailySettings: migrate exit $LASTEXITCODE" }
if (([string]$migrated).Trim() -ne $legacy) { throw "BackupDailySettings: legacy task path was not migrated; got '$migrated'" }
if (-not (Test-Path -LiteralPath $sidecar)) { throw "BackupDailySettings: migration did not write backup-settings.json" }
$side = Get-Content -LiteralPath $sidecar -Raw | ConvertFrom-Json
if ([string]$side.secondaryBackupDir -ne $legacy) { throw "BackupDailySettings: migrated sidecar path mismatch" }

# After migration, a later Settings clear still wins over the legacy argument
@{ secondaryBackupDir = "" } | ConvertTo-Json | Set-Content -LiteralPath $sidecar -Encoding UTF8
$afterClear = Invoke-Resolve $legacy
if ($afterClear) { throw "BackupDailySettings: cleared setting lost to legacy argument" }

Write-Host "BackupDailySettings: ok"
