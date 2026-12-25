$ErrorActionPreference = "Stop"
$issPath = Join-Path $PSScriptRoot "..\server\CheckpointServer.iss"
$iss = Get-Content -LiteralPath $issPath -Raw
$dirs = [regex]::Match($iss, '(?ms)^\[Dirs\]\r?\n(.*?)(?=^\[|\z)')
if (-not $dirs.Success) { throw "UnifiedDataDirsUninstall: [Dirs] section missing" }

$required = @(
    '{code:GetDataRoot}',
    '{code:GetDataRoot}\config',
    '{code:GetDataRoot}\pgdata',
    '{code:GetDataRoot}\backups',
    '{code:GetDataRoot}\logs'
)
foreach ($name in $required) {
    $line = @($dirs.Groups[1].Value -split '\r?\n' | Where-Object { $_ -match ('Name:\s*"' + [regex]::Escape($name) + '"') })
    if ($line.Count -ne 1) { throw "UnifiedDataDirsUninstall: expected one [Dirs] entry for $name" }
    if ($line[0] -notmatch 'Flags:\s*uninsneveruninstall') {
        throw "UnifiedDataDirsUninstall: $name is missing Flags: uninsneveruninstall"
    }
    if ($line[0] -notmatch 'Check:\s*IsUnifiedInstallLayout') {
        throw "UnifiedDataDirsUninstall: $name is not limited to the unified layout"
    }
}

$legacy = @($dirs.Groups[1].Value -split '\r?\n' | Where-Object { $_ -match 'commonappdata' })
if ($legacy.Count -ne 5) { throw "UnifiedDataDirsUninstall: legacy [Dirs] entries changed; got $($legacy.Count)" }

Write-Host "UnifiedDataDirsUninstall: ok"
