# Behavioural mutant kills for MainWindow post-close navigation guards (SHELL-BLANK r14).
# Requires Windows + WebView2 (same as ShellPollerCloseRaceTests), except -SelfTest modes.
param(
    [string] $RepoRoot = "",
    # Loud-failure self-tests (not used on the real push CI job):
    #   MissingNeedle — expect red with check=needle-once and printed output
    #   BrokenBuild   — expect red with check=mutated-build and printed output
    #   EndOfTableSurvivor / EndOfTableAllKilled / EndOfTableAllowedEquivalent / EndOfTableMissingRequiredId
    #     — exercise the real end-of-table decision (no WebView2)
    [ValidateSet(
        "",
        "MissingNeedle",
        "BrokenBuild",
        "EndOfTableSurvivor",
        "EndOfTableAllKilled",
        "EndOfTableAllowedEquivalent",
        "EndOfTableMissingRequiredId")]
    [string] $SelfTest = "",
    # Linux / local gate: run Assert-NeedlePreflight only (no WebView2 mutant execution).
    [switch] $PreflightOnly
)

$ErrorActionPreference = "Stop"
if ([string]::IsNullOrWhiteSpace($RepoRoot)) {
    $RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
}
Set-Location $RepoRoot

$mainPath = Join-Path $RepoRoot "src/GameClub.Shell/MainWindow.xaml.cs"
$shellProj = Join-Path $RepoRoot "src/GameClub.Shell/GameClub.Shell.csproj"
$testProj = Join-Path $RepoRoot "tests/GameClub.Shell.Windows.IntegrationTests/GameClub.Shell.Windows.IntegrationTests.csproj"
$closeRaceFilter = "FullyQualifiedName~shell_close_during_ensure_webview_does_not_reach_panel_or_post_close_cancel_counter"
$placeholderCloseFilter = "FullyQualifiedName~shell_close_after_loading_placeholder_does_not_arm_ready_or_reach_panel"
$postCloseApiFilter = "FullyQualifiedName~shell_post_close_api_calls_do_not_navigate_present_offline_or_arm_loopback"
$navAsyncPendingFilter = "FullyQualifiedName~shell_post_close_navigate_panel_async_while_first_probe_held_does_not_enter"
$closedCoreNavFilter = "FullyQualifiedName~shell_closed_core_navigate_is_cancelled_without_pending_or_loopback"
$heldNavCompletedFilter = "FullyQualifiedName~shell_held_operator_navigation_completed_after_close_is_noop"
$orig = [System.IO.File]::ReadAllText($mainPath)
$script:KillTable = New-Object System.Collections.Generic.List[object]

# ADJ-5 / ADJ-9: single shared definition of required + allowed-equivalent lists.
# Live suite and EndOfTable self-tests both read these script-scope lists (never pass a private copy).
$script:RequiredKilledIds = @(
    "P1", "P2", "P3", "P4", "P5", "P6", "P7", "P8", "P9",
    "OnNavCompleted-_closed",
    "L1", "L2", "L3", "L4", "L5",
    "TryProbe-_closed", "ShowOffline-_closed", "NavigatePanelAsync-_closed",
    "NavigatePanelFromProbe+RunningGate-_closed",
    "N1", "N2", "N3", "N4", "N5", "N6",
    "F14-M1", "F14-M2", "F14-M3", "F14-M5a", "F14-M5b"
)
$script:AllowedEquivalentSurvivors = @{
    "NavigatePanelFromProbe-_closed" = "ALLOWED_EQUIVALENT reason=r21-FromProbe deeper-guard=RunningVisualStateGate pair=NavigatePanelFromProbe+RunningGate-_closed must be KILLED"
}

function Restore-Main {
    [System.IO.File]::WriteAllText($mainPath, $orig)
}

function New-KillTableRow {
    param(
        [string] $Mutant,
        [string] $Result
    )
    return [pscustomobject]@{
        Mutant      = $Mutant
        Result      = $Result
        Test        = "selftest"
        AssertionId = $Result
        Needle      = ""
        Detail      = ""
    }
}

function Invoke-CloseAbortEndOfTableDecision {
    param(
        $KillTableRows = $null
    )
    # Sentinel printed only by this extracted function (ADJ-5b) — must appear in Windows race-checks logs.
    Write-Host "CLOSE_ABORT_END_OF_TABLE_DECISION_SENTINEL"

    $rows = if ($null -ne $KillTableRows) { $KillTableRows } else { $script:KillTable }
    $requiredKilled = @($script:RequiredKilledIds)
    $allowedEquivalentSurvivors = $script:AllowedEquivalentSurvivors

    $requiredPresent = $requiredKilled + @($allowedEquivalentSurvivors.Keys)
    $fail = $false
    $byId = @{}
    foreach ($row in $rows) { $byId[$row.Mutant] = $row }
    foreach ($need in $requiredPresent) {
        if (-not $byId.ContainsKey($need)) {
            Write-Host "::error::MUTANT_FAIL id=$need check=table-complete detail=missing row"
            $fail = $true
            continue
        }
        $row = $byId[$need]
        if ($row.Result -in @("ABORTED", "UNMATCHED", "BUILD_FAIL", "HANG")) {
            Write-Host "::error::MUTANT_FAIL id=$need check=table-complete detail=result=$($row.Result)"
            $fail = $true
        }
        if ($requiredKilled -contains $need -and $row.Result -ne "KILLED") {
            Write-Host "::error::MUTANT_FAIL id=$need check=required-killed detail=result=$($row.Result) want KILLED"
            $fail = $true
        }
    }
    foreach ($opt in $allowedEquivalentSurvivors.Keys) {
        if ($byId.ContainsKey($opt) -and $byId[$opt].Result -eq "SURVIVED") {
            Write-Host ("ALLOWED_EQUIVALENT_SURVIVOR id={0} {1}" -f $opt, $allowedEquivalentSurvivors[$opt])
        }
        elseif ($byId.ContainsKey($opt) -and $byId[$opt].Result -eq "KILLED") {
            Write-Host "ALLOWED_EQUIVALENT_NOTE id=$opt result=KILLED (acceptable; pair still required)"
        }
    }
    $unexpectedSurvived = @()
    foreach ($row in $rows) {
        if ($row.Result -eq "SURVIVED" -and -not $allowedEquivalentSurvivors.ContainsKey($row.Mutant)) {
            $unexpectedSurvived += $row.Mutant
        }
    }
    if ($unexpectedSurvived.Count -gt 0) {
        Write-Host ("::error::MUTANT_FAIL check=unexpected-survived detail={0}" -f ($unexpectedSurvived -join ","))
        $fail = $true
    }
    if ($fail) {
        Write-Host "SHELL-CLOSE-ABORT-MUTANT-SUITE FAIL"
        exit 1
    }
    Write-Host "SHELL-CLOSE-ABORT-MUTANT-SUITE PASS"
    exit 0
}

function Build-SelfTestKillTable {
    param(
        [string] $Mode
    )
    $list = New-Object System.Collections.Generic.List[object]
    foreach ($id in $script:RequiredKilledIds) {
        $result = "KILLED"
        if ($Mode -eq "Survivor" -and $id -eq "NavigatePanelAsync-_closed") {
            $result = "SURVIVED"
        }
        if ($Mode -eq "MissingRequiredId" -and $id -eq "F14-M1") {
            continue
        }
        $list.Add((New-KillTableRow -Mutant $id -Result $result)) | Out-Null
    }
    $fromProbeResult = if ($Mode -eq "AllowedEquivalent") { "SURVIVED" } else { "KILLED" }
    $list.Add((New-KillTableRow -Mutant "NavigatePanelFromProbe-_closed" -Result $fromProbeResult)) | Out-Null
    return $list
}

