# PS 5.1 8.3 short-name TEMP / bracket-path installer behavioral checks.
$ErrorActionPreference = "Stop"
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$toolsSrc = Join-Path $root "installer/tools"
$ciSrc = Join-Path $root "installer/ci"
$script:IsWin = ($env:OS -eq "Windows_NT")
$script:Failures = New-Object System.Collections.Generic.List[string]

function Add-Fail([string] $Message) {
    $script:Failures.Add($Message) | Out-Null
    Write-Host "Ps51ShortTempPath: FAIL $Message"
}

function Get-HostExe {
    if ($script:IsWin) { return "powershell.exe" }
    return [System.Diagnostics.Process]::GetCurrentProcess().MainModule.FileName
}

function Write-Utf8File([string] $Path, [string] $Text) {
    $parent = Split-Path -Parent $Path
    if ($parent -and -not [System.IO.Directory]::Exists($parent)) {
        [void][System.IO.Directory]::CreateDirectory($parent)
    }
    $enc = New-Object System.Text.UTF8Encoding $false
    [System.IO.File]::WriteAllText($Path, $Text, $enc)
}

function Get-ShortPath83([string] $LongPath) {
    if (-not $script:IsWin) { return $LongPath }
    if (-not ("CheckpointShortPathNative" -as [type])) {
        Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class CheckpointShortPathNative {
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern uint GetShortPathName(string lpszLongPath, StringBuilder lpszShortPath, uint cchBuffer);
    public static string Get(string path) {
        int cap = 520;
        while (true) {
            var sb = new StringBuilder(cap);
            uint n = GetShortPathName(path, sb, (uint)sb.Capacity);
            if (n == 0) { return path; }
            if (n < (uint)sb.Capacity) { return sb.ToString(); }
            cap = (int)n + 1;
        }
    }
}
"@
    }
    return [CheckpointShortPathNative]::Get($LongPath)
}

function New-WorkRoot {
    $base = Join-Path ([System.IO.Path]::GetTempPath()) ("ckpt-short-temp-" + [guid]::NewGuid().ToString("N"))
    [void][System.IO.Directory]::CreateDirectory($base)
    $longTemp = Join-Path $base "CheckpointLongTempName"
    [void][System.IO.Directory]::CreateDirectory($longTemp)
    $shortTemp = $longTemp
    if ($script:IsWin) {
        $shortTemp = Get-ShortPath83 $longTemp
        if ($shortTemp -notmatch '~1') {
            throw "Ps51ShortTempPath: Windows 8.3 short path missing ~1 for $longTemp (got $shortTemp). Enable NTFS 8.3 names."
        }
    } else {
        $shortTemp = Join-Path $base "SLKING~1"
        [void][System.IO.Directory]::CreateDirectory($shortTemp)
    }
    $install = Join-Path $shortTemp "install"
    [void][System.IO.Directory]::CreateDirectory($install)
    return [pscustomobject]@{
        Base      = $base
        Temp      = $shortTemp
        Install   = $install
        LongTemp  = $longTemp
    }
}

function Copy-Tools([string] $Install) {
    $tools = Join-Path $Install "tools"
    [void][System.IO.Directory]::CreateDirectory($tools)
    foreach ($name in @(
            "CheckpointInstall.Common.psm1",
            "Initialize-CheckpointPostgres.ps1",
            "Register-CheckpointDailyBackup.ps1",
            "backup-daily.ps1",
            "CheckpointDbConfig.ps1",
            "Test-CheckpointPgDataCluster.ps1"
        )) {
        $src = Join-Path $toolsSrc $name
        if ([System.IO.File]::Exists($src)) {
            Copy-StubFile $src (Join-Path $tools $name)
        }
    }
    Copy-StubFile (Join-Path $ciSrc "checkpoint-setup-exit-codes.ps1") (Join-Path $tools "checkpoint-setup-exit-codes.ps1")
    $pgRoot = Join-Path $Install "PostgreSQL"
    $marker = @{
        layout      = "unified"
        installRoot = $Install
        serverDir   = (Join-Path $Install "Server")
        pgRoot      = $pgRoot
        dataRoot    = $Install
    } | ConvertTo-Json
    $cfg = Join-Path $Install "config"
    [void][System.IO.Directory]::CreateDirectory($cfg)
    Write-Utf8File (Join-Path $cfg "install-layout.json") $marker
    [void][System.IO.Directory]::CreateDirectory((Join-Path $Install "logs"))
    [void][System.IO.Directory]::CreateDirectory((Join-Path $pgRoot "bin"))
    return $tools
}

