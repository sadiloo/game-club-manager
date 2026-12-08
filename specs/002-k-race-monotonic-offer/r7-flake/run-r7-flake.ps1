#Requires -Version 5.1
<#
.SYNOPSIS
  K-RACE r9 R7: 50× MAIN vs 50× HEAD for internet_off_guard_process_restart_reasserts_before_pipe_ready.
  Counting only (no retries). Exit 1 if schedule incomplete or HEAD fails ≥1.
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

function Write-R7([string]$msg) {
    $line = "{0:u}  {1}" -f (Get-Date).ToUniversalTime(), $msg
    Write-Host $line
    Add-Content -Path (Join-Path $OutDir "r7-runner.log") -Value $line -Encoding UTF8
}

function Stop-R7Orphans([string]$Reason) {
    foreach ($name in @("GameClub.Kiosk.Guard", "GameClub.Kiosk", "testhost", "testhost.x86")) {
        Get-Process -Name $name -ErrorAction SilentlyContinue | ForEach-Object {
            Write-R7 "CLEANUP reason=$Reason name=$name pid=$($_.Id)"
            try { Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue } catch { }
        }
    }
}

function Ensure-R7Tree {
    param([string]$Label, [string]$Sha, [string]$Dest)
    if (Test-Path $Dest) { Remove-Item -Recurse -Force $Dest }
    New-Item -ItemType Directory -Force -Path $Dest | Out-Null
    Write-R7 "CHECKOUT tree=$Label sha=$Sha dest=$Dest"
    # Full history already present in $repoRoot; worktree from that clone.
    Push-Location $repoRoot
    try {
        git worktree remove --force $Dest 2>$null | Out-Null
        git worktree add --detach $Dest $Sha
        if ($LASTEXITCODE -ne 0) { throw "git worktree add failed for $Label $Sha" }
    } finally {
        Pop-Location
    }

    Write-R7 "BUILD tree=$Label (PcInternetFirewall prerequisites)"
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
            if ($LASTEXITCODE -ne 0) { throw "build failed tree=$Label args=$($args -join ' ')" }
        }
    } finally {
        Pop-Location
    }
}

# --- schedule (must match generate-schedule.py) ---
$py = Join-Path $PSScriptRoot "generate-schedule.py"
$schedJson = & python $py --seed $Seed --n $NPerTree --json
if ($LASTEXITCODE -ne 0) { throw "schedule generator failed" }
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

foreach ($row in $schedule) {
    $tree = [string]$row.tree
    $sha = if ($tree -eq "MAIN") { $MainSha } else { $HeadSha }
    $dir = if ($tree -eq "MAIN") { $mainDir } else { $headDir }
    $runLog = Join-Path $OutDir ("run-{0:d3}-{1}.log" -f $row.run_index, $tree.ToLowerInvariant())
    Stop-R7Orphans -Reason ("pre-run-{0}" -f $row.run_index)
    $start = (Get-Date).ToUniversalTime()
    Write-R7 ("RUN_START run_index={0} tree={1} sha={2} seed={3}" -f $row.run_index, $tree, $sha, $Seed)
    Push-Location $dir
    $exit = 1
    try {
        $testArgs = @(
            "test", $testProjRel,
            "-c", "Release", "-f", "net10.0", "--no-build", "--nologo",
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
    }
    $results.Add($rec)
    ($rec | ConvertTo-Json -Compress) | Add-Content -Path (Join-Path $OutDir "results.jsonl") -Encoding UTF8
    Write-R7 ("RUN_END run_index={0} tree={1} exit={2} dur_s={3}" -f $row.run_index, $tree, $exit, [math]::Round($dur, 1))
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
