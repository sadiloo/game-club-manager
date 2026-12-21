# Kiosk installer post-install (elevated). setup.json / admin-lock.json ACL via Guard writes — R8b (hook only).
param(
    [string] $KioskDir = "C:\Program Files\Checkpoint\Kiosk",
    [string] $GuardDir = "C:\Program Files\Checkpoint\Guard",
    [string] $KioskUser = "CheckpointKiosk"
)

$ErrorActionPreference = "Stop"
Import-Module (Join-Path $PSScriptRoot "CheckpointInstall.Common.psm1") -Force
. (Join-Path $PSScriptRoot "checkpoint-setup-exit-codes.ps1")
Import-Module Microsoft.PowerShell.LocalAccounts -ErrorAction SilentlyContinue

#region CHECKPOINT_INTERNAL_TEST_HOOKS_BEGIN
if ($env:CHECKPOINT_INTERNAL_TEST_HOOKS -eq "1") {
    if (-not [string]::IsNullOrWhiteSpace($env:CHECKPOINT_TEST_PASSWORD_BYTES)) {
        Set-CheckpointRandomPasswordByteStream -Hex $env:CHECKPOINT_TEST_PASSWORD_BYTES
    }
    if ($env:CHECKPOINT_KIOSK_POSTINSTALL_FAIL -eq "1") {
        Write-Host "CHECKPOINT_KIOSK_POSTINSTALL_FAILED (internal test hook)"
        exit $script:CheckpointSetupExitFailKioskPostinstall
    }
}
#endregion CHECKPOINT_INTERNAL_TEST_HOOKS_END

function Write-KioskInstallStep {
    param([string] $Message)
    Write-Host "kiosk-postinstall: $Message"
}

function Assert-LastExitCode {
    param([string] $Label)
    if ($LASTEXITCODE -ne 0) {
        throw "${Label}: exit code $LASTEXITCODE"
    }
}

$kioskExe = Join-Path $KioskDir "GameClub.Kiosk.exe"
$guardExe = Join-Path $GuardDir "GameClub.Kiosk.Guard.exe"
if (-not (Test-Path -LiteralPath $kioskExe)) { throw "Kiosk exe missing" }
if (-not (Test-Path -LiteralPath $guardExe)) { throw "Guard exe missing" }

Write-KioskInstallStep "creating kiosk user"
$password = New-CheckpointRandomPassword -Length 32
$securePassword = New-CheckpointPlainSecureString -Plain $password
try {
    if (Get-Command Get-LocalUser -ErrorAction SilentlyContinue) {
        $existing = Get-LocalUser -Name $KioskUser -ErrorAction SilentlyContinue
        if ($existing) {
            Set-LocalUser -Name $KioskUser -Password $securePassword -ErrorAction Stop | Out-Null
            Write-KioskInstallStep "updated existing local user"
        } else {
            New-LocalUser -Name $KioskUser -Password $securePassword -PasswordNeverExpires -UserMayNotChangePassword -ErrorAction Stop | Out-Null
            Add-LocalGroupMember -Group "Users" -Member $KioskUser -ErrorAction SilentlyContinue
            Write-KioskInstallStep "created local user"
        }
    } else {
        & net.exe user $KioskUser $password /add /y | Out-Null
        if ($LASTEXITCODE -eq 2) {
            & net.exe user $KioskUser $password | Out-Null
            Assert-LastExitCode "net user set password"
        } elseif ($LASTEXITCODE -ne 0) {
            throw "net user add failed exit $LASTEXITCODE"
        }
        & net.exe user $KioskUser /passwordchg:no | Out-Null
        Assert-LastExitCode "net user passwordchg"
        & net.exe user $KioskUser /expires:never | Out-Null
        Assert-LastExitCode "net user expires"
        Write-KioskInstallStep "created local user via net.exe"
    }
    if (Get-Command Get-LocalUser -ErrorAction SilentlyContinue) {
        & net.exe user $KioskUser /passwordchg:no | Out-Null
        Assert-LastExitCode "net user passwordchg:no"
        & net.exe user $KioskUser /expires:never | Out-Null
        Assert-LastExitCode "net user expires:never"
    }
    Write-KioskInstallStep "kiosk account password change disabled"
} catch {
    Write-Host "kiosk-postinstall: user setup failed: $($_.Exception.Message)"
    throw
}

#region CHECKPOINT_INTERNAL_TEST_HOOKS_BEGIN
if ($env:CHECKPOINT_INTERNAL_TEST_HOOKS -eq "1" -and $env:CHECKPOINT_KIOSK_POSTINSTALL_STOP_AFTER_USER -eq "1") {
    Write-Host "CHECKPOINT_KIOSK_POSTINSTALL_USER_SETUP_OK (internal test hook)"
    exit 161
}
#endregion CHECKPOINT_INTERNAL_TEST_HOOKS_END

$sid = (New-Object System.Security.Principal.NTAccount($KioskUser)).Translate([System.Security.Principal.SecurityIdentifier]).Value
[Environment]::SetEnvironmentVariable("CHECKPOINT_KIOSK_SID", $sid, "Machine")
[Environment]::SetEnvironmentVariable("CHECKPOINT_KIOSK_USER", $KioskUser, "Machine")
[Environment]::SetEnvironmentVariable("CHECKPOINT_KIOSK_EXE", $kioskExe, "Machine")