function Write-LinuxStub([string] $Path, [string] $Body) {
    $text = "#!/bin/sh`n" + $Body + "`n"
    Write-Utf8File $Path $text
    & chmod +x $Path | Out-Null
}

function Copy-StubFile([string] $Source, [string] $Destination) {
    $srcFull = [System.IO.Path]::GetFullPath($Source)
    $dstFull = [System.IO.Path]::GetFullPath($Destination)
    if ([string]::Equals($srcFull, $dstFull, [System.StringComparison]::OrdinalIgnoreCase)) {
        return
    }
    [System.IO.File]::Copy($Source, $Destination, $true)
}

function Write-CmdStub([string] $Path, [string] $Body) {
    $normalized = ($Body -replace "`r`n", "`n") -replace "`n", "`r`n"
    $text = "@echo off`r`n" + $normalized + "`r`n"
    [System.IO.File]::WriteAllText($Path, $text, [System.Text.Encoding]::ASCII)
}

function Build-WindowsStubLauncher([string] $OutDir) {
    $exe = Join-Path $OutDir "stub-launcher.exe"
    $cs = Join-Path $OutDir "stub-launcher.cs"
    $compile = Join-Path $OutDir "compile-stub-launcher.ps1"
    $code = @"
using System.Diagnostics;
using System.IO;
public static class StubLauncher {
    public static int Main(string[] args) {
        string exe = Process.GetCurrentProcess().MainModule.FileName;
        string dir = Path.GetDirectoryName(exe);
        string name = Path.GetFileNameWithoutExtension(exe);
        string cmd = Path.Combine(dir, name + ".cmd");
        string quoted = "";
        for (int i = 0; i < args.Length; i++) {
            if (i > 0) quoted += " ";
            quoted += "\"" + args[i].Replace("\"", "\\\"") + "\"";
        }
        var psi = new ProcessStartInfo();
        psi.FileName = "cmd.exe";
        psi.Arguments = "/d /c \"\"" + cmd + "\" " + quoted + "\"";
        psi.UseShellExecute = false;
        using (var p = Process.Start(psi)) {
            p.WaitForExit();
            return p.ExitCode;
        }
    }
}
"@
    Write-Utf8File $cs $code
    # PowerShell 7 rejects Add-Type -OutputType ConsoleApplication; compile under Windows PowerShell 5.1.
    $compileScript = @'
param(
    [Parameter(Mandatory)][string] $SourcePath,
    [Parameter(Mandatory)][string] $OutputPath
)
$ErrorActionPreference = "Stop"
$code = [System.IO.File]::ReadAllText($SourcePath)
Add-Type -TypeDefinition $code -Language CSharp -OutputAssembly $OutputPath -OutputType ConsoleApplication
if (-not (Test-Path -LiteralPath $OutputPath)) {
    throw "compile-stub-launcher: output missing $OutputPath"
}
'@
    Write-Utf8File $compile $compileScript
    & powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File $compile -SourcePath $cs -OutputPath $exe
    if ($LASTEXITCODE -ne 0) {
        throw "Ps51ShortTempPath: powershell.exe stub compile failed exit $LASTEXITCODE"
    }
    if (-not (Test-Path -LiteralPath $exe)) {
        throw "Ps51ShortTempPath: stub launcher exe missing: $exe"
    }
    return $exe
}

