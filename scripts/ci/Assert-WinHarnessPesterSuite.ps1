# CI entry: require Pester on PATH, run suite, enforce exact total (N3).
# Runs Invoke in a child pwsh and independently checks a Pester result artifact
# so Invoke's failure exit cannot mask a non-zero Assert process exit (R10-4).
param(
    [int]$ExpectedTotal = 181,
    [string]$PesterModuleSearchPath
)
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot 'WinHarnessRunnerSafety.ps1')
if (-not (Test-CiHarnessScriptHasNoSwallowingCatch -ScriptPath $PSCommandPath)) {
    throw 'CI_ASSERT_RUNNER_SWALLOWS_FAILURES'
}
. (Join-Path $PSScriptRoot "WinHarnessPesterCi.ps1")

$resultPath = Join-Path ([System.IO.Path]::GetTempPath()) ("ci-harness-pester-result-" + [guid]::NewGuid().ToString('n') + ".txt")
if (Test-Path -LiteralPath $resultPath) {
    Remove-Item -LiteralPath $resultPath -Force
}

$invokeScript = Join-Path $PSScriptRoot "Invoke-WinHarnessPester.ps1"
$argList = [System.Collections.Generic.List[string]]::new()
[void]$argList.Add('-NoProfile')
[void]$argList.Add('-File')
[void]$argList.Add($invokeScript)
[void]$argList.Add('-ExpectedTotal')
[void]$argList.Add("$ExpectedTotal")
if ($PSBoundParameters.ContainsKey('PesterModuleSearchPath')) {
    [void]$argList.Add('-PesterModuleSearchPath')
    [void]$argList.Add($PesterModuleSearchPath)
}

# Top-level suite must discover ChildPwshRecursion tests; nested probes still set =1.
$run = Start-CiHarnessTestPwshProcess -ArgumentList @($argList.ToArray()) -Environment @{
    '__CI_HARNESS_IN_CHILD' = '0'
    'CI_HARNESS_PESTER_RESULT' = $resultPath
} -DeadlineMs 600000

if ($run.TimedOut) {
    Write-Host 'CI_ASSERT_INVOKE_TIMEOUT'
    exit 1
}
if (-not (Test-Path -LiteralPath $resultPath -PathType Leaf)) {
    Write-Host 'CI_ASSERT_MISSING_PESTER_RESULT'
    exit 1
}

$map = @{}
Get-Content -LiteralPath $resultPath | ForEach-Object {
    if ($_ -match '^(total|passed|failed|skipped)=(\d+)$') {
        $map[$Matches[1]] = [int]$Matches[2]
    }
}
foreach ($required in @('total', 'failed')) {
    if (-not $map.ContainsKey($required)) {
        Write-Host "CI_ASSERT_BAD_PESTER_RESULT missing=$required"
        exit 1
    }
}
if ($map['failed'] -ne 0) {
    Write-Host "CI_ASSERT_PESTER_FAILED failed=$($map['failed']) total=$($map['total'])"
    exit 1
}
if ($map['total'] -ne $ExpectedTotal) {
    Write-Host "CI_ASSERT_PESTER_TOTAL expected=$ExpectedTotal got=$($map['total'])"
    exit 1
}
exit 0
