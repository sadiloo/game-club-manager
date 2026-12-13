#Requires -Version 5.1
<#
.SYNOPSIS
  K-RACE r10 R7/F5: 50× MAIN vs 50× HEAD for
  internet_off_guard_process_restart_reasserts_before_pipe_ready on net48,
  with CI firewall-integration prerequisites (ExtraAllow, TestHost, restore).
  Counting only (no retries). Exit 1 if schedule incomplete or HEAD fails ≥1.
  SETUP failures print SETUP_FAILED and exit 1 (never counted as MAIN/HEAD test fails).
#>
param(
    [string]$MainSha = "0af6267abfe993dccb9369e08ddf2e0fd16df162",
    [string]$HeadSha = $env:GITHUB_SHA,
    [int]$Seed = 20261208,
    [int]$NPerTree = 50,
    [string]$WorkRoot = "",
    [string]$OutDir = ""
)

$ErrorActionPreference = "Stop"
if ([string]::IsNullOrWhiteSpace($HeadSha)) { throw "HeadSha / GITHUB_SHA required" }

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../../..")).Path
if ([string]::IsNullOrWhiteSpace($WorkRoot)) {
    $WorkRoot = Join-Path $env:RUNNER_TEMP "krace-r7-work"
}
if ([string]::IsNullOrWhiteSpace($OutDir)) {
    $OutDir = Join-Path $repoRoot "specs/002-k-race-monotonic-offer/r7-flake/out"
}
New-Item -ItemType Directory -Force -Path $WorkRoot | Out-Null
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$filter = "FullyQualifiedName=GameClub.Kiosk.Windows.IntegrationTests.Guard.WindowsPcInternetGuardPersistenceIntegrationTests.internet_off_guard_process_restart_reasserts_before_pipe_ready"
$testProjRel = "tests/GameClub.Kiosk.Windows.IntegrationTests/GameClub.Kiosk.Windows.IntegrationTests.csproj"
$restoreScript = Join-Path $repoRoot "scripts/windows/ci-firewall-restore.ps1"

function Write-R7([string]$msg) {
    $line = "{0:u}  {1}" -f (Get-Date).ToUniversalTime(), $msg
    Write-Host $line
    Add-Content -Path (Join-Path $OutDir "r7-runner.log") -Value $line -Encoding UTF8
}

function Fail-Setup([string]$reason) {
    Write-R7 "SETUP_FAILED $reason"
    Write-Host "SETUP_FAILED $reason"
    exit 1
}

# Replicate Set-CiRunnerInternetExtraAllow / Get-CiRunnerProgramAllowList (ci-integration.ps1:113-157).
function Get-R7CiRunnerProgramAllowList {
    $paths = New-Object System.Collections.Generic.List[string]
    foreach ($runnerName in @("Runner.Listener", "Runner.Worker")) {
        $procs = @(Get-Process -Name $runnerName -ErrorAction SilentlyContinue)
        foreach ($p in $procs) {
            if (-not [string]::IsNullOrWhiteSpace($p.Path)) {
                [void]$paths.Add($p.Path)
                $binDir = Split-Path -Parent $p.Path
                if (Test-Path -LiteralPath $binDir) {
                    Get-ChildItem -Path $binDir -Filter "*.exe" -File -ErrorAction SilentlyContinue | ForEach-Object {
                        if (-not $paths.Contains($_.FullName)) { [void]$paths.Add($_.FullName) }
                    }
                }
            }
        }
    }
    if ($paths.Count -eq 0 -and $env:RUNNER_ROOT) {
        $listener = Join-Path $env:RUNNER_ROOT "bin\Runner.Listener.exe"
        $worker = Join-Path $env:RUNNER_ROOT "bin\Runner.Worker.exe"
        if ((Test-Path -LiteralPath $listener) -and (Test-Path -LiteralPath $worker)) {
            [void]$paths.Add($listener)
            [void]$paths.Add($worker)
        }
    }
    if ($paths.Count -eq 0) {
        Fail-Setup "CI_RUNNER_ALLOW: Runner.Listener/Worker not found (processes or RUNNER_ROOT)"
    }
    return @($paths | Select-Object -Unique)
}

