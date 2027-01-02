# Shared helpers for Checkpoint installers (B).
$ErrorActionPreference = "Stop"

function Get-CheckpointUtf8NoBomEncoding {
    return New-Object System.Text.UTF8Encoding $false
}

function Get-CheckpointFullPath {
    param([string] $Path)
    if ([string]::IsNullOrWhiteSpace($Path)) { return $Path }
    try {
        return [System.IO.Path]::GetFullPath($Path)
    } catch {
        return $Path
    }
}

function Test-CheckpointFileExists {
    param([string] $Path)
    if ([string]::IsNullOrWhiteSpace($Path)) { return $false }
    try {
        if ([System.IO.File]::Exists($Path)) { return $true }
        $full = Get-CheckpointFullPath $Path
        return [System.IO.File]::Exists($full)
    } catch {
        return $false
    }
}

function Test-CheckpointDirectoryExists {
    param([string] $Path)
    if ([string]::IsNullOrWhiteSpace($Path)) { return $false }
    try {
        if ([System.IO.Directory]::Exists($Path)) { return $true }
        $full = Get-CheckpointFullPath $Path
        return [System.IO.Directory]::Exists($full)
    } catch {
        return $false
    }
}

function Remove-CheckpointFileSafe {
    param([Parameter(Mandatory)][string] $Path)
    # PS 5.1 Remove-Item -LiteralPath fails on 8.3 short names (USER~1) and can
    # mis-handle '[' ']' paths. System.IO.File handles both; cleanup must not throw.
    try {
        if ([System.IO.File]::Exists($Path)) {
            [System.IO.File]::Delete($Path)
            return
        }
        $full = Get-CheckpointFullPath $Path
        if ($full -and [System.IO.File]::Exists($full)) {
            [System.IO.File]::Delete($full)
        }
    } catch {
        try {
            $full = Get-CheckpointFullPath $Path
            if ($full -and [System.IO.File]::Exists($full)) {
                [System.IO.File]::Delete($full)
            }
        } catch {
        }
    }
}

function Move-CheckpointDirectorySafe {
    param(
        [Parameter(Mandatory)][string] $Source,
        [Parameter(Mandatory)][string] $Destination
    )
    $src = $Source
    $dst = $Destination
    if (-not [System.IO.Directory]::Exists($src)) {
        $src = Get-CheckpointFullPath $Source
    }
    try {
        $dstFull = Get-CheckpointFullPath $Destination
        if ($dstFull) { $dst = $dstFull }
    } catch {
    }
    [System.IO.Directory]::Move($src, $dst)
}

function Set-CheckpointUtf8NoBomFile {
    param(
        [Parameter(Mandatory)][string] $Path,
        [Parameter(Mandatory)][string] $Content
    )
    $parent = Split-Path -Parent $Path
    if ($parent -and -not (Test-Path -LiteralPath $parent)) {
        New-Item -ItemType Directory -Force -Path $parent | Out-Null
    }
    [System.IO.File]::WriteAllText($Path, $Content, (Get-CheckpointUtf8NoBomEncoding))
}

function Add-CheckpointUtf8NoBomLine {
    param(
        [Parameter(Mandatory)][string] $Path,
        [Parameter(Mandatory)][string] $Line
    )
    $parent = Split-Path -Parent $Path
    if ($parent -and -not (Test-Path -LiteralPath $parent)) {
        New-Item -ItemType Directory -Force -Path $parent | Out-Null
    }
    $enc = Get-CheckpointUtf8NoBomEncoding
    $fs = [System.IO.File]::Open($Path, [System.IO.FileMode]::Append, [System.IO.FileAccess]::Write, [System.IO.FileShare]::Read)
    try {
        $sw = New-Object System.IO.StreamWriter($fs, $enc)
        $sw.WriteLine($Line)
        $sw.Flush()
    } finally {
        $fs.Close()
    }
}

function Get-CheckpointRepoRoot {
    param([string] $StartDir = $PSScriptRoot)
    $dir = $StartDir
    while ($dir) {
        if (Test-Path (Join-Path $dir "GameClub.slnx")) {
            return $dir
        }
        $parent = Split-Path $dir -Parent
        if (-not $parent -or $parent -eq $dir) { break }
        $dir = $parent
    }
    throw "GameClub.slnx not found above $StartDir"
}

function Get-CheckpointAppVersion {
    param([string] $RepoRoot)
    $props = Join-Path $RepoRoot "Directory.Build.props"
    if (-not (Test-Path -LiteralPath $props)) {
        throw "Directory.Build.props missing; <Version> required for installers."
    }
    [xml] $xml = Get-Content -LiteralPath $props -Raw
    $version = $xml.Project.PropertyGroup.Version | Select-Object -First 1
    if ([string]::IsNullOrWhiteSpace($version)) {
        throw "<Version> missing in Directory.Build.props; another track must add it (e.g. 0.1.0)."
    }
    return [string]$version
}

function New-CheckpointRandomSecret {
    param([int] $Length = 32)
    $bytes = New-Object byte[] $Length
    [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    return [Convert]::ToBase64String($bytes)
}

function New-CheckpointPlainSecureString {
    param([Parameter(Mandatory)][string] $Plain)
    $secure = New-Object System.Security.SecureString
    foreach ($ch in $Plain.ToCharArray()) {
        [void]$secure.AppendChar($ch)
    }
    $secure.MakeReadOnly()
    return $secure
}

function Set-CheckpointWinlogonAutoLogonPassword {
    param([Parameter(Mandatory)][string] $Password)
    if (-not ('CheckpointInstallWinlogonLsa' -as [type])) {
        Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class CheckpointInstallWinlogonLsa {
    const int PolicyCreateSecret = 0x00000020;
    [StructLayout(LayoutKind.Sequential)]
    struct LsaUnicodeString {
        public ushort Length;
        public ushort MaximumLength;
        public IntPtr Buffer;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct LsaObjectAttributes {
        public int Length;
        public IntPtr RootDirectory;
        public IntPtr ObjectName;
        public uint Attributes;
        public IntPtr SecurityDescriptor;
        public IntPtr SecurityQualityOfService;
    }
    [DllImport("advapi32.dll", SetLastError = true)]
    static extern uint LsaOpenPolicy(IntPtr SystemName, ref LsaObjectAttributes ObjectAttributes, int DesiredAccess, out IntPtr PolicyHandle);
    [DllImport("advapi32.dll", SetLastError = true)]
    static extern uint LsaStorePrivateData(IntPtr PolicyHandle, IntPtr KeyName, IntPtr PrivateData);
    [DllImport("advapi32.dll")]
    static extern uint LsaClose(IntPtr ObjectHandle);
    static LsaUnicodeString NewLsaString(string value) {
        var s = new LsaUnicodeString();
        s.Buffer = Marshal.StringToHGlobalUni(value);
        s.Length = (ushort)(value.Length * 2);
        s.MaximumLength = (ushort)(s.Length + 2);
        return s;
    }
    public static void StoreDefaultPassword(string password) {
        var attrs = new LsaObjectAttributes();
        attrs.Length = Marshal.SizeOf(typeof(LsaObjectAttributes));
        IntPtr policy;
        uint err = LsaOpenPolicy(IntPtr.Zero, ref attrs, PolicyCreateSecret, out policy);
        if (err != 0) { throw new InvalidOperationException("LsaOpenPolicy: " + err); }
        try {
            var keyName = NewLsaString("DefaultPassword");
            IntPtr keyPtr = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(LsaUnicodeString)));
            Marshal.StructureToPtr(keyName, keyPtr, false);
            var secret = NewLsaString(password);
            IntPtr secretPtr = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(LsaUnicodeString)));
            Marshal.StructureToPtr(secret, secretPtr, false);
            err = LsaStorePrivateData(policy, keyPtr, secretPtr);
            if (err != 0) { throw new InvalidOperationException("LsaStorePrivateData: " + err); }
        } finally {
            LsaClose(policy);
        }
    }
}
'@
    }
    [CheckpointInstallWinlogonLsa]::StoreDefaultPassword($Password)
}

