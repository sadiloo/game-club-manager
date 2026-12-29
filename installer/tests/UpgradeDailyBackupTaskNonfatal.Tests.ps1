# Upgrade daily-backup task registration: non-fatal warn path, schtasks stub, probes (spec 062).
$ErrorActionPreference = "Stop"
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$toolsSrc = Join-Path $root "installer/tools"
$ciSrc = Join-Path $root "installer/ci"
$script:IsWin = ($env:OS -eq "Windows_NT")
$script:Failures = New-Object System.Collections.Generic.List[string]

function Add-Fail([string] $Message) {
    $script:Failures.Add($Message) | Out-Null
    Write-Host "UpgradeDailyBackupTaskNonfatal: FAIL $Message"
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

function Copy-StubFile([string] $Source, [string] $Destination) {
    $srcFull = [System.IO.Path]::GetFullPath($Source)
    $dstFull = [System.IO.Path]::GetFullPath($Destination)
    if ([string]::Equals($srcFull, $dstFull, [System.StringComparison]::OrdinalIgnoreCase)) {
        return
    }
    [System.IO.File]::Copy($Source, $Destination, $true)
}

function Write-LinuxStub([string] $Path, [string] $Body) {
    $text = "#!/bin/sh`n" + $Body + "`n"
    Write-Utf8File $Path $text
    & chmod +x $Path | Out-Null
}

function Write-CmdStub([string] $Path, [string] $Body) {
    $normalized = ($Body -replace "`r`n", "`n") -replace "`n", "`r`n"
    $text = "@echo off`r`n" + $normalized + "`r`n"
    [System.IO.File]::WriteAllText($Path, $text, [System.Text.Encoding]::ASCII)
}

function Build-WindowsStubLauncher([string] $OutDir) {
    $exe = Join-Path $OutDir "stub-launcher.exe"
    if (Test-Path -LiteralPath $exe) { return $exe }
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
    $compileScript = @'
param([Parameter(Mandatory)][string] $SourcePath, [Parameter(Mandatory)][string] $OutputPath)
$ErrorActionPreference = "Stop"
$code = [System.IO.File]::ReadAllText($SourcePath)
Add-Type -TypeDefinition $code -Language CSharp -OutputAssembly $OutputPath -OutputType ConsoleApplication
'@
    Write-Utf8File $compile $compileScript
    if ($script:IsWin) {
        & powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File $compile -SourcePath $cs -OutputPath $exe
        if ($LASTEXITCODE -ne 0) { throw "stub compile failed $LASTEXITCODE" }
    } else {
        return $null
    }
    return $exe
}

function Get-SchtasksStubBodyCmd {
    return @'
setlocal EnableDelayedExpansion
set "SDIR=%~dp0"
set "STATE=%SDIR%schtasks-state.txt"
set "CNTF=%SDIR%schtasks-create.count"
if not exist "%STATE%" echo taskPresent=0> "%STATE%"
if not exist "%CNTF%" echo 0> "%CNTF%"
if /I "%~1"=="/Query" (
  findstr /B "taskPresent=1" "%STATE%" >nul
  if errorlevel 1 exit /b 1
  echo TaskName: CheckpointDailyBackup
  exit /b 0
)
if /I "%~1"=="/Change" exit /b 0
if /I "%~1" NEQ "/Create" exit /b 0
set "XMLPATH="
:parse
if "%~1"=="" goto parseDone
if /I "%~1"=="/XML" (
  set "XMLPATH=%~2"
  shift
)
shift
goto parse
:parseDone
if not defined XMLPATH (
  echo schtasks stub: missing /XML 1>&2
  exit /b 1
)
if not exist "%XMLPATH%" (
  echo schtasks stub: XML unreadable "%XMLPATH%" 1>&2
  exit /b 1
)
>>"%STATE%" echo lastXmlPath=%XMLPATH%
if defined CHECKPOINT_SCHTASKS_CREATE_WAIT_SIGNAL (
  :waitLoop
  if exist "%CHECKPOINT_SCHTASKS_CREATE_WAIT_SIGNAL%" goto waitDone
  ping 127.0.0.1 -n 2 >nul
  goto waitLoop
  :waitDone
)
set /p PRIOR=<"%CNTF%"
set /a NEXT=PRIOR+1
echo !NEXT!> "%CNTF%"
set FAIL=0
if "%CHECKPOINT_SCHTASKS_CREATE_FAIL_MODE%"=="always" set FAIL=1
if "%CHECKPOINT_SCHTASKS_CREATE_FAIL_MODE%"=="once" if "!PRIOR!"=="0" set FAIL=1
if "%FAIL%"=="1" (
  echo schtasks stub: forced create failure mode=%CHECKPOINT_SCHTASKS_CREATE_FAIL_MODE% attempt=!NEXT! 1>&2
  exit /b 1
)
echo taskPresent=1> "%STATE%"
exit /b 0
'@
}

function Get-SchtasksStubBodySh {
    return @'
SDIR="$(dirname "$0")"
STATE="$SDIR/schtasks-state.txt"
CNTF="$SDIR/schtasks-create.count"
if [ ! -f "$STATE" ]; then echo "taskPresent=0" > "$STATE"; fi
if [ ! -f "$CNTF" ]; then echo 0 > "$CNTF"; fi
case "$1" in
  /Query)
    grep -q '^taskPresent=1' "$STATE" || exit 1
    echo "TaskName: CheckpointDailyBackup"
    exit 0
    ;;
  /Change) exit 0 ;;