function Set-CiRunnerInternetExtraAllow {
    $paths = Get-R7CiRunnerProgramAllowList
    $joined = ($paths -join ";")
    $env:CHECKPOINT_INTERNET_EXTRA_ALLOW = $joined
    Write-R7 "CI_RUNNER_ALLOW programs=$joined"
    foreach ($path in $paths) {
        Write-R7 "CI_RUNNER_ALLOW path=$path"
    }
}

function Stop-R7Orphans([string]$Reason) {
    foreach ($name in @("GameClub.Kiosk.Guard", "GameClub.Kiosk", "testhost", "testhost.x86", "GameClub.Server.TestHost")) {
        Get-Process -Name $name -ErrorAction SilentlyContinue | ForEach-Object {
            Write-R7 "CLEANUP reason=$Reason name=$name pid=$($_.Id)"
            try { Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue } catch { }
        }
    }
}

function Invoke-R7FirewallRestore([string]$Label) {
    if (-not (Test-Path -LiteralPath $restoreScript)) {
        Fail-Setup "ci-firewall-restore.ps1 missing at $restoreScript"
    }
    Write-R7 "FIREWALL_RESTORE start label=$Label"
    & $restoreScript -Restore -Evidence
    if ($LASTEXITCODE -ne 0) {
        Fail-Setup "firewall restore failed label=$Label exit=$LASTEXITCODE"
    }
    Write-R7 "FIREWALL_RESTORE done label=$Label"
}

