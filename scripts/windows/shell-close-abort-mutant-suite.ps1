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
$filter = "FullyQualifiedName~shell_close_during_ensure_webview_does_not_reach_panel_or_post_close_cancel_counter"
$orig = [System.IO.File]::ReadAllText($mainPath)

function Restore-Main {
    [System.IO.File]::WriteAllText($mainPath, $orig)
}

function Invoke-CloseAbortTest {
    param([string] $Label)
    & dotnet build (Join-Path $RepoRoot "src/GameClub.Shell/GameClub.Shell.csproj") -c Release -f net48 --nologo | Out-Null
    if ($LASTEXITCODE -ne 0) {
        return [ordered]@{ ok = $false; label = $Label; reason = "shell build failed"; exit = $LASTEXITCODE; output = "" }
    }
    & dotnet build $testProj -c Release -f net48 --nologo | Out-Null
    if ($LASTEXITCODE -ne 0) {
        return [ordered]@{ ok = $false; label = $Label; reason = "test project build failed"; exit = $LASTEXITCODE; output = "" }
    }

    $raw = & dotnet test $testProj -c Release -f net48 --no-build --nologo --filter $filter 2>&1 | ForEach-Object { $_.ToString() }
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
    Write-Host "RED $($Result.label) exit=$($Result.exit)"
    ($Result.output -split "`n") | Where-Object {
        $_ -match 'Error Message:|post-close|no navigation|Failed!'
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

try {
    Write-Host "=== BASELINE GREEN ==="
    $green = Invoke-CloseAbortTest -Label "baseline"
    Assert-Green $green

    # P4: keep args.Cancel=true but drop the early return in OnPanelNavigationStarting.
    # Also drop the post-placeholder _closed return so a real post-close Navigate occurs;
    # P4's distinctive failure is NavigationStartingCount advancing despite Cancel=true.
    Write-Host "=== P4 MUTANT (Cancel without return) ==="
    $p4 = $orig -replace '(?s)(if \(_closed\)\s*\{\s*_postCloseCancelledNavigationCount\+\+;\s*args\.Cancel = true;\s*)return;', '$1'
    $p4 = [regex]::Replace(
        $p4,
        '(?s)(await ShowInitialLoadingPlaceholderAsync\(\);\s*)if \(_closed\)\s*\{\s*return;\s*\}',
        '$1')
    if ($p4 -eq $orig) { throw "P4 mutant did not apply" }
    [System.IO.File]::WriteAllText($mainPath, $p4)
    $p4Result = Invoke-CloseAbortTest -Label "P4-cancel-without-return"
    Assert-Red $p4Result "no navigation reaches the panel after close"
    Restore-Main

    Write-Host "=== MUTANT drop _closed after EnsureCoreWebView2Async ==="
    $m1 = [regex]::Replace(
        $orig,
        '(?s)(await PanelWebView\.EnsureCoreWebView2Async\(_webViewEnvironment\);\s*)if \(_closed\)\s*\{\s*return;\s*\}',
        '$1')
    if ($m1 -eq $orig) { throw "EnsureCoreWebView2Async closed-guard mutant did not apply" }
    [System.IO.File]::WriteAllText($mainPath, $m1)
    $m1Result = Invoke-CloseAbortTest -Label "drop-closed-after-EnsureCoreWebView2Async"
    Assert-Red $m1Result "post-close cancelled navigation counter|no navigation reaches the panel after close"
    Restore-Main

    Write-Host "=== MUTANT drop _closed after ShowInitialLoadingPlaceholderAsync ==="
    $m2 = [regex]::Replace(
        $orig,
        '(?s)(await ShowInitialLoadingPlaceholderAsync\(\);\s*)if \(_closed\)\s*\{\s*return;\s*\}',
        '$1')
    if ($m2 -eq $orig) { throw "placeholder closed-guard mutant did not apply" }
    [System.IO.File]::WriteAllText($mainPath, $m2)
    $m2Result = Invoke-CloseAbortTest -Label "drop-closed-after-placeholder"
    Assert-Red $m2Result "post-close cancelled navigation counter|no navigation reaches the panel after close"
    Restore-Main

    Write-Host "=== MUTANT drop PresentOfflinePageAsync _closed early return ==="
    $m3 = [regex]::Replace(
        $orig,
        '(?s)(private Task PresentOfflinePageAsync\(string state\)\s*\{\s*)if \(_closed\)\s*\{\s*LogOfflineTrace\("present-offline-skip", \$"closed=true offlineState=\{state\}"\);\s*return Task\.CompletedTask;\s*\}',
        '$1')
    if ($m3 -eq $orig) { throw "PresentOfflinePageAsync closed-guard mutant did not apply" }
    [System.IO.File]::WriteAllText($mainPath, $m3)
    $m3Result = Invoke-CloseAbortTest -Label "drop-present-offline-closed-guard"
    Assert-Red $m3Result "post-close cancelled navigation counter|no navigation reaches the panel after close"
    Restore-Main

    Write-Host "=== FINAL GREEN ==="
    $final = Invoke-CloseAbortTest -Label "final"
    Assert-Green $final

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