esac
if [ "$1" != "/Create" ]; then exit 0; fi
XMLPATH=""
while [ $# -gt 0 ]; do
  if [ "$1" = "/XML" ]; then XMLPATH="$2"; shift 2; continue; fi
  shift
done
if [ -z "$XMLPATH" ]; then echo "schtasks stub: missing /XML" >&2; exit 1; fi
if [ ! -f "$XMLPATH" ]; then echo "schtasks stub: XML unreadable $XMLPATH" >&2; exit 1; fi
echo "lastXmlPath=$XMLPATH" >> "$STATE"
if [ -n "$CHECKPOINT_SCHTASKS_CREATE_WAIT_SIGNAL" ]; then
  while [ ! -f "$CHECKPOINT_SCHTASKS_CREATE_WAIT_SIGNAL" ]; do sleep 1; done
fi
PRIOR=$(cat "$CNTF")
NEXT=$((PRIOR + 1))
echo "$NEXT" > "$CNTF"
FAIL=0
if [ "$CHECKPOINT_SCHTASKS_CREATE_FAIL_MODE" = "always" ]; then FAIL=1; fi
if [ "$CHECKPOINT_SCHTASKS_CREATE_FAIL_MODE" = "once" ] && [ "$PRIOR" = "0" ]; then FAIL=1; fi
if [ "$FAIL" = "1" ]; then
  echo "schtasks stub: forced create failure mode=$CHECKPOINT_SCHTASKS_CREATE_FAIL_MODE attempt=$NEXT" >&2
  exit 1
fi
echo taskPresent=1 > "$STATE"
exit 0
'@
}

function Install-Stubs([string] $StubDir) {
    [void][System.IO.Directory]::CreateDirectory($StubDir)
    if ($script:IsWin) {
        $launcher = Build-WindowsStubLauncher $StubDir
        Write-CmdStub (Join-Path $StubDir "schtasks.cmd") (Get-SchtasksStubBodyCmd)
        Write-CmdStub (Join-Path $StubDir "icacls.cmd") "exit /b 0"
        Copy-StubFile $launcher (Join-Path $StubDir "schtasks.exe")
        Copy-StubFile $launcher (Join-Path $StubDir "icacls.exe")
    } else {
        Write-LinuxStub (Join-Path $StubDir "schtasks.exe") (Get-SchtasksStubBodySh)
        Write-LinuxStub (Join-Path $StubDir "icacls.exe") "exit 0"
    }
}

function New-InstallRoot {
    $base = Join-Path ([System.IO.Path]::GetTempPath()) ("ckpt-upg-bak-" + [guid]::NewGuid().ToString("N"))
    [void][System.IO.Directory]::CreateDirectory($base)
    return $base
}

