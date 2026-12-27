# Counter (Shell) installed app display name must be strictly English "Checkpoint".
$ErrorActionPreference = "Stop"
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$issPath = Join-Path $root "installer/server/CheckpointServer.iss"
$issRepoRel = "installer/server/CheckpointServer.iss"
$iss = Get-Content -LiteralPath $issPath -Raw

function Get-IssSection([string] $Text, [string] $Name) {
    $match = [regex]::Match($Text, ('(?ms)^\[' + [regex]::Escape($Name) + '\]\r?\n(.*?)(?=^\[|\z)'))
    if (-not $match.Success) {
        throw "CheckpointCounterAppNameStatic: [$Name] section missing"
    }
    return $match.Groups[1].Value
}

function Assert-IssNoBomOnDisk([string] $Path) {
    $bytes = [IO.File]::ReadAllBytes($Path)
    if ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF) {
        throw "CheckpointCounterAppNameStatic: $Path must be UTF-8 without BOM"
    }
}

function Get-GitBlobBytes([string] $RepoRelativePath) {
    $git = Get-Command git -ErrorAction SilentlyContinue
    if (-not $git) { return $null }
    foreach ($spec in @("HEAD:$RepoRelativePath", ":$RepoRelativePath")) {
        $psi = New-Object System.Diagnostics.ProcessStartInfo
        $psi.FileName = $git.Source
        $psi.Arguments = "-C `"$root`" cat-file blob $spec"
        $psi.RedirectStandardOutput = $true
        $psi.RedirectStandardError = $true
        $psi.UseShellExecute = $false
        $psi.CreateNoWindow = $true
        $proc = [Diagnostics.Process]::Start($psi)
        $ms = New-Object IO.MemoryStream
        $proc.StandardOutput.BaseStream.CopyTo($ms)
        $proc.WaitForExit()
        if ($proc.ExitCode -eq 0 -and $ms.Length -gt 0) {
            return $ms.ToArray()
        }
    }
    return $null
}

function Assert-IssLfOnlyCommitted([string] $DiskPath, [string] $RepoRelativePath) {
    Assert-IssNoBomOnDisk $DiskPath
    $blob = Get-GitBlobBytes $RepoRelativePath
    if ($null -eq $blob) {
        throw "CheckpointCounterAppNameStatic: git blob unavailable for $RepoRelativePath"
    }
    if ($blob -contains 13) {
        throw "CheckpointCounterAppNameStatic: committed $RepoRelativePath must be LF-only"
    }
}

if ($iss -notmatch '(?m)^#define AppName "Checkpoint"\s*$') {
    throw "CheckpointCounterAppNameStatic: AppName must be #define AppName `"Checkpoint`""
}
if ($iss -notmatch '(?m)^DefaultGroupName=\{#AppName\}\s*$') {
    throw "CheckpointCounterAppNameStatic: DefaultGroupName must be {#AppName} (Checkpoint)"
}
if ($iss -notmatch '(?m)^UsePreviousGroup=no\s*$') {
    throw "CheckpointCounterAppNameStatic: UsePreviousGroup must be no so Start Menu folder is Checkpoint"
}

$icons = Get-IssSection $iss "Icons"
if ($icons -match 'Checkpoint Server|چک‌پوینت|پیشخوان') {
    throw "CheckpointCounterAppNameStatic: [Icons] user-visible shortcut names must be strictly Checkpoint"
}
$installDelete = Get-IssSection $iss "InstallDelete"
$requiredShortcutDeletes = @(
    '{userdesktop}\چک‌پوینت — پیشخوان.lnk',
    '{autodesktop}\چک‌پوینت — پیشخوان.lnk',
    '{group}\چک‌پوینت — پیشخوان.lnk',
    '{autoprograms}\چک‌پوینت سرور\چک‌پوینت — پیشخوان.lnk',
    '{commonprograms}\چک‌پوینت سرور\چک‌پوینت — پیشخوان.lnk',
    '{userprograms}\چک‌پوینت سرور\چک‌پوینت — پیشخوان.lnk',
    '{commonprograms}\(Default)\چک‌پوینت — پیشخوان.lnk'
)
foreach ($name in $requiredShortcutDeletes) {
    if ($installDelete.IndexOf($name, [StringComparison]::Ordinal) -lt 0) {
        throw "CheckpointCounterAppNameStatic: [InstallDelete] missing $name"
    }
}
$requiredGuideDeletes = @(
    '{autoprograms}\چک‌پوینت سرور\راهنمای نصب.lnk',
    '{commonprograms}\چک‌پوینت سرور\راهنمای نصب.lnk',
    '{userprograms}\چک‌پوینت سرور\راهنمای نصب.lnk',
    '{commonprograms}\(Default)\راهنمای نصب.lnk',
    '{userprograms}\(Default)\راهنمای نصب.lnk'
)
foreach ($name in $requiredGuideDeletes) {
    if ($installDelete.IndexOf($name, [StringComparison]::Ordinal) -lt 0) {
        throw "CheckpointCounterAppNameStatic: [InstallDelete] missing legacy guide shortcut $name"
    }
}
$requiredDirIfEmpty = @(
    '{autoprograms}\چک‌پوینت سرور',
    '{commonprograms}\چک‌پوینت سرور',
    '{commonprograms}\(Default)',
    '{userprograms}\چک‌پوینت سرور',
    '{userprograms}\(Default)'
)
foreach ($name in $requiredDirIfEmpty) {
    $needle = 'Type: dirifempty; Name: "{0}"' -f $name
    if ($installDelete.IndexOf($needle, [StringComparison]::Ordinal) -lt 0) {
        throw "CheckpointCounterAppNameStatic: [InstallDelete] missing $needle"
    }
}
if ($installDelete.IndexOf('{userdesktop}\Checkpoint.lnk', [StringComparison]::Ordinal) -ge 0) {
    throw "CheckpointCounterAppNameStatic: [InstallDelete] must not delete unused {userdesktop}\Checkpoint.lnk"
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

Assert-IssLfOnlyCommitted $issPath $issRepoRel

Write-Host "CheckpointCounterAppNameStatic: ok"
