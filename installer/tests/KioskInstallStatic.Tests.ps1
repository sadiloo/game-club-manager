# B-5 static: kiosk .iss has no input pages; no forced shutdown /r; postinstall via ssPostInstall Exec
# Issue #84: Guard uninstall/register waits (AC-1..AC-8, ADJ-1..ADJ-6).
$ErrorActionPreference = "Stop"
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$iss = Join-Path $root "installer/kiosk/CheckpointKiosk.iss"
$wizard = Join-Path $root "installer/kiosk/KioskWizard.inc.iss"
$text = Get-Content -LiteralPath $iss -Raw
$wiz = Get-Content -LiteralPath $wizard -Raw
if ($text -match 'shutdown\.exe.*/r') {
    throw "Kiosk installer must not force reboot (shutdown /r)"
}
if ($text -notmatch 'DisableWelcomePage\s*=\s*yes') {
    throw "Kiosk installer must keep welcome page disabled (no input pages)"
}
if ($text -notmatch 'NeedsRestart\s*:=\s*False') {
    throw "Kiosk PrepareToInstall must set NeedsRestart False"
}
if ($text -match 'NeedsRestart\s*:=\s*True') {
    throw "Kiosk PrepareToInstall must not set NeedsRestart True"
}
if ($text -match 'kiosk-postinstall\.ps1[^\r\n]*Flags:[^\r\n]*postinstall') {
    throw "Kiosk kiosk-postinstall must not use [Run] postinstall flag (mandatory config runs from ssPostInstall)"
}
if ($wiz -notmatch 'procedure RunKioskPostinstallPhase') {
    throw "KioskWizard must run kiosk-postinstall from ssPostInstall"
}
if ($wiz -notmatch 'CHECKPOINT_EXIT_FAIL_KIOSK_POSTINSTALL\s*=\s*150') {
    throw "KioskWizard must define exit code 150 for postinstall failure"
}
# ADJ-1 / ADJ-5 packaging
if ($text -notmatch 'kiosk-uninstall-guard\.ps1') {
    throw "KioskInstallStatic: CheckpointKiosk.iss must package kiosk-uninstall-guard.ps1"
}
if ($text -match '(?m)^Filename:\s*"sc\.exe";\s*Parameters:\s*"stop CheckpointGuard"') {
    throw "KioskInstallStatic: sc stop must not remain fire-and-forget in [UninstallRun] (ADJ-1)"
}
if ($wiz -notmatch 'procedure KioskCurUninstallStepChanged') {
    throw "KioskInstallStatic: KioskWizard must define KioskCurUninstallStepChanged"
}
if ($wiz -notmatch 'RunKioskUninstallGuardWait') {
    throw "KioskInstallStatic: KioskWizard must Exec uninstall wait helper"
}
if ($wiz -notmatch '(?s)if CurUninstallStep = usUninstall then\s+RunKioskUninstallGuardWait') {
    throw "KioskInstallStatic: usUninstall must call RunKioskUninstallGuardWait (M-01 / ADJ-1)"
}
if ($wiz -notlike '*-File "'' + Script + ''"*') {
    throw "KioskInstallStatic: uninstall Exec must quote -File path (ADJ-1)"
}
$uninsScript = Join-Path $root "installer/tools/kiosk-uninstall-guard.ps1"
$uninsBytes = [System.IO.File]::ReadAllBytes($uninsScript)
if (-not ($uninsBytes.Length -ge 3 -and $uninsBytes[0] -eq 0xEF -and $uninsBytes[1] -eq 0xBB -and $uninsBytes[2] -eq 0xBF)) {
    throw "KioskInstallStatic: kiosk-uninstall-guard.ps1 must have UTF-8 BOM (ADJ-5)"
}
$uninsText = Get-Content -LiteralPath $uninsScript -Raw
if ($uninsText -notmatch 'Wait-CheckpointGuardServiceDeleted') {
    throw "KioskInstallStatic: kiosk-uninstall-guard.ps1 must call Wait-CheckpointGuardServiceDeleted (M-01 / AC-1)"
}
if ($uninsText -notmatch 'CHECKPOINT_KIOSK_UNINSTALL_ABORT') {
    throw "KioskInstallStatic: uninstall wait deadline must log CHECKPOINT_KIOSK_UNINSTALL_ABORT"
}

