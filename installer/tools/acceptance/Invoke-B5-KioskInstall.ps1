param(
    [string] $KioskSetup,
    [string] $LogsDir
)

$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "Invoke-AcceptanceCommon.ps1")
Import-Module (Join-Path $PSScriptRoot "..\CheckpointInstall.Common.psm1") -Force
New-Item -ItemType Directory -Force -Path $LogsDir | Out-Null
$log = Join-Path $LogsDir "b5-kiosk-install.log"

function Write-B5InnoLogTail {
    param(
        [string] $LogPath,
        [string] $Label
    )
    if (-not $LogPath) {
        Write-Host "B-5: ($Label) Inno log path empty"
        return
    }
    if (-not (Test-Path -LiteralPath $LogPath)) {
        Write-Host "B-5: ($Label) Inno log missing: $LogPath"
        return
    }
    Write-Host "B-5: === tail Inno /LOG ($Label): $LogPath ==="
    Get-Content -LiteralPath $LogPath -Tail 120 -ErrorAction SilentlyContinue |
        ForEach-Object { Write-Host "B-5 inno: $_" }
}

function Invoke-B5SilentKioskSetup {
    param(
        [string] $SetupPath,
        [string] $LogPath,
        [string] $Label
    )
    Write-Host "B-5: silent kiosk install ($Label)"
    $proc = Start-Process -FilePath $SetupPath -ArgumentList @(
        "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/LOG=$LogPath"
    ) -Wait -PassThru
    if ($proc.ExitCode -notin 0, 3010) {
        Write-B5InnoLogTail -LogPath $LogPath -Label $Label
        throw "B-5: kiosk setup exit $($proc.ExitCode) ($Label)"
    }
    if ($proc.ExitCode -eq 3010) {
        Write-Host "B-5: exit 3010 (restart needed) with /NORESTART as expected ($Label)"
    }
    return $proc
}

Write-Host "B-5: silent kiosk install"
$proc = Invoke-B5SilentKioskSetup -SetupPath $KioskSetup -LogPath $log -Label "first"
Assert-InnoSetupLogNoFailedRuns -LogPath $log
Assert-KioskPostinstallCompleted -InnoLogPath $log
Assert-CheckpointDisplayIcon -AppId "{1B3B2A4E-5A6D-4E5C-8F9A-2E1D3C4B5A6F}" -ExpectedPath "C:\Program Files\Checkpoint\Kiosk\checkpoint-app.ico" -Label "B-5-first"

$reg = Get-ItemProperty -Path "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon" -ErrorAction Stop
if ($reg.DefaultPassword) {
    throw "B-5: plaintext DefaultPassword in registry"
}

foreach ($name in @("CHECKPOINT_SERVER_URL", "CHECKPOINT_ADMIN_PASSWORD")) {
    $val = [Environment]::GetEnvironmentVariable($name, "Machine")
    if ($val) { throw "B-5: machine env $name must not be set" }
}

$fpMatch = Select-String -LiteralPath $log -Pattern "password fingerprint sha256=([0-9a-f]{64}) length=(\d+)" | Select-Object -Last 1
if (-not $fpMatch) { throw "B-5: kiosk password fingerprint line missing from Inno log" }
$len = [int]$fpMatch.Matches[0].Groups[2].Value
if ($len -lt 24) { throw "B-5: kiosk password length $len must be >= 24" }

$fp1 = $fpMatch.Matches[0].Groups[1].Value
$kioskUnins = Get-ChildItem "C:\Program Files\Checkpoint\Kiosk\unins*.exe" -ErrorAction SilentlyContinue | Select-Object -First 1
if ($kioskUnins) {
    $u = Start-Process -FilePath $kioskUnins.FullName -ArgumentList @("/VERYSILENT", "/SUPPRESSMSGBOXES") -Wait -PassThru
    if ($u.ExitCode -ne 0) {
        Write-B5InnoLogTail -LogPath $log -Label "first-before-uninstall"
        throw "B-5: kiosk uninstall exit $($u.ExitCode)"
    }
    Assert-NoLeftoverCheckpointAppIco -InstallRoot "C:\Program Files\Checkpoint\Kiosk" -Label "B-5-first-uninstall"
}
$log2 = Join-Path $LogsDir "b5-kiosk-install-second.log"
$proc2 = Invoke-B5SilentKioskSetup -SetupPath $KioskSetup -LogPath $log2 -Label "second"
Assert-CheckpointDisplayIcon -AppId "{1B3B2A4E-5A6D-4E5C-8F9A-2E1D3C4B5A6F}" -ExpectedPath "C:\Program Files\Checkpoint\Kiosk\checkpoint-app.ico" -Label "B-5-second"
$fpLine2 = Select-String -LiteralPath $log2 -Pattern "password fingerprint sha256=([0-9a-f]{64})" | Select-Object -Last 1
if (-not $fpLine2) { throw "B-5: second install fingerprint line missing" }
$fp2 = $fpLine2.Matches[0].Groups[1].Value
if ($fp1 -eq $fp2) { throw "B-5: kiosk password fingerprint must differ between installs" }