function Invoke-SelfTest-EndOfTable {
    param([string] $Mode)
    Write-Host "=== SELFTEST EndOfTable mode=$Mode ==="
    $table = Build-SelfTestKillTable -Mode $Mode
    Invoke-CloseAbortEndOfTableDecision -KillTableRows $table
}

function Write-OutputTail {
    param([string] $Output, [int] $MinLines = 200)
    $lines = @()
    if (-not [string]::IsNullOrEmpty($Output)) {
        $lines = $Output -split "`r?`n"
    }
    Write-Host "----- output tail (showing last $MinLines lines of $($lines.Count)) -----"
    if ($lines.Count -eq 0) {
        Write-Host "(empty output)"
        return
    }
    $start = [Math]::Max(0, $lines.Count - $MinLines)
    for ($i = $start; $i -lt $lines.Count; $i++) {
        Write-Host $lines[$i]
    }
}

function Fail-MutantCheck {
    param(
        [string] $MutantId,
        [string] $Check,
        [string] $Detail,
        [string] $Output = ""
    )
    Write-Host "::error::MUTANT_FAIL id=$MutantId check=$Check detail=$Detail"
    Write-Host "MUTANT_FAIL id=$MutantId check=$Check detail=$Detail"
    Write-OutputTail -Output $Output -MinLines 200
    throw "MUTANT_FAIL id=$MutantId check=$Check detail=$Detail"
}

function Invoke-DotNetCapture {
    param([string[]] $DotNetArgs)
    $raw = & dotnet @DotNetArgs 2>&1 | ForEach-Object { $_.ToString() }
    $exit = $LASTEXITCODE
    return [ordered]@{
        exit   = $exit
        output = ($raw -join "`n")
    }
}

function Invoke-CloseAbortTest {
    param(
        [string] $Label,
        [string] $Filter,
        [string] $MutantId = $Label
    )

    $shellBuild = Invoke-DotNetCapture @(
        "build", $shellProj, "-c", "Release", "-f", "net48", "--nologo", "-p:EnableWindowsTargeting=true"
    )
    if ($shellBuild.exit -ne 0) {
        return [ordered]@{
            ok            = $false
            label         = $Label
            mutantId      = $MutantId
            reason        = "shell build failed"
            check         = "mutated-build"
            exit          = $shellBuild.exit
            output        = $shellBuild.output
            executedCount = 0
            filter        = $Filter
        }
    }

    $testBuild = Invoke-DotNetCapture @(
        "build", $testProj, "-c", "Release", "-f", "net48", "--nologo", "-p:EnableWindowsTargeting=true"
    )
    if ($testBuild.exit -ne 0) {
        return [ordered]@{
            ok            = $false
            label         = $Label
            mutantId      = $MutantId
            reason        = "test project build failed"
            check         = "mutated-build"
            exit          = $testBuild.exit
            output        = $testBuild.output
            executedCount = 0
            filter        = $Filter
        }
    }

    $testRun = Invoke-DotNetCapture @(
        "test", $testProj, "-c", "Release", "-f", "net48", "--no-build", "--nologo", "--filter", $Filter
    )
    $joined = $testRun.output
    $executed = 0
    if ($joined -match 'Total tests:\s*(\d+)') {
        $executed = [int]$Matches[1]
    }
    elseif ($joined -match 'Passed!\s*-\s*Failed:\s*\d+,\s*Passed:\s*(\d+)') {
        $executed = [int]$Matches[1]
    }
    elseif ($joined -match 'Failed!\s*-\s*Failed:\s*(\d+),\s*Passed:\s*(\d+)') {
        $executed = [int]$Matches[1] + [int]$Matches[2]
    }
    elseif ($joined -match 'Total:\s*(\d+)') {
        $executed = [int]$Matches[1]
    }

    return [ordered]@{
        ok            = ($testRun.exit -eq 0)
        label         = $Label
        mutantId      = $MutantId
        reason        = if ($testRun.exit -eq 0) { "passed" } else { "failed" }
        check         = "test-run"
        exit          = $testRun.exit
        output        = $joined
        executedCount = $executed
        filter        = $Filter
    }
}

function Assert-FileDiffNonEmpty {
    param([string] $MutantId)
    $now = [System.IO.File]::ReadAllText($mainPath)
    if ($now -eq $orig) {
        Fail-MutantCheck -MutantId $MutantId -Check "diff-not-empty" -Detail "mutated MainWindow.xaml.cs matches original"
    }
}

function Assert-NeedleOnce {
    param(
        [string] $MutantId,
        [string] $Output,
        [string] $NeedleRegex
    )
    $matches = [regex]::Matches($Output, $NeedleRegex)
    if ($matches.Count -ne 1) {
        Fail-MutantCheck -MutantId $MutantId -Check "needle-once" `
            -Detail "needle='$NeedleRegex' matchCount=$($matches.Count) (want 1)" `
            -Output $Output
    }
}

function Get-AssertionIdFromNeedle {
    param([string] $NeedleRegex)
    if ($NeedleRegex -match 'CLOSE_ABORT_NEEDLE_([A-Z0-9_]+)') {
        return $Matches[1]
    }
    return $NeedleRegex
}

function Record-MutantRow {
    param(
        [string] $MutantId,
        [string] $Result,
        [string] $KilledByTest,
        [string] $AssertionId,
        [string] $Needle,
        [string] $Detail = "",
        [string] $Output = ""
    )
    Write-Host "MUTANT_ROW id=$MutantId result=$Result assertion=$AssertionId needle=$Needle detail=$Detail"
    if ($Result -ne "KILLED") {
        Write-OutputTail -Output $Output -MinLines 200
    }
    $script:KillTable.Add([pscustomobject]@{
            Mutant      = $MutantId
            Result      = $Result
            Test        = $KilledByTest
            AssertionId = $AssertionId
            Needle      = $Needle
            Detail      = $Detail
        }) | Out-Null
}

