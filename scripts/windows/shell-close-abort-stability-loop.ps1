# SHELL-BLANK r18: 20-iteration stability loop for all five close-abort integration tests (net48)
# plus closed-abort unit guards on net10.0 (passed == 7 each iteration).
# Any failed iteration fails the job (no retry / || true / continue-on-error).
param(
    [string] $RepoRoot = "",
    [int] $Iterations = 20
)

$ErrorActionPreference = "Stop"
if ([string]::IsNullOrWhiteSpace($RepoRoot)) {
    $RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
}
Set-Location $RepoRoot

$integrationProj = Join-Path $RepoRoot "tests/GameClub.Shell.Windows.IntegrationTests/GameClub.Shell.Windows.IntegrationTests.csproj"
$unitProj = Join-Path $RepoRoot "tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj"
$integrationFilter = @(
    "FullyQualifiedName~shell_close_during_ensure_webview_does_not_reach_panel_or_post_close_cancel_counter",
    "FullyQualifiedName~shell_close_after_loading_placeholder_does_not_arm_ready_or_reach_panel",
    "FullyQualifiedName~shell_post_close_api_calls_do_not_navigate_present_offline_or_arm_loopback",
    "FullyQualifiedName~shell_closed_core_navigate_is_cancelled_without_pending_or_loopback",
    "FullyQualifiedName~shell_held_operator_navigation_completed_after_close_is_noop"
) -join "|"
$unitFilter = "FullyQualifiedName~ShellEnsureWebViewClosedAbortTests"
$expectedIntegrationPassed = 5
$expectedUnitPassed = 7

Write-Host "=== SHELL-CLOSE-ABORT STABILITY LOOP iterations=$Iterations ==="
Write-Host "integration filter=$integrationFilter"
Write-Host "unit filter=$unitFilter expectedUnitPassed=$expectedUnitPassed"

$artifactDir = Join-Path $RepoRoot "artifacts"
New-Item -ItemType Directory -Force -Path $artifactDir | Out-Null
$stabilityTrx = Join-Path $artifactDir "close-abort-stability.trx"

Write-Host "=== BUILD net48 integration ==="
& dotnet build $integrationProj -c Release -f net48 --nologo -p:EnableWindowsTargeting=true
if ($LASTEXITCODE -ne 0) { throw "stability-loop build failed net48 integration" }

Write-Host "=== BUILD net10.0 unit ==="
& dotnet build $unitProj -c Release -f net10.0 --nologo
if ($LASTEXITCODE -ne 0) { throw "stability-loop build failed net10.0 unit" }

for ($i = 1; $i -le $Iterations; $i++) {
    Write-Host "=== STABILITY integration iter=$i/$Iterations tfm=net48 ==="
    # Last iteration overwrites trx — still an always-on evidence file for race-checks upload.
    $out = & dotnet test $integrationProj -c Release -f net48 --no-build --nologo `
        --filter $integrationFilter `
        --logger "console;verbosity=detailed" `
        --logger "trx;LogFileName=close-abort-stability.trx" `
        --results-directory $artifactDir `
        2>&1 | ForEach-Object { $_.ToString() }
    $text = $out -join [Environment]::NewLine
    $exit = $LASTEXITCODE
    $failedCount = -1
    $passedCount = -1
    if ($text -match 'Passed!\s+- Failed:\s+(\d+),\s+Passed:\s+(\d+)' -or
        $text -match 'Failed!\s+- Failed:\s+(\d+),\s+Passed:\s+(\d+)') {
        $failedCount = [int]$Matches[1]
        $passedCount = [int]$Matches[2]
    }
    elseif ($text -match '(?ms)Total tests:\s*\d+\s*.*?Passed:\s*(\d+)\s*.*?Failed:\s*(\d+)') {
        # net48 VSTest multi-line summary (Passed before Failed).
        $passedCount = [int]$Matches[1]
        $failedCount = [int]$Matches[2]
    }
    elseif ($text -match '(?ms)Total tests:\s*\d+\s*.*?Failed:\s*(\d+)\s*.*?Passed:\s*(\d+)') {
        $failedCount = [int]$Matches[1]
        $passedCount = [int]$Matches[2]
    }
    else {
        Write-Host $text
        throw "STABILITY_FAIL integration iter=$i could not parse summary"
    }
    Write-Host "STABILITY_ITER label=integration tfm=net48 i=$i exit=$exit passedCount=$passedCount failedCount=$failedCount"
    $passedNames = [regex]::Matches($text, '(?m)^\s*Passed\s+(\S*shell_(?:close_during_ensure|close_after_loading|post_close_api|closed_core_navigate|held_operator)\S*)') |
        ForEach-Object { $_.Groups[1].Value }
    foreach ($n in $passedNames) { Write-Host "STABILITY_PASS label=integration tfm=net48 i=$i test=$n" }
    if ($exit -ne 0 -or $failedCount -ne 0 -or $passedCount -lt $expectedIntegrationPassed) {
        Write-Host $text
        throw "STABILITY_FAIL integration iter=$i exit=$exit passed=$passedCount failed=$failedCount wantPassed>=$expectedIntegrationPassed"
    }
}

for ($i = 1; $i -le $Iterations; $i++) {
    Write-Host "=== STABILITY unit iter=$i/$Iterations tfm=net10.0 ==="
    $out = & dotnet test $unitProj -c Release -f net10.0 --no-build --nologo `
        --filter $unitFilter `
        --logger "console;verbosity=detailed" 2>&1 | ForEach-Object { $_.ToString() }
    $text = $out -join [Environment]::NewLine
    $exit = $LASTEXITCODE
    $failedCount = -1
    $passedCount = -1
    if ($text -match 'Passed!\s+- Failed:\s+(\d+),\s+Passed:\s+(\d+)' -or
        $text -match 'Failed!\s+- Failed:\s+(\d+),\s+Passed:\s+(\d+)') {
        $failedCount = [int]$Matches[1]
        $passedCount = [int]$Matches[2]
    }
    elseif ($text -match '(?ms)Total tests:\s*\d+\s*.*?Passed:\s*(\d+)\s*.*?Failed:\s*(\d+)') {
        $passedCount = [int]$Matches[1]
        $failedCount = [int]$Matches[2]
    }
    elseif ($text -match '(?ms)Total tests:\s*\d+\s*.*?Failed:\s*(\d+)\s*.*?Passed:\s*(\d+)') {
        $failedCount = [int]$Matches[1]
        $passedCount = [int]$Matches[2]
    }
    else {
        Write-Host $text
        throw "STABILITY_FAIL unit iter=$i could not parse summary"
    }
    Write-Host "STABILITY_ITER label=unit tfm=net10.0 i=$i exit=$exit passedCount=$passedCount failedCount=$failedCount"
    if ($exit -ne 0 -or $failedCount -ne 0 -or $passedCount -ne $expectedUnitPassed) {
        Write-Host $text
        throw "STABILITY_FAIL unit iter=$i exit=$exit passed=$passedCount failed=$failedCount wantPassed=$expectedUnitPassed"
    }
    Write-Host "STABILITY_PASS label=unit tfm=net10.0 i=$i passedCount=$passedCount"
}

Write-Host "SHELL-CLOSE-ABORT STABILITY LOOP PASS iterations=$Iterations frameworks=net48(integration x5),net10.0(unit x7)"
exit 0
