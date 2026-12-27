$ErrorActionPreference = "Stop"
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$issPath = Join-Path $root "installer/server/CheckpointServer.iss"
$iss = Get-Content -LiteralPath $issPath -Raw

function Get-IssSection([string] $Text, [string] $Name) {
    $match = [regex]::Match($Text, ('(?ms)^\[' + [regex]::Escape($Name) + '\]\r?\n(.*?)(?=^\[|\z)'))
    if (-not $match.Success) {
        throw "ShellIsolationStatic: [$Name] section missing"
    }
    return $match.Groups[1].Value
}

$icons = Get-IssSection $iss "Icons"
$installDelete = Get-IssSection $iss "InstallDelete"

if ($icons -match '\{userdesktop\}') {
    throw "ShellIsolationStatic: [Icons] must not use {userdesktop}"
}
if ($icons -notmatch '\{autodesktop\}' -and $icons -notmatch '\{commondesktop\}') {
    throw "ShellIsolationStatic: [Icons] must use {autodesktop} or {commondesktop}"
}
if ($iss -match 'TODO_UIUX') {
    throw "ShellIsolationStatic: CheckpointServer.iss must not contain TODO_UIUX"
}
if ($iss -notmatch 'GetShellPayloadDest') {
    throw "ShellIsolationStatic: CheckpointServer.iss missing GetShellPayloadDest"
}
if ($iss -notmatch 'StagingShellDir') {
    throw "ShellIsolationStatic: CheckpointServer.iss missing StagingShellDir"
}

$requiredDeletes = @(
    '{code:GetServerPayloadDest}\GameClub.Shell.exe',
    '{code:GetServerPayloadDest}\GameClub.Shell.exe.config',
    '{code:GetServerPayloadDest}\Microsoft.Web.WebView2.*.dll',
    '{code:GetServerPayloadDest}\WebView2Loader.dll',
    '{userdesktop}\چک‌پوینت — پیشخوان.lnk',
    '{autodesktop}\چک‌پوینت — پیشخوان.lnk',
    '{group}\چک‌پوینت — پیشخوان.lnk',
    '{autoprograms}\چک‌پوینت سرور\چک‌پوینت — پیشخوان.lnk',
    '{commonprograms}\چک‌پوینت سرور\چک‌پوینت — پیشخوان.lnk',
    '{userprograms}\چک‌پوینت سرور\چک‌پوینت — پیشخوان.lnk',
    '{commonprograms}\(Default)\چک‌پوینت — پیشخوان.lnk'
)
if ($installDelete.IndexOf('{userdesktop}\Checkpoint.lnk', [StringComparison]::Ordinal) -ge 0) {
    throw "ShellIsolationStatic: [InstallDelete] must not delete unused {userdesktop}\Checkpoint.lnk"
}
foreach ($name in $requiredDeletes) {
    if ($installDelete.IndexOf($name, [StringComparison]::Ordinal) -lt 0) {
        throw "ShellIsolationStatic: [InstallDelete] missing $name"
    }
}

$wizard = Get-Content -LiteralPath (Join-Path $root "installer/server/ServerWizard.inc.iss") -Raw
if ($wizard -notmatch 'taskkill\.exe' -or $wizard -notmatch 'GameClub\.Shell\.exe') {
    throw "ShellIsolationStatic: installer must taskkill GameClub.Shell.exe before replacing payload"
}

$stageServer = Join-Path $root "artifacts/installer/stage-server"
$stageShell = Join-Path $root "artifacts/installer/stage-shell"
if (Test-Path -LiteralPath $stageServer) {
    $shellInServer = Join-Path $stageServer "GameClub.Shell.exe"
    if (Test-Path -LiteralPath $shellInServer) {
        throw "ShellIsolationStatic: stage-server contains GameClub.Shell.exe"
    }
}
if (Test-Path -LiteralPath $stageShell) {
    foreach ($forbidden in @("coreclr.dll", "System.Private.CoreLib.dll")) {
        if (Test-Path -LiteralPath (Join-Path $stageShell $forbidden)) {
            throw "ShellIsolationStatic: stage-shell contains $forbidden"
        }
    }
}

Write-Host "ShellIsolationStatic: ok"