function Test-CheckpointKioskPasswordLocked {
    param([string] $AccountName = "CheckpointKiosk")
    $localUser = Get-LocalUser -Name $AccountName -ErrorAction SilentlyContinue
    if ($localUser -and (-not $localUser.UserMayChangePassword) -and $localUser.PasswordNeverExpires) {
        return $true
    }
    $net = (& net.exe user $AccountName 2>&1 | Out-String)
    $changeBlocked = ($net -match '(?i)Password changeable\s+No') -or ($net -match '(?i)User may change password\s+No')
    $neverExpires = ($localUser -and $localUser.PasswordNeverExpires) -or ($net -match '(?i)Password expires\s+Never')
    return $changeBlocked -and $neverExpires
}

# Module-scoped byte-stream seam for deterministic tests (ADJ-3). Default unset = live CSPRNG.
$script:CheckpointRandomPasswordByteStream = $null
$script:CheckpointRandomPasswordByteOffset = 0

function Set-CheckpointRandomPasswordByteStream {
    param(
        [byte[]] $Bytes,
        [string] $Hex
    )
    if (-not [string]::IsNullOrWhiteSpace($Hex)) {
        $hexClean = ($Hex -replace '\s', '')
        if (($hexClean.Length % 2) -ne 0) {
            throw "Set-CheckpointRandomPasswordByteStream: Hex length must be even"
        }
        $list = New-Object 'System.Collections.Generic.List[System.Byte]'
        for ($i = 0; $i -lt $hexClean.Length; $i += 2) {
            $list.Add([Convert]::ToByte($hexClean.Substring($i, 2), 16))
        }
        $Bytes = $list.ToArray()
    }
    if ($null -eq $Bytes) {
        throw "Set-CheckpointRandomPasswordByteStream: Bytes or Hex required"
    }
    $script:CheckpointRandomPasswordByteStream = $Bytes
    $script:CheckpointRandomPasswordByteOffset = 0
}

function Clear-CheckpointRandomPasswordByteStream {
    $script:CheckpointRandomPasswordByteStream = $null
    $script:CheckpointRandomPasswordByteOffset = 0
}

function Get-CheckpointPasswordRandomByte {
    if ($null -ne $script:CheckpointRandomPasswordByteStream) {
        if ($script:CheckpointRandomPasswordByteOffset -ge $script:CheckpointRandomPasswordByteStream.Length) {
            throw ("CheckpointRandomPasswordByteStream exhausted (offset={0} len={1})" -f $script:CheckpointRandomPasswordByteOffset, $script:CheckpointRandomPasswordByteStream.Length)
        }
        $b = $script:CheckpointRandomPasswordByteStream[$script:CheckpointRandomPasswordByteOffset]
        $script:CheckpointRandomPasswordByteOffset++
        return [byte]$b
    }
    $buf = New-Object byte[] 1
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try {
        $rng.GetBytes($buf)
    } finally {
        $rng.Dispose()
    }
    return [byte]$buf[0]
}

function Get-CheckpointUnbiasedIndex {
    param([Parameter(Mandatory)][int] $Modulus)
    if ($Modulus -le 0) {
        throw "Get-CheckpointUnbiasedIndex: Modulus must be > 0"
    }
    if ($Modulus -eq 1) {
        return 0
    }
    # Rejection sampling: accept b in [0, limit) where limit = floor(256/N)*N (ADJ-3 / M-07).
    $limit = [int]([Math]::Floor(256.0 / $Modulus) * $Modulus)
    while ($true) {
        $b = Get-CheckpointPasswordRandomByte
        if ($b -lt $limit) {
            return [int]($b % $Modulus)
        }
    }
}

function New-CheckpointRandomPassword {
    param([int] $Length = 24)
    if ($Length -lt 14) {
        throw "New-CheckpointRandomPassword: Length must be >= 14 (got $Length)"
    }

    $upper = "ABCDEFGHJKLMNPQRSTUVWXYZ"
    $lower = "abcdefghijkmnopqrstuvwxyz"
    $digits = "23456789"
    $symbols = "!@#"
    $combined = $upper + $lower + $digits + $symbols

    $chars = New-Object char[] $Length
    # Guaranteed class placements (positions randomized by Fisher-Yates below).
    $chars[0] = $upper[(Get-CheckpointUnbiasedIndex -Modulus $upper.Length)]
    $chars[1] = $lower[(Get-CheckpointUnbiasedIndex -Modulus $lower.Length)]
    $chars[2] = $digits[(Get-CheckpointUnbiasedIndex -Modulus $digits.Length)]
    $chars[3] = $symbols[(Get-CheckpointUnbiasedIndex -Modulus $symbols.Length)]
    for ($i = 4; $i -lt $Length; $i++) {
        $chars[$i] = $combined[(Get-CheckpointUnbiasedIndex -Modulus $combined.Length)]
    }

    # Unbiased Fisher-Yates: j drawn uniformly from [0, i] inclusive.
    for ($i = $Length - 1; $i -ge 1; $i--) {
        $j = Get-CheckpointUnbiasedIndex -Modulus ($i + 1)
        $tmp = $chars[$i]
        $chars[$i] = $chars[$j]
        $chars[$j] = $tmp
    }

    return (-join $chars)
}

function Invoke-CheckpointNative {
    param(
        [string] $FilePath,
        [string[]] $ArgumentList,
        [string] $FailureMessage = "native command failed"
    )
    & $FilePath @ArgumentList
    if ($LASTEXITCODE -ne 0) {
        throw "$FailureMessage (exit $LASTEXITCODE): $FilePath $($ArgumentList -join ' ')"
    }
}

function Get-CheckpointThirdPartyManifest {
    param([string] $RepoRoot)
    $path = Join-Path $RepoRoot "installer/third-party/versions.json"
    if (-not (Test-Path -LiteralPath $path)) {
        throw "Missing installer/third-party/versions.json"
    }
    return Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
}

function Save-FileSha256 {
    param([string] $Path)
    $hash = Get-FileHash -LiteralPath $Path -Algorithm SHA256
    return $hash.Hash.ToLowerInvariant()
}

function Assert-FileSha256 {
    param(
        [string] $Path,
        [string] $ExpectedSha256,
        [string] $Label
    )
    if ([string]::IsNullOrWhiteSpace($ExpectedSha256)) {
        throw "$Label sha256 must be pinned in installer/third-party/versions.json"
    }
    $actual = Save-FileSha256 $Path
    if ($actual -ne $ExpectedSha256.ToLowerInvariant()) {
        throw "$Label sha256 mismatch expected=$ExpectedSha256 actual=$actual"
    }
    Write-Host "installer-third-party: $Label sha256 verified ($actual)"
    return $actual
}

