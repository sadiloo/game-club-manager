$ErrorActionPreference = "Stop"
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$issPath = Join-Path $root "installer/server/CheckpointServer.iss"
$iss = Get-Content -LiteralPath $issPath -Raw

if ($iss -match '\{userdesktop\}') {
    throw "ShellIsolationStatic: CheckpointServer.iss must not use {userdesktop}"
}
if ($iss -notmatch '\{autodesktop\}' -and $iss -notmatch '\{commondesktop\}') {
    throw "ShellIsolationStatic: CheckpointServer.iss must use {autodesktop} or {commondesktop}"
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