# Winlogon shell + autologon (password in LSA via nltest/autologon — not DefaultPassword in plain registry per N-16)
$RegPath = "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon"
Set-ItemProperty -Path $RegPath -Name "AutoAdminLogon" -Value "1"
Set-ItemProperty -Path $RegPath -Name "DefaultUserName" -Value $KioskUser
Set-ItemProperty -Path $RegPath -Name "DefaultDomainName" -Value $env:COMPUTERNAME
Set-CheckpointWinlogonAutoLogonPassword -Password $password
Remove-ItemProperty -Path $RegPath -Name "DefaultPassword" -ErrorAction SilentlyContinue

$programDataKiosk = "C:\ProgramData\Checkpoint\kiosk"
New-Item -ItemType Directory -Force -Path $programDataKiosk | Out-Null
Write-KioskInstallStep "trust file ACL"
Set-KioskTrustFileAcl -KioskAccount $KioskUser -Root $programDataKiosk

$guardAcl = "D:(A;;CCLCSWRPWPDTLOCRRC;;;SY)(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;BA)(A;;CCLCSWLOCRRC;;;IU)(A;;CCLCSWLOCRRC;;;SU)(A;;CCLCSWLOCRRC;;;S-1-5-32-545)(A;;CCLCSWLOCRRC;;;$sid)"
# Issue #84 AC-2/AC-3/ADJ-2/ADJ-6: wait out delete-pending; reuse Running/Stopped safely; always reapply config.
Write-KioskInstallStep "wait CheckpointGuard ready for register"
$ready = Wait-CheckpointGuardReadyForRegister -TimeoutSeconds 60
if (-not $ready.Ok) {
    Write-Host "kiosk-postinstall: CHECKPOINT_KIOSK_POSTINSTALL_ABORT phase=guard-register reason=$($ready.Reason) status=$($ready.Status) marked=$($ready.MarkedForDeletion) elapsed_ms=$($ready.ElapsedMs)"
    exit $script:CheckpointSetupExitFailKioskPostinstall
}
if ($ready.Outcome -eq "Gone") {
    Write-KioskInstallStep "register CheckpointGuard service"
    New-Service -Name CheckpointGuard -BinaryPathName $guardExe -DisplayName "Checkpoint Guard" -StartupType Automatic -ErrorAction Stop | Out-Null
} else {
    Write-KioskInstallStep "reuse CheckpointGuard service (status=$($ready.Status))"
}
# AC-3 / M-05: failure actions + SDDL (current SID) on every install, including reuse / Running (ADJ-6).
Set-CheckpointGuardServiceConfig -BinaryPath $guardExe -Sddl $guardAcl
Write-KioskInstallStep "harden kiosk exe ACL"
icacls $kioskExe /deny "${KioskUser}:(WD,AD,WA)" | Out-Null
Assert-LastExitCode "icacls deny on kiosk exe"

# Never Start-Service while marked-for-delete (AC-2 / AC-8). Ready path already cleared that.
if ($ready.Status -ne "Running") {
    Write-KioskInstallStep "start CheckpointGuard"
    try {
        Start-Service CheckpointGuard -ErrorAction Stop
    } catch {
        $q = sc.exe query CheckpointGuard 2>&1
        throw "Start-Service CheckpointGuard failed: $($_.Exception.Message); sc query: $q"
    }
} else {
    Write-KioskInstallStep "CheckpointGuard already Running (in-place upgrade); config reapplied"
}
# R10j (BL-rr8-1, product ruling): Setup reports success only with Guard already Running (no 60 s recovery).
Write-KioskInstallStep "wait CheckpointGuard Running (max 30s, stable 5s)"
$guardWait = Wait-CheckpointGuardRunning -TimeoutSeconds 30 -StableSeconds 5
if (-not $guardWait.Ok) {
    $q = (sc.exe query CheckpointGuard 2>&1 | Out-String) -replace '\s+', ' '
    $watchdogLog = Join-Path $env:ProgramData "Checkpoint\guard\watchdog.log"
    $tail = ""
    if (Test-Path -LiteralPath $watchdogLog) { $tail = (Get-Content -LiteralPath $watchdogLog -Tail 10 -ErrorAction SilentlyContinue) -join " | " }
    Write-Host "kiosk-postinstall: CHECKPOINT_KIOSK_POSTINSTALL_ABORT phase=guard-running reason=$($guardWait.Reason) status=$($guardWait.Status) elapsed_ms=$($guardWait.ElapsedMs); sc query: $q; watchdog.log: $tail"
    exit $script:CheckpointSetupExitFailKioskPostinstall
}
Write-KioskInstallStep "CheckpointGuard Running (stable, elapsed_ms=$($guardWait.ElapsedMs))"

$bytes = [Text.Encoding]::UTF8.GetBytes($password)
$fp = [System.BitConverter]::ToString([System.Security.Cryptography.SHA256]::Create().ComputeHash($bytes)).Replace("-", "").ToLowerInvariant()
Remove-ItemProperty -Path $RegPath -Name "DefaultPassword" -ErrorAction SilentlyContinue
Write-Host "kiosk-postinstall: CheckpointKiosk password fingerprint sha256=$fp length=$($password.Length)"
# Never log password; fingerprint is over bytes for CI B-5 comparison between installs.