function Copy-Tools([string] $Install) {
    $tools = Join-Path $Install "tools"
    [void][System.IO.Directory]::CreateDirectory($tools)
    foreach ($name in @(
            "CheckpointInstall.Common.psm1",
            "Register-CheckpointDailyBackup.ps1",
            "backup-daily.ps1",
            "CheckpointDbConfig.ps1",
            "server-postinstall.ps1"
        )) {
        Copy-StubFile (Join-Path $toolsSrc $name) (Join-Path $tools $name)
    }
    Copy-StubFile (Join-Path $ciSrc "checkpoint-setup-exit-codes.ps1") (Join-Path $tools "checkpoint-setup-exit-codes.ps1")
    $cfg = Join-Path $Install "config"
    [void][System.IO.Directory]::CreateDirectory($cfg)
    [void][System.IO.Directory]::CreateDirectory((Join-Path $Install "logs"))
    [void][System.IO.Directory]::CreateDirectory((Join-Path $Install "backups"))
    [void][System.IO.Directory]::CreateDirectory((Join-Path $Install "Server"))
    [void][System.IO.Directory]::CreateDirectory((Join-Path $Install "PostgreSQL\bin"))
    $marker = @{
        layout      = "unified"
        installRoot = $Install
        serverDir   = (Join-Path $Install "Server")
        pgRoot      = (Join-Path $Install "PostgreSQL")
        dataRoot    = $Install
    } | ConvertTo-Json
    Write-Utf8File (Join-Path $cfg "install-layout.json") $marker
    $serverJson = @{
        ConnectionStrings     = @{ Default = "Host=127.0.0.1;Port=5433;Database=checkpoint;Username=postgres;Password=TestPassword-1" }
        OperatorSessionSecret = "sess"
        GAMECLUB_API_KEY      = "key"
    } | ConvertTo-Json -Compress
    Write-Utf8File (Join-Path $cfg "server.json") $serverJson
    $null = New-Item -ItemType File -Force -Path (Join-Path $Install "Server\GameClub.Server.exe")
    return $tools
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
        [string] $StubDir,
        [hashtable] $EnvDelta = @{}
    )
    $oldPath = $env:PATH
    $saved = @{}
    foreach ($k in $EnvDelta.Keys) { $saved[$k] = (Get-Item -Path "Env:$k" -ErrorAction SilentlyContinue).Value }
    $env:PATH = $StubDir + [IO.Path]::PathSeparator + $env:PATH
    foreach ($k in $EnvDelta.Keys) { Set-Item -Path "Env:$k" -Value $EnvDelta[$k] }
    $outFile = Join-Path $StubDir ("child-out-" + [guid]::NewGuid().ToString("N") + ".txt")
    $errFile = Join-Path $StubDir ("child-err-" + [guid]::NewGuid().ToString("N") + ".txt")
    try {
        $hostExe = Get-HostExe
        $allArgs = @("-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", $File) + $ArgumentList
        $argString = ConvertTo-ProcessArgumentString $allArgs
        $p = Start-Process -FilePath $hostExe -ArgumentList $argString -Wait -PassThru -NoNewWindow -RedirectStandardOutput $outFile -RedirectStandardError $errFile
        $stdout = ""
        $stderr = ""
        if ([System.IO.File]::Exists($outFile)) { $stdout = [System.IO.File]::ReadAllText($outFile) }
        if ([System.IO.File]::Exists($errFile)) { $stderr = [System.IO.File]::ReadAllText($errFile) }
        return [pscustomobject]@{ ExitCode = $p.ExitCode; StdOut = $stdout; StdErr = $stderr; Combined = $stdout + "`n" + $stderr }
    } finally {
        $env:PATH = $oldPath
        foreach ($k in $saved.Keys) {
            if ($null -eq $saved[$k]) { Remove-Item "Env:$k" -ErrorAction SilentlyContinue } else { Set-Item -Path "Env:$k" -Value $saved[$k] }
        }
    }
}