function Start-R7TestHost([string]$TreeDir, [string]$Label) {
    $serverDll = Join-Path $TreeDir "tests/GameClub.Server.TestHost/bin/Release/net10.0/GameClub.Server.TestHost.dll"
    if (-not (Test-Path -LiteralPath $serverDll)) {
        Fail-Setup "TestHost dll missing tree=$Label path=$serverDll"
    }
    if (-not $env:CHECKPOINT_SERVER_URL) { $env:CHECKPOINT_SERVER_URL = "http://127.0.0.1:5225" }
    if (-not $env:ASPNETCORE_URLS) { $env:ASPNETCORE_URLS = $env:CHECKPOINT_SERVER_URL }
    if (-not $env:GAMECLUB_API_KEY) { $env:GAMECLUB_API_KEY = "ci-test-key" }

    Stop-R7Orphans -Reason "pre-testhost-$Label"
    $stdout = Join-Path $OutDir "testhost-$Label-out.log"
    $stderr = Join-Path $OutDir "testhost-$Label-err.log"
    if (Test-Path $stdout) { Remove-Item -Force $stdout }
    if (Test-Path $stderr) { Remove-Item -Force $stderr }

    $bandArgs = @("--pc-band", "day")
    Write-R7 "TESTHOST_START tree=$Label dll=$serverDll"
    $proc = Start-Process -FilePath "dotnet" -ArgumentList (@("exec", $serverDll) + $bandArgs) -PassThru -NoNewWindow `
        -RedirectStandardOutput $stdout -RedirectStandardError $stderr -WorkingDirectory $TreeDir
    $null = $proc.Handle
    $script:R7TestHostProc = $proc

    $ready = $false
    $deadline = (Get-Date).AddMinutes(2)
    while ((Get-Date) -lt $deadline) {
        try {
            $r = Invoke-WebRequest -Uri "$($env:CHECKPOINT_SERVER_URL)/api/stations" -Headers @{ "X-Api-Key" = $env:GAMECLUB_API_KEY } -UseBasicParsing -TimeoutSec 3
            if ($r.StatusCode -eq 200) { $ready = $true; break }
        } catch {
            Start-Sleep -Seconds 2
        }
    }
    if (-not $ready) {
        try { Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue } catch { }
        Fail-Setup "TestHost not ready tree=$Label"
    }
    Write-R7 "TESTHOST_READY tree=$Label pid=$($proc.Id)"
}

function Ensure-R7KioskEnv {
    # Best-effort mirror of ci-integration.ps1 kiosk/guest env (Windows CI only).
    $kioskAccountName = if ($env:CHECKPOINT_KIOSK_ACCOUNT) { $env:CHECKPOINT_KIOSK_ACCOUNT } else { "CheckpointKiosk" }
    $guestUser = if ($env:CHECKPOINT_SECOND_USER) { $env:CHECKPOINT_SECOND_USER } else { "CheckpointGuest" }
    $guestPassword = if ($env:CHECKPOINT_SECOND_PASSWORD) { $env:CHECKPOINT_SECOND_PASSWORD } else { "CheckpointGuest!1" }
    $kioskPassword = if ($env:CHECKPOINT_KIOSK_PASSWORD) { $env:CHECKPOINT_KIOSK_PASSWORD } else { "CheckpointKiosk!1" }

    try {
        if (-not (Get-LocalUser -Name $kioskAccountName -ErrorAction SilentlyContinue)) {
            $sec = ConvertTo-SecureString $kioskPassword -AsPlainText -Force
            New-LocalUser -Name $kioskAccountName -Password $sec -PasswordNeverExpires -UserMayNotChangePassword | Out-Null
        }
        if (-not (Get-LocalUser -Name $guestUser -ErrorAction SilentlyContinue)) {
            $sec = ConvertTo-SecureString $guestPassword -AsPlainText -Force
            New-LocalUser -Name $guestUser -Password $sec -PasswordNeverExpires -UserMayNotChangePassword | Out-Null
        }
        $guestProbe = Get-LocalUser -Name $guestUser -ErrorAction Stop
        if ($guestProbe.Enabled -eq $false) { Enable-LocalUser -Name $guestUser }
        $kioskSid = (New-Object System.Security.Principal.NTAccount($kioskAccountName)).Translate([System.Security.Principal.SecurityIdentifier]).Value
        $env:CHECKPOINT_KIOSK_SID = $kioskSid
        $env:CHECKPOINT_KIOSK_USER = $kioskAccountName
        $env:CHECKPOINT_SECOND_USER = $guestUser
        $env:CHECKPOINT_SECOND_PASSWORD = $guestPassword
        $env:CHECKPOINT_GUARD_CI_RUNNER_LAUNCH = "1"
        Write-R7 "KIOSK_ENV ready sid=$kioskSid user=$kioskAccountName guest=$guestUser"
    } catch {
        Fail-Setup "kiosk/guest user provisioning failed: $($_.Exception.Message)"
    }
}

function Ensure-R7Tree {
    param([string]$Label, [string]$Sha, [string]$Dest)
    if (Test-Path $Dest) { Remove-Item -Recurse -Force $Dest }
    New-Item -ItemType Directory -Force -Path $Dest | Out-Null
    Write-R7 "CHECKOUT tree=$Label sha=$Sha dest=$Dest"
    Push-Location $repoRoot
    try {
        git worktree remove --force $Dest 2>$null | Out-Null
        git worktree add --detach $Dest $Sha
        if ($LASTEXITCODE -ne 0) { Fail-Setup "git worktree add failed for $Label $Sha" }
    } finally {
        Pop-Location
    }

    Write-R7 "BUILD tree=$Label (Ensure-PcInternetFirewallBuildOutputs set)"
    $builds = @(
        @("build", "tests/GameClub.Kiosk.Core.Tests/GameClub.Kiosk.Core.Tests.csproj", "-c", "Release", "-f", "net10.0", "--nologo"),
        @("build", "tests/GameClub.Kiosk.Windows.IntegrationTests/GameClub.Kiosk.Windows.IntegrationTests.csproj", "-c", "Release", "-f", "net48", "--nologo"),
        @("build", "tests/GameClub.Kiosk.Windows.IntegrationTests/GameClub.Kiosk.Windows.IntegrationTests.csproj", "-c", "Release", "-f", "net10.0", "--nologo"),
        @("build", "src/GameClub.Kiosk.Guard/GameClub.Kiosk.Guard.csproj", "-c", "Release", "-f", "net48", "--nologo"),
        @("build", "tests/GameClub.Server.TestHost/GameClub.Server.TestHost.csproj", "-c", "Release", "--nologo")
    )
    Push-Location $Dest
    try {
        foreach ($args in $builds) {
            & dotnet @args
            if ($LASTEXITCODE -ne 0) { Fail-Setup "build failed tree=$Label args=$($args -join ' ')" }
        }

        $listArgs = @(
            "test", $testProjRel,
            "-c", "Release", "-f", "net48", "--no-build", "--nologo",
            "--list-tests", "--filter", $filter
        )
        $listOut = & dotnet @listArgs 2>&1 | Out-String
        $names = @([regex]::Matches($listOut, 'GameClub\.Kiosk\.Windows\.IntegrationTests\.Guard\.WindowsPcInternetGuardPersistenceIntegrationTests\.internet_off_guard_process_restart_reasserts_before_pipe_ready') | ForEach-Object { $_.Value })
        $uniq = @($names | Select-Object -Unique)
        Write-R7 "LIST_TESTS tree=$Label count=$($uniq.Count)"
        if ($uniq.Count -ne 1) {
            Fail-Setup "list-tests count=$($uniq.Count) expected=1 tree=$Label"
        }
    } finally {
        Pop-Location
    }
}

function Prepare-R7TreeRuntime([string]$Label, [string]$Dir) {
    Ensure-R7KioskEnv
    Set-CiRunnerInternetExtraAllow
    Start-R7TestHost -TreeDir $Dir -Label $Label
    Write-R7 "EGRESS_PROBE pre-tree=$Label (best-effort)"
}

# --- schedule (must match generate-schedule.py) ---
$py = Join-Path $PSScriptRoot "generate-schedule.py"
$schedJson = & python $py --seed $Seed --n $NPerTree --json
if ($LASTEXITCODE -ne 0) { Fail-Setup "schedule generator failed" }
$schedule = $schedJson | ConvertFrom-Json
$schedPath = Join-Path $OutDir "schedule-seed-$Seed.json"
$schedJson | Set-Content -Path $schedPath -Encoding UTF8
Write-R7 "SCHEDULE seed=$Seed n=$($schedule.Count) path=$schedPath"
$schedule | ForEach-Object {
    Write-R7 ("SCHEDULE_ROW run_index={0:d3} slot={1:d3} tree={2}" -f $_.run_index, $_.slot, $_.tree)
}

$mainDir = Join-Path $WorkRoot "MAIN-$MainSha"
$headDir = Join-Path $WorkRoot "HEAD-$HeadSha"
Ensure-R7Tree -Label "MAIN" -Sha $MainSha -Dest $mainDir
Ensure-R7Tree -Label "HEAD" -Sha $HeadSha -Dest $headDir

$results = New-Object System.Collections.Generic.List[object]
$mainFail = 0
$headFail = 0
$msgCounts = @{}
$prepared = @{}

try {
foreach ($row in $schedule) {
    $tree = [string]$row.tree
    $sha = if ($tree -eq "MAIN") { $MainSha } else { $HeadSha }
    $dir = if ($tree -eq "MAIN") { $mainDir } else { $headDir }
    $runLog = Join-Path $OutDir ("run-{0:d3}-{1}.log" -f $row.run_index, $tree.ToLowerInvariant())

    if (-not $prepared.ContainsKey($tree)) {
        Prepare-R7TreeRuntime -Label $tree -Dir $dir
        $prepared[$tree] = $true
    }

    Stop-R7Orphans -Reason ("pre-run-{0}" -f $row.run_index)
    $start = (Get-Date).ToUniversalTime()
    Write-R7 ("RUN_START run_index={0} tree={1} sha={2} seed={3} tfm=net48" -f $row.run_index, $tree, $sha, $Seed)
    Push-Location $dir
    $exit = 1
    try {
        $testArgs = @(
            "test", $testProjRel,
            "-c", "Release", "-f", "net48", "--no-build", "--nologo",
            "--filter", $filter,
            "--logger", "console;verbosity=detailed"
        )
        & dotnet @testArgs 2>&1 | Tee-Object -FilePath $runLog | Out-Null
        $exit = $LASTEXITCODE
    } finally {
        Pop-Location
        Stop-R7Orphans -Reason ("post-run-{0}" -f $row.run_index)
    }
    $end = (Get-Date).ToUniversalTime()
    $dur = ($end - $start).TotalSeconds
    $logText = if (Test-Path $runLog) { Get-Content -Raw $runLog } else { "" }
    $failLine = ""
    foreach ($pat in @('(?m)^\s+Failed\s+\S+', '(?m)Assert\.\w+\(', '(?m)GUARD_TIMELINE.*')) {
        $m = [regex]::Match($logText, $pat)
        if ($m.Success) { $failLine = $m.Value.Trim(); break }
    }
    $guardLines = @([regex]::Matches($logText, '(?m)^.*GUARD_TIMELINE.*$') | ForEach-Object { $_.Value.Trim() })
    if ($exit -ne 0) {
        if ($tree -eq "MAIN") { $mainFail++ } else { $headFail++ }
        $key = if ($failLine) { $failLine } else { "exit=$exit" }
        if (-not $msgCounts.ContainsKey($key)) { $msgCounts[$key] = 0 }
        $msgCounts[$key]++
    }
    $rec = [ordered]@{
        run_index = [int]$row.run_index
        slot = [int]$row.slot
        tree = $tree
        sha = $sha
        seed = $Seed
        start_utc = $start.ToString("o")
        duration_sec = [math]::Round($dur, 3)
        exit_code = $exit
        fail_line = $failLine
        guard_timeline = ($guardLines -join "`n")
        log = $runLog
        tfm = "net48"
    }
    $results.Add($rec)
    ($rec | ConvertTo-Json -Compress) | Add-Content -Path (Join-Path $OutDir "results.jsonl") -Encoding UTF8
    Write-R7 ("RUN_END run_index={0} tree={1} exit={2} dur_s={3}" -f $row.run_index, $tree, $exit, [math]::Round($dur, 1))

    # After finishing all runs of a tree in the schedule, restore once when tree flips or at end.
}
} finally {
    foreach ($t in @("MAIN", "HEAD")) {
        if ($prepared.ContainsKey($t)) {
            try { Invoke-R7FirewallRestore -Label "post-tree-$t" } catch { Write-R7 "RESTORE_WARN tree=$t err=$($_.Exception.Message)" }
        }
    }
    Stop-R7Orphans -Reason "final"
}

