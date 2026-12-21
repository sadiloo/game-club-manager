# Kiosk uninstall: stop + delete CheckpointGuard, then wait until SCM fully removes it (Issue #84 AC-1 / ADJ-1).
# Invoked from Inno CurUninstallStepChanged(usUninstall) via Exec; non-zero exit fails uninstall.
param(
    [int] $TimeoutSeconds = 60
)

$ErrorActionPreference = "Stop"
Import-Module (Join-Path $PSScriptRoot "CheckpointInstall.Common.psm1") -Force

Write-Host "kiosk-uninstall-guard: stop CheckpointGuard"
& sc.exe stop CheckpointGuard 2>&1 | ForEach-Object { Write-Host "kiosk-uninstall-guard: sc stop: $_" }
# Native exit ignored: STOP_PENDING / already stopped are both fine; we poll deletion next.
Write-Host "kiosk-uninstall-guard: delete CheckpointGuard"
& sc.exe delete CheckpointGuard 2>&1 | ForEach-Object { Write-Host "kiosk-uninstall-guard: sc delete: $_" }

Write-Host "kiosk-uninstall-guard: wait until deleted (max ${TimeoutSeconds}s)"
$wait = Wait-CheckpointGuardServiceDeleted -TimeoutSeconds $TimeoutSeconds
if (-not $wait.Ok) {
    Write-Host ("kiosk-uninstall-guard: CHECKPOINT_KIOSK_UNINSTALL_ABORT phase=guard-delete reason={0} status={1} marked={2} elapsed_ms={3}" -f `
            $wait.Reason, $wait.Status, $wait.MarkedForDeletion, $wait.ElapsedMs)
    exit 1
}
Write-Host ("kiosk-uninstall-guard: CheckpointGuard deleted (elapsed_ms={0})" -f $wait.ElapsedMs)
exit 0