function Set-CheckpointServerJsonAcl {
    param([string] $ConfigPath)
    if (-not (Test-Path -LiteralPath $ConfigPath)) {
        throw "server.json not found at $ConfigPath"
    }
    icacls "$ConfigPath" /inheritance:r /grant:r "Administrators:(F)" "SYSTEM:(F)" | Out-Null
    if ($LASTEXITCODE -ne 0) {
        throw "icacls failed for server.json"
    }
}

function Set-KioskTrustFileAcl {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory = $true)]
        [string]$KioskAccount,
        [string]$Root = (Join-Path $env:ProgramData 'Checkpoint\kiosk')
    )

    if (-not (Test-Path -LiteralPath $Root)) {
        New-Item -ItemType Directory -Force -Path $Root | Out-Null
    }

    $kioskSid = $null
    try {
        $kioskSid = (New-Object System.Security.Principal.NTAccount($KioskAccount)).Translate(
            [System.Security.Principal.SecurityIdentifier]).Value
    }
    catch {
        $msg = "Set-KioskTrustFileAcl: failed to resolve SID for kiosk account '$KioskAccount': $($_.Exception.Message)"
        Write-Error $msg
        throw $msg
    }

    $trustNames = @('setup.json', 'admin-lock.json')
    foreach ($name in $trustNames) {
        $path = Join-Path $Root $name
        if (-not (Test-Path -LiteralPath $path)) {
            [System.IO.File]::WriteAllText($path, '')
        }

        icacls $path /setowner "NT AUTHORITY\SYSTEM" | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "icacls setowner failed for $path" }
        icacls $path /inheritance:r `
            /grant:r "SYSTEM:(F)" "Administrators:(F)" "${KioskAccount}:(R)" `
            /deny "${KioskAccount}:(W,D,WDAC,WO)" | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "icacls failed for $path" }
    }

    icacls $Root /setowner "NT AUTHORITY\SYSTEM" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "icacls setowner failed for $Root" }
    icacls $Root /inheritance:r `
        /grant:r "SYSTEM:(OI)(CI)(F)" "Administrators:(OI)(CI)(F)" "${KioskAccount}:(OI)(CI)(RX)" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "icacls failed for directory $Root" }
}

function Get-CheckpointIranTimeZone {
    try {
        return [System.TimeZoneInfo]::FindSystemTimeZoneById("Iran Standard Time")
    } catch {
        return [System.TimeZoneInfo]::FindSystemTimeZoneById("Asia/Tehran")
    }
}

function Get-CheckpointDailyBackupStartBoundaryUtc {
    $tehran = Get-CheckpointIranTimeZone
    $localNine = [DateTime]::SpecifyKind([DateTime]::Today.AddHours(9), [DateTimeKind]::Unspecified)
    return [System.TimeZoneInfo]::ConvertTimeToUtc($localNine, $tehran).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'")
}

$script:CheckpointDailyBackupWarnPersian = [string]::new([char[]]@(0x0628, 0x06A9, 0x0627, 0x067E, 0x0020, 0x0631, 0x0648, 0x0632, 0x0627, 0x0646, 0x0647, 0x0020, 0x062B, 0x0628, 0x062A, 0x0020, 0x0646, 0x0634, 0x062F, 0x061B, 0x0020, 0x0646, 0x0635, 0x0627, 0x0628, 0x0020, 0x0631, 0x0627, 0x0020, 0x062F, 0x0648, 0x0628, 0x0627, 0x0631, 0x0647, 0x0020, 0x0627, 0x062C, 0x0631, 0x0627, 0x0020, 0x06A9, 0x0646, 0x06CC, 0x062F))

function Get-CheckpointDailyBackupWarnPersianText {
    return $script:CheckpointDailyBackupWarnPersian
}

function Write-CheckpointInstallDiagnosticSafe {
    param(
        [Parameter(Mandatory)][string] $Path,
        [string] $Content = "",
        [string] $Line = "",
        [switch] $AppendLine
    )
    try {
        if ($AppendLine -or (-not [string]::IsNullOrEmpty($Line))) {
            Add-CheckpointUtf8NoBomLine -Path $Path -Line $Line
        } else {
            Set-CheckpointUtf8NoBomFile -Path $Path -Content $Content
        }
        return $true
    } catch {
        $leaf = [System.IO.Path]::GetFileName($Path)
        if ([string]::IsNullOrEmpty($leaf)) { $leaf = $Path }
        Write-Host "CHECKPOINT_DAILY_BACKUP_WARN_WRITE_FAILED file=$leaf error=$($_.Exception.Message)"
        return $false
    }
}

function Get-CheckpointVolumeFreeBytes {
    param([string] $Path)
    try {
        if ([string]::IsNullOrWhiteSpace($Path)) { return -1 }
        $root = [System.IO.Path]::GetPathRoot((Get-CheckpointFullPath $Path))
        if ([string]::IsNullOrWhiteSpace($root)) { return -1 }
        $drive = $root.TrimEnd('\')
        if ($drive.Length -eq 2 -and $drive[1] -eq ':') {
            $di = [System.IO.DriveInfo]::new($drive)
            return [int64]$di.AvailableFreeSpace
        }
    } catch {
    }
    return -1
}

function Test-CheckpointReparsePoint {
    param([Parameter(Mandatory)][string] $Path)
    if (-not (Test-CheckpointDirectoryExists $Path) -and -not (Test-CheckpointFileExists $Path)) { return $false }
    try {
        $item = Get-Item -LiteralPath $Path -Force -ErrorAction Stop
        return ($item.Attributes -band [System.IO.FileAttributes]::ReparsePoint) -ne 0
    } catch {
        return $false
    }
}

function Set-CheckpointTaskXmlStagingAcl {
    param([Parameter(Mandatory)][string] $DirectoryPath)
    if ($env:CHECKPOINT_HARNESS_SKIP_INSTALL_ACL -eq '1') { return }
    if (-not (Test-CheckpointDirectoryExists $DirectoryPath)) {
        New-Item -ItemType Directory -Force -Path $DirectoryPath | Out-Null
    }
    if (Test-CheckpointReparsePoint -Path $DirectoryPath) {
        throw "Task XML staging path is a reparse point: $DirectoryPath"
    }
    & icacls.exe $DirectoryPath /setowner "Administrators" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "icacls setowner failed for $DirectoryPath" }
    & icacls.exe $DirectoryPath /inheritance:r /grant:r "SYSTEM:(OI)(CI)(F)" "Administrators:(OI)(CI)(F)" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "icacls grant failed for $DirectoryPath" }
}

function Write-CheckpointRegisterHostDiagnostic {
    param(
        [Parameter(Mandatory)][string] $Prefix,
        [hashtable] $Fields
    )
    $parts = New-Object System.Collections.Generic.List[string]
    # Inno acceptance and support tooling consume the operation immediately after the prefix.
    $keys = @($Fields.Keys | Sort-Object)
    if ($Fields.ContainsKey('op')) {
        $keys = @('op') + @($keys | Where-Object { $_ -ne 'op' })
    }
    foreach ($key in $keys) {
        $val = [string]$Fields[$key]
        if ($val -match '\s') { $val = $val -replace '\s+', '_' }
        $parts.Add("${key}=$val") | Out-Null
    }
    $line = "$Prefix $($parts -join ' ')"
    # Stderr is captured by harness Start-Process redirects on PS 5.1 (Write-Host/Write-Output are not).
    [Console]::Error.WriteLine($line)
    try { [Console]::Error.Flush() } catch { }
}

function Remove-CheckpointRegisterProbeFile {
    param([Parameter(Mandatory)][string] $DirectoryPath)
    $probe = Join-Path $DirectoryPath ".checkpoint-register-probe.tmp"
    Remove-CheckpointFileSafe -Path $probe
}

function Invoke-CheckpointRegisterPathProbe {
    param(
        [Parameter(Mandatory)][string] $DirectoryPath,
        [Parameter(Mandatory)][string] $Label
    )
    if ($env:CHECKPOINT_REGISTER_PROBE_THROW -eq "1" -and $Label -eq "staging") {
        throw "CHECKPOINT_REGISTER_PROBE_THROW harness-only throw label=$Label"
    }
    Remove-CheckpointRegisterProbeFile -DirectoryPath $DirectoryPath
    $probe = Join-Path $DirectoryPath ".checkpoint-register-probe.tmp"
    $freeBytes = Get-CheckpointVolumeFreeBytes -Path $probe
    if ($env:CHECKPOINT_REGISTER_PROBE_BLOCK_STAGING -eq "1" -and $Label -eq "staging") {
        Write-CheckpointRegisterHostDiagnostic -Prefix "CHECKPOINT_REGISTER_PROBE" -Fields @{
            probe         = $Label
            targetPath    = $probe
            exceptionType = "System.UnauthorizedAccessException"
            hresult       = "-2147024891"
            freeBytes     = [string]$freeBytes
            outcome       = "failed"
        }
        Remove-CheckpointRegisterProbeFile -DirectoryPath $DirectoryPath
        return
    }
    if ($env:CHECKPOINT_REGISTER_PROBE_BLOCK_USERTEMP -eq "1" -and $Label -eq "userTemp") {
        Write-CheckpointRegisterHostDiagnostic -Prefix "CHECKPOINT_REGISTER_PROBE" -Fields @{
            probe         = $Label
            targetPath    = $probe
            exceptionType = "System.UnauthorizedAccessException"
            hresult       = "-2147024891"
            freeBytes     = [string]$freeBytes
            outcome       = "failed"
        }
        Remove-CheckpointRegisterProbeFile -DirectoryPath $DirectoryPath
        return
    }
    if ($env:CHECKPOINT_REGISTER_PROBE_SIMULATE_DISK_FULL -eq "1" -and $Label -eq "staging") {
        Write-CheckpointRegisterHostDiagnostic -Prefix "CHECKPOINT_REGISTER_PROBE" -Fields @{
            probe        = $Label
            targetPath   = $probe
            exceptionType = "IOException"
            hresult      = "112"
            freeBytes    = "0"
            outcome      = "simulated_disk_full"
        }
        return
    }
    try {
        $bytes = [System.Text.Encoding]::UTF8.GetBytes("probe")
        [System.IO.File]::WriteAllBytes($probe, $bytes)
        [System.IO.File]::Delete($probe)
        Write-CheckpointRegisterHostDiagnostic -Prefix "CHECKPOINT_REGISTER_PROBE" -Fields @{
            probe      = $Label
            targetPath = $probe
            outcome    = "ok"
            freeBytes  = [string]$freeBytes
        }
    } catch {
        $hr = $_.Exception.HResult
        Write-CheckpointRegisterHostDiagnostic -Prefix "CHECKPOINT_REGISTER_PROBE" -Fields @{
            probe         = $Label
            targetPath    = $probe
            exceptionType = $_.Exception.GetType().FullName
            hresult       = [string]$hr
            freeBytes     = [string]$freeBytes
            outcome       = "failed"
        }
    } finally {
        Remove-CheckpointRegisterProbeFile -DirectoryPath $DirectoryPath
    }
}

function ConvertTo-CheckpointTaskXmlText {
    param([string] $Value)
    return ($Value -replace '&', '&amp;' -replace '<', '&lt;' -replace '>', '&gt;')
}

function Invoke-CheckpointRegisterDailyBackup {
    param(
        [Parameter(Mandatory)][string] $BackupScriptPath,
        [string] $SecondaryBackupDir = "",
        [Parameter(Mandatory)][string] $LogsDir,
        [Parameter(Mandatory)][string] $InstallRoot,
        [ValidateSet("Stop", "WarnUpgrade")][string] $FailureMode = "Stop",
        [string] $InstallPhase = "",
        [switch] $InternalTestPreflightThrow
    )

    $global:CheckpointRegisterDailyBackupSucceeded = $false
    $taskName = "CheckpointDailyBackup"
    $registerLog = Join-Path $LogsDir "checkpoint-daily-backup-register.log"
    $upgradeLog = Join-Path $LogsDir "upgrade.log"
    $warnFlag = Join-Path $LogsDir "backup-task-missing.flag"
    $toolsTmp = Join-Path $InstallRoot "tools\tmp"
    $stagingRoot = Join-Path $InstallRoot "tools"

    $preflight = @{}
    $tempXmlWriteFailed = $false
    $lastExit = 0
    $attempts = 0
    $taskPresent = "unknown"
    $regInvokeResult = $null
    $regInvokeThrow = $null

    function Write-RegLog([string] $Line) {
        Write-CheckpointInstallDiagnosticSafe -Path $registerLog -AppendLine -Line $Line | Out-Null
    }

  try {
    if ($InternalTestPreflightThrow) {
        $preflight = @{
            freeTempMB   = "unknown"
            freeSystemMB = "unknown"
            freeDataMB   = "unknown"
        }
        $pfLine = "checkpointDailyBackup=preflight freeTempMB=unknown freeSystemMB=unknown freeDataMB=unknown internalTestPreflightThrow=1"
        Write-CheckpointInstallDiagnosticSafe -Path $upgradeLog -AppendLine -Line "$(Get-Date -Format o) $pfLine" | Out-Null
    } else {
    foreach ($pair in @(
            @{ Key = "freeTempMB"; Path = { [System.IO.Path]::GetTempPath() }; Low = $true }
            @{ Key = "freeSystemMB"; Path = { $env:SystemRoot }; Low = $true }
            @{ Key = "freeDataMB"; Path = { $InstallRoot }; Low = $false }
        )) {
        try {
            $path = & $pair.Path
            $free = Get-CheckpointVolumeFreeBytes -Path $path
            if ($env:CHECKPOINT_REGISTER_TEST_LOW_FREE_MB -eq "1" -and $pair.Low) {
                $preflight[$pair.Key] = "1"
            } elseif ($free -ge 0) {
                $preflight[$pair.Key] = [string]([Math]::Floor($free / 1MB))
            } else {
                $preflight[$pair.Key] = "unknown"
            }
        } catch {
            $preflight[$pair.Key] = "unknown"
        }
    }
    $pfLine = "checkpointDailyBackup=preflight " + (($preflight.GetEnumerator() | ForEach-Object { "$($_.Key)=$($_.Value)" }) -join " ")
    Write-CheckpointInstallDiagnosticSafe -Path $upgradeLog -AppendLine -Line "$(Get-Date -Format o) $pfLine" | Out-Null
    }

    foreach ($probePair in @(
            @{ Path = $toolsTmp; Label = "staging" }
            @{ Path = [System.IO.Path]::GetTempPath(); Label = "userTemp" }
        )) {
        try {
            Invoke-CheckpointRegisterPathProbe -DirectoryPath $probePair.Path -Label $probePair.Label
        } catch {
            Write-CheckpointRegisterHostDiagnostic -Prefix "CHECKPOINT_REGISTER_PROBE" -Fields @{
                probe         = $probePair.Label
                targetPath    = $probePair.Path
                exceptionType = $_.Exception.GetType().FullName
                hresult       = [string]$_.Exception.HResult
                freeBytes     = [string](Get-CheckpointVolumeFreeBytes -Path $probePair.Path)
                outcome       = "failed"
            }
        }
    }

    $xmlPath = $null
    try {
        if (Test-CheckpointReparsePoint -Path $stagingRoot) {
            throw "tools directory is a reparse point"
        }
        Set-CheckpointTaskXmlStagingAcl -DirectoryPath $toolsTmp
        $xmlPath = Join-Path $toolsTmp "checkpoint-daily-backup-task.xml"
        $argList = "-NoProfile -ExecutionPolicy Bypass -File `"$BackupScriptPath`""
        if (-not [string]::IsNullOrWhiteSpace($SecondaryBackupDir)) {
            $argList += " -SecondaryBackupDir `"$SecondaryBackupDir`""
        }
        $argList = ConvertTo-CheckpointTaskXmlText $argList
        $startBoundary = Get-CheckpointDailyBackupStartBoundaryUtc
        $xml = @"
<?xml version="1.0" encoding="UTF-16"?>
<Task version="1.4" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
  <RegistrationInfo><URI>\$taskName</URI></RegistrationInfo>
  <Triggers>
    <CalendarTrigger>
      <StartBoundary>$startBoundary</StartBoundary>
      <ScheduleByDay><DaysInterval>1</DaysInterval></ScheduleByDay>
    </CalendarTrigger>
  </Triggers>
  <Principals><Principal id="Author"><UserId>S-1-5-18</UserId><RunLevel>HighestAvailable</RunLevel></Principal></Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <StartWhenAvailable>true</StartWhenAvailable>
    <Enabled>true</Enabled>
  </Settings>
  <Actions>
    <Exec>
      <Command>powershell.exe</Command>
      <Arguments>$argList</Arguments>
    </Exec>
  </Actions>
</Task>
"@
        Set-Content -LiteralPath $xmlPath -Value $xml -Encoding Unicode -ErrorAction Stop
        & icacls.exe $xmlPath /inheritance:r /grant:r "SYSTEM:(F)" "Administrators:(F)" | Out-Null
    } catch {
        $tempXmlWriteFailed = $true
        Write-RegLog "$(Get-Date -Format o) tempXmlWriteFailed=1 error=$($_.Exception.Message)"
        Write-CheckpointRegisterHostDiagnostic -Prefix "CHECKPOINT_SCHTASKS_DIAG" -Fields @{
            exceptionType = $_.Exception.GetType().FullName
            hresult       = [string]$_.Exception.HResult
            targetPath    = [string]$xmlPath
            freeBytes     = [string](Get-CheckpointVolumeFreeBytes -Path $toolsTmp)
        }
    }

    # F-2 follow-up: per-call schtasks timeout is not enforced here; retries use Start-Sleep only (see plan F-2).
    $failMode = $env:CHECKPOINT_SCHTASKS_CREATE_FAIL_MODE
    if ([string]::IsNullOrWhiteSpace($failMode)) { $failMode = "off" }
    $maxAttempts = 3
    $registered = $false
    if ($xmlPath -and (Test-CheckpointFileExists $xmlPath)) {
        for ($i = 1; $i -le $maxAttempts; $i++) {
            $attempts = $i
            $shouldFail = ($failMode -eq "always") -or ($failMode -eq "once" -and $i -eq 1)
            $waitSignal = $env:CHECKPOINT_SCHTASKS_CREATE_WAIT_SIGNAL
            if (-not [string]::IsNullOrWhiteSpace($waitSignal)) {
                $waitDeadline = [DateTime]::UtcNow.AddMinutes(2)
                while (-not (Test-CheckpointFileExists $waitSignal) -and [DateTime]::UtcNow -lt $waitDeadline) {
                    Start-Sleep -Milliseconds 50
                }
            }
            $oldEap = $ErrorActionPreference
            $ErrorActionPreference = "Continue"
            $createExit = 1
            try {
                $out = & schtasks.exe /Create /TN $taskName /XML $xmlPath /F 2>&1
                $createExit = $LASTEXITCODE
            } finally {
                $ErrorActionPreference = $oldEap
            }
            $combined = ($out | Out-String).Trim()
            if ($shouldFail -and $failMode -ne "off") {
                if ($createExit -eq 0) { $createExit = -2147467259 }
            }
            $lastExit = $createExit
            Write-RegLog "$(Get-Date -Format o) attempt=$i exit=$lastExit $combined"
            Write-CheckpointRegisterHostDiagnostic -Prefix "CHECKPOINT_SCHTASKS" -Fields @{
                op      = "Create"
                attempt = [string]$i
                exit    = [string]$lastExit
            }
            if ($combined) {
                Write-CheckpointRegisterHostDiagnostic -Prefix "CHECKPOINT_SCHTASKS_OUTPUT" -Fields @{
                    attempt = [string]$i
                    text    = $(if ($combined.Length -gt 400) { $combined.Substring(0, 400) } else { $combined })
                }
            }
            if ($createExit -eq 0) {
                $registered = $true
                break
            }
            if ($i -lt $maxAttempts) { Start-Sleep -Seconds 1 }
        }
        if (-not $registered -and $lastExit -eq 0) {
            $registered = $true
        }
    } else {
        $lastExit = -2147467259
        Write-RegLog "$(Get-Date -Format o) attempt=0 exit=$lastExit error=xml_missing_or_write_failed"
    }

    $oldEap = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    $queryExit = 1
    try {
        $q = & schtasks.exe /Query /TN $taskName /FO LIST 2>&1
        $queryExit = $LASTEXITCODE
    } finally {
        $ErrorActionPreference = $oldEap
    }
    $taskPresent = if ($queryExit -eq 0) { "true" } else { "false" }
    Write-RegLog "$(Get-Date -Format o) taskPresent=$taskPresent"
    if (-not $registered -and $taskPresent -eq "true" -and $lastExit -eq 0) {
        $registered = $true
    }

    if ($registered) {
        $global:CheckpointRegisterDailyBackupSucceeded = $true
        $regInvokeResult = @{ Success = $true; Attempts = $attempts; LastExit = $lastExit; TaskPresent = $taskPresent }
        $oldEapChange = $ErrorActionPreference
        $ErrorActionPreference = "Continue"
        try {
            $null = & schtasks.exe /Change /TN $taskName /TZ "Iran Standard Time" 2>&1
            # F-1: /Change /TZ failure is log-only; upgrade exit is unchanged.
            $tzExit = $LASTEXITCODE
            if ($tzExit -ne 0) {
                Write-RegLog "$(Get-Date -Format o) changeTzExit=$tzExit"
            }
            if ((Test-CheckpointFileExists $warnFlag) -or (Test-Path -LiteralPath $warnFlag)) {
                Remove-CheckpointFileSafe -Path $warnFlag
            }
        } finally {
            $ErrorActionPreference = $oldEapChange
        }
    }
    elseif ($FailureMode -eq "WarnUpgrade") {
        $warnLine = "CHECKPOINT_DAILY_BACKUP_TASK_NOT_REGISTERED action=re-run_Setup_to_register_daily_backup freeTempMB=$($preflight['freeTempMB']) freeSystemMB=$($preflight['freeSystemMB']) freeDataMB=$($preflight['freeDataMB']) taskPresent=$taskPresent lastExit=$lastExit attempts=$attempts tempXmlWriteFailed=$([int]$tempXmlWriteFailed)"
        Write-CheckpointInstallDiagnosticSafe -Path $upgradeLog -AppendLine -Line "$(Get-Date -Format o) $warnLine" | Out-Null
        $persian = Get-CheckpointDailyBackupWarnPersianText
        Write-CheckpointInstallDiagnosticSafe -Path $upgradeLog -AppendLine -Line "$(Get-Date -Format o) $persian" | Out-Null
        Write-CheckpointInstallDiagnosticSafe -Path $warnFlag -Content "1" | Out-Null
        $regInvokeResult = @{ Success = $false; Warn = $true; Attempts = $attempts; LastExit = $lastExit; TaskPresent = $taskPresent }
    }
    elseif ($lastExit -eq 0 -and $taskPresent -eq "true") {
        $global:CheckpointRegisterDailyBackupSucceeded = $true
        $regInvokeResult = @{ Success = $true; Attempts = $attempts; LastExit = $lastExit; TaskPresent = $taskPresent }
    }
    else {
        $regInvokeThrow = "schtasks /Create failed for $taskName (exit $lastExit)"
    }
  } finally {
    if ($xmlPath) {
        Remove-CheckpointFileSafe -Path $xmlPath
    }
  }
    if ($null -ne $regInvokeResult) { return $regInvokeResult }
    if ($regInvokeThrow) { throw $regInvokeThrow }
}

function Get-CheckpointInstallLayout {
    param(
        [string] $ToolsRoot = $PSScriptRoot,
        [string] $InstallDir = ""
    )

    $legacyData = if ($env:ProgramData) { Join-Path $env:ProgramData "Checkpoint" } else { "C:\ProgramData\Checkpoint" }
    $legacyServer = "C:\Program Files\Checkpoint\Server"
    $legacyPg = "C:\Program Files\Checkpoint\PostgreSQL"

    function Read-Marker([string] $MarkerPath) {
        if (-not (Test-Path -LiteralPath $MarkerPath)) { return $null }
        try {
            return Get-Content -LiteralPath $MarkerPath -Raw | ConvertFrom-Json
        } catch {
            return $null
        }
    }

    if (-not [string]::IsNullOrWhiteSpace($InstallDir)) {
        $root = $InstallDir.TrimEnd('\')
        $unifiedMarker = Join-Path $root "config\install-layout.json"
        $marker = Read-Marker $unifiedMarker
        if ($marker -and [string]$marker.layout -eq "unified") {
            return [pscustomobject]@{
                Layout     = "unified"
                InstallRoot = [string]$marker.installRoot
                ServerDir  = [string]$marker.serverDir
                PgRoot     = [string]$marker.pgRoot
                DataRoot   = [string]$marker.dataRoot
                ToolsDir   = Join-Path ([string]$marker.installRoot) "tools"
                DocsDir    = Join-Path ([string]$marker.installRoot) "docs"
            }
        }
        if (Test-Path -LiteralPath (Join-Path $root "GameClub.Server.exe")) {
            return [pscustomobject]@{
                Layout      = "legacy"
                InstallRoot = $root
                ServerDir   = $root
                PgRoot      = $legacyPg
                DataRoot    = $legacyData
                ToolsDir    = Join-Path $root "tools"
                DocsDir     = Join-Path $root "docs"
            }
        }
        return [pscustomobject]@{
            Layout      = "unified"
            InstallRoot = $root
            ServerDir   = Join-Path $root "Server"
            PgRoot      = Join-Path $root "PostgreSQL"
            DataRoot    = $root
            ToolsDir    = Join-Path $root "tools"
            DocsDir     = Join-Path $root "docs"
        }
    }

    $tools = $ToolsRoot
    if ([string]::IsNullOrWhiteSpace($tools)) { $tools = $PSScriptRoot }
    $parent = Split-Path -Parent $tools
    $unifiedMarker = Join-Path $parent "config\install-layout.json"
    $marker = Read-Marker $unifiedMarker
    if ($marker -and [string]$marker.layout -eq "unified") {
        return [pscustomobject]@{
            Layout      = "unified"
            InstallRoot = [string]$marker.installRoot
            ServerDir   = [string]$marker.serverDir
            PgRoot      = [string]$marker.pgRoot
            DataRoot    = [string]$marker.dataRoot
            ToolsDir    = $tools
            DocsDir     = Join-Path ([string]$marker.installRoot) "docs"
        }
    }

    $legacyMarker = Join-Path $legacyData "config\install-layout.json"
    $legacyMarked = Read-Marker $legacyMarker
    if ($legacyMarked -and [string]$legacyMarked.layout -eq "legacy") {
        return [pscustomobject]@{
            Layout      = "legacy"
            InstallRoot = [string]$legacyMarked.installRoot
            ServerDir   = [string]$legacyMarked.serverDir
            PgRoot      = [string]$legacyMarked.pgRoot
            DataRoot    = [string]$legacyMarked.dataRoot
            ToolsDir    = $tools
            DocsDir     = Join-Path ([string]$legacyMarked.serverDir) "docs"
        }
    }

    if ((Split-Path -Leaf $parent) -eq "Server") {
        return [pscustomobject]@{
            Layout      = "legacy"
            InstallRoot = $parent
            ServerDir   = $parent
            PgRoot      = $legacyPg
            DataRoot    = $legacyData
            ToolsDir    = $tools
            DocsDir     = Join-Path $parent "docs"
        }
    }

    if (Test-Path -LiteralPath (Join-Path $legacyData "config\server.json")) {
        return [pscustomobject]@{
            Layout      = "legacy"
            InstallRoot = $legacyServer
            ServerDir   = $legacyServer
            PgRoot      = $legacyPg
            DataRoot    = $legacyData
            ToolsDir    = Join-Path $legacyServer "tools"
            DocsDir     = Join-Path $legacyServer "docs"
        }
    }

    return [pscustomobject]@{
        Layout      = "legacy"
        InstallRoot = $legacyServer
        ServerDir   = $legacyServer
        PgRoot      = $legacyPg
        DataRoot    = $legacyData
        ToolsDir    = Join-Path $legacyServer "tools"
        DocsDir     = Join-Path $legacyServer "docs"
    }
}

function Write-CheckpointInstallLayoutMarker {
    param(
        [Parameter(Mandatory)][string] $Layout,
        [Parameter(Mandatory)][string] $InstallRoot,
        [Parameter(Mandatory)][string] $ServerDir,
        [Parameter(Mandatory)][string] $PgRoot,
        [Parameter(Mandatory)][string] $DataRoot
    )
    $configDir = Join-Path $DataRoot "config"
    if (-not (Test-Path -LiteralPath $configDir)) {
        New-Item -ItemType Directory -Force -Path $configDir | Out-Null
    }
    $marker = [ordered]@{
        layout      = $Layout
        installRoot = $InstallRoot
        serverDir   = $ServerDir
        pgRoot      = $PgRoot
        dataRoot    = $DataRoot
    }
    $json = $marker | ConvertTo-Json
    Set-Content -LiteralPath (Join-Path $configDir "install-layout.json") -Value $json -Encoding UTF8
}

function Set-CheckpointInstallAcl {
    param([Parameter(Mandatory)][string] $InstallRoot, [string] $Layout = "unified")
    if ($env:CHECKPOINT_HARNESS_SKIP_INSTALL_ACL -eq '1') { return }
    $root = $InstallRoot.TrimEnd('\')
    $children = @()
    if ($Layout -eq "unified") {
        $children = @("Server", "PostgreSQL", "tools", "docs", "_thirdparty", "config", "pgdata", "backups", "logs")
    } else {
        $children = @("tools", "docs", "_thirdparty")
    }

    function Invoke-Icacls([string] $Path, [string[]] $AclArgs) {
        if (-not (Test-Path -LiteralPath $Path)) { return }
        $all = @($Path) + $AclArgs
        & icacls.exe @all | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "icacls failed for $Path" }
    }

    Invoke-Icacls $root @("/setowner", "Administrators")
    Invoke-Icacls $root @("/inheritance:r", "/grant:r", "SYSTEM:(OI)(CI)F", "Administrators:(OI)(CI)F", "Users:(OI)(CI)RX")
    foreach ($name in $children) {
        $path = Join-Path $root $name
        if (-not (Test-Path -LiteralPath $path)) { continue }
        Invoke-Icacls $path @("/setowner", "Administrators")
        if ($name -in @("config", "pgdata", "backups")) {
            Invoke-Icacls $path @("/inheritance:r", "/grant:r", "SYSTEM:(OI)(CI)F", "Administrators:(OI)(CI)F")
        } elseif ($name -eq "logs") {
            Invoke-Icacls $path @("/inheritance:r", "/grant:r", "SYSTEM:(OI)(CI)F", "Administrators:(OI)(CI)F", "Users:(OI)(CI)R")
        } else {
            Invoke-Icacls $path @("/inheritance:r", "/grant:r", "SYSTEM:(OI)(CI)F", "Administrators:(OI)(CI)F", "Users:(OI)(CI)RX")
        }
    }
}

function Get-CheckpointSetupFailureIniPath {
    param(
        [string] $InstallDir = "",
        [string] $LogsDir = ""
    )
    if (-not [string]::IsNullOrWhiteSpace($LogsDir)) {
        return (Join-Path $LogsDir "checkpoint-setup-failure.ini")
    }
    $layout = Get-CheckpointInstallLayout -InstallDir $InstallDir
    return Join-Path $layout.DataRoot "logs\checkpoint-setup-failure.ini"
}

function Clear-CheckpointSetupFailureRecord {
    param(
        [string] $InstallDir = "",
        [string] $LogsDir = ""
    )
    $path = Get-CheckpointSetupFailureIniPath -InstallDir $InstallDir -LogsDir $LogsDir
    if ((Test-CheckpointFileExists $path) -or (Test-Path -LiteralPath $path)) {
        Remove-CheckpointFileSafe -Path $path
    }
}

function Write-CheckpointSetupFailureRecord {
    param(
        [Parameter(Mandatory)][string] $Phase,
        [Parameter(Mandatory)][int] $InstallerExitCode,
        [string] $Message = "",
        [string] $InstallDir = "",
        [string] $LogsDir = ""
    )
    if ([string]::IsNullOrWhiteSpace($LogsDir)) {
        $layout = Get-CheckpointInstallLayout -InstallDir $InstallDir
        $LogsDir = Join-Path $layout.DataRoot "logs"
    }
    New-Item -ItemType Directory -Force -Path $LogsDir | Out-Null
    $path = Get-CheckpointSetupFailureIniPath -LogsDir $LogsDir
    $lines = @(
        "installerExitCode=$InstallerExitCode",
        "phase=$Phase",
        "message=$($Message -replace '[\r\n]', ' ')"
    )
    Set-CheckpointUtf8NoBomFile -Path $path -Content ($lines -join "`n")
    Write-Host "CHECKPOINT_SETUP_FAILURE recorded exit=$InstallerExitCode phase=$Phase"
}