# R10j (BL-rr8-1, product ruling): kiosk Setup reports success only with CheckpointGuard already Running.
Import-Module (Join-Path $root "installer/tools/CheckpointInstall.Common.psm1") -Force
function New-KioskGuardStatusFeed([string[]] $Seq, [bool] $Cycle = $false) {
    $state = @{ I = 0; Seq = $Seq; Cycle = $Cycle }
    return {
        $i = if ($state.Cycle) { $state.I % $state.Seq.Count } else { [Math]::Min($state.I, $state.Seq.Count - 1) }
        $state.I++
        $state.Seq[$i]
    }.GetNewClosure()
}
function New-SeqFeed([object[]] $Seq, [bool] $Cycle = $false) {
    $state = @{ I = 0; Seq = $Seq; Cycle = $Cycle }
    return {
        $i = if ($state.Cycle) { $state.I % $state.Seq.Count } else { [Math]::Min($state.I, $state.Seq.Count - 1) }
        $state.I++
        $state.Seq[$i]
    }.GetNewClosure()
}
$fastSleep = { param([int] $Ms) Start-Sleep -Milliseconds $Ms }
$cases = @(
    @{ Name = "running stays"; Seq = @("Running"); Ok = $true; Reason = "running_stable" },
    @{ Name = "start pending then running"; Seq = @("StartPending", "StartPending", "Running"); Ok = $true; Reason = "running_stable" },
    @{ Name = "running then stopped (B7 shape)"; Seq = @("Running", "Running", "Stopped"); Ok = $false; Reason = "guard_stopped_after_start" },
    @{ Name = "running then stop pending then stopped"; Seq = @("Running", "StopPending", "Stopped"); Ok = $false; Reason = "guard_stopped_after_start" },
    @{ Name = "never leaves start pending"; Seq = @("StartPending"); Ok = $false; Reason = "guard_not_running_within_1s" },
    @{ Name = "service missing"; Seq = @("Missing"); Ok = $false; Reason = "guard_stopped_after_start" },
    @{ Name = "flapping running/start pending never stable"; Seq = @("Running", "StartPending"); Cycle = $true; Ok = $false; Reason = "guard_not_running_within_1s" }
)
foreach ($c in $cases) {
    $r = Wait-CheckpointGuardRunning -TimeoutSeconds 1 -StableSeconds 0.3 -PollMilliseconds 20 -GetStatus (New-KioskGuardStatusFeed $c.Seq ([bool]$c.Cycle)) -Sleep $fastSleep
    if ($r.Ok -ne $c.Ok -or $r.Reason -ne $c.Reason) {
        throw "KioskInstallStatic: Wait-CheckpointGuardRunning '$($c.Name)' got Ok=$($r.Ok) Reason=$($r.Reason), want Ok=$($c.Ok) Reason=$($c.Reason)"
    }
    if ($c.Ok -and $r.ElapsedMs -lt 300) { throw "KioskInstallStatic: '$($c.Name)' returned Ok before the 0.3s stability window ($($r.ElapsedMs) ms)" }
    if ($c.Reason -like "guard_not_running_within_*" -and $r.ElapsedMs -lt 1000) { throw "KioskInstallStatic: '$($c.Name)' gave up before the 1s timeout ($($r.ElapsedMs) ms)" }
}