function Classify-MutantResult {
    param(
        $Result,
        [string[]] $NeedleIds,
        [string] $KilledByTest,
        [double] $ElapsedSec = 0,
        [double] $DeadlineSec = 150
    )
    $id = [string]$Result.mutantId
    $out = [string]$Result.output
    if ($ElapsedSec -gt $DeadlineSec) {
        Record-MutantRow -MutantId $id -Result "HANG" -KilledByTest $KilledByTest `
            -AssertionId "HANG" -Needle ($NeedleIds -join "|") `
            -Detail "wall-clock ${ElapsedSec}s > deadline ${DeadlineSec}s" -Output $out
        return
    }
    if ($Result.check -eq "mutated-build") {
        Record-MutantRow -MutantId $id -Result "BUILD_FAIL" -KilledByTest $KilledByTest `
            -AssertionId "BUILD_FAIL" -Needle ($NeedleIds -join "|") `
            -Detail $Result.reason -Output $out
        return
    }
    if ($Result.ok) {
        Record-MutantRow -MutantId $id -Result "SURVIVED" -KilledByTest $KilledByTest `
            -AssertionId "SURVIVED" -Needle ($NeedleIds -join "|") `
            -Detail "test PASSED (exit=0)" -Output $out
        return
    }
    if ([int]$Result.executedCount -lt 1) {
        Record-MutantRow -MutantId $id -Result "ABORTED" -KilledByTest $KilledByTest `
            -AssertionId "ABORTED" -Needle ($NeedleIds -join "|") `
            -Detail "executedCount=$($Result.executedCount)" -Output $out
        return
    }

    $matched = @()
    foreach ($nid in $NeedleIds) {
        $needle = "CLOSE_ABORT_NEEDLE_$nid"
        if ([regex]::Matches($out, [regex]::Escape($needle)).Count -ge 1) {
            $matched += $nid
        }
    }
    if ($matched.Count -ge 1) {
        $pick = $matched[0]
        Record-MutantRow -MutantId $id -Result "KILLED" -KilledByTest $KilledByTest `
            -AssertionId $pick -Needle ("CLOSE_ABORT_NEEDLE_$pick") `
            -Detail ("matched=" + ($matched -join ",")) -Output $out
        Write-Host "KILLED $id by $KilledByTest assertion=$pick"
        return
    }

    if ($out -match "CLOSE_ABORT_TIMEOUT_" -or $out -match "TimeoutException" -or $out -match "WPF test body did not complete") {
        Record-MutantRow -MutantId $id -Result "ABORTED" -KilledByTest $KilledByTest `
            -AssertionId "ABORTED" -Needle ($NeedleIds -join "|") `
            -Detail "timeout/exception without declared needle" -Output $out
        return
    }

    Record-MutantRow -MutantId $id -Result "UNMATCHED" -KilledByTest $KilledByTest `
        -AssertionId "UNMATCHED" -Needle ($NeedleIds -join "|") `
        -Detail "red without declared CLOSE_ABORT_NEEDLE_*" -Output $out
}

function Assert-Red {
    param(
        $Result,
        [string] $NeedleRegex,
        [string] $KilledByTest
    )
    # Self-test / loud path still throws.
    $id = [string]$Result.mutantId
    if ($Result.check -eq "mutated-build") {
        Fail-MutantCheck -MutantId $id -Check "mutated-build" `
            -Detail $Result.reason -Output $Result.output
    }
    if ($Result.ok) {
        Fail-MutantCheck -MutantId $id -Check "expected-red" `
            -Detail "test PASSED (exit=0) filter=$($Result.filter)" -Output $Result.output
    }
    if ([int]$Result.executedCount -lt 1) {
        Fail-MutantCheck -MutantId $id -Check "executed-count" `
            -Detail "executedCount=$($Result.executedCount) filter=$($Result.filter)" `
            -Output $Result.output
    }
    Assert-NeedleOnce -MutantId $id -Output $Result.output -NeedleRegex $NeedleRegex
    $assertionId = Get-AssertionIdFromNeedle -NeedleRegex $NeedleRegex
    Write-Host "KILLED $id by $KilledByTest assertion=$assertionId needle=$NeedleRegex exit=$($Result.exit)"
    $script:KillTable.Add([pscustomobject]@{
            Mutant       = $id
            Result       = "KILLED"
            Test         = $KilledByTest
            AssertionId  = $assertionId
            Needle       = $NeedleRegex
        }) | Out-Null
}

function Assert-Green {
    param($Result)
    $id = [string]$Result.label
    if ($Result.check -eq "mutated-build") {
        Fail-MutantCheck -MutantId $id -Check "mutated-build" `
            -Detail $Result.reason -Output $Result.output
    }
    if (-not $Result.ok) {
        Fail-MutantCheck -MutantId $id -Check "expected-green" `
            -Detail "test FAILED exit=$($Result.exit) filter=$($Result.filter)" `
            -Output $Result.output
    }
    if ([int]$Result.executedCount -lt 1) {
        Fail-MutantCheck -MutantId $id -Check "executed-count" `
            -Detail "executedCount=$($Result.executedCount) filter=$($Result.filter)" `
            -Output $Result.output
    }
    Write-Host "GREEN $id executed=$($Result.executedCount)"
}

function Apply-OrThrow {
    param([string] $Mutated, [string] $Name)
    if ($Mutated -eq $orig) {
        Fail-MutantCheck -MutantId $Name -Check "diff-not-empty" -Detail "mutant regex did not change MainWindow.xaml.cs"
    }
    [System.IO.File]::WriteAllText($mainPath, $Mutated)
    Assert-FileDiffNonEmpty -MutantId $Name
}

function Invoke-MutantKill {
    param(
        [string] $MutantId,
        [string] $MutatedSource,
        [string] $Filter,
        [string[]] $NeedleIds,
        [string] $KilledByTest,
        [double] $DeadlineSec = 150
    )
    Write-Host "=== MUTANT $MutantId needles=$($NeedleIds -join ',') deadlineSec=$DeadlineSec ==="
    try {
        if ($MutatedSource -eq $orig) {
            Record-MutantRow -MutantId $MutantId -Result "UNMATCHED" -KilledByTest $KilledByTest `
                -AssertionId "UNMATCHED" -Needle ($NeedleIds -join "|") `
                -Detail "mutant regex did not change MainWindow.xaml.cs" -Output ""
            return
        }
        $sha = [System.Security.Cryptography.SHA256]::Create()
        try {
            $hashBytes = $sha.ComputeHash([System.Text.Encoding]::UTF8.GetBytes($MutatedSource))
            $hashHex = ([System.BitConverter]::ToString($hashBytes) -replace "-", "").ToLowerInvariant()
        }
        finally {
            $sha.Dispose()
        }
        Write-Host "APPLY_OK id=$MutantId hash=$hashHex"
        [System.IO.File]::WriteAllText($mainPath, $MutatedSource)
        $sw = [System.Diagnostics.Stopwatch]::StartNew()
        try {
            $result = Invoke-CloseAbortTest -Label $MutantId -Filter $Filter -MutantId $MutantId
        }
        catch {
            Record-MutantRow -MutantId $MutantId -Result "ABORTED" -KilledByTest $KilledByTest `
                -AssertionId "ABORTED" -Needle ($NeedleIds -join "|") `
                -Detail $_.Exception.Message -Output ($_.Exception.ToString())
            return
        }
        $sw.Stop()
        Classify-MutantResult -Result $result -NeedleIds $NeedleIds -KilledByTest $KilledByTest `
            -ElapsedSec $sw.Elapsed.TotalSeconds -DeadlineSec $DeadlineSec
    }
    finally {
        Restore-Main
    }
}

function Write-KillTable {
    Write-Host ""
    Write-Host "===== MUTANT KILLED/SURVIVED TABLE ====="
    Write-Host ("{0,-36} {1,-10} {2,-52} {3}" -f "Mutant", "Result", "KillingTest", "AssertionId")
    Write-Host ("{0,-36} {1,-10} {2,-52} {3}" -f ("-" * 36), ("-" * 10), ("-" * 52), ("-" * 24))
    foreach ($row in $script:KillTable) {
        $aid = if ($row.PSObject.Properties.Name -contains "AssertionId") { $row.AssertionId } else { "" }
        Write-Host ("{0,-36} {1,-10} {2,-52} {3}" -f $row.Mutant, $row.Result, $row.Test, $aid)
    }
    Write-Host "===== END MUTANT TABLE ====="
}