function Install-PgStubs {
    param(
        [string] $Install,
        [string] $StubDir,
        [int] $InitdbFailTimes = 0,
        [switch] $InitdbAlwaysFail
    )
    $bin = Join-Path $Install "PostgreSQL\bin"
    [void][System.IO.Directory]::CreateDirectory($bin)
    [void][System.IO.Directory]::CreateDirectory($StubDir)
    $failFile = Join-Path $StubDir "initdb-fail-left.txt"
    $always = "0"
    if ($InitdbAlwaysFail) { $always = "1" }
    Write-Utf8File $failFile ([string]$InitdbFailTimes)

    if ($script:IsWin) {
        $launcher = Build-WindowsStubLauncher $StubDir
        $initdbCmd = @"
setlocal EnableDelayedExpansion
set "DATA="
:parse
if "%~1"=="" goto run
if /I "%~1"=="-D" (
  set "DATA=%~2"
  shift
)
shift
goto parse
:run
if "$always"=="1" exit /b 1
set /p LEFT=<"$failFile"
if not "!LEFT!"=="0" (
  set /a LEFT-=1
  >"$failFile" echo !LEFT!
  if defined DATA mkdir "!DATA!" 2>nul
  if defined DATA echo partial>"!DATA!\partial.txt"
  exit /b 1
)
if not defined DATA exit /b 2
mkdir "%DATA%" 2>nul
echo 16>"%DATA%\PG_VERSION"
echo #port = 5432>"%DATA%\postgresql.conf"
echo #listen_addresses = 'localhost'>>"%DATA%\postgresql.conf"
exit /b 0
"@
        Write-CmdStub (Join-Path $bin "initdb.cmd") $initdbCmd
        Write-CmdStub (Join-Path $bin "pg_ctl.cmd") "exit /b 0"
        Write-CmdStub (Join-Path $bin "psql.cmd") @"
echo %*| findstr /C:"datname='checkpoint'" >nul
if not errorlevel 1 echo 1
exit /b 0
"@
        Write-CmdStub (Join-Path $bin "pg_dump.cmd") @"
set "OUT="
:pd
if "%~1"=="" goto pdone
if /I "%~1"=="-f" (
  set "OUT=%~2"
  shift
)
shift
goto pd
:pdone
if defined OUT echo dump>"%OUT%"
exit /b 0
"@
        Write-CmdStub (Join-Path $bin "pg_restore.cmd") "exit /b 0"
        foreach ($n in @("initdb", "pg_ctl", "psql", "pg_dump", "pg_restore")) {
            Copy-StubFile $launcher (Join-Path $bin "$n.exe")
        }
        Write-CmdStub (Join-Path $StubDir "sc.cmd") "exit /b 0"
        Write-CmdStub (Join-Path $StubDir "schtasks.cmd") @"
if "%CHECKPOINT_SCHTASKS_FAIL%"=="1" exit /b 1
exit /b 0
"@
        Copy-StubFile $launcher (Join-Path $StubDir "sc.exe")
        Copy-StubFile $launcher (Join-Path $StubDir "schtasks.exe")
    } else {
        $initdbSh = @"
DATA=""
while [ `$# -gt 0 ]; do
  case "`$1" in
    -D) DATA="`$2"; shift 2 ;;
    *) shift ;;
  esac
done
if [ "$always" = "1" ]; then exit 1; fi
LEFT=`$(cat "$failFile" 2>/dev/null || echo 0)
if [ "`$LEFT" != "0" ]; then
  echo `$((LEFT-1)) > "$failFile"
  mkdir -p "`$DATA"
  echo partial > "`$DATA/partial.txt"
  exit 1
fi
mkdir -p "`$DATA"
echo 16 > "`$DATA/PG_VERSION"
printf '%s\n' '#port = 5432' > "`$DATA/postgresql.conf"
exit 0
"@
        Write-LinuxStub (Join-Path $bin "initdb.exe") $initdbSh
        Write-LinuxStub (Join-Path $bin "pg_ctl.exe") "exit 0"
        Write-LinuxStub (Join-Path $bin "psql.exe") @"
for a in "`$@"; do
  case "`$a" in
    *checkpoint*) echo "`$a" | grep -q "datname" && echo 1 ;;
  esac
done
exit 0
"@
        Write-LinuxStub (Join-Path $bin "pg_dump.exe") @"
OUT=""
while [ `$# -gt 0 ]; do
  case "`$1" in
    -f) OUT="`$2"; shift 2 ;;
    *) shift ;;
  esac
