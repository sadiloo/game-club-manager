# CI entry: require Pester on PATH, run suite, enforce exact total (N3).
param(
    [int]$ExpectedTotal = 123,
    [string]$PesterModuleSearchPath
)
$ErrorActionPreference = "Stop"
$invokeArgs = @{ ExpectedTotal = $ExpectedTotal }
if ($PSBoundParameters.ContainsKey('PesterModuleSearchPath')) {
    $invokeArgs.PesterModuleSearchPath = $PesterModuleSearchPath
}
try {
    & (Join-Path $PSScriptRoot "Invoke-WinHarnessPester.ps1") @invokeArgs
    exit 0
}
catch {
    exit 1
}
