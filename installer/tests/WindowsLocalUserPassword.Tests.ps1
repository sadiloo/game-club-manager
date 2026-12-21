# AC-4 / AC-5 / AC-6 / ADJ-2 / ADJ-6 — real Windows LocalAccounts + kiosk-postinstall harness.
# Skip on non-Windows. Throw-style.
$ErrorActionPreference = "Stop"
if (-not ($IsWindows -or $env:OS -eq 'Windows_NT')) {
    Write-Host "SKIP WindowsLocalUserPassword (Windows only)"
    exit 0
}

$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
Import-Module (Join-Path $root "installer/tools/CheckpointInstall.Common.psm1") -Force
Import-Module Microsoft.PowerShell.LocalAccounts -ErrorAction Stop
Add-Type -AssemblyName System.DirectoryServices.AccountManagement

function New-ThrowawayUserName {
    $suffix = [Guid]::NewGuid().ToString('N').Substring(0, 8)
    $name = "Gcpw$suffix"
    if ($name.Length -gt 20) { $name = $name.Substring(0, 20) }
    return $name
}

function Remove-ThrowawayUser {
    param([string] $Name)
    if ([string]::IsNullOrWhiteSpace($Name)) { return }
    try {
        $u = Get-LocalUser -Name $Name -ErrorAction SilentlyContinue
        if ($u) { Remove-LocalUser -Name $Name -ErrorAction SilentlyContinue }
    } catch { }
    try { & net.exe user $Name /delete 2>&1 | Out-Null } catch { }
}

function Test-LocalCredentials {
    param([string] $User, [string] $Password)
    $ctx = New-Object System.DirectoryServices.AccountManagement.PrincipalContext(
        [System.DirectoryServices.AccountManagement.ContextType]::Machine)
    return [bool]$ctx.ValidateCredentials($User, $Password)
}

function ConvertTo-HexBytes {
    param([byte[]] $Bytes)
    $sb = New-Object System.Text.StringBuilder
    foreach ($b in $Bytes) { [void]$sb.AppendFormat("{0:x2}", $b) }
    return $sb.ToString()
}

# --- RED: old-algorithm weak password must fail complexity on Set-LocalUser ---
function New-OldStylePassword {
    param([int] $Length = 32, [byte[]] $Bytes)
    $chars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789!@#"
    if ($null -eq $Bytes -or $Bytes.Length -lt $Length) {
        $Bytes = New-Object byte[] $Length
        # All zeros → only letters (upper+lower), no digit/symbol → fails 3-of-4 complexity.
        for ($i = 0; $i -lt $Length; $i++) { $Bytes[$i] = 0 }
    }
    $sb = New-Object System.Text.StringBuilder
    foreach ($b in $Bytes) {
        [void]$sb.Append($chars[$b % $chars.Length])
    }
    return $sb.ToString()
}

$weakUser = New-ThrowawayUserName
$weakPwd = New-OldStylePassword -Length 32
$weakSecure = New-CheckpointPlainSecureString -Plain $weakPwd
$weakThrew = $false
$weakEx = $null
try {
    try {
        New-LocalUser -Name $weakUser -Password $weakSecure -PasswordNeverExpires -UserMayNotChangePassword -ErrorAction Stop | Out-Null
        # If New-LocalUser somehow accepted (policy off), try Set-LocalUser with same weak after creating with strong then setting weak.
    } catch {
        $weakThrew = $true
        $weakEx = $_
    }
    if (-not $weakThrew) {
        # Created somehow — force Set-LocalUser with weak (should fail if complexity on)
        try {
            Set-LocalUser -Name $weakUser -Password $weakSecure -ErrorAction Stop | Out-Null
        } catch {
            $weakThrew = $true
            $weakEx = $_
        }
    }
} finally {
    Remove-ThrowawayUser -Name $weakUser
}
if (-not $weakThrew) {
    throw "WindowsLocalUserPassword: weak old-style password did not raise InvalidPasswordException (complexity disabled?)"
}
$msg = [string]$weakEx.Exception.Message + " " + [string]$weakEx.FullyQualifiedErrorId + " " + [string]$weakEx.Exception.GetType().FullName
if ($msg -notmatch 'InvalidPassword|password does not meet|PasswordException') {
    throw "WindowsLocalUserPassword: weak password failed with unexpected error: $msg"
}
Write-Host "WindowsLocalUserPassword: RED weak-password InvalidPasswordException ok"