done
if [ -n "`$OUT" ]; then echo dump > "`$OUT"; fi
exit 0
"@
        Write-LinuxStub (Join-Path $bin "pg_restore.exe") "exit 0"
        Write-LinuxStub (Join-Path $StubDir "sc.exe") "exit 0"
        Write-LinuxStub (Join-Path $StubDir "schtasks.exe") @"
if [ "`$CHECKPOINT_SCHTASKS_FAIL" = "1" ]; then exit 1; fi
exit 0
"@
        foreach ($n in @("pg_dump", "pg_restore", "psql")) {
            Copy-StubFile (Join-Path $bin "$n.exe") (Join-Path $StubDir $n)
            & chmod +x (Join-Path $StubDir $n) | Out-Null
        }
    }
}

function Write-ServiceWrapper([string] $Path, [string] $TargetScript) {
    $escaped = $TargetScript.Replace("'", "''")
    $wrapper = @"
`$ErrorActionPreference = 'Stop'
`$global:CpSvc = `$null
function Get-Service {
    param([string] `$Name, `$ErrorAction)
    if (`$Name -ne 'CheckpointPostgres') {
        if ("`$ErrorAction" -eq 'SilentlyContinue') { return `$null }
        throw "service `$Name missing"
    }
    if (-not `$global:CpSvc) {
        if ("`$ErrorAction" -eq 'SilentlyContinue') { return `$null }
        throw 'Cannot find service CheckpointPostgres'
    }
    return `$global:CpSvc
}
function Start-Service {
    param([string] `$Name, `$ErrorAction)
    `$global:CpSvc = New-Object psobject -Property @{ Status = 'Running'; Name = 'CheckpointPostgres' }
    `$global:CpSvc | Add-Member -MemberType ScriptMethod -Name Refresh -Value { `$this.Status = 'Running' } -Force
}
function Stop-Service {
    param([string] `$Name, `$Force, `$ErrorAction)
    if (`$global:CpSvc) { `$global:CpSvc.Status = 'Stopped' }
}
function Restart-Service {
    param([string] `$Name, [switch] `$Force, `$ErrorAction)
    Start-Service -Name `$Name
}
& '$escaped' @args
if ((`$null -ne `$LASTEXITCODE) -and (`$LASTEXITCODE -ne 0)) { exit `$LASTEXITCODE }
exit 0
"@
    Write-Utf8File $Path $wrapper
}

function ConvertTo-ProcessArgumentString([string[]] $ArgumentList) {
    $parts = New-Object System.Collections.Generic.List[string]
    foreach ($a in $ArgumentList) {
        if ($null -eq $a) { continue }
        if ($a -match '[\s"\[\]]') {
            $parts.Add(('"' + ($a -replace '"', '\"') + '"')) | Out-Null
        } else {
            $parts.Add($a) | Out-Null
        }
    }
    return ($parts -join ' ')
}

function Invoke-Child {
    param(
        [string] $File,
        [string[]] $ArgumentList,
        [string] $TempDir,
        [string] $StubDir
    )
    $oldTemp = $env:TEMP
    $oldTmp = $env:TMP
    $oldPath = $env:PATH
    $env:TEMP = $TempDir
    $env:TMP = $TempDir
    $env:PATH = $StubDir + [IO.Path]::PathSeparator + $env:PATH
    $outFile = Join-Path $TempDir ("child-out-" + [guid]::NewGuid().ToString("N") + ".txt")
    $errFile = Join-Path $TempDir ("child-err-" + [guid]::NewGuid().ToString("N") + ".txt")
    try {
        $hostExe = Get-HostExe
        $allArgs = @("-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", $File) + $ArgumentList
        $argString = ConvertTo-ProcessArgumentString $allArgs
        $p = Start-Process -FilePath $hostExe -ArgumentList $argString -Wait -PassThru -NoNewWindow -RedirectStandardOutput $outFile -RedirectStandardError $errFile
        $stdout = ""
        $stderr = ""
        if ([System.IO.File]::Exists($outFile)) { $stdout = [System.IO.File]::ReadAllText($outFile) }
        if ([System.IO.File]::Exists($errFile)) { $stderr = [System.IO.File]::ReadAllText($errFile) }
        return [pscustomobject]@{ ExitCode = $p.ExitCode; StdOut = $stdout; StdErr = $stderr }
    } finally {
        $env:TEMP = $oldTemp
        $env:TMP = $oldTmp
        $env:PATH = $oldPath
    }
}

function Assert-NoPwFile([string] $TempDir, [string] $Label) {
    $pw = Join-Path $TempDir "checkpoint-initdb-pw.txt"
    if ([System.IO.File]::Exists($pw)) {
        Add-Fail "$Label left checkpoint-initdb-pw.txt in TEMP"
        return $false
    }
    return $true
}

function Invoke-InitCase {
    param(
        [string] $Label,
        [int] $InitdbFailTimes = 0,
        [switch] $InitdbAlwaysFail,
        [switch] $StaleWithVersion,
        [switch] $PartialNoVersion
    )
    $work = New-WorkRoot
    try {
        $tools = Copy-Tools $work.Install
        $stubDir = Join-Path $work.Base "stubs"
        Install-PgStubs -Install $work.Install -StubDir $stubDir -InitdbFailTimes $InitdbFailTimes -InitdbAlwaysFail:$InitdbAlwaysFail
        $pgData = Join-Path $work.Install "pgdata"
        if ($StaleWithVersion) {
            [void][System.IO.Directory]::CreateDirectory($pgData)
            Write-Utf8File (Join-Path $pgData "PG_VERSION") "16"
            Write-Utf8File (Join-Path $pgData "postgresql.conf") "#port = 5432`n"
            Write-Utf8File (Join-Path $pgData "stale.txt") "old"
        } elseif ($PartialNoVersion) {
            [void][System.IO.Directory]::CreateDirectory($pgData)
            Write-Utf8File (Join-Path $pgData "partial.txt") "partial"
        }
        $wrapper = Join-Path $work.Base "invoke-init.ps1"
        Write-ServiceWrapper $wrapper (Join-Path $tools "Initialize-CheckpointPostgres.ps1")
        $r = Invoke-Child -File $wrapper -TempDir $work.Temp -StubDir $stubDir -ArgumentList @(
            "-PgRoot", (Join-Path $work.Install "PostgreSQL"),
            "-PgData", $pgData,
            "-SuperPassword", "TestPassword-1",
            "-InstallDir", $work.Install
        )
        $combined = ($r.StdOut + "`n" + $r.StdErr)
        if ($combined -match 'An object at the specified path .+ does not exist') {
            Add-Fail "$Label threw short-path missing-object error: $combined"
        }
        if ($InitdbAlwaysFail) {
            if ($r.ExitCode -eq 0) { Add-Fail "$Label expected initdb failure exit, got 0" }
            [void](Assert-NoPwFile $work.Temp $Label)
            return
        }
        if ($r.ExitCode -ne 0) {
            Add-Fail "$Label exit $($r.ExitCode): $combined"
        }
        [void](Assert-NoPwFile $work.Temp $Label)
        if ($StaleWithVersion -or $PartialNoVersion -or ($InitdbFailTimes -gt 0)) {
            $moved = @([System.IO.Directory]::GetDirectories($work.Install) | Where-Object { (Split-Path $_ -Leaf) -like "pgdata-stale*" })
            if ($moved.Count -lt 1) {
                Add-Fail "$Label did not move stale pgdata aside"
            }
        }
        if (-not [System.IO.File]::Exists((Join-Path $pgData "PG_VERSION"))) {
            Add-Fail "$Label missing PG_VERSION after success"
        }
    } finally {
        try { [System.IO.Directory]::Delete($work.Base, $true) } catch { }
    }
}

