$ErrorActionPreference = "Stop"
$inc = Get-Content -LiteralPath (Join-Path $PSScriptRoot "..\server\ServerInstallPath.inc.iss") -Raw

if ($inc -notmatch 'function CmdLineHasSwitch') { throw "UninstallPurgeData: bare /PURGEDATA must be detected with ParamStr" }
if ($inc -notmatch "CmdLineHasSwitch\('PURGEDATA'\)") { throw "UninstallPurgeData: PurgeDataRequested must look for the PURGEDATA switch" }
if ($inc -notmatch "CompareText\(V, '0'\)") { throw "UninstallPurgeData: /PURGEDATA=0 must still keep data" }
if ($inc -notmatch "CompareText\(V, 'false'\)") { throw "UninstallPurgeData: /PURGEDATA=false must still keep data" }
if ($inc -notmatch 'CHECKPOINT_UNINSTALL_KEEP_DATA') { throw "UninstallPurgeData: silent keep path missing" }
if ($inc -notmatch 'function InitializeUninstall') { throw "UninstallPurgeData: layout must be captured before uninstall removes the registry" }
if ($inc -notmatch 'function WaitForCheckpointServicesGone') { throw "UninstallPurgeData: purge must wait for services to disappear" }
if ($inc -notmatch 'procedure DeleteDataFolderWithRetry') { throw "UninstallPurgeData: purge must retry locked data folders" }
if ($inc -notmatch 'CHECKPOINT_UNINSTALL_PURGE skip=services_still_present') { throw "UninstallPurgeData: skipped purge must be logged" }
if ($inc -notmatch 'DeleteDataFolderWithRetry\(AddBackslash\(Root\) \+ ''pgdata''') { throw "UninstallPurgeData: pgdata purge missing" }
if ($inc -match 'CheckpointSecondaryKeep') { throw "UninstallPurgeData: purge must not target the secondary backup folder" }

Write-Host "UninstallPurgeData: ok"