function Wait-CheckpointGuardRunning {
    <#
    R10j (BL-rr8-1, product ruling): kiosk Setup may report success only when CheckpointGuard is already Running;
    the 60 s service recovery is not acceptable. Start-Service returns as soon as the SCM sees SERVICE_RUNNING,
    which a Guard that dies right after OnStart also reaches, so a single Running sample is not enough: wait up to
    TimeoutSeconds for Running to hold for StableSeconds. Stopped after the start request fails at once.
    Returns @{ Ok; Reason; Status; ElapsedMs }. GetStatus/Sleep are injectable for the box static test.
    #>
    param(
        [int] $TimeoutSeconds = 30,
        [double] $StableSeconds = 5,
        [int] $PollMilliseconds = 500,
        [scriptblock] $GetStatus = { $s = Get-Service CheckpointGuard -ErrorAction SilentlyContinue; if ($s) { [string]$s.Status } else { "Missing" } },
        [scriptblock] $Sleep = { param([int] $Ms) Start-Sleep -Milliseconds $Ms }
    )
    $clock = [System.Diagnostics.Stopwatch]::StartNew()
    $runningSinceMs = -1
    $status = "Unknown"
    while ($true) {
        $status = [string](& $GetStatus)
        $now = [int]$clock.ElapsedMilliseconds
        if ($status -eq "Running") {
            if ($runningSinceMs -lt 0) { $runningSinceMs = $now }
            if (($now - $runningSinceMs) -ge ($StableSeconds * 1000)) {
                return @{ Ok = $true; Reason = "running_stable"; Status = $status; ElapsedMs = $now }
            }
        } else {
            $runningSinceMs = -1
            if ($status -eq "Stopped" -or $status -eq "Missing") {
                return @{ Ok = $false; Reason = "guard_stopped_after_start"; Status = $status; ElapsedMs = $now }
            }
        }
        if ($now -ge ($TimeoutSeconds * 1000)) {
            return @{ Ok = $false; Reason = "guard_not_running_within_${TimeoutSeconds}s"; Status = $status; ElapsedMs = $now }
        }
        & $Sleep $PollMilliseconds
    }
}