function Invoke-RegisterCase {
    param([string] $Label, [switch] $Fail)
    $work = New-WorkRoot
    try {
        $tools = Copy-Tools $work.Install
        $stubDir = Join-Path $work.Base "stubs"
        Install-PgStubs -Install $work.Install -StubDir $stubDir
        $xml = Join-Path $work.Temp "checkpoint-daily-backup-task.xml"
        if ([System.IO.File]::Exists($xml)) { [System.IO.File]::Delete($xml) }
        $oldFail = $env:CHECKPOINT_SCHTASKS_FAIL
        if ($Fail) { $env:CHECKPOINT_SCHTASKS_FAIL = "1" } else { $env:CHECKPOINT_SCHTASKS_FAIL = "0" }
        try {
            $r = Invoke-Child -File (Join-Path $tools "Register-CheckpointDailyBackup.ps1") -TempDir $work.Temp -StubDir $stubDir -ArgumentList @(
                "-BackupScriptPath", (Join-Path $tools "backup-daily.ps1")
            )
        } finally {
            if ($null -eq $oldFail) { Remove-Item Env:CHECKPOINT_SCHTASKS_FAIL -ErrorAction SilentlyContinue } else { $env:CHECKPOINT_SCHTASKS_FAIL = $oldFail }
        }
        if ($Fail) {
            if ($r.ExitCode -eq 0) { Add-Fail "$Label expected register failure" }
        } else {
            if ($r.ExitCode -ne 0) { Add-Fail "$Label exit $($r.ExitCode): $($r.StdOut) $($r.StdErr)" }
        }
        if ([System.IO.File]::Exists($xml)) {
            Add-Fail "$Label left checkpoint-daily-backup-task.xml"
        }
        if (($r.StdOut + $r.StdErr) -match 'An object at the specified path .+ does not exist') {
            Add-Fail "$Label threw short-path missing-object error"
        }
    } finally {
        try { [System.IO.Directory]::Delete($work.Base, $true) } catch { }
    }
}