# Issue #84 AC-1/AC-8: Wait-CheckpointGuardServiceDeleted
foreach ($c in @(
        @{ Name = "gone"; Status = @("Missing"); Marked = @($false); Ok = $true; Reason = "deleted" },
        @{ Name = "pending then gone"; Status = @("StopPending", "Missing"); Marked = @($true, $false); Ok = $true; Reason = "deleted" },
        @{ Name = "never gone"; Status = @("StopPending"); Marked = @($true); Ok = $false },
        @{ Name = "missing while marked (M-03)"; Status = @("Missing"); Marked = @($true); Ok = $false }
    )) {
    $r = Wait-CheckpointGuardServiceDeleted -TimeoutSeconds 1 -PollMilliseconds 20 `
        -GetStatus (New-SeqFeed $c.Status) -TestMarked (New-SeqFeed $c.Marked) -Sleep $fastSleep
    if ($r.Ok -ne $c.Ok) { throw "KioskInstallStatic: delete '$($c.Name)' Ok=$($r.Ok) want $($c.Ok) reason=$($r.Reason)" }
    if ($c.ContainsKey("Reason") -and $r.Reason -ne $c.Reason) { throw "KioskInstallStatic: delete '$($c.Name)' reason=$($r.Reason)" }
    if (-not $c.Ok -and $r.ElapsedMs -lt 1000) { throw "KioskInstallStatic: delete '$($c.Name)' early exit $($r.ElapsedMs)" }
}

# Issue #84 AC-2/AC-8/ADJ-6: Wait-CheckpointGuardReadyForRegister
foreach ($c in @(
        @{ Name = "gone"; Status = @("Missing"); Marked = @($false); Outcome = "Gone"; Ok = $true },
        @{ Name = "pending then gone"; Status = @("Running", "Missing"); Marked = @($true, $false); Outcome = "Gone"; Ok = $true },
        @{ Name = "stopped reusable"; Status = @("Stopped"); Marked = @($false); Outcome = "Reusable"; Ok = $true },
        @{ Name = "running reusable"; Status = @("Running"); Marked = @($false); Outcome = "Reusable"; Ok = $true },
        @{ Name = "abort never ready"; Status = @("StopPending"); Marked = @($true); Outcome = "Abort"; Ok = $false },
        @{ Name = "missing+marked abort"; Status = @("Missing"); Marked = @($true); Outcome = "Abort"; Ok = $false }
    )) {
    $r = Wait-CheckpointGuardReadyForRegister -TimeoutSeconds 1 -PollMilliseconds 20 `
        -GetStatus (New-SeqFeed $c.Status) -TestMarked (New-SeqFeed $c.Marked) -Sleep $fastSleep
    if ($r.Ok -ne $c.Ok -or $r.Outcome -ne $c.Outcome) {
        throw "KioskInstallStatic: ready '$($c.Name)' got $($r.Ok)/$($r.Outcome) want $($c.Ok)/$($c.Outcome)"
    }
}

# AC-3 / M-05: Set-CheckpointGuardServiceConfig always applies failure+sdset
$calls = New-Object System.Collections.Generic.List[string]
$invokeSc = { param([string[]] $ScArgs) $calls.Add(($ScArgs -join " ")); return 0 }.GetNewClosure()
Set-CheckpointGuardServiceConfig -BinaryPath "C:\Program Files\Checkpoint\Guard\GameClub.Kiosk.Guard.exe" `
    -Sddl "D:(A;;CCLCSWLOCRRC;;;S-1-5-21-TESTSID)" -InvokeSc $invokeSc
$joined = ($calls -join " | ")
if ($joined -notmatch 'config ' -or $joined -notmatch 'failure ' -or $joined -notmatch 'sdset .*TESTSID') {
    throw "KioskInstallStatic: Set-CheckpointGuardServiceConfig missing calls: $joined"
}

$post = (Get-Content -LiteralPath (Join-Path $root "installer/tools/kiosk-postinstall.ps1") -Raw) -replace "`r`n", "`n"
if ($post -notmatch 'Wait-CheckpointGuardReadyForRegister\s+-TimeoutSeconds\s+60') {
    throw "KioskInstallStatic: kiosk-postinstall must wait via Wait-CheckpointGuardReadyForRegister (M-02 / AC-2)"
}
if ($post -notmatch 'Set-CheckpointGuardServiceConfig\s+-BinaryPath') {
    throw "KioskInstallStatic: kiosk-postinstall must reapply config via Set-CheckpointGuardServiceConfig (M-05 / AC-3)"
}