# ADJ-3: deterministic delete-pending leg — hold an open SCM handle across uninstall so delete stays
# pending until the handle is released inside the uninstall wait window. Base/M-01/M-02 fail with 150.
Write-Host "B-5: deterministic delete-pending reinstall leg"
$logPending = Join-Path $LogsDir "b5-kiosk-install-pending.log"
$null = Invoke-B5SilentKioskSetup -SetupPath $KioskSetup -LogPath $logPending -Label "pending-prep"
Assert-KioskPostinstallCompleted -InnoLogPath $logPending

Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class CheckpointB5ScmHold {
  // IntPtr (not string): PowerShell $null binds to String.Empty and OpenSCManagerW("", ...) returns ERROR_INVALID_NAME (123).
  [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "OpenSCManagerW")]
  public static extern IntPtr OpenSCManager(IntPtr machine, IntPtr db, uint access);
  public static IntPtr OpenLocalScm(uint access) {
    return OpenSCManager(IntPtr.Zero, IntPtr.Zero, access);
  }
  [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
  public static extern IntPtr OpenService(IntPtr scm, string name, uint access);
  [DllImport("advapi32.dll", SetLastError = true)]
  public static extern bool CloseServiceHandle(IntPtr handle);
}
"@
$scm = [CheckpointB5ScmHold]::OpenLocalScm(0x0001) # SC_MANAGER_CONNECT; local machine via IntPtr.Zero (not PS $null string)
if ($scm -eq [IntPtr]::Zero) { throw "B-5: OpenSCManager failed err=$([Runtime.InteropServices.Marshal]::GetLastWin32Error())" }
$svcHandle = [CheckpointB5ScmHold]::OpenService($scm, "CheckpointGuard", 0x0001) # SERVICE_QUERY_STATUS
if ($svcHandle -eq [IntPtr]::Zero) {
    [void][CheckpointB5ScmHold]::CloseServiceHandle($scm)
    throw "B-5: OpenService CheckpointGuard failed err=$([Runtime.InteropServices.Marshal]::GetLastWin32Error())"
}
Write-Host "B-5: holding OpenService handle during uninstall (delete-pending)"
$unins2 = Get-ChildItem "C:\Program Files\Checkpoint\Kiosk\unins*.exe" -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $unins2) {
    [void][CheckpointB5ScmHold]::CloseServiceHandle($svcHandle)
    [void][CheckpointB5ScmHold]::CloseServiceHandle($scm)
    throw "B-5: pending leg missing uninstaller"
}
$uJob = Start-Process -FilePath $unins2.FullName -ArgumentList @("/VERYSILENT", "/SUPPRESSMSGBOXES") -PassThru
# Poll until DeleteFlag/1072 appears while uninstall is still blocked on the open handle (ADJ-3 / BLOCKER-5).
$markedBy = (Get-Date).AddSeconds(45)
$sawMarked = $false
while ((Get-Date) -lt $markedBy) {
    if (Test-CheckpointGuardMarkedForDeletion) { $sawMarked = $true; break }
    if ($uJob.HasExited) { break }
    Start-Sleep -Milliseconds 200
}
if (-not $sawMarked) {
    [void][CheckpointB5ScmHold]::CloseServiceHandle($svcHandle)
    [void][CheckpointB5ScmHold]::CloseServiceHandle($scm)
    throw "B-5: pending-leg never saw DeleteFlag/1072 while holding OpenService (M-01 / ADJ-3)"
}
if ($uJob.HasExited) {
    [void][CheckpointB5ScmHold]::CloseServiceHandle($svcHandle)
    [void][CheckpointB5ScmHold]::CloseServiceHandle($scm)
    throw "B-5: pending-leg uninstall exited before delete-pending was observed (M-01 / ADJ-3)"
}
Write-Host "B-5: releasing OpenService handle (sawMarked=$sawMarked uninstallStillRunning=$true)"
[void][CheckpointB5ScmHold]::CloseServiceHandle($svcHandle)
[void][CheckpointB5ScmHold]::CloseServiceHandle($scm)
$uJob.WaitForExit()
if ($uJob.ExitCode -ne 0) {
    Write-B5InnoLogTail -LogPath $logPending -Label "pending-prep"
    throw "B-5: pending-leg uninstall exit $($uJob.ExitCode)"
}
$logPending2 = Join-Path $LogsDir "b5-kiosk-install-pending-second.log"
$null = Invoke-B5SilentKioskSetup -SetupPath $KioskSetup -LogPath $logPending2 -Label "pending-second"

Start-Sleep -Seconds 5
Start-InstallerCheckpointGuard
Write-Host "B-5: ok length=$len"