function Invoke-BackupBracketCase {
    $work = New-WorkRoot
    try {
        $tools = Copy-Tools $work.Install
        $stubDir = Join-Path $work.Base "stubs"
        Install-PgStubs -Install $work.Install -StubDir $stubDir
        $bracketRoot = Join-Path $work.Temp "Checkpoint Bracket [x86]"
        $logs = Join-Path $bracketRoot "logs"
        $primary = Join-Path $bracketRoot "backups"
        $config = Join-Path $work.Install "config"
        [void][System.IO.Directory]::CreateDirectory($logs)
        [void][System.IO.Directory]::CreateDirectory($primary)
        $serverJson = Join-Path $config "server.json"
        Write-Utf8File $serverJson '{"ConnectionStrings":{"Default":"Host=127.0.0.1;Port=5433;Database=checkpoint;Username=postgres;Password=x"}}'
        $lowFlag = Join-Path $logs "backup-low-disk.flag"
        $secFlag = Join-Path $logs "backup-secondary-missing.flag"
        Write-Utf8File $lowFlag "stale-low"
        Write-Utf8File $secFlag "stale-sec"
        $secondary = Join-Path $bracketRoot "secondary"
        [void][System.IO.Directory]::CreateDirectory($secondary)
        $r = Invoke-Child -File (Join-Path $tools "backup-daily.ps1") -TempDir $work.Temp -StubDir $stubDir -ArgumentList @(
            "-PrimaryBackupDir", $primary,
            "-SecondaryBackupDir", $secondary,
            "-LogsDir", $logs,
            "-ServerJsonPath", $serverJson,
            "-MinFreeBytes", "0"
        )
        $combined = $r.StdOut + "`n" + $r.StdErr
        if ($r.ExitCode -ne 0) {
            Add-Fail "backup-daily bracket path exit $($r.ExitCode): $combined"
        }
        $logPath = Join-Path $logs "backup.log"
        if (-not [System.IO.File]::Exists($logPath)) {
            Add-Fail "Write-BackupLog did not create backup.log on [x86] path"
        } else {
            $logText = [System.IO.File]::ReadAllText($logPath)
            if ($logText -notmatch "backup ok") {
                Add-Fail "Write-BackupLog missing backup ok on [x86] path: $logText"
            }
        }
        if ([System.IO.File]::Exists($lowFlag)) {
            Add-Fail "backup-daily left backup-low-disk.flag on bracket/short path"
        }
        if ([System.IO.File]::Exists($secFlag)) {
            Add-Fail "backup-daily left backup-secondary-missing.flag on bracket/short path"
        }
        if ($combined -match 'An object at the specified path .+ does not exist') {
            Add-Fail "backup-daily threw short-path missing-object error"
        }
    } finally {
        try { [System.IO.Directory]::Delete($work.Base, $true) } catch { }
    }
}