$expected = 2 * $NPerTree
$completed = $results.Count
$summary = New-Object System.Text.StringBuilder
[void]$summary.AppendLine("# K-RACE r7-flake summary")
[void]$summary.AppendLine("")
[void]$summary.AppendLine("- seed: $Seed")
[void]$summary.AppendLine("- schedule: $schedPath")
[void]$summary.AppendLine("- MAIN sha: $MainSha")
[void]$summary.AppendLine("- HEAD sha: $HeadSha")
[void]$summary.AppendLine("- filter: $filter")
[void]$summary.AppendLine("- tfm: net48")
[void]$summary.AppendLine("- completed: $completed / $expected")
[void]$summary.AppendLine("- MAIN fails: $mainFail / $NPerTree")
[void]$summary.AppendLine("- HEAD fails: $headFail / $NPerTree")
[void]$summary.AppendLine("")
[void]$summary.AppendLine("## Distinct fail messages")
if ($msgCounts.Count -eq 0) {
    [void]$summary.AppendLine("(none)")
} else {
    foreach ($k in ($msgCounts.Keys | Sort-Object)) {
        [void]$summary.AppendLine("- count=$($msgCounts[$k]): $k")
    }
}
[void]$summary.AppendLine("")
[void]$summary.AppendLine("## Per-run exit codes")
foreach ($r in $results) {
    [void]$summary.AppendLine(("- run={0:d3} tree={1} exit={2} dur_s={3} fail={4}" -f $r.run_index, $r.tree, $r.exit_code, $r.duration_sec, $r.fail_line))
}
$summaryPath = Join-Path $OutDir "summary.md"
$summary.ToString() | Set-Content -Path $summaryPath -Encoding UTF8
Write-R7 "SUMMARY written $summaryPath MAIN_fail=$mainFail HEAD_fail=$headFail completed=$completed"

if ($completed -ne $expected) {
    Write-R7 "FAIL schedule incomplete"
    exit 1
}
if ($headFail -gt 0) {
    Write-R7 "FAIL HEAD has failures"
    exit 1
}
Write-R7 "PASS schedule complete; HEAD 0 failures (MAIN failures alone do not fail the job)"
exit 0