# --- AC-4: >=200 Set-LocalUser with generated passwords ---
$loopUser = New-ThrowawayUserName
$loopSecure0 = New-CheckpointPlainSecureString -Plain (New-CheckpointRandomPassword -Length 32)
try {
    New-LocalUser -Name $loopUser -Password $loopSecure0 -PasswordNeverExpires -UserMayNotChangePassword -ErrorAction Stop | Out-Null
    for ($i = 0; $i -lt 200; $i++) {
        Clear-CheckpointRandomPasswordByteStream
        $pwd = New-CheckpointRandomPassword -Length 32
        if ($pwd.Length -ne 32) { throw "WindowsLocalUserPassword: generated len $($pwd.Length)" }
        $sec = New-CheckpointPlainSecureString -Plain $pwd
        Set-LocalUser -Name $loopUser -Password $sec -ErrorAction Stop | Out-Null
    }
    Write-Host "WindowsLocalUserPassword: 200 Set-LocalUser ok"
} finally {
    Remove-ThrowawayUser -Name $loopUser
    Clear-CheckpointRandomPasswordByteStream
}

# --- ADJ-6: one net.exe user /add with generated password ---
$netUser = New-ThrowawayUserName
$netPwd = New-CheckpointRandomPassword -Length 32
try {
    $out = & net.exe user $netUser $netPwd /add /y 2>&1 | Out-String
    if ($LASTEXITCODE -ne 0) {
        throw "WindowsLocalUserPassword: net.exe user /add failed exit=$LASTEXITCODE out=$out"
    }
    if (-not (Test-LocalCredentials -User $netUser -Password $netPwd)) {
        throw "WindowsLocalUserPassword: net.exe-added user failed ValidateCredentials"
    }
    Write-Host "WindowsLocalUserPassword: net.exe /add + ValidateCredentials ok"
} finally {
    Remove-ThrowawayUser -Name $netUser
}

# --- ADJ-2: real kiosk-postinstall.ps1 up to user-setup stop (hooks) ---
# Stage a mini tools dir so PSScriptRoot resolves Common + exit-codes like a real install.
$work = Join-Path $env:TEMP ("gcpw-kiosk-" + [Guid]::NewGuid().ToString("N"))
$toolsDir = Join-Path $work "tools"
$kioskDir = Join-Path $work "Kiosk"
$guardDir = Join-Path $work "Guard"
New-Item -ItemType Directory -Force -Path $toolsDir, $kioskDir, $guardDir | Out-Null
Copy-Item -LiteralPath (Join-Path $root "installer/tools/kiosk-postinstall.ps1") -Destination $toolsDir -Force
Copy-Item -LiteralPath (Join-Path $root "installer/tools/CheckpointInstall.Common.psm1") -Destination $toolsDir -Force
Copy-Item -LiteralPath (Join-Path $root "installer/ci/checkpoint-setup-exit-codes.ps1") -Destination $toolsDir -Force
Set-Content -LiteralPath (Join-Path $kioskDir "GameClub.Kiosk.exe") -Value "dummy" -Encoding ASCII
Set-Content -LiteralPath (Join-Path $guardDir "GameClub.Kiosk.Guard.exe") -Value "dummy" -Encoding ASCII
$kioskPost = Join-Path $toolsDir "kiosk-postinstall.ps1"