function Invoke-HelperCase {
    Import-Module (Join-Path $toolsSrc "CheckpointInstall.Common.psm1") -Force
    $work = New-WorkRoot
    try {
        $dir = Join-Path $work.Temp "Checkpoint Bracket [x86]"
        [void][System.IO.Directory]::CreateDirectory($dir)
        $file = Join-Path $dir "flag with spaces.txt"
        Write-Utf8File $file "x"
        if (-not (Get-Command Remove-CheckpointFileSafe -ErrorAction SilentlyContinue)) {
            Add-Fail "Remove-CheckpointFileSafe helper missing"
        } else {
            Remove-CheckpointFileSafe -Path $file
            if ([System.IO.File]::Exists($file)) { Add-Fail "Remove-CheckpointFileSafe left bracket path file" }
            Remove-CheckpointFileSafe -Path $file
            Remove-CheckpointFileSafe -Path (Join-Path $dir "missing.txt")
        }
        $src = Join-Path $work.Temp "pgdata-src"
        $dst = Join-Path $work.Temp "pgdata-stale-moved"
        [void][System.IO.Directory]::CreateDirectory($src)
        Write-Utf8File (Join-Path $src "PG_VERSION") "16"
        if (-not (Get-Command Move-CheckpointDirectorySafe -ErrorAction SilentlyContinue)) {
            Add-Fail "Move-CheckpointDirectorySafe helper missing"
        } else {
            Move-CheckpointDirectorySafe -Source $src -Destination $dst
            if ([System.IO.Directory]::Exists($src)) { Add-Fail "Move-CheckpointDirectorySafe left source" }
            if (-not [System.IO.Directory]::Exists($dst)) { Add-Fail "Move-CheckpointDirectorySafe missing dest" }
        }
        $iniDir = Join-Path $dir "logs"
        [void][System.IO.Directory]::CreateDirectory($iniDir)
        Write-CheckpointSetupFailureRecord -Phase "database" -InstallerExitCode 135 -Message "probe" -LogsDir $iniDir
        Clear-CheckpointSetupFailureRecord -LogsDir $iniDir
        $ini = Join-Path $iniDir "checkpoint-setup-failure.ini"
        if ([System.IO.File]::Exists($ini)) { Add-Fail "Clear-CheckpointSetupFailureRecord left ini on bracket path" }
    } finally {
        try { [System.IO.Directory]::Delete($work.Base, $true) } catch { }
    }
}

Write-Host "Ps51ShortTempPath: begin win=$($script:IsWin) host=$($PSVersionTable.PSVersion)"

Invoke-HelperCase
Invoke-InitCase -Label "fresh-short-temp"
Invoke-InitCase -Label "initdb-failure-finally" -InitdbAlwaysFail
Invoke-InitCase -Label "retry-partial-initdb-fail-once" -PartialNoVersion -InitdbFailTimes 1
Invoke-InitCase -Label "retry-stale-pgversion-missing-service" -StaleWithVersion
Invoke-RegisterCase -Label "register-success"
Invoke-RegisterCase -Label "register-failure" -Fail
Invoke-BackupBracketCase

if ($script:IsWin) {
    $probe = New-WorkRoot
    try {
        Write-Host "Ps51ShortTempPath: windows short TEMP=$($probe.Temp)"
        if ($probe.Temp -notmatch '~1') {
            Add-Fail "Windows TEMP short path does not contain ~1: $($probe.Temp)"
        }
        $hostExe = Get-HostExe
        if ($hostExe -ne "powershell.exe") {
            Add-Fail "Windows behavioral spawn must use powershell.exe"
        }
    } finally {
        try { [System.IO.Directory]::Delete($probe.Base, $true) } catch { }
    }
}

if ($script:Failures.Count -gt 0) {
    throw "Ps51ShortTempPath: $($script:Failures.Count) failure(s)"
}
Write-Host "Ps51ShortTempPath: ok"