function Write-PostinstallServiceWrapper([string] $Path, [string] $TargetScript) {
    $escaped = $TargetScript.Replace("'", "''")
    $wrapper = @"
`$ErrorActionPreference = 'Stop'
`$script:CheckpointServiceStartCount = 0
`$global:CpSvc = New-Object psobject -Property @{ Status = 'Stopped'; Name = 'CheckpointServer' }
`$global:CpSvc | Add-Member -MemberType ScriptMethod -Name Refresh -Value { } -Force
function Get-Service {
    param([string] `$Name, `$ErrorAction)
    if (`$Name -eq 'CheckpointServer' -or `$Name -eq 'CheckpointPostgres') {
        return `$global:CpSvc
    }
    if ("`$ErrorAction" -eq 'SilentlyContinue') { return `$null }
    throw "service `$Name missing"
}
function Start-Service {
    param([string] `$Name, `$ErrorAction)
    if (`$Name -eq 'CheckpointServer') { `$script:CheckpointServiceStartCount++ }
    `$global:CpSvc.Status = 'Running'
}
function Stop-Service { param([string] `$Name, `$Force, `$ErrorAction) `$global:CpSvc.Status = 'Stopped' }
& '$escaped' @args
Write-Host "CHECKPOINT_TEST_SERVICE_START count=`$script:CheckpointServiceStartCount"
if ((`$null -ne `$LASTEXITCODE) -and (`$LASTEXITCODE -ne 0)) { exit `$LASTEXITCODE }
exit 0
"@
    Write-Utf8File $Path $wrapper
}

function Get-SchtasksCreateCount([string] $StubDir) {
    $cntf = Join-Path $StubDir "schtasks-create.count"
    if (-not (Test-Path -LiteralPath $cntf)) { return 0 }
    $txt = ([string](Get-Content -LiteralPath $cntf -Raw)).Trim()
    if ($txt -match '^\d+$') { return [int]$txt }
    return 0
}

function Set-StubTaskPresent([string] $StubDir) {
    $state = Join-Path $StubDir "schtasks-state.txt"
    Write-Utf8File $state "taskPresent=1"
    Write-Utf8File (Join-Path $StubDir "schtasks-create.count") "0"
}

function Get-LastXmlPathFromStub([string] $StubDir) {
    $state = Join-Path $StubDir "schtasks-state.txt"
    if (-not (Test-Path -LiteralPath $state)) { return "" }
    foreach ($line in [System.IO.File]::ReadAllLines($state)) {
        if ($line -match '^lastXmlPath=(.+)$') { return $Matches[1] }
    }
    return ""
}

function Invoke-RegisterDirect {
    param(
        [string] $Label,
        [string] $FailureMode,
        [string] $FailModeEnv,
        [hashtable] $ExtraEnv = @{}
    )
    $install = New-InstallRoot
  try {
    $tools = Copy-Tools $install
    $stubDir = Join-Path $install "stubs"
    Install-Stubs $stubDir
    $envDelta = @{ CHECKPOINT_SCHTASKS_CREATE_FAIL_MODE = $FailModeEnv }
    foreach ($k in $ExtraEnv.Keys) { $envDelta[$k] = $ExtraEnv[$k] }
    $r = Invoke-Child -File (Join-Path $tools "Register-CheckpointDailyBackup.ps1") -StubDir $stubDir -EnvDelta $envDelta -ArgumentList @(
        "-BackupScriptPath", (Join-Path $tools "backup-daily.ps1"),
        "-FailureMode", $FailureMode,
        "-LogsDir", (Join-Path $install "logs"),
        "-InstallDir", $install
    )
    return [pscustomobject]@{ Label = $Label; Result = $r; Install = $install; StubDir = $stubDir; Tools = $tools }
  } catch {
    try { [System.IO.Directory]::Delete($install, $true) } catch { }
    throw
  }
}

function Invoke-PostinstallPhase {
    param(
        [string] $Label,
        [string] $InstallPhase,
        [string] $InstallMode,
        [string] $FailModeEnv,
        [hashtable] $ExtraEnv = @{},
        [switch] $SeedStubTask
    )
    $install = New-InstallRoot
  try {
    $tools = Copy-Tools $install
    $stubDir = Join-Path $install "stubs"
    Install-Stubs $stubDir
    if ($SeedStubTask) { Set-StubTaskPresent $stubDir }
    $wrapper = Join-Path $install "postinstall-wrap.ps1"
    Write-PostinstallServiceWrapper $wrapper (Join-Path $tools "server-postinstall.ps1")
    $envDelta = @{ CHECKPOINT_SCHTASKS_CREATE_FAIL_MODE = $FailModeEnv }
    foreach ($k in $ExtraEnv.Keys) { $envDelta[$k] = $ExtraEnv[$k] }
    $r = Invoke-Child -File $wrapper -StubDir $stubDir -EnvDelta $envDelta -ArgumentList @(
        "-InstallMode", $InstallMode,
        "-InstallPhase", $InstallPhase,
        "-InstallDir", $install
    )
    return [pscustomobject]@{ Label = $Label; Result = $r; Install = $install; StubDir = $stubDir; Tools = $tools }
  } catch {
    try { [System.IO.Directory]::Delete($install, $true) } catch { }
    throw
  }
}

function Cleanup-Work($Work) {
    if ($null -eq $Work) { return }
    try { [System.IO.Directory]::Delete($Work.Install, $true) } catch { }
}

Import-Module (Join-Path $toolsSrc "CheckpointInstall.Common.psm1") -Force
$persianExpected = Get-CheckpointDailyBackupWarnPersianText

Write-Host "UpgradeDailyBackupTaskNonfatal: begin win=$($script:IsWin)"

# C1 once mode: two /Create attempts, exit 0 on upgrade-start
$w = Invoke-PostinstallPhase -Label "C1-once" -InstallPhase "upgrade-start" -InstallMode "upgrade" -FailModeEnv "once"
try {
    if ($w.Result.ExitCode -ne 0) { Add-Fail "C1 exit $($w.Result.ExitCode) $($w.Result.Combined)" }
    $cnt = Get-SchtasksCreateCount $w.StubDir
    if ($cnt -ne 2) { Add-Fail "C1 expected 2 schtasks /Create, got $cnt" }
    $flag = Join-Path $w.Install "logs\backup-task-missing.flag"
    if (Test-Path -LiteralPath $flag) { Add-Fail "C1 left warn flag" }
} finally { Cleanup-Work $w }

# C2 always fail WarnUpgrade: exit 0, flag, Persian line after structured warn
$w = Invoke-PostinstallPhase -Label "C2-always" -InstallPhase "upgrade-start" -InstallMode "upgrade" -FailModeEnv "always" -SeedStubTask
try {
    if ($w.Result.ExitCode -ne 0) { Add-Fail "C2 exit $($w.Result.ExitCode)" }
    $flag = Join-Path $w.Install "logs\backup-task-missing.flag"
    if (-not (Test-Path -LiteralPath $flag)) { Add-Fail "C2 missing backup-task-missing.flag" }
    $upgradeLog = Join-Path $w.Install "logs\upgrade.log"
    if (-not (Test-Path -LiteralPath $upgradeLog)) { Add-Fail "C2 missing upgrade.log" }
    else {
        $lines = @([System.IO.File]::ReadAllLines($upgradeLog) | ForEach-Object { if ($_ -match '^\d{4}-\d{2}-\d{2}T.*\s+(.*)$') { $Matches[1] } else { $_ } })
        $warnIdx = -1
        for ($i = 0; $i -lt $lines.Count; $i++) {
            if ($lines[$i] -match '^CHECKPOINT_DAILY_BACKUP_TASK_NOT_REGISTERED ') { $warnIdx = $i; break }
        }
        if ($warnIdx -lt 0) { Add-Fail "C2 structured warn line missing" }
        else {
            if ($warnIdx + 1 -ge $lines.Count) { Add-Fail "C2 Persian line missing after warn" }
            elseif ($lines[$warnIdx + 1] -cne $persianExpected) {
                $gotBytes = [System.Text.Encoding]::UTF8.GetBytes($lines[$warnIdx + 1])
                $expBytes = [System.Text.Encoding]::UTF8.GetBytes($persianExpected)
                Add-Fail "C2 Persian byte mismatch got=[$($lines[$warnIdx + 1])] expected=[$persianExpected]"
            }
            if ($lines[$warnIdx] -notmatch 'taskPresent=true') { Add-Fail "C2 taskPresent=true missing on warn line: $($lines[$warnIdx])" }
        }
    }
    if ($w.Result.Combined -notmatch 'CHECKPOINT_TEST_SERVICE_START count=1') { Add-Fail "C2/M-7 CheckpointServer not started once" }
    $statePath = Join-Path $w.StubDir "schtasks-state.txt"
    $stateTxt = [System.IO.File]::ReadAllText($statePath)
    if ($stateTxt -notmatch '(?m)^taskPresent=1') { Add-Fail "C2/M-3prime stub task cleared after failed /Create" }
    if ($w.Result.Combined -match 'upgrade_restore=') { Add-Fail "C2/M-11 must not upgrade_restore" }
} finally { Cleanup-Work $w }

# C3 register log attempts under always fail
$w = Invoke-RegisterDirect -Label "C3" -FailureMode "WarnUpgrade" -FailModeEnv "always"
try {
    $regLog = Join-Path $w.Install "logs\checkpoint-daily-backup-register.log"
    if (-not (Test-Path -LiteralPath $regLog)) { Add-Fail "C3 missing register log" }
    else {
        $text = [System.IO.File]::ReadAllText($regLog)
        if ($text -notmatch 'attempt=1') { Add-Fail "C3 attempt=1 missing" }
        if ($text -notmatch 'attempt=3') { Add-Fail "C3/M-9 attempt=3 missing" }
        $cnt = Get-SchtasksCreateCount $w.StubDir
        if ($cnt -ne 3) { Add-Fail "C3/M-9 expected exactly 3 /Create got $cnt" }
        if ($text -notmatch 'exit=-2147467259' -and $text -notmatch 'exit=1') { Add-Fail "C3/M-16 failed exit not logged" }
        if ($text -match 'Password=') { Add-Fail "C3 leaked Password=" }
    }
    if ($w.Result.Combined -notmatch 'CHECKPOINT_SCHTASKS op=Create') { Add-Fail "C3 missing CHECKPOINT_SCHTASKS stdout" }
} finally { Cleanup-Work $w }

# C4 backup phase exit 139
$w = Invoke-PostinstallPhase -Label "C4" -InstallPhase "backup" -InstallMode "install" -FailModeEnv "always"
try {
    if ($w.Result.ExitCode -ne 139) { Add-Fail "C4 expected 139 got $($w.Result.ExitCode)" }
} finally { Cleanup-Work $w }

# C5 backup with server.json present (default layout) exit 139 / M-2
$w = Invoke-PostinstallPhase -Label "C5" -InstallPhase "backup" -InstallMode "install" -FailModeEnv "always"
try {
    if ($w.Result.ExitCode -ne 139) { Add-Fail "C5 expected 139 got $($w.Result.ExitCode)" }
    if ($w.Result.Combined -match 'severity=warning') { Add-Fail "C5 must not severity=warning" }
} finally { Cleanup-Work $w }

# C6 upgrade mode + backup phase exit 139 / M-12
$w = Invoke-PostinstallPhase -Label "C6" -InstallPhase "backup" -InstallMode "upgrade" -FailModeEnv "always"
try {
    if ($w.Result.ExitCode -ne 139) { Add-Fail "C6/M-12 expected 139 got $($w.Result.ExitCode)" }
} finally { Cleanup-Work $w }

# C11 low free MB in preflight / M-21
$w = Invoke-RegisterDirect -Label "C11" -FailureMode "WarnUpgrade" -FailModeEnv "always" -ExtraEnv @{ CHECKPOINT_REGISTER_TEST_LOW_FREE_MB = "1" }
try {
    if ($w.Result.ExitCode -ne 0) { Add-Fail "C11/M-15 exit $($w.Result.ExitCode)" }
    $ul = Join-Path $w.Install "logs\upgrade.log"
    if (-not (Test-Path -LiteralPath $ul)) { Add-Fail "C11 missing upgrade.log" }
    else {
        $t = [System.IO.File]::ReadAllText($ul)
        if ($t -notmatch 'freeTempMB=1') { Add-Fail "C11/M-21 freeTempMB=1 missing" }
    }
} finally { Cleanup-Work $w }

# C17 XML under tools\tmp; stub records path; xml removed after run
$w = Invoke-RegisterDirect -Label "C17" -FailureMode "WarnUpgrade" -FailModeEnv "off"
try {
    $xmlRecorded = Get-LastXmlPathFromStub $w.StubDir
    if (-not $xmlRecorded) { Add-Fail "C17 stub did not record lastXmlPath" }
    if ($xmlRecorded -notmatch '\\tools\\tmp\\checkpoint-daily-backup-task\.xml' -and $xmlRecorded -notmatch '/tools/tmp/checkpoint-daily-backup-task\.xml') {
        Add-Fail "C17 XML path not under tools\tmp: $xmlRecorded"
    }
    $xmlOnDisk = Join-Path $w.Install "tools\tmp\checkpoint-daily-backup-task.xml"
    if (Test-Path -LiteralPath $xmlOnDisk) { Add-Fail "C17 left temp XML on disk" }
} finally { Cleanup-Work $w }

# C21 staging probe blocked via env
$w = Invoke-RegisterDirect -Label "C21" -FailureMode "WarnUpgrade" -FailModeEnv "off" -ExtraEnv @{ CHECKPOINT_REGISTER_PROBE_BLOCK_STAGING = "1" }
try {
    if ($w.Result.ExitCode -ne 0) { Add-Fail "C21 exit $($w.Result.ExitCode)" }
    if ($w.Result.Combined -notmatch 'CHECKPOINT_REGISTER_PROBE.*probe=staging') { Add-Fail "C21 missing staging probe" }
    if ($w.Result.Combined -notmatch 'exceptionType=') { Add-Fail "C21 missing exceptionType" }
    if ($w.Result.Combined -notmatch 'CHECKPOINT_SCHTASKS op=Create') { Add-Fail "C21 register not attempted" }
} finally { Cleanup-Work $w }

# C22 user TEMP probe blocked
$w = Invoke-RegisterDirect -Label "C22" -FailureMode "WarnUpgrade" -FailModeEnv "off" -ExtraEnv @{ CHECKPOINT_REGISTER_PROBE_BLOCK_USERTEMP = "1" }
try {
    if ($w.Result.Combined -notmatch 'CHECKPOINT_REGISTER_PROBE.*probe=userTemp') { Add-Fail "C22 missing userTemp probe" }
} finally { Cleanup-Work $w }

# C23 simulated disk full on staging probe
$w = Invoke-RegisterDirect -Label "C23" -FailureMode "WarnUpgrade" -FailModeEnv "always" -ExtraEnv @{ CHECKPOINT_REGISTER_PROBE_SIMULATE_DISK_FULL = "1" }
try {
    if ($w.Result.ExitCode -ne 0) { Add-Fail "C23 exit $($w.Result.ExitCode)" }
    if ($w.Result.Combined -notmatch 'CHECKPOINT_REGISTER_PROBE.*freeBytes=0') { Add-Fail "C23 freeBytes=0 missing" }
    if ($w.Result.Combined -notmatch 'outcome=simulated_disk_full') { Add-Fail "C23 outcome=simulated_disk_full missing" }
} finally { Cleanup-Work $w }

# M-26 direct register FailureMode default Stop vs WarnUpgrade
$w = Invoke-RegisterDirect -Label "M-26-stop" -FailureMode "Stop" -FailModeEnv "always"
try {
    if ($w.Result.ExitCode -eq 0) { Add-Fail "M-26 default Stop expected non-zero exit" }
} finally { Cleanup-Work $w }
$w = Invoke-RegisterDirect -Label "M-26-warn" -FailureMode "WarnUpgrade" -FailModeEnv "always"
try {
    if ($w.Result.ExitCode -ne 0) { Add-Fail "M-26 WarnUpgrade expected 0 got $($w.Result.ExitCode)" }
} finally { Cleanup-Work $w }

# M-33 optional CHECKPOINT_REGISTER_PROBE_THROW (outer catch); WarnUpgrade exit 0
$w = Invoke-RegisterDirect -Label "M-33" -FailureMode "WarnUpgrade" -FailModeEnv "off" -ExtraEnv @{ CHECKPOINT_REGISTER_PROBE_THROW = "1" }
try {
    if ($w.Result.ExitCode -ne 0) { Add-Fail "M-33 exit $($w.Result.ExitCode)" }
    if ($w.Result.Combined -notmatch 'CHECKPOINT_REGISTER_PROBE.*probe=staging') { Add-Fail "M-33 missing probe diagnostic after throw" }
} finally { Cleanup-Work $w }

# M-34 probe file cleaned; second run also clean
$install = New-InstallRoot
$tools = Copy-Tools $install
$stubDir = Join-Path $install "stubs"
Install-Stubs $stubDir
$probeDir = Join-Path $install "tools\tmp"
[void][System.IO.Directory]::CreateDirectory($probeDir)
foreach ($n in 1..2) {
    $r = Invoke-Child -File (Join-Path $tools "Register-CheckpointDailyBackup.ps1") -StubDir $stubDir -EnvDelta @{ CHECKPOINT_SCHTASKS_CREATE_FAIL_MODE = "off" } -ArgumentList @(
        "-BackupScriptPath", (Join-Path $tools "backup-daily.ps1"),
        "-FailureMode", "WarnUpgrade",
        "-LogsDir", (Join-Path $install "logs"),
        "-InstallDir", $install
    )
    $probeFile = Join-Path $probeDir ".checkpoint-register-probe.tmp"
    if (Test-Path -LiteralPath $probeFile) { Add-Fail "M-34 leftover probe after run $n" }
}
try { [System.IO.Directory]::Delete($install, $true) } catch { }

if ($script:Failures.Count -gt 0) {
    throw "UpgradeDailyBackupTaskNonfatal: $($script:Failures.Count) failure(s)"
}
Write-Host "UpgradeDailyBackupTaskNonfatal: ok"