function Test-CheckpointGuardMarkedForDeletion {
    <#
    Issue #84 / ADJ-2: detect SCM delete-pending via real signals (DeleteFlag=1 and/or Win32 1072),
    not status-text parsing. -Probe is injectable so box Pester can drive it deterministically.
    #>
    param(
        [string] $ServiceName = "CheckpointGuard",
        [scriptblock] $Probe = $null
    )
    if ($null -ne $Probe) {
        return [bool](& $Probe)
    }
    $key = "HKLM:\SYSTEM\CurrentControlSet\Services\$ServiceName"
    if (Test-Path -LiteralPath $key) {
        try {
            $flag = (Get-ItemProperty -LiteralPath $key -Name DeleteFlag -ErrorAction SilentlyContinue).DeleteFlag
            if ([int]$flag -eq 1) { return $true }
        } catch { }
    }
    # ERROR_SERVICE_MARKED_FOR_DELETE = 1072: sc config against a delete-pending service.
    # BLOCKER-2: use start= auto (idempotent for CheckpointGuard Automatic) — never start= demand.
    $prev = $global:LASTEXITCODE
    try {
        $null = & sc.exe config $ServiceName start= auto 2>&1
        if ($LASTEXITCODE -eq 1072) { return $true }
    } finally {
        if ($null -ne $prev) { $global:LASTEXITCODE = $prev } else { $global:LASTEXITCODE = 0 }
    }
    return $false
}