function Assert-NeedlePreflight {
    param(
        [string[]] $Needles,
        [string[]] $SearchRoots
    )
    Write-Host "=== NEEDLE PREFLIGHT (all mutants) ==="
    $corpus = ""
    foreach ($root in $SearchRoots) {
        if (Test-Path -LiteralPath $root) {
            $corpus += [System.IO.File]::ReadAllText($root)
            $corpus += "`n"
        }
    }
    $bad = New-Object System.Collections.Generic.List[string]
    foreach ($needle in $Needles) {
        $matches = [regex]::Matches($corpus, [regex]::Escape($needle))
        if ($matches.Count -ne 1) {
            $bad.Add("needle='$needle' matchCount=$($matches.Count) (want exactly 1 in test sources)")
            Write-Host "NEEDLE_PREFLIGHT_FAIL $needle matchCount=$($matches.Count)"
        }
        else {
            Write-Host "NEEDLE_PREFLIGHT_OK $needle matchCount=$($matches.Count)"
        }
    }
    if ($bad.Count -gt 0) {
        Fail-MutantCheck -MutantId "preflight" -Check "needle-preflight" `
            -Detail ("bad needles: " + ($bad -join "; "))
    }
    Write-Host "NEEDLE PREFLIGHT PASS count=$($Needles.Count)"
}

function Invoke-SelfTest-MissingNeedle {
    Write-Host "=== SELFTEST MissingNeedle ==="
    # Baseline green first so the environment is real; then claim a RED with an impossible needle.
    $green = Invoke-CloseAbortTest -Label "selftest-green" -Filter $closedCoreNavFilter -MutantId "SelfTest-MissingNeedle"
    if (-not $green.ok) {
        # On Linux / no WebView this may fail to run tests; synthesize a failed-test payload.
        $fake = [ordered]@{
            ok            = $false
            label         = "SelfTest-MissingNeedle"
            mutantId      = "SelfTest-MissingNeedle"
            reason        = "failed"
            check         = "test-run"
            exit          = 1
            output        = "Failed!`nError Message:`n some other assertion failure without the expected needle"
            executedCount = 1
            filter        = $closedCoreNavFilter
        }
        Assert-Red -Result $fake -NeedleRegex "THIS_NEEDLE_DOES_NOT_EXIST_r14" -KilledByTest "selftest"
    }
    else {
        $fake = [ordered]@{
            ok            = $false
            label         = "SelfTest-MissingNeedle"
            mutantId      = "SelfTest-MissingNeedle"
            reason        = "failed"
            check         = "test-run"
            exit          = 1
            output        = $green.output + "`nFailed!`nError Message:`n unrelated failure"
            executedCount = [Math]::Max(1, [int]$green.executedCount)
            filter        = $closedCoreNavFilter
        }
        Assert-Red -Result $fake -NeedleRegex "THIS_NEEDLE_DOES_NOT_EXIST_r14" -KilledByTest "selftest"
    }
}

function Invoke-SelfTest-BrokenBuild {
    Write-Host "=== SELFTEST BrokenBuild ==="
    $broken = $orig + "`r`n#error r14-selftest-broken-build`r`n"
    Apply-OrThrow $broken "SelfTest-BrokenBuild"
    try {
        $result = Invoke-CloseAbortTest -Label "SelfTest-BrokenBuild" -Filter $closedCoreNavFilter -MutantId "SelfTest-BrokenBuild"
        Assert-Red -Result $result -NeedleRegex "unused" -KilledByTest "selftest"
    }
    finally {
        Restore-Main
    }
}

