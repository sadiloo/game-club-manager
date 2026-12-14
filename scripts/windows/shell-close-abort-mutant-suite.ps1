# Behavioural mutant kills for MainWindow post-close navigation guards (SHELL-BLANK r14).
# Requires Windows + WebView2 (same as ShellPollerCloseRaceTests), except -SelfTest modes.
param(
    [string] $RepoRoot = "",
    # Loud-failure self-tests (not used on the real push CI job):
    #   MissingNeedle — expect red with check=needle-once and printed output
    #   BrokenBuild   — expect red with check=mutated-build and printed output
    [ValidateSet("", "MissingNeedle", "BrokenBuild")]
    [string] $SelfTest = ""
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
$closedCoreNavFilter = "FullyQualifiedName~shell_closed_core_navigate_is_cancelled_without_pending_or_loopback"
$heldNavCompletedFilter = "FullyQualifiedName~shell_held_operator_navigation_completed_after_close_is_noop"
$orig = [System.IO.File]::ReadAllText($mainPath)
$script:KillTable = New-Object System.Collections.Generic.List[object]

function Restore-Main {
    [System.IO.File]::WriteAllText($mainPath, $orig)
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

function Assert-Red {
    param(
        $Result,
        [string] $NeedleRegex,
        [string] $KilledByTest
    )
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
        [string] $NeedleRegex,
        [string] $KilledByTest
    )
    Write-Host "=== MUTANT $MutantId ==="
    Apply-OrThrow $MutatedSource $MutantId
    try {
        $result = Invoke-CloseAbortTest -Label $MutantId -Filter $Filter -MutantId $MutantId
        Assert-Red -Result $result -NeedleRegex $NeedleRegex -KilledByTest $KilledByTest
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

    $plannedNeedles = @(
        "CLOSE_ABORT_NEEDLE_P1_WIRE",
        "CLOSE_ABORT_NEEDLE_P2_READY",
        "CLOSE_ABORT_NEEDLE_CANCEL_INC",
        "CLOSE_ABORT_NEEDLE_CLOSED_NAV_PENDING",
        "CLOSE_ABORT_NEEDLE_PRESENT_OFFLINE",
        "CLOSE_ABORT_NEEDLE_P7_CANCEL",
        "CLOSE_ABORT_NEEDLE_NO_NAV",
        "CLOSE_ABORT_NEEDLE_CLOSED_NAV_HANDLED",
        "CLOSE_ABORT_NEEDLE_HELD_NAV_HANDLED",
        "CLOSE_ABORT_NEEDLE_TRYPROBE_FAIL",
        "CLOSE_ABORT_NEEDLE_SHOW_OFFLINE",
        "CLOSE_ABORT_NEEDLE_NAV_ASYNC_ENTER",
        "CLOSE_ABORT_NEEDLE_FROM_PROBE_NAV"
    )
    $testSources = @(
        (Join-Path $RepoRoot "tests/GameClub.Shell.Windows.IntegrationTests/Wpf/ShellPollerCloseRaceTests.cs")
    )
    Assert-NeedlePreflight -Needles $plannedNeedles -SearchRoots $testSources

    Write-Host "=== BASELINE GREEN (close-during-ensure) ==="
    Assert-Green (Invoke-CloseAbortTest -Label "baseline-close-race" -Filter $closeRaceFilter)

    Write-Host "=== BASELINE GREEN (close-after-placeholder) ==="
    Assert-Green (Invoke-CloseAbortTest -Label "baseline-placeholder-close" -Filter $placeholderCloseFilter)

    Write-Host "=== BASELINE GREEN (post-close API) ==="
    Assert-Green (Invoke-CloseAbortTest -Label "baseline-post-close-api" -Filter $postCloseApiFilter)

    Write-Host "=== BASELINE GREEN (closed-core navigate cancel) ==="
    Assert-Green (Invoke-CloseAbortTest -Label "baseline-closed-core-nav" -Filter $closedCoreNavFilter)

    Write-Host "=== BASELINE GREEN (held operator NavigationCompleted after close) ==="
    Assert-Green (Invoke-CloseAbortTest -Label "baseline-held-nav-completed" -Filter $heldNavCompletedFilter)

    # P1: remove the _closed guard after await EnsureCoreWebView2Async (and its seam).
    $p1 = [regex]::Replace(
        $orig,
        '(?s)(await afterEnsureCore\(\);\s*\}\s*)if \(_closed\)\s*\{\s*return;\s*\}',
        '$1')
    Invoke-MutantKill -MutantId "P1" -MutatedSource $p1 -Filter $closeRaceFilter `
        -NeedleRegex "CLOSE_ABORT_NEEDLE_P1_WIRE" `
        -KilledByTest "shell_close_during_ensure_webview_does_not_reach_panel_or_post_close_cancel_counter"

    # P2: remove the guard after await ShowInitialLoadingPlaceholderAsync (and its seam).
    $p2 = [regex]::Replace(
        $orig,
        '(?s)(await afterPlaceholder\(\);\s*\}\s*)if \(_closed\)\s*\{\s*return;\s*\}',
        '$1')
    Invoke-MutantKill -MutantId "P2" -MutatedSource $p2 -Filter $placeholderCloseFilter `
        -NeedleRegex "CLOSE_ABORT_NEEDLE_P2_READY" `
        -KilledByTest "shell_close_after_loading_placeholder_does_not_arm_ready_or_reach_panel"

    # P3: remove the cancel guard in OnPanelNavigationStarting (including Cancel-true counter).
    $p3 = [regex]::Replace(
        $orig,
        '(?s)private void OnPanelNavigationStarting\(object\? sender, CoreWebView2NavigationStartingEventArgs args\)\s*\{\s*if \(_closed\)\s*\{\s*_postCloseCancelledNavigationCount\+\+;\s*args\.Cancel = true;.*?_postCloseNavigationStartingCancelTrueCount\+\+;\s*\}\s*PostCloseNavigationStartingObservedForTests\?\.Invoke\(\);\s*return;\s*\}',
        "private void OnPanelNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs args)`n    {`n")
    Invoke-MutantKill -MutantId "P3" -MutatedSource $p3 -Filter $closedCoreNavFilter `
        -NeedleRegex "CLOSE_ABORT_NEEDLE_CANCEL_INC" `
        -KilledByTest "shell_closed_core_navigate_is_cancelled_without_pending_or_loopback"

    # P4: keep Cancel=true but drop the return → pending after closed navigate.
    $p4 = [regex]::Replace(
        $orig,
        '(?s)(if \(_closed\)\s*\{\s*_postCloseCancelledNavigationCount\+\+;\s*args\.Cancel = true;.*?_postCloseNavigationStartingCancelTrueCount\+\+;\s*\}\s*PostCloseNavigationStartingObservedForTests\?\.Invoke\(\);\s*)return;',
        '$1')
    Invoke-MutantKill -MutantId "P4" -MutatedSource $p4 -Filter $closedCoreNavFilter `
        -NeedleRegex "CLOSE_ABORT_NEEDLE_CLOSED_NAV_PENDING" `
        -KilledByTest "shell_closed_core_navigate_is_cancelled_without_pending_or_loopback"

    # P5: remove the _closed guard in PresentOfflinePageAsync.
    $p5 = [regex]::Replace(
        $orig,
        '(?s)(private Task PresentOfflinePageAsync\(string state\)\s*\{\s*)if \(_closed\)\s*\{\s*LogOfflineTrace\("present-offline-skip", \$"closed=true offlineState=\{state\}"\);\s*return Task\.CompletedTask;\s*\}',
        '$1')
    Invoke-MutantKill -MutantId "P5" -MutatedSource $p5 -Filter $postCloseApiFilter `
        -NeedleRegex "CLOSE_ABORT_NEEDLE_PRESENT_OFFLINE" `
        -KilledByTest "shell_post_close_api_calls_do_not_navigate_present_offline_or_arm_loopback"

    # P6: invert the guard to !_closed.
    $p6 = [regex]::Replace(
        $orig,
        '(?s)(private void OnPanelNavigationStarting\(object\? sender, CoreWebView2NavigationStartingEventArgs args\)\s*\{\s*)if \(_closed\)',
        '$1if (!_closed)')
    Invoke-MutantKill -MutantId "P6" -MutatedSource $p6 -Filter $closedCoreNavFilter `
        -NeedleRegex "CLOSE_ABORT_NEEDLE_CANCEL_INC" `
        -KilledByTest "shell_closed_core_navigate_is_cancelled_without_pending_or_loopback"

    # P7: set Cancel=false.
    $p7 = [regex]::Replace(
        $orig,
        '(?s)(if \(_closed\)\s*\{\s*_postCloseCancelledNavigationCount\+\+;\s*)args\.Cancel = true;',
        '$1args.Cancel = false;')
    Invoke-MutantKill -MutantId "P7" -MutatedSource $p7 -Filter $closedCoreNavFilter `
        -NeedleRegex "CLOSE_ABORT_NEEDLE_P7_CANCEL" `
        -KilledByTest "shell_closed_core_navigate_is_cancelled_without_pending_or_loopback"

    # P8: delete _closed = true in OnClosed.
    $p8 = [regex]::Replace(
        $orig,
        '(?s)(protected override void OnClosed\(EventArgs e\)\s*\{\s*)_closed = true;\s*',
        '$1')
    Invoke-MutantKill -MutantId "P8" -MutatedSource $p8 -Filter $closeRaceFilter `
        -NeedleRegex "CLOSE_ABORT_NEEDLE_NO_NAV" `
        -KilledByTest "shell_close_during_ensure_webview_does_not_reach_panel_or_post_close_cancel_counter"

    # P9: set _webViewReady before the return (inside closed branch after placeholder).
    $p9 = [regex]::Replace(
        $orig,
        '(?s)(await afterPlaceholder\(\);\s*\}\s*if \(_closed\)\s*\{\s*)return;',
        '$1_webViewReady = true; return;')
    Invoke-MutantKill -MutantId "P9" -MutatedSource $p9 -Filter $placeholderCloseFilter `
        -NeedleRegex "CLOSE_ABORT_NEEDLE_P2_READY" `
        -KilledByTest "shell_close_after_loading_placeholder_does_not_arm_ready_or_reach_panel"

    # Root-cause guard: OnNavigationCompleted must abort on _closed (r15/r17 held-response killer).
    $mNavCompleted = [regex]::Replace(
        $orig,
        '(?s)(NavigationCompletedObservedForTests\?\.Invoke\([\s\S]*?\);)[\s\S]*?if \(_closed\)\s*\{\s*LogOfflineTrace\([\s\S]*?"nav-completed-closed"[\s\S]*?return;\s*\}',
        "`$1`n")
    Invoke-MutantKill -MutantId "OnNavCompleted-_closed" -MutatedSource $mNavCompleted -Filter $heldNavCompletedFilter `
        -NeedleRegex "CLOSE_ABORT_NEEDLE_HELD_NAV_HANDLED" `
        -KilledByTest "shell_held_operator_navigation_completed_after_close_is_noop"

    # Method guards — each single removal must RED the post-close API behavioural test.
    $mTry = [regex]::Replace(
        $orig,
        '(?s)(NavigatePanelFromProbe\(generationAtProbeStart\);\s*return;\s*\}\s*// Close can land during ProbePanelHttp; do not enter failing/offline after close\.\s*if \(_closed\)\s*\{\s*return;\s*\})',
        "NavigatePanelFromProbe(generationAtProbeStart);`n                return;`n            }`n")
    Invoke-MutantKill -MutantId "TryProbe-_closed" -MutatedSource $mTry -Filter $postCloseApiFilter `
        -NeedleRegex "CLOSE_ABORT_NEEDLE_TRYPROBE_FAIL" `
        -KilledByTest "shell_post_close_api_calls_do_not_navigate_present_offline_or_arm_loopback"

    $mShow = [regex]::Replace(
        $orig,
        '(?s)(private async Task ShowOfflineAsync\(ServerStateSnapshot snap\)\s*\{\s*)if \(_closed\)\s*\{\s*return;\s*\}',
        '$1')
    Invoke-MutantKill -MutantId "ShowOffline-_closed" -MutatedSource $mShow -Filter $postCloseApiFilter `
        -NeedleRegex "CLOSE_ABORT_NEEDLE_SHOW_OFFLINE" `
        -KilledByTest "shell_post_close_api_calls_do_not_navigate_present_offline_or_arm_loopback"

    $mNav = [regex]::Replace(
        $orig,
        '(?s)(public Task NavigatePanelAsync\(\)\s*\{\s*)if \(_closed\)\s*\{\s*return Task\.CompletedTask;\s*\}',
        '$1')
    Invoke-MutantKill -MutantId "NavigatePanelAsync-_closed" -MutatedSource $mNav -Filter $postCloseApiFilter `
        -NeedleRegex "CLOSE_ABORT_NEEDLE_NAV_ASYNC_ENTER" `
        -KilledByTest "shell_post_close_api_calls_do_not_navigate_present_offline_or_arm_loopback"

    $mFrom = [regex]::Replace(
        $orig,
        '(?s)(private void NavigatePanelFromProbe\(int probeGeneration\)\s*\{.*?IsProbeNavigateStillValid\(probeGeneration\).*?\}\s*)if \(_closed \|\| !_webViewReady\)\s*\{\s*return;\s*\}',
        '$1if (!_webViewReady)`n        {`n            return;`n        }')
    Invoke-MutantKill -MutantId "NavigatePanelFromProbe-_closed" -MutatedSource $mFrom -Filter $postCloseApiFilter `
        -NeedleRegex "CLOSE_ABORT_NEEDLE_FROM_PROBE_NAV" `
        -KilledByTest "shell_post_close_api_calls_do_not_navigate_present_offline_or_arm_loopback"

    Write-Host "=== FINAL GREEN ==="
    Assert-Green (Invoke-CloseAbortTest -Label "final-close-race" -Filter $closeRaceFilter)
    Assert-Green (Invoke-CloseAbortTest -Label "final-placeholder-close" -Filter $placeholderCloseFilter)
    Assert-Green (Invoke-CloseAbortTest -Label "final-post-close-api" -Filter $postCloseApiFilter)
    Assert-Green (Invoke-CloseAbortTest -Label "final-closed-core-nav" -Filter $closedCoreNavFilter)
    Assert-Green (Invoke-CloseAbortTest -Label "final-held-nav-completed" -Filter $heldNavCompletedFilter)

    $required = @(
        "P1", "P2", "P3", "P4", "P5", "P6", "P7", "P8", "P9",
        "OnNavCompleted-_closed",
        "TryProbe-_closed", "ShowOffline-_closed", "NavigatePanelAsync-_closed", "NavigatePanelFromProbe-_closed"
    )
    $killedIds = @($script:KillTable | ForEach-Object { $_.Mutant })
    foreach ($need in $required) {
        if ($killedIds -notcontains $need) {
            Fail-MutantCheck -MutantId $need -Check "table-complete" `
                -Detail "required mutant missing from KILLED table (got: $($killedIds -join ', '))"
        }
        $row = $script:KillTable | Where-Object { $_.Mutant -eq $need } | Select-Object -First 1
        if ($row.Result -ne "KILLED") {
            Fail-MutantCheck -MutantId $need -Check "table-complete" -Detail "result=$($row.Result) want KILLED"
        }
    }

    Write-KillTable
    Write-Host "SHELL-CLOSE-ABORT-MUTANT-SUITE PASS"
    exit 0
}
catch {
    Write-Host "::error::$($_.Exception.Message)"
    try { Write-KillTable } catch { }
    exit 1
}
finally {
    Restore-Main
}