function Wait-CheckpointGuardServiceDeleted {
    <#
    Issue #84 AC-1: after sc stop/delete, poll until CheckpointGuard is fully gone (Missing and not
    marked-for-delete). Bounded deadline; injectable GetStatus / TestMarked / Sleep (no fixed-sleep fix).
    Returns @{ Ok; Reason; Status; MarkedForDeletion; ElapsedMs }.
    #>
    param(
        [int] $TimeoutSeconds = 60,
        [int] $PollMilliseconds = 250,
        [scriptblock] $GetStatus = { $s = Get-Service CheckpointGuard -ErrorAction SilentlyContinue; if ($s) { [string]$s.Status } else { "Missing" } },
        [scriptblock] $TestMarked = { Test-CheckpointGuardMarkedForDeletion },
        [scriptblock] $Sleep = { param([int] $Ms) Start-Sleep -Milliseconds $Ms }
    )
    $clock = [System.Diagnostics.Stopwatch]::StartNew()
    $status = "Unknown"
    $marked = $false
    while ($true) {
        $status = [string](& $GetStatus)
        $marked = [bool](& $TestMarked)
        $now = [int]$clock.ElapsedMilliseconds
        # M-03: Missing alone is not enough while DeleteFlag/1072 still says pending.
        if ($status -eq "Missing" -and -not $marked) {
            return @{ Ok = $true; Reason = "deleted"; Status = $status; MarkedForDeletion = $false; ElapsedMs = $now }
        }
        if ($now -ge ($TimeoutSeconds * 1000)) {
            return @{
                Ok                 = $false
                Reason             = "guard_not_deleted_within_${TimeoutSeconds}s"
                Status             = $status
                MarkedForDeletion  = $marked
                ElapsedMs          = $now
            }
        }
        & $Sleep $PollMilliseconds
    }
}

