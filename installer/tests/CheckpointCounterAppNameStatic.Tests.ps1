# Counter (Shell) installed app display name must be strictly English "Checkpoint".
$ErrorActionPreference = "Stop"
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$issPath = Join-Path $root "installer/server/CheckpointServer.iss"
$iss = Get-Content -LiteralPath $issPath -Raw

if ($iss -notmatch '(?m)^#define AppName "Checkpoint"\s*$') {
    throw "CheckpointCounterAppNameStatic: AppName must be #define AppName `"Checkpoint`""
}
function Get-IssSection([string] $Text, [string] $Name) {
    $match = [regex]::Match($Text, ('(?ms)^\[' + [regex]::Escape($Name) + '\]\r?\n(.*?)(?=^\[|\z)'))
    if (-not $match.Success) {
        throw "CheckpointCounterAppNameStatic: [$Name] section missing"
    }
    return $match.Groups[1].Value
}

$icons = Get-IssSection $iss "Icons"
if ($icons -match 'Checkpoint Server|چک‌پوینت|پیشخوان') {
    throw "CheckpointCounterAppNameStatic: [Icons] user-visible shortcut names must be strictly Checkpoint"
}
if ($iss -notmatch 'AppId=\{\{8E5E6B2E-6B6D-4F5B-9D9A-4F4E7F8F6B6D\}') {
    throw "CheckpointCounterAppNameStatic: AppId must remain unchanged for upgrades"
}
if ($iss -notmatch 'GetShellExePath') {
    throw "CheckpointCounterAppNameStatic: missing GetShellExePath"
}
if ($iss -notmatch '\{autodesktop\}\\Checkpoint') {
    throw "CheckpointCounterAppNameStatic: desktop shortcut name must be Checkpoint"
}
if ($iss -notmatch '\{group\}\\Checkpoint') {
    throw "CheckpointCounterAppNameStatic: start menu shortcut name must be Checkpoint"
}
if ($iss -notmatch 'GameClub\.Shell\.exe') {
    throw "CheckpointCounterAppNameStatic: must keep GameClub.Shell.exe filename"
}

$bytes = [IO.File]::ReadAllBytes($issPath)
if ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF) {
    throw "CheckpointCounterAppNameStatic: CheckpointServer.iss must be UTF-8 without BOM"
}
if ($bytes -contains 13) {
    throw "CheckpointCounterAppNameStatic: CheckpointServer.iss must be LF-only"
}

Write-Host "CheckpointCounterAppNameStatic: ok"