try {
    if ($SelfTest -eq "MissingNeedle") {
        Invoke-SelfTest-MissingNeedle
        throw "SELFTEST MissingNeedle should have failed the job"
    }
    if ($SelfTest -eq "BrokenBuild") {
        Invoke-SelfTest-BrokenBuild
        throw "SELFTEST BrokenBuild should have failed the job"
    }
    if ($SelfTest -eq "EndOfTableSurvivor") {
        Invoke-SelfTest-EndOfTable -Mode "Survivor"
        throw "SELFTEST EndOfTableSurvivor should have exited"
    }
    if ($SelfTest -eq "EndOfTableAllKilled") {
        Invoke-SelfTest-EndOfTable -Mode "AllKilled"
        throw "SELFTEST EndOfTableAllKilled should have exited"
    }
    if ($SelfTest -eq "EndOfTableAllowedEquivalent") {
        Invoke-SelfTest-EndOfTable -Mode "AllowedEquivalent"
        throw "SELFTEST EndOfTableAllowedEquivalent should have exited"
    }
    if ($SelfTest -eq "EndOfTableMissingRequiredId") {
        Invoke-SelfTest-EndOfTable -Mode "MissingRequiredId"
        throw "SELFTEST EndOfTableMissingRequiredId should have exited"
    }

    $firstNavFilter = "FullyQualifiedName~shell_first_panel_navigation_is_loading_placeholder_not_about_blank"
    $l5Filter = "FullyQualifiedName~shell_poller_running_branch_does_not_navigate_before_webview_ready"
    $alreadyShownFilter = "FullyQualifiedName~shell_offline_already_shown_skips_second_present"
    $restoreTrackedFilter = "FullyQualifiedName~shell_restore_running_panel_offline_uses_tracked_nav"
    $staleFailFilter = "FullyQualifiedName~shell_failed_or_stale_completion_does_not_count_as_offline_shown"
    $recreateCloseFilter = "FullyQualifiedName~shell_recreate_panel_webview_aborts_when_closed_during_awaits"
    $recreateOpenFilter = "FullyQualifiedName~shell_browser_process_exit_recreates_operator_panel"

    $plannedNeedles = @(
        "CLOSE_ABORT_NEEDLE_P1_WIRE",
        "CLOSE_ABORT_NEEDLE_P2_READY",
        "CLOSE_ABORT_NEEDLE_CANCEL_INC",
        "CLOSE_ABORT_NEEDLE_CLOSED_NAV_PENDING",
        "CLOSE_ABORT_NEEDLE_PRESENT_OFFLINE",
        "CLOSE_ABORT_NEEDLE_P7_CANCEL",
        "CLOSE_ABORT_NEEDLE_P7_SOURCE_FORCE",
        "CLOSE_ABORT_NEEDLE_P7_SOURCE_SETTLED",
        "CLOSE_ABORT_NEEDLE_NO_NAV",
        "CLOSE_ABORT_NEEDLE_CLOSED_NAV_HANDLED",
        "CLOSE_ABORT_NEEDLE_P7_BODY_ZERO",
        "CLOSE_ABORT_NEEDLE_HELD_NAV_HANDLED",
        "CLOSE_ABORT_NEEDLE_TRYPROBE_FAIL",
        "CLOSE_ABORT_NEEDLE_SHOW_OFFLINE",
        "CLOSE_ABORT_NEEDLE_NAV_ASYNC_ENTER",
        "CLOSE_ABORT_NEEDLE_FROM_PROBE_NAV",
        "CLOSE_ABORT_NEEDLE_L1_READY_TOO_EARLY",
        "CLOSE_ABORT_NEEDLE_L_FIRST_NOT_BLANK",
        "CLOSE_ABORT_NEEDLE_L_FIRST_LOADING",
        "CLOSE_ABORT_NEEDLE_L3_OFFLINE_NOT_FROM_LOADING",
        "CLOSE_ABORT_NEEDLE_L4_LOADING_NOT_OFFLINE",
        "CLOSE_ABORT_NEEDLE_L5_NO_PRE_READY_ACTIVITY",
        "CLOSE_ABORT_NEEDLE_OFFLINE_ALREADY_SHOWN_SKIP",
        "CLOSE_ABORT_NEEDLE_RESTORE_OFFLINE_TRACKED",
        "CLOSE_ABORT_NEEDLE_OFFLINE_NOT_SHOWN_ON_FAIL",
        "CLOSE_ABORT_NEEDLE_OFFLINE_STALE_NOT_SHOWN",
        "CLOSE_ABORT_NEEDLE_N2_STALE_SUCCESS_NOT_TRACKED",
        "CLOSE_ABORT_NEEDLE_F14_ENSURE_NOT_ENTERED",
        "CLOSE_ABORT_NEEDLE_F14_CREATE_NO_WIRE",
        "CLOSE_ABORT_NEEDLE_F14_CREATE_NOT_READY",
        "CLOSE_ABORT_NEEDLE_F14_CREATE_NO_NAV_ASYNC",
        "CLOSE_ABORT_NEEDLE_F14_ENSURE_NO_WIRE",
        "CLOSE_ABORT_NEEDLE_F14_ENSURE_NOT_READY",
        "CLOSE_ABORT_NEEDLE_F14_ENSURE_NO_NAV_ASYNC",
        "CLOSE_ABORT_NEEDLE_F14_M5A_RECREATE",
        "CLOSE_ABORT_NEEDLE_F14_M5B_RECREATE"
    )
    $testSources = @(
        (Join-Path $RepoRoot "tests/GameClub.Shell.Windows.IntegrationTests/Wpf/ShellPollerCloseRaceTests.cs"),
        (Join-Path $RepoRoot "tests/GameClub.Shell.Windows.IntegrationTests/Wpf/ShellRecreateCloseAbortTests.cs"),
        (Join-Path $RepoRoot "tests/GameClub.Shell.Windows.IntegrationTests/Wpf/ShellPlanAIntegrationTests.cs")
    )
    Assert-NeedlePreflight -Needles $plannedNeedles -SearchRoots $testSources
    if ($PreflightOnly) {
        Write-Host "PREFLIGHT_ONLY exit (skipping mutant execution)"
        exit 0
    }

    Write-Host "=== BASELINE GREEN (close-during-ensure) ==="
    Assert-Green (Invoke-CloseAbortTest -Label "baseline-close-race" -Filter $closeRaceFilter)

    Write-Host "=== BASELINE GREEN (close-after-placeholder) ==="
    Assert-Green (Invoke-CloseAbortTest -Label "baseline-placeholder-close" -Filter $placeholderCloseFilter)

    Write-Host "=== BASELINE GREEN (post-close API) ==="
    Assert-Green (Invoke-CloseAbortTest -Label "baseline-post-close-api" -Filter $postCloseApiFilter)

    Write-Host "=== BASELINE GREEN (post-close NavigatePanelAsync while first probe held) ==="
    Assert-Green (Invoke-CloseAbortTest -Label "baseline-nav-async-pending" -Filter $navAsyncPendingFilter)

    Write-Host "=== BASELINE GREEN (closed-core navigate cancel) ==="
    Assert-Green (Invoke-CloseAbortTest -Label "baseline-closed-core-nav" -Filter $closedCoreNavFilter)

    Write-Host "=== BASELINE GREEN (held operator NavigationCompleted after close) ==="
    Assert-Green (Invoke-CloseAbortTest -Label "baseline-held-nav-completed" -Filter $heldNavCompletedFilter)

    Write-Host "=== BASELINE GREEN (first loading nav) ==="
    Assert-Green (Invoke-CloseAbortTest -Label "baseline-first-loading-nav" -Filter $firstNavFilter)

    Write-Host "=== BASELINE GREEN (L5 no operator before ready) ==="
    Assert-Green (Invoke-CloseAbortTest -Label "baseline-l5" -Filter $l5Filter)

    Write-Host "=== BASELINE GREEN (alreadyShown skip) ==="
    Assert-Green (Invoke-CloseAbortTest -Label "baseline-already-shown" -Filter $alreadyShownFilter)

    Write-Host "=== BASELINE GREEN (restore tracked) ==="
    Assert-Green (Invoke-CloseAbortTest -Label "baseline-restore-tracked" -Filter $restoreTrackedFilter)

    Write-Host "=== BASELINE GREEN (stale/fail not shown) ==="
    Assert-Green (Invoke-CloseAbortTest -Label "baseline-stale-fail" -Filter $staleFailFilter)

    Write-Host "=== BASELINE GREEN (recreate close-during-awaits F14) ==="
    Assert-Green (Invoke-CloseAbortTest -Label "baseline-recreate-close" -Filter $recreateCloseFilter)

    Write-Host "=== BASELINE GREEN (recreate open-window PlanA) ==="
    Assert-Green (Invoke-CloseAbortTest -Label "baseline-recreate-open" -Filter $recreateOpenFilter)

    # P1: remove the _closed guard after await EnsureCoreWebView2Async (and its seam).
    $p1 = [regex]::Replace(
        $orig,
        '(?s)(await afterEnsureCore\(\);\s*\}\s*)if \(_closed\)\s*\{\s*return;\s*\}',
        '$1')
    Invoke-MutantKill -MutantId "P1" -MutatedSource $p1 -Filter $closeRaceFilter `
        -NeedleIds @("P1_WIRE") `
        -KilledByTest "shell_close_during_ensure_webview_does_not_reach_panel_or_post_close_cancel_counter"

    # P2: remove the guard after await ShowInitialLoadingPlaceholderAsync (and its seam).
    $p2 = [regex]::Replace(
        $orig,
        '(?s)(await afterPlaceholder\(\);\s*\}\s*)if \(_closed\)\s*\{\s*return;\s*\}',
        '$1')
    Invoke-MutantKill -MutantId "P2" -MutatedSource $p2 -Filter $placeholderCloseFilter `
        -NeedleIds @("P2_READY") `
        -KilledByTest "shell_close_after_loading_placeholder_does_not_arm_ready_or_reach_panel"

    # P3: remove the cancel guard in OnPanelNavigationStarting (including Cancel-true counter + cancel log).
    $p3 = [regex]::Replace(
        $orig,
        '(?s)private void OnPanelNavigationStarting\(object\? sender, CoreWebView2NavigationStartingEventArgs args\)\s*\{\s*var issuedWhileClosed = TakeIssuedWhileClosedForNavigationId\(args\.NavigationId\);\s*if \(_closed\)\s*\{\s*_postCloseCancelledNavigationCount\+\+;\s*args\.Cancel = true;.*?_postCloseNavigationStartingCancelTrueCount\+\+;\s*\}\s*.*?LogOfflineTrace\(\s*"nav-starting-closed-cancel".*?\);\s*return;\s*\}',
        "private void OnPanelNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs args)`n    {`n        var issuedWhileClosed = TakeIssuedWhileClosedForNavigationId(args.NavigationId);`n")
    Invoke-MutantKill -MutantId "P3" -MutatedSource $p3 -Filter $closedCoreNavFilter `
        -NeedleIds @("CANCEL_INC", "P7_CANCEL", "P7_SOURCE_FORCE", "P7_SOURCE_SETTLED", "CLOSED_NAV_PENDING", "P7_BODY_ZERO", "CLOSED_NAV_HANDLED") `
        -KilledByTest "shell_closed_core_navigate_is_cancelled_without_pending_or_loopback"

    # P4: keep Cancel=true but drop the return → pending after closed navigate.
    $p4 = [regex]::Replace(
        $orig,
        '(?s)(if \(_closed\)\s*\{\s*_postCloseCancelledNavigationCount\+\+;\s*args\.Cancel = true;.*?_postCloseNavigationStartingCancelTrueCount\+\+;\s*\}\s*.*?LogOfflineTrace\(\s*"nav-starting-closed-cancel".*?\);\s*)return;',
        '$1')
    Invoke-MutantKill -MutantId "P4" -MutatedSource $p4 -Filter $closedCoreNavFilter `
        -NeedleIds @("CLOSED_NAV_PENDING", "P7_BODY_ZERO", "CLOSED_NAV_HANDLED") `
        -KilledByTest "shell_closed_core_navigate_is_cancelled_without_pending_or_loopback"

    # P5: remove the _closed guard in PresentOfflinePageAsync.
    $p5 = [regex]::Replace(
        $orig,
        '(?s)(private Task PresentOfflinePageAsync\(string state\)\s*\{\s*)if \(_closed\)\s*\{\s*LogOfflineTrace\("present-offline-skip", \$"closed=true offlineState=\{state\}"\);\s*return Task\.CompletedTask;\s*\}',
        '$1')
    Invoke-MutantKill -MutantId "P5" -MutatedSource $p5 -Filter $postCloseApiFilter `
        -NeedleIds @("PRESENT_OFFLINE") `
        -KilledByTest "shell_post_close_api_calls_do_not_navigate_present_offline_or_arm_loopback"

    # P6: invert the guard to !_closed.
    $p6 = [regex]::Replace(
        $orig,
        '(?s)(private void OnPanelNavigationStarting\(object\? sender, CoreWebView2NavigationStartingEventArgs args\)\s*\{\s*var issuedWhileClosed = TakeIssuedWhileClosedForNavigationId\(args\.NavigationId\);\s*)if \(_closed\)',
        '$1if (!_closed)')
    Invoke-MutantKill -MutantId "P6" -MutatedSource $p6 -Filter $closedCoreNavFilter `
        -NeedleIds @("CANCEL_INC", "P7_CANCEL", "P7_SOURCE_FORCE", "P7_SOURCE_SETTLED", "CLOSED_NAV_PENDING", "P7_BODY_ZERO") `
        -KilledByTest "shell_closed_core_navigate_is_cancelled_without_pending_or_loopback"

    # P7: set Cancel=false.
    $p7 = [regex]::Replace(
        $orig,
        '(?s)(if \(_closed\)\s*\{\s*_postCloseCancelledNavigationCount\+\+;\s*)args\.Cancel = true;',
        '$1args.Cancel = false;')
    Invoke-MutantKill -MutantId "P7" -MutatedSource $p7 -Filter $closedCoreNavFilter `
        -NeedleIds @("P7_CANCEL", "P7_SOURCE_FORCE", "P7_SOURCE_SETTLED") `
        -KilledByTest "shell_closed_core_navigate_is_cancelled_without_pending_or_loopback"

    # P8: delete _closed = true in OnClosed.
    $p8 = [regex]::Replace(
        $orig,
        '(?s)(protected override void OnClosed\(EventArgs e\)\s*\{\s*)_closed = true;\s*',
        '$1')
    Invoke-MutantKill -MutantId "P8" -MutatedSource $p8 -Filter $closeRaceFilter `
        -NeedleIds @("NO_NAV", "P1_WIRE") `
        -KilledByTest "shell_close_during_ensure_webview_does_not_reach_panel_or_post_close_cancel_counter"

    # P9: set _webViewReady before the return (inside closed branch after placeholder).
    $p9 = [regex]::Replace(
        $orig,
        '(?s)(await afterPlaceholder\(\);\s*\}\s*if \(_closed\)\s*\{\s*)return;',
        '$1_webViewReady = true; return;')
    Invoke-MutantKill -MutantId "P9" -MutatedSource $p9 -Filter $placeholderCloseFilter `
        -NeedleIds @("P2_READY") `
        -KilledByTest "shell_close_after_loading_placeholder_does_not_arm_ready_or_reach_panel"

    # Root-cause guard: OnNavigationCompleted must abort on _closed.
    $mNavCompleted = [regex]::Replace(
        $orig,
        '(?s)(NavigationCompletedObservedForTests\?\.Invoke\([\s\S]*?\);)[\s\S]*?if \(_closed\)\s*\{\s*LogOfflineTrace\([\s\S]*?"nav-completed-closed"[\s\S]*?return;\s*\}',
        "`$1`n")
    Invoke-MutantKill -MutantId "OnNavCompleted-_closed" -MutatedSource $mNavCompleted -Filter $heldNavCompletedFilter `
        -NeedleIds @("HELD_NAV_HANDLED") `
        -KilledByTest "shell_held_operator_navigation_completed_after_close_is_noop" `
        -DeadlineSec 180

    # L1: _webViewReady set before the placeholder await.
    $l1 = [regex]::Replace(
        $orig,
        '(?s)(NativeHost\.Visibility = Visibility\.Collapsed;\s*)(// Commit a non-blank loading[\s\S]*?await ShowInitialLoadingPlaceholderAsync\(\);\s*if \(ShellSeams\.AfterShowInitialLoadingPlaceholderAsync is \{ \} afterPlaceholder\)\s*\{\s*await afterPlaceholder\(\);\s*\}\s*if \(_closed\)\s*\{\s*return;\s*\}\s*)_webViewReady = true;',
        "`${1}_webViewReady = true;`n`${2}")
    Invoke-MutantKill -MutantId "L1" -MutatedSource $l1 -Filter $firstNavFilter `
        -NeedleIds @("L1_READY_TOO_EARLY", "L_FIRST_LOADING", "L_FIRST_NOT_BLANK") `
        -KilledByTest "shell_first_panel_navigation_is_loading_placeholder_not_about_blank"

    # L2: remove placeholder await (skip ShowInitialLoadingPlaceholderAsync body call).
    $l2 = [regex]::Replace(
        $orig,
        '(?s)await ShowInitialLoadingPlaceholderAsync\(\);\s*if \(ShellSeams\.AfterShowInitialLoadingPlaceholderAsync is \{ \} afterPlaceholder\)\s*\{\s*await afterPlaceholder\(\);\s*\}',
        '// L2 mutant: placeholder await removed')
    Invoke-MutantKill -MutantId "L2" -MutatedSource $l2 -Filter $firstNavFilter `
        -NeedleIds @("L_FIRST_LOADING", "L_FIRST_NOT_BLANK") `
        -KilledByTest "shell_first_panel_navigation_is_loading_placeholder_not_about_blank"

    # L3: remove loading-data early return so offline-shown path runs for the loading URI.
    $l3 = [regex]::Replace(
        $orig,
        '(?s)(if \(ShellPanelLoadingHtml\.IsLoadingDataUri\(startUri\)\)\s*\{[\s\S]*?)return;\s*(\}\s*\r?\n\s*_offlinePresentInFlightState)',
        '${1}${2}')
    Invoke-MutantKill -MutantId "L3" -MutatedSource $l3 -Filter $firstNavFilter `
        -NeedleIds @("L3_OFFLINE_NOT_FROM_LOADING") `
        -KilledByTest "shell_first_panel_navigation_is_loading_placeholder_not_about_blank"

    # L4: remove loading exclusion in IsOfflineDataPageActive (tracked URI).
    $l4 = [regex]::Replace(
        $orig,
        '(?s)(private bool IsOfflineDataPageActive\(\)\s*\{[\s\S]*?var uri = _trackedCompletedNavigation\.CompletedSuccessUri \?\? "";\s*)if \(ShellPanelLoadingHtml\.IsLoadingDataUri\(uri\)\)\s*\{\s*return false;\s*\}',
        '$1')
    Invoke-MutantKill -MutantId "L4" -MutatedSource $l4 -Filter $firstNavFilter `
        -NeedleIds @("L4_LOADING_NOT_OFFLINE") `
        -KilledByTest "shell_first_panel_navigation_is_loading_placeholder_not_about_blank"

    # L5: remove && _webViewReady in poller Running branch.
    $l5 = [regex]::Replace(
        $orig,
        'if \(snap\.VisualState == ShellServerVisualState\.Running && _webViewReady\)',
        'if (snap.VisualState == ShellServerVisualState.Running)')
    Invoke-MutantKill -MutantId "L5" -MutatedSource $l5 -Filter $l5Filter `
        -NeedleIds @("L5_NO_PRE_READY_ACTIVITY") `
        -KilledByTest "shell_poller_running_branch_does_not_navigate_before_webview_ready"

    # Method guards — each single removal must RED the post-close API behavioural test.
    $mTry = [regex]::Replace(
        $orig,
        '(?s)(NavigatePanelFromProbe\(generationAtProbeStart\);\s*return;\s*\}\s*// Close can land during ProbePanelHttp; do not enter failing/offline after close\.\s*if \(_closed\)\s*\{\s*return;\s*\})',
        "NavigatePanelFromProbe(generationAtProbeStart);`n                return;`n            }`n")
    Invoke-MutantKill -MutantId "TryProbe-_closed" -MutatedSource $mTry -Filter $postCloseApiFilter `
        -NeedleIds @("TRYPROBE_FAIL") `
        -KilledByTest "shell_post_close_api_calls_do_not_navigate_present_offline_or_arm_loopback"

    $mShow = [regex]::Replace(
        $orig,
        '(?s)(private async Task ShowOfflineAsync\(ServerStateSnapshot snap\)\s*\{\s*)if \(_closed\)\s*\{\s*return;\s*\}',
        '$1')
    Invoke-MutantKill -MutantId "ShowOffline-_closed" -MutatedSource $mShow -Filter $postCloseApiFilter `
        -NeedleIds @("SHOW_OFFLINE") `
        -KilledByTest "shell_post_close_api_calls_do_not_navigate_present_offline_or_arm_loopback"

    $mNav = [regex]::Replace(
        $orig,
        '(?s)(public Task NavigatePanelAsync\(\)\s*\{\s*)if \(_closed\)\s*\{\s*return Task\.CompletedTask;\s*\}',
        '$1')
    Invoke-MutantKill -MutantId "NavigatePanelAsync-_closed" -MutatedSource $mNav -Filter $navAsyncPendingFilter `
        -NeedleIds @("NAV_ASYNC_ENTER") `
        -KilledByTest "shell_post_close_navigate_panel_async_while_first_probe_held_does_not_enter"

    $mFrom = [regex]::Replace(
        $orig,
        '(?s)(private void NavigatePanelFromProbe\(int probeGeneration\)\s*\{.*?IsProbeNavigateStillValid\(probeGeneration\).*?\}\s*)if \(_closed \|\| !_webViewReady\)\s*\{\s*return;\s*\}',
        "`$1if (!_webViewReady)`n        {`n            return;`n        }")
    Invoke-MutantKill -MutantId "NavigatePanelFromProbe-_closed" -MutatedSource $mFrom -Filter $postCloseApiFilter `
        -NeedleIds @("FROM_PROBE_NAV") `
        -KilledByTest "shell_post_close_api_calls_do_not_navigate_present_offline_or_arm_loopback"

    # Double-mutant: FromProbe `_closed` + Running VisualState early-return in NavigatePanelFromProbe.
    # One-line proof: NavigatePanelFromProbe-_closed alone is masked by
    # `if (_poller?.Current.VisualState != Running) return;` (deeper guard) so TryStartLoopback never
    # logs panel-navigate; removing both forces FROM_PROBE_NAV. Pair must be KILLED.
    $mFromPair = [regex]::Replace(
        $orig,
        '(?s)(private void NavigatePanelFromProbe\(int probeGeneration\)\s*\{.*?IsProbeNavigateStillValid\(probeGeneration\).*?\}\s*)if \(_closed \|\| !_webViewReady\)\s*\{\s*return;\s*\}',
        "`$1if (!_webViewReady)`n        {`n            return;`n        }")
    $mFromPair = [regex]::Replace(
        $mFromPair,
        '(?s)if \(_poller\?\.Current\.VisualState != ShellServerVisualState\.Running\)\s*\{\s*return;\s*\}',
        '/* r21 double-mutant: Running VisualState deeper guard removed */')
    Invoke-MutantKill -MutantId "NavigatePanelFromProbe+RunningGate-_closed" -MutatedSource $mFromPair `
        -Filter $postCloseApiFilter `
        -NeedleIds @("FROM_PROBE_NAV") `
        -KilledByTest "shell_post_close_api_calls_do_not_navigate_present_offline_or_arm_loopback"

    # N1: tracked state set regardless of IsSuccess.
    $n1 = [regex]::Replace(
        $orig,
        'if \(e\.IsSuccess && e\.NavigationId == _trackedCompletedNavigation\.ActiveNavigationId\)',
        'if (e.NavigationId == _trackedCompletedNavigation.ActiveNavigationId)')
    Invoke-MutantKill -MutantId "N1" -MutatedSource $n1 -Filter $staleFailFilter `
        -NeedleIds @("OFFLINE_NOT_SHOWN_ON_FAIL") `
        -KilledByTest "shell_failed_or_stale_completion_does_not_count_as_offline_shown"

    # N2: stale-id completion accepted (success without Active match).
    $n2Filter = "FullyQualifiedName~shell_success_completion_after_new_navigate_issue_is_not_tracked"
    $n2 = [regex]::Replace(
        $orig,
        'if \(e\.IsSuccess && e\.NavigationId == _trackedCompletedNavigation\.ActiveNavigationId\)',
        'if (e.IsSuccess)')
    Invoke-MutantKill -MutantId "N2" -MutatedSource $n2 -Filter $n2Filter `
        -NeedleIds @("N2_STALE_SUCCESS_NOT_TRACKED") `
        -KilledByTest "shell_success_completion_after_new_navigate_issue_is_not_tracked"

    # N3: alreadyShown guard removed (IsOfflineDataPageActive clause).
    $n3 = [regex]::Replace(
        $orig,
        '(?s)if \(_offlineShown\s*&&\s*string\.Equals\(_currentOfflineState, state, StringComparison\.Ordinal\)\s*&&\s*IsOfflineDataPageActive\(\)\)\s*\{\s*LogOfflineTrace\("present-offline-skip", \$"offlineState=\{state\} alreadyShown=true"\);\s*return Task\.CompletedTask;\s*\}',
        '/* N3: alreadyShown guard removed */')
    Invoke-MutantKill -MutantId "N3" -MutatedSource $n3 -Filter $alreadyShownFilter `
        -NeedleIds @("OFFLINE_ALREADY_SHOWN_SKIP") `
        -KilledByTest "shell_offline_already_shown_skips_second_present"

    # N4: IsOfflineDataPageActive reverted to WPF Source.
    $n4 = [regex]::Replace(
        $orig,
        '(?s)private bool IsOfflineDataPageActive\(\)\s*\{[\s\S]*?var uri = _trackedCompletedNavigation\.CompletedSuccessUri \?\? "";\s*if \(ShellPanelLoadingHtml\.IsLoadingDataUri\(uri\)\)\s*\{\s*return false;\s*\}\s*return uri\.StartsWith\("data:text/html", StringComparison\.OrdinalIgnoreCase\);\s*\}',
        "private bool IsOfflineDataPageActive()`n    {`n        var uri = CurrentPanelUriForTrace();`n        if (ShellPanelLoadingHtml.IsLoadingDataUri(uri))`n        {`n            return false;`n        }`n`n        return uri.StartsWith(`"data:text/html`", StringComparison.OrdinalIgnoreCase);`n    }")
    # N4 breaks alreadyShown (Source stays about:blank) — kill on T2, not L4 vacuous false.
    Invoke-MutantKill -MutantId "N4" -MutatedSource $n4 -Filter $alreadyShownFilter `
        -NeedleIds @("OFFLINE_ALREADY_SHOWN_SKIP") `
        -KilledByTest "shell_offline_already_shown_skips_second_present"

    # N5: RestoreRunningPanelOfflineView :1213 reverted to WPF Source.
    $n5 = [regex]::Replace(
        $orig,
        '(?s)// Use tracked completed-success URI — WPF Source stays about:blank for data: navigations\.\s*var uri = _trackedCompletedNavigation\.CompletedSuccessUri \?\? "";',
        'var uri = CurrentPanelUriForTrace();')
    Invoke-MutantKill -MutantId "N5" -MutatedSource $n5 -Filter $restoreTrackedFilter `
        -NeedleIds @("RESTORE_OFFLINE_TRACKED") `
        -KilledByTest "shell_restore_running_panel_offline_uses_tracked_nav"

    # N6: state not invalidated on new navigation (keep completed-success across Starting/Navigate).
    $n6 = [regex]::Replace(
        $orig,
        '(?s)_navigateIssuedWhileClosed\.Enqueue\(_closed\);\s*// New Navigate invalidates prior completed-success \(data: never raises SourceChanged\)\.\s*_trackedCompletedNavigation\.InvalidateOnNavigateIssued\(\);',
        '_navigateIssuedWhileClosed.Enqueue(_closed);')
    $n6 = [regex]::Replace(
        $n6,
        '_trackedCompletedNavigation\.BeginNavigation\(args\.NavigationId\);',
        '_trackedCompletedNavigation.AdvanceActiveNavigationKeepingCompleted(args.NavigationId);')
    Invoke-MutantKill -MutantId "N6" -MutatedSource $n6 -Filter $staleFailFilter `
        -NeedleIds @("OFFLINE_STALE_NOT_SHOWN") `
        -KilledByTest "shell_failed_or_stale_completion_does_not_count_as_offline_shown"

    # F14 mutants: patterns anchored on recreate seam locals afterCreate / afterEnsure (ADJ-1).
    $f14m1 = [regex]::Replace(
        $orig,
        '(?s)(await afterCreate\(\);\s*\}\s*)if \(_closed\)\s*\{\s*return;\s*\}',
        '$1')
    Invoke-MutantKill -MutantId "F14-M1" -MutatedSource $f14m1 -Filter $recreateCloseFilter `
        -NeedleIds @("F14_ENSURE_NOT_ENTERED") `
        -KilledByTest "shell_recreate_panel_webview_aborts_when_closed_during_awaits"

    $f14m2 = [regex]::Replace(
        $orig,
        '(?s)(await afterEnsure\(\);\s*\}\s*)if \(_closed\)\s*\{\s*return;\s*\}',
        '$1')
    Invoke-MutantKill -MutantId "F14-M2" -MutatedSource $f14m2 -Filter $recreateCloseFilter `
        -NeedleIds @("F14_ENSURE_NO_WIRE", "F14_ENSURE_NOT_READY", "F14_ENSURE_NO_NAV_ASYNC") `
        -KilledByTest "shell_recreate_panel_webview_aborts_when_closed_during_awaits"

    $f14m3 = [regex]::Replace(
        $orig,
        '(?s)(await afterCreate\(\);\s*\}\s*)if \(_closed\)\s*\{\s*return;\s*\}',
        '$1')
    $f14m3 = [regex]::Replace(
        $f14m3,
        '(?s)(await afterEnsure\(\);\s*\}\s*)if \(_closed\)\s*\{\s*return;\s*\}',
        '$1')
    Invoke-MutantKill -MutantId "F14-M3" -MutatedSource $f14m3 -Filter $recreateCloseFilter `
        -NeedleIds @("F14_ENSURE_NOT_ENTERED", "F14_CREATE_NO_WIRE", "F14_CREATE_NOT_READY", "F14_CREATE_NO_NAV_ASYNC") `
        -KilledByTest "shell_recreate_panel_webview_aborts_when_closed_during_awaits"

    $f14m5a = [regex]::Replace(
        $orig,
        '(?s)(await afterCreate\(\);\s*\}\s*)if \(_closed\)',
        '$1if (!_closed)')
    Invoke-MutantKill -MutantId "F14-M5a" -MutatedSource $f14m5a -Filter $recreateOpenFilter `
        -NeedleIds @("F14_M5A_RECREATE") `
        -KilledByTest "shell_browser_process_exit_recreates_operator_panel"

    $f14m5b = [regex]::Replace(
        $orig,
        '(?s)(await afterEnsure\(\);\s*\}\s*)if \(_closed\)',
        '$1if (!_closed)')
    Invoke-MutantKill -MutantId "F14-M5b" -MutatedSource $f14m5b -Filter $recreateOpenFilter `
        -NeedleIds @("F14_M5B_RECREATE") `
        -KilledByTest "shell_browser_process_exit_recreates_operator_panel"

    Write-Host "=== FINAL GREEN ==="
    Assert-Green (Invoke-CloseAbortTest -Label "final-close-race" -Filter $closeRaceFilter)
    Assert-Green (Invoke-CloseAbortTest -Label "final-placeholder-close" -Filter $placeholderCloseFilter)
    Assert-Green (Invoke-CloseAbortTest -Label "final-post-close-api" -Filter $postCloseApiFilter)
    Assert-Green (Invoke-CloseAbortTest -Label "final-nav-async-pending" -Filter $navAsyncPendingFilter)
    Assert-Green (Invoke-CloseAbortTest -Label "final-closed-core-nav" -Filter $closedCoreNavFilter)
    Assert-Green (Invoke-CloseAbortTest -Label "final-held-nav-completed" -Filter $heldNavCompletedFilter)
    Assert-Green (Invoke-CloseAbortTest -Label "final-first-loading-nav" -Filter $firstNavFilter)
    Assert-Green (Invoke-CloseAbortTest -Label "final-l5" -Filter $l5Filter)
    Assert-Green (Invoke-CloseAbortTest -Label "final-already-shown" -Filter $alreadyShownFilter)
    Assert-Green (Invoke-CloseAbortTest -Label "final-restore-tracked" -Filter $restoreTrackedFilter)
    Assert-Green (Invoke-CloseAbortTest -Label "final-stale-fail" -Filter $staleFailFilter)
    Assert-Green (Invoke-CloseAbortTest -Label "final-recreate-close" -Filter $recreateCloseFilter)
    Assert-Green (Invoke-CloseAbortTest -Label "final-recreate-open" -Filter $recreateOpenFilter)

    Write-KillTable

    # ADJ-5: live path calls the extracted decision (same RequiredKilledIds / AllowedEquivalentSurvivors).
    Invoke-CloseAbortEndOfTableDecision
}
catch {
    Write-Host "::error::$($_.Exception.Message)"
    try { Write-KillTable } catch { }
    exit 1
}
finally {
    Restore-Main
}
