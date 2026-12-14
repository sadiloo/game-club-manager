# Behavioural mutant kills for MainWindow post-close navigation guards (FU-r6-1 / r13).
# Requires Windows + WebView2 (same as ShellPollerCloseRaceTests).
param(
    [string] $RepoRoot = ""
)

$ErrorActionPreference = "Stop"
if ([string]::IsNullOrWhiteSpace($RepoRoot)) {
    $RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
}
Set-Location $RepoRoot

$mainPath = Join-Path $RepoRoot "src/GameClub.Shell/MainWindow.xaml.cs"
$testProj = Join-Path $RepoRoot "tests/GameClub.Shell.Windows.IntegrationTests/GameClub.Shell.Windows.IntegrationTests.csproj"
$closeRaceFilter = "FullyQualifiedName~shell_close_during_ensure_webview_does_not_reach_panel_or_post_close_cancel_counter"
$placeholderCloseFilter = "FullyQualifiedName~shell_close_after_loading_placeholder_does_not_arm_ready_or_reach_panel"
$postCloseApiFilter = "FullyQualifiedName~shell_post_close_api_calls_do_not_navigate_present_offline_or_arm_loopback"
$orig = [System.IO.File]::ReadAllText($mainPath)

function Restore-Main {
    [System.IO.File]::WriteAllText($mainPath, $orig)
}

function Invoke-CloseAbortTest {
    param(
        [string] $Label,
        [string] $Filter
    )
    & dotnet build (Join-Path $RepoRoot "src/GameClub.Shell/GameClub.Shell.csproj") -c Release -f net48 --nologo | Out-Null
    if ($LASTEXITCODE -ne 0) {
        return [ordered]@{ ok = $false; label = $Label; reason = "shell build failed"; exit = $LASTEXITCODE; output = "" }
    }
    & dotnet build $testProj -c Release -f net48 --nologo | Out-Null
    if ($LASTEXITCODE -ne 0) {
        return [ordered]@{ ok = $false; label = $Label; reason = "test project build failed"; exit = $LASTEXITCODE; output = "" }
    }

    $raw = & dotnet test $testProj -c Release -f net48 --no-build --nologo --filter $Filter 2>&1 | ForEach-Object { $_.ToString() }
    $exit = $LASTEXITCODE
    $joined = ($raw -join "`n")
    return [ordered]@{
        ok     = ($exit -eq 0)
        label  = $Label
        reason = if ($exit -eq 0) { "passed" } else { "failed" }
        exit   = $exit
        output = $joined
    }
}

function Assert-Red {
    param($Result, [string] $NeedleRegex)
    if ($Result.ok) {
        throw "EXPECTED RED for $($Result.label) but test PASSED"
    }
    if ($Result.output -notmatch $NeedleRegex -and $Result.output -notmatch 'Failed!') {
        Write-Host $Result.output
        throw "EXPECTED RED assertion for $($Result.label) missing needle='$NeedleRegex'"
    }
    Write-Host "RED $($Result.label) exit=$($Result.exit) killer=$NeedleRegex"
    ($Result.output -split "`n") | Where-Object {
        $_ -match 'Error Message:|post-close|NavigatePanel|PresentOffline|loopback|pending|Failed!|navigate-panel-async|present-offline|show-offline'
    } | ForEach-Object { Write-Host $_ }
}

function Assert-Green {
    param($Result)
    if (-not $Result.ok) {
        Write-Host $Result.output
        throw "EXPECTED GREEN for $($Result.label) but test FAILED exit=$($Result.exit)"
    }
    Write-Host "GREEN $($Result.label)"
}

function Apply-OrThrow {
    param([string] $Mutated, [string] $Name)
    if ($Mutated -eq $orig) {
        throw "$Name mutant did not apply"
    }
    [System.IO.File]::WriteAllText($mainPath, $Mutated)
}

