# CI entry: require Pester on PATH, run suite, enforce exact total (N3).
param(
    [int]$ExpectedTotal = 150,
    [string]$PesterModuleSearchPath
)
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot 'WinHarnessRunnerSafety.ps1')
if (-not (Test-CiHarnessScriptHasNoSwallowingCatch -ScriptPath $PSCommandPath)) {
    throw 'CI_ASSERT_RUNNER_SWALLOWS_FAILURES'
}
$invokeArgs = @{ ExpectedTotal = $ExpectedTotal }
if ($PSBoundParameters.ContainsKey('PesterModuleSearchPath')) {
    $invokeArgs.PesterModuleSearchPath = $PesterModuleSearchPath
}
& (Join-Path $PSScriptRoot "Invoke-WinHarnessPester.ps1") @invokeArgs
exit 0