function Wait-CheckpointGuardReadyForRegister {
    <#
    Issue #84 AC-2/AC-8 / ADJ-2/ADJ-6: wait until Gone (New-Service) or Reusable (exists, not delete-pending;
    Running is reusable in-place for B-7). Abort on deadline while still marked/transitional.
    Returns @{ Outcome = Gone|Reusable|Abort; Ok; Reason; Status; MarkedForDeletion; ElapsedMs }.
    #>
    param(
        [int] $TimeoutSeconds = 60,
        [int] $PollMilliseconds = 250,
        [scriptblock] $GetStatus = { $s = Get-Service CheckpointGuard -ErrorAction SilentlyContinue; if ($s) { [string]$s.Status } else { "Missing" } },
        [scriptblock] $TestMarked = { Test-CheckpointGuardMarkedForDeletion },
        [scriptblock] $Sleep = { param([int] $Ms) Start-Sleep -Milliseconds $Ms }
    )
    $clock = [System.Diagnostics.Stopwatch]::StartNew()
    $status = "Unknown"
    $marked = $false
    while ($true) {
        $status = [string](& $GetStatus)
        $marked = [bool](& $TestMarked)
        $now = [int]$clock.ElapsedMilliseconds
        if ($marked) {
            # Stay in wait; never treat Missing+marked as ready (M-03).
        } elseif ($status -eq "Missing") {
            return @{ Outcome = "Gone"; Ok = $true; Reason = "gone"; Status = $status; MarkedForDeletion = $false; ElapsedMs = $now }
        } elseif ($status -eq "Running" -or $status -eq "Stopped") {
            # ADJ-6: Running (B-7 upgrade) is reusable without stopping.
            return @{ Outcome = "Reusable"; Ok = $true; Reason = "reusable"; Status = $status; MarkedForDeletion = $false; ElapsedMs = $now }
        }
        # StopPending / StartPending / other transitional without DeleteFlag: keep polling.
        if ($now -ge ($TimeoutSeconds * 1000)) {
            return @{
                Outcome            = "Abort"
                Ok                 = $false
                Reason             = "guard_not_ready_for_register_within_${TimeoutSeconds}s"
                Status             = $status
                MarkedForDeletion  = $marked
                ElapsedMs          = $now
            }
        }
        & $Sleep $PollMilliseconds
    }
}

