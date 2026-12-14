# SHELL-BLANK r20: 3-case self-test for Get-CloseAbortStabilitySummaryCounts.
# Exactly: (a) net48 all-pass no Failed line; (b) net48 one failure; (c) net10 one-liner.
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "shell-close-abort-stability-parse.ps1")

function Assert-ParseCase {
    param(
        [string] $Name,
        [string] $Text,
        [int] $WantPassed,
        [int] $WantFailed
    )
    $got = Get-CloseAbortStabilitySummaryCounts -Text $Text
    if ($got.Passed -ne $WantPassed -or $got.Failed -ne $WantFailed) {
        throw "PARSE_SELFTEST_FAIL case=$Name gotPassed=$($got.Passed) gotFailed=$($got.Failed) wantPassed=$WantPassed wantFailed=$WantFailed kind=$($got.Kind)"
    }
    Write-Host "PARSE_SELFTEST_OK case=$Name passed=$($got.Passed) failed=$($got.Failed) kind=$($got.Kind)"
}

$caseA = @"
Total tests: 5
     Passed: 5
 Total time: 12.3456 Seconds
"@
Assert-ParseCase -Name "a-net48-allpass-no-failed" -Text $caseA -WantPassed 5 -WantFailed 0

$caseB = @"
Total tests: 5
     Passed: 4
     Failed: 1
 Total time: 12.3456 Seconds
"@
Assert-ParseCase -Name "b-net48-one-failure" -Text $caseB -WantPassed 4 -WantFailed 1

$caseC = "Passed!  - Failed:     0, Passed:     7, Skipped:     0, Total:     7, Duration: 16 ms - GameClub.Shell.Tests.dll (net10.0)"
Assert-ParseCase -Name "c-net10-oneliner" -Text $caseC -WantPassed 7 -WantFailed 0

Write-Host "PARSE_SELFTEST PASS cases=3"
exit 0