# Deterministic zero stream (accepted for all moduli) — Length 32 needs 63 bytes.
$budget = 4 + 28 + 31
$zeroBytes = New-Object byte[] $budget
$hex = ConvertTo-HexBytes -Bytes $zeroBytes
Clear-CheckpointRandomPasswordByteStream
Set-CheckpointRandomPasswordByteStream -Bytes $zeroBytes
$expectedPwd = New-CheckpointRandomPassword -Length 32
Clear-CheckpointRandomPasswordByteStream
if ($expectedPwd.Length -ne 32) { throw "WindowsLocalUserPassword: expected password length $($expectedPwd.Length)" }

$adjUser = New-ThrowawayUserName
$stdoutPath = Join-Path $work "stdout.txt"
$stderrPath = Join-Path $work "stderr.txt"
try {
    $env:CHECKPOINT_INTERNAL_TEST_HOOKS = "1"
    $env:CHECKPOINT_TEST_PASSWORD_BYTES = $hex
    $env:CHECKPOINT_KIOSK_POSTINSTALL_STOP_AFTER_USER = "1"
    Remove-Item Env:CHECKPOINT_KIOSK_POSTINSTALL_FAIL -ErrorAction SilentlyContinue

    $argList = @(
        "-NoProfile",
        "-NonInteractive",
        "-ExecutionPolicy", "Bypass",
        "-File", $kioskPost,
        "-KioskDir", $kioskDir,
        "-GuardDir", $guardDir,
        "-KioskUser", $adjUser
    )
    $proc = Start-Process -FilePath "powershell.exe" -ArgumentList $argList `
        -Wait -PassThru -NoNewWindow `
        -RedirectStandardOutput $stdoutPath -RedirectStandardError $stderrPath
    $code = $proc.ExitCode
    $stdout = if (Test-Path -LiteralPath $stdoutPath) { Get-Content -LiteralPath $stdoutPath -Raw -ErrorAction SilentlyContinue } else { "" }
    $stderr = if (Test-Path -LiteralPath $stderrPath) { Get-Content -LiteralPath $stderrPath -Raw -ErrorAction SilentlyContinue } else { "" }
    if ($null -eq $stdout) { $stdout = "" }
    if ($null -eq $stderr) { $stderr = "" }

    if ($code -ne 161) {
        throw ("WindowsLocalUserPassword: ADJ-2 expected exit 161, got {0}; stdout={1}; stderr={2}" -f $code, $stdout, $stderr)
    }
    if ($stdout.Contains($expectedPwd) -or $stderr.Contains($expectedPwd)) {
        throw "WindowsLocalUserPassword: ADJ-2 plaintext password leaked to stdout/stderr (M-11)"
    }
    if ($stdout -notmatch 'CHECKPOINT_KIOSK_POSTINSTALL_USER_SETUP_OK') {
        throw "WindowsLocalUserPassword: ADJ-2 missing USER_SETUP_OK marker in stdout"
    }
    if (-not (Test-LocalCredentials -User $adjUser -Password $expectedPwd)) {
        throw "WindowsLocalUserPassword: ADJ-2 ValidateCredentials failed for expected 32-char password (M-12a/M-12b)"
    }
    # Negative: wrong password must not validate
    if (Test-LocalCredentials -User $adjUser -Password ($expectedPwd + "x")) {
        throw "WindowsLocalUserPassword: ADJ-2 unexpected validate of wrong password"
    }
    Write-Host "WindowsLocalUserPassword: ADJ-2 kiosk-postinstall harness ok (no leak, ValidateCredentials)"
} finally {
    Remove-Item Env:CHECKPOINT_INTERNAL_TEST_HOOKS -ErrorAction SilentlyContinue
    Remove-Item Env:CHECKPOINT_TEST_PASSWORD_BYTES -ErrorAction SilentlyContinue
    Remove-Item Env:CHECKPOINT_KIOSK_POSTINSTALL_STOP_AFTER_USER -ErrorAction SilentlyContinue
    Remove-ThrowawayUser -Name $adjUser
    Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
    Clear-CheckpointRandomPasswordByteStream
}

Write-Host "WindowsLocalUserPassword: ok"
)