try {
    Write-Host "=== BASELINE GREEN (close-during-ensure) ==="
    Assert-Green (Invoke-CloseAbortTest -Label "baseline-close-race" -Filter $closeRaceFilter)

    Write-Host "=== BASELINE GREEN (close-after-placeholder) ==="
    Assert-Green (Invoke-CloseAbortTest -Label "baseline-placeholder-close" -Filter $placeholderCloseFilter)

    Write-Host "=== BASELINE GREEN (post-close API) ==="
    Assert-Green (Invoke-CloseAbortTest -Label "baseline-post-close-api" -Filter $postCloseApiFilter)

    # P1: remove the _closed guard after await EnsureCoreWebView2Async (and its seam).
    Write-Host "=== P1 MUTANT (drop _closed after EnsureCoreWebView2Async) ==="
    $p1 = [regex]::Replace(
        $orig,
        '(?s)(ShellSeams\.AfterEnsureCoreWebView2Async\?\.Invoke\(\);\s*)if \(_closed\)\s*\{\s*return;\s*\}',
        '$1')
    Apply-OrThrow $p1 "P1"
    Assert-Red (Invoke-CloseAbortTest -Label "P1" -Filter $closeRaceFilter) `
        "post-close cancelled navigation counter|no NavigatePanel or PresentOffline|no navigation reaches the panel"
    Restore-Main

    # P2: remove the guard after await ShowInitialLoadingPlaceholderAsync (and its seam).
    Write-Host "=== P2 MUTANT (drop _closed after placeholder) ==="
    $p2 = [regex]::Replace(
        $orig,
        '(?s)(ShellSeams\.AfterShowInitialLoadingPlaceholderAsync\?\.Invoke\(\);\s*)if \(_closed\)\s*\{\s*return;\s*\}',
        '$1')
    Apply-OrThrow $p2 "P2"
    Assert-Red (Invoke-CloseAbortTest -Label "P2" -Filter $placeholderCloseFilter) `
        "post-close cancelled navigation counter|no NavigatePanel or PresentOffline|no navigation reaches the panel"
    Restore-Main

    # P3: remove the cancel guard in OnPanelNavigationStarting.
    # Drop placeholder return so a real post-close NavigationStarting reaches the handler.
    Write-Host "=== P3 MUTANT (remove OnPanelNavigationStarting cancel guard) ==="
    $p3 = [regex]::Replace(
        $orig,
        '(?s)private void OnPanelNavigationStarting\(object\? sender, CoreWebView2NavigationStartingEventArgs args\)\s*\{\s*if \(_closed\)\s*\{\s*_postCloseCancelledNavigationCount\+\+;\s*args\.Cancel = true;\s*return;\s*\}',
        'private void OnPanelNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs args)
    {
')
    $p3 = [regex]::Replace(
        $p3,
        '(?s)(ShellSeams\.AfterShowInitialLoadingPlaceholderAsync\?\.Invoke\(\);\s*)if \(_closed\)\s*\{\s*return;\s*\}',
        '$1')
    Apply-OrThrow $p3 "P3"
    Assert-Red (Invoke-CloseAbortTest -Label "P3" -Filter $placeholderCloseFilter) `
        "no pending navigation is recorded|no loopback timer is armed|no NavigatePanel or PresentOffline|post-close cancelled"
    Restore-Main

    # P4: keep Cancel=true but drop the return.
    Write-Host "=== P4 MUTANT (Cancel without return) ==="
    $p4 = $orig -replace '(?s)(if \(_closed\)\s*\{\s*_postCloseCancelledNavigationCount\+\+;\s*args\.Cancel = true;\s*)return;', '$1'
    $p4 = [regex]::Replace(
        $p4,
        '(?s)(ShellSeams\.AfterShowInitialLoadingPlaceholderAsync\?\.Invoke\(\);\s*)if \(_closed\)\s*\{\s*return;\s*\}',
        '$1')
    Apply-OrThrow $p4 "P4"
    Assert-Red (Invoke-CloseAbortTest -Label "P4" -Filter $placeholderCloseFilter) `
        "no pending navigation is recorded|no loopback timer is armed|no NavigatePanel or PresentOffline"
    Restore-Main

    # P5: remove the _closed guard in PresentOfflinePageAsync.
    Write-Host "=== P5 MUTANT (drop PresentOfflinePageAsync _closed) ==="
    $p5 = [regex]::Replace(
        $orig,
        '(?s)(private Task PresentOfflinePageAsync\(string state\)\s*\{\s*)if \(_closed\)\s*\{\s*LogOfflineTrace\("present-offline-skip", \$"closed=true offlineState=\{state\}"\);\s*return Task\.CompletedTask;\s*\}',
        '$1')
    Apply-OrThrow $p5 "P5"
    Assert-Red (Invoke-CloseAbortTest -Label "P5" -Filter $postCloseApiFilter) `
        "present-offline|panel-navigate caller=PresentOffline|PostCloseCancelled|NavigationStarting"
    Restore-Main

    # P6: invert the guard to !_closed.
    Write-Host "=== P6 MUTANT (invert OnPanelNavigationStarting guard to !_closed) ==="
    $p6 = [regex]::Replace(
        $orig,
        '(?s)(private void OnPanelNavigationStarting\(object\? sender, CoreWebView2NavigationStartingEventArgs args\)\s*\{\s*)if \(_closed\)',
        '$1if (!_closed)')
    $p6 = [regex]::Replace(
        $p6,
        '(?s)(ShellSeams\.AfterShowInitialLoadingPlaceholderAsync\?\.Invoke\(\);\s*)if \(_closed\)\s*\{\s*return;\s*\}',
        '$1')
    Apply-OrThrow $p6 "P6"
    Assert-Red (Invoke-CloseAbortTest -Label "P6" -Filter $placeholderCloseFilter) `
        "post-close cancelled navigation counter|no pending navigation|no loopback|no NavigatePanel"
    Restore-Main

    # P7: set Cancel=false.
    Write-Host "=== P7 MUTANT (Cancel=false) ==="
    $p7 = [regex]::Replace(
        $orig,
        '(?s)(if \(_closed\)\s*\{\s*_postCloseCancelledNavigationCount\+\+;\s*)args\.Cancel = true;',
        '$1args.Cancel = false;')
    $p7 = [regex]::Replace(
        $p7,
        '(?s)(ShellSeams\.AfterShowInitialLoadingPlaceholderAsync\?\.Invoke\(\);\s*)if \(_closed\)\s*\{\s*return;\s*\}',
        '$1')
    Apply-OrThrow $p7 "P7"
    Assert-Red (Invoke-CloseAbortTest -Label "P7" -Filter $placeholderCloseFilter) `
        "no pending navigation is recorded|no loopback timer is armed|no NavigatePanel or PresentOffline|post-close cancelled"
    Restore-Main

    # P8: delete _closed = true in OnClosed.
    Write-Host "=== P8 MUTANT (drop _closed = true in OnClosed) ==="
    $p8 = [regex]::Replace(
        $orig,
        '(?s)(protected override void OnClosed\(EventArgs e\)\s*\{\s*)_closed = true;\s*',
        '$1')
    Apply-OrThrow $p8 "P8"
    Assert-Red (Invoke-CloseAbortTest -Label "P8" -Filter $closeRaceFilter) `
        "post-close cancelled navigation counter|no NavigatePanel or PresentOffline|no pending|no loopback"
    Restore-Main

    # P9: set _webViewReady before the return (inside closed branch after placeholder).
    Write-Host "=== P9 MUTANT (_webViewReady before closed return after placeholder) ==="
    $p9 = [regex]::Replace(
        $orig,
        '(?s)(ShellSeams\.AfterShowInitialLoadingPlaceholderAsync\?\.Invoke\(\);\s*if \(_closed\)\s*\{\s*)return;',
        '$1_webViewReady = true; return;')
    Apply-OrThrow $p9 "P9"
    Assert-Red (Invoke-CloseAbortTest -Label "P9" -Filter $placeholderCloseFilter) `
        "post-close cancelled navigation counter|no NavigatePanel or PresentOffline|no pending|no loopback"
    Restore-Main

    # Method guards — each single removal must RED the post-close API behavioural test.
    Write-Host "=== MUTANT drop TryProbeThenNavigatePanelAsync _closed ==="
    $mTry = [regex]::Replace(
        $orig,
        '(?s)(NavigatePanelFromProbe\(generationAtProbeStart\);\s*return;\s*\}\s*// Close can land during ProbePanelHttp; do not enter failing/offline after close\.\s*if \(_closed\)\s*\{\s*return;\s*\})',
        'NavigatePanelFromProbe(generationAtProbeStart);
                return;
            }
')
    Apply-OrThrow $mTry "TryProbe-_closed"
    Assert-Red (Invoke-CloseAbortTest -Label "drop-TryProbe-closed" -Filter $postCloseApiFilter) `
        "present-offline-skip|present-offline-enter|panel-nav-retry"
    Restore-Main

    Write-Host "=== MUTANT drop ShowOfflineAsync _closed ==="
    $mShow = [regex]::Replace(
        $orig,
        '(?s)(private async Task ShowOfflineAsync\(ServerStateSnapshot snap\)\s*\{\s*)if \(_closed\)\s*\{\s*return;\s*\}',
        '$1')
    Apply-OrThrow $mShow "ShowOffline-_closed"
    Assert-Red (Invoke-CloseAbortTest -Label "drop-ShowOffline-closed" -Filter $postCloseApiFilter) `
        "show-offline-enter|show-offline-throttle-skip|present-offline|panel-navigate caller=PresentOffline"
    Restore-Main

    Write-Host "=== MUTANT drop NavigatePanelAsync _closed ==="
    $mNav = [regex]::Replace(
        $orig,
        '(?s)(public Task NavigatePanelAsync\(\)\s*\{\s*)if \(_closed\)\s*\{\s*return Task\.CompletedTask;\s*\}',
        '$1')
    Apply-OrThrow $mNav "NavigatePanelAsync-_closed"
    Assert-Red (Invoke-CloseAbortTest -Label "drop-NavigatePanelAsync-closed" -Filter $postCloseApiFilter) `
        "navigate-panel-async-enter"
    Restore-Main

    Write-Host "=== MUTANT drop NavigatePanelFromProbe _closed ==="
    $mFrom = [regex]::Replace(
        $orig,
        '(?s)(private void NavigatePanelFromProbe\(int probeGeneration\)\s*\{.*?IsProbeNavigateStillValid\(probeGeneration\).*?\}\s*)if \(_closed \|\| !_webViewReady\)\s*\{\s*return;\s*\}',
        '$1if (!_webViewReady)
        {
            return;
        }')
    Apply-OrThrow $mFrom "NavigatePanelFromProbe-_closed"
    Assert-Red (Invoke-CloseAbortTest -Label "drop-NavigatePanelFromProbe-closed" -Filter $postCloseApiFilter) `
        "panel-navigate caller=NavigatePanel"
    Restore-Main

    Write-Host "=== FINAL GREEN ==="
    Assert-Green (Invoke-CloseAbortTest -Label "final-close-race" -Filter $closeRaceFilter)
    Assert-Green (Invoke-CloseAbortTest -Label "final-placeholder-close" -Filter $placeholderCloseFilter)
    Assert-Green (Invoke-CloseAbortTest -Label "final-post-close-api" -Filter $postCloseApiFilter)

    Write-Host "SHELL-CLOSE-ABORT-MUTANT-SUITE PASS"
    exit 0
}
catch {
    Write-Host "::error::$($_.Exception.Message)"
    exit 1
}
finally {
    Restore-Main
}