# Register abort: phase=guard-register, exit 150, never Start-Service (AC-4/AC-8/M-07)
$regStart = $post.IndexOf('Write-KioskInstallStep "wait CheckpointGuard ready for register"')
$regEnd = $post.IndexOf('Write-KioskInstallStep "wait CheckpointGuard Running')
if ($regStart -lt 0 -or $regEnd -le $regStart) { throw "KioskInstallStatic: register wait block missing" }
$regBlock = $post.Substring($regStart, $regEnd - $regStart)
$tmp = Join-Path ([System.IO.Path]::GetTempPath()) ("kiosk-guard-reg-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $tmp | Out-Null
try {
    $harness = @"
`$ErrorActionPreference = "Stop"
`$script:CheckpointSetupExitFailKioskPostinstall = 150
function Write-KioskInstallStep { param([string] `$Message) Write-Host "kiosk-postinstall: `$Message" }
function Wait-CheckpointGuardReadyForRegister { param([int] `$TimeoutSeconds) return @{ Outcome = "Abort"; Ok = `$false; Reason = "guard_not_ready_for_register_within_1s"; Status = "StopPending"; MarkedForDeletion = `$true; ElapsedMs = 42 } }
function Set-CheckpointGuardServiceConfig { throw "config must not run on abort" }
function New-Service { throw "New-Service must not run on abort" }
function Start-Service { throw "Start-Service must not run when marked-for-delete" }
function Assert-LastExitCode { }
$regBlock
Write-Host "AFTER-REG"
exit 0
"@
    $file = Join-Path $tmp "reg-abort.ps1"
    [System.IO.File]::WriteAllText($file, $harness, (New-Object System.Text.UTF8Encoding($true)))
    $out = & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $file 2>&1 | Out-String
    $rc = $LASTEXITCODE
    if ($rc -ne 150) { throw "KioskInstallStatic: register abort exit $rc want 150: $out" }
    if ($out -notmatch 'CHECKPOINT_KIOSK_POSTINSTALL_ABORT phase=guard-register reason=') {
        throw "KioskInstallStatic: abort missing phase=guard-register/reason (M-07): $out"
    }
    if ($out -match 'AFTER-REG') { throw "KioskInstallStatic: continued after register abort: $out" }
} finally {
    Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue
}

# Stability wait wiring + ADJ-4/M-06 behavioural TimeoutSeconds=30 and StableSeconds=5
$iWait = $post.IndexOf('$guardWait = Wait-CheckpointGuardRunning -TimeoutSeconds 30 -StableSeconds 5')
$iFp = $post.IndexOf("password fingerprint sha256=")
$iGate = $post.IndexOf("`nif (-not `$guardWait.Ok) {")
if ($iWait -lt 0 -or $iGate -lt $iWait -or $iFp -lt $iGate) {
    throw "KioskInstallStatic: kiosk-postinstall must call Wait-CheckpointGuardRunning then gate before fingerprint (wait=$iWait gate=$iGate fp=$iFp)"
}
$m = [regex]::Match($post, '(?s)\nif \(-not \$guardWait\.Ok\) \{\n(.*?)\n\}\n')
if (-not $m.Success) { throw "KioskInstallStatic: kiosk-postinstall missing 'if (-not `$guardWait.Ok) { ... }' block" }
$failBlock = $m.Groups[1].Value
if ($failBlock -notmatch 'CHECKPOINT_KIOSK_POSTINSTALL_ABORT phase=guard-running reason=\$\(\$guardWait\.Reason\)') {
    throw "KioskInstallStatic: guard wait failure must log 'CHECKPOINT_KIOSK_POSTINSTALL_ABORT phase=guard-running reason=...'"
}
if ($failBlock -notmatch '(?m)^\s*exit \$script:CheckpointSetupExitFailKioskPostinstall\s*$') {
    throw "KioskInstallStatic: guard wait failure must exit `$script:CheckpointSetupExitFailKioskPostinstall"
}
. (Join-Path $root "installer/ci/checkpoint-setup-exit-codes.ps1")
if ($script:CheckpointSetupExitFailKioskPostinstall -ne 150) { throw "KioskInstallStatic: CheckpointSetupExitFailKioskPostinstall must be 150" }
if ($wiz -notmatch '(?s)if \(Rc >= 128\) then\s*ExitProcess\(Rc\)') { throw "KioskInstallStatic: KioskWizard must pass postinstall exit codes >= 128 through" }

$blockStart = $post.IndexOf('$guardWait = Wait-CheckpointGuardRunning')
$blockEnd = $post.IndexOf("`n", $post.IndexOf('Write-KioskInstallStep "CheckpointGuard Running (stable'))
if ($blockStart -lt 0 -or $blockEnd -le $blockStart) { throw "KioskInstallStatic: kiosk-postinstall must call Wait-CheckpointGuardRunning before its stable line (start=$blockStart end=$blockEnd)" }
$block = $post.Substring($blockStart, $blockEnd - $blockStart)
$tmp = Join-Path ([System.IO.Path]::GetTempPath()) ("kiosk-guard-wait-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $tmp | Out-Null
try {
    foreach ($scenario in @(
            @{ Name = "stopped"; Ok = '$false'; Reason = "guard_stopped_after_start"; WantExit = 150 },
            @{ Name = "running"; Ok = '$true'; Reason = "running_stable"; WantExit = 0 })) {
        $harness = @"
`$ErrorActionPreference = "Stop"
`$script:CheckpointSetupExitFailKioskPostinstall = 150
`$env:ProgramData = '$tmp'
function Write-KioskInstallStep { param([string] `$Message) Write-Host "kiosk-postinstall: `$Message" }
function Wait-CheckpointGuardRunning { param([int] `$TimeoutSeconds, [double] `$StableSeconds) Write-Host "WAIT timeout=`$TimeoutSeconds stable=`$StableSeconds"; return @{ Ok = $($scenario.Ok); Reason = "$($scenario.Reason)"; Status = "Stopped"; ElapsedMs = 42 } }
function sc.exe { "SERVICE_NAME: CheckpointGuard STATE : 1 STOPPED" }
$block
Write-Host "AFTER-BLOCK"
exit 0
"@
        $file = Join-Path $tmp "block-$($scenario.Name).ps1"
        [System.IO.File]::WriteAllText($file, $harness, (New-Object System.Text.UTF8Encoding($true)))
        $out = & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $file 2>&1 | Out-String
        $rc = $LASTEXITCODE
        if ($rc -ne $scenario.WantExit) { throw "KioskInstallStatic: postinstall guard block '$($scenario.Name)' exit $rc, want $($scenario.WantExit): $out" }
        # ADJ-4 / M-06: behavioural proof of both args (not source regex alone).
        if ($out -notmatch 'WAIT timeout=30 stable=5') { throw "KioskInstallStatic: ADJ-4/M-06 must observe TimeoutSeconds=30 StableSeconds=5: $out" }
        if ($scenario.WantExit -eq 150) {
            if ($out -notmatch 'CHECKPOINT_KIOSK_POSTINSTALL_ABORT phase=guard-running reason=guard_stopped_after_start status=Stopped') { throw "KioskInstallStatic: abort line missing: $out" }
            if ($out -match 'AFTER-BLOCK|CheckpointGuard Running \(stable') { throw "KioskInstallStatic: postinstall continued after a Guard that is not Running: $out" }
        } elseif ($out -notmatch 'kiosk-postinstall: CheckpointGuard Running \(stable, elapsed_ms=42\)' -or $out -notmatch 'AFTER-BLOCK') {
            throw "KioskInstallStatic: running scenario must log the stable line and continue: $out"
        }
    }
} finally {
    Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue
}

# M-08 / AC-6: B-5 prints second Inno log before throw
$b5 = Get-Content -LiteralPath (Join-Path $root "installer/tools/acceptance/Invoke-B5-KioskInstall.ps1") -Raw
if ($b5 -notmatch 'function Write-B5InnoLogTail') { throw "KioskInstallStatic: B-5 must define Write-B5InnoLogTail" }
if ($b5 -notmatch '(?s)if \(\$proc\.ExitCode -notin 0, 3010\) \{\s*Write-B5InnoLogTail') {
    throw "KioskInstallStatic: B-5 must print Inno log before throw (M-08)"
}
$tmp3 = Join-Path ([System.IO.Path]::GetTempPath()) ("b5-log2-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $tmp3 | Out-Null
try {
    $fakeLog2 = Join-Path $tmp3 "b5-kiosk-install-second.log"
    Set-Content -LiteralPath $fakeLog2 -Value "FAKE-SECOND-LOG-LINE-ISSUE84" -Encoding UTF8
    $m = [regex]::Match($b5, '(?s)function Write-B5InnoLogTail \{.*?\n\}')
    if (-not $m.Success) { throw "KioskInstallStatic: cannot extract Write-B5InnoLogTail" }
    $probe = @"
`$ErrorActionPreference = "Stop"
$($m.Value)
Write-B5InnoLogTail -LogPath '$fakeLog2' -Label 'second'
"@
    $probeFile = Join-Path $tmp3 "probe.ps1"
    [System.IO.File]::WriteAllText($probeFile, $probe, (New-Object System.Text.UTF8Encoding($true)))
    $out = & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $probeFile 2>&1 | Out-String
    if ($out -notmatch 'FAKE-SECOND-LOG-LINE-ISSUE84') {
        throw "KioskInstallStatic: M-08 log2 tail did not print second log: $out"
    }
} finally {
    Remove-Item -LiteralPath $tmp3 -Recurse -Force -ErrorAction SilentlyContinue
}

Write-Host "KioskInstallStatic: guard wait ok (7 wait cases; Issue #84 delete/ready/register/ADJ-4/M-08)"
Write-Host "KioskInstallStatic: ok"