function Set-CheckpointGuardServiceConfig {
    <#
    Issue #84 AC-3: reapply binary path, start type, failure actions, and SDDL on every install
    (fresh New-Service and reuse / Running upgrade path).
    #>
    param(
        [Parameter(Mandatory)][string] $BinaryPath,
        [Parameter(Mandatory)][string] $Sddl,
        [string] $ServiceName = "CheckpointGuard",
        [scriptblock] $InvokeSc = {
            param([string[]] $ScArgs)
            & sc.exe @ScArgs | Out-Null
            return [int]$LASTEXITCODE
        }
    )
    $cfg = & $InvokeSc @("config", $ServiceName, "binPath=", $BinaryPath, "start=", "auto")
    if ($cfg -ne 0) { throw "sc.exe config $ServiceName failed exit $cfg" }
    $fail = & $InvokeSc @("failure", $ServiceName, "reset=", "86400", "actions=", "restart/60000/restart/60000/restart/60000")
    if ($fail -ne 0) { throw "sc.exe failure $ServiceName failed exit $fail" }
    $sd = & $InvokeSc @("sdset", $ServiceName, $Sddl)
    if ($sd -ne 0) { throw "sc.exe sdset $ServiceName failed exit $sd" }
}

Export-ModuleMember -Function @(
    "Get-CheckpointUtf8NoBomEncoding",
    "Set-CheckpointUtf8NoBomFile",
    "Add-CheckpointUtf8NoBomLine",
    "Get-CheckpointFullPath",
    "Test-CheckpointFileExists",
    "Test-CheckpointDirectoryExists",
    "Remove-CheckpointFileSafe",
    "Move-CheckpointDirectorySafe",
    "New-CheckpointPlainSecureString",
    "Test-CheckpointKioskPasswordLocked",
    "Set-CheckpointWinlogonAutoLogonPassword",
    "Get-CheckpointRepoRoot",
    "Get-CheckpointAppVersion",
    "New-CheckpointRandomSecret",
    "New-CheckpointRandomPassword",
    "Set-CheckpointRandomPasswordByteStream",
    "Clear-CheckpointRandomPasswordByteStream",
    "Invoke-CheckpointNative",
    "Get-CheckpointThirdPartyManifest",
    "Save-FileSha256",
    "Assert-FileSha256",
    "Set-CheckpointServerJsonAcl",
    "Get-CheckpointInstallLayout",
    "Write-CheckpointInstallLayoutMarker",
    "Set-CheckpointInstallAcl",
    "Set-KioskTrustFileAcl",
    "Get-CheckpointDailyBackupStartBoundaryUtc",
    "Get-CheckpointDailyBackupWarnPersianText",
    "Write-CheckpointInstallDiagnosticSafe",
    "Invoke-CheckpointRegisterDailyBackup",
    "Get-CheckpointIranTimeZone",
    "Get-CheckpointSetupFailureIniPath",
    "Clear-CheckpointSetupFailureRecord",
    "Write-CheckpointSetupFailureRecord",
    "Wait-CheckpointGuardRunning",
    "Test-CheckpointGuardMarkedForDeletion",
    "Wait-CheckpointGuardServiceDeleted",
    "Wait-CheckpointGuardReadyForRegister",
    "Set-CheckpointGuardServiceConfig"
)
