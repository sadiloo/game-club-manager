# Child-process probe: missing Pester module path (no full-suite recursion).
param(
    [ValidateSet('Invoke', 'Assert')]
    [string]$Mode = 'Invoke',
    [Parameter(Mandatory)]
    [int]$ExpectedTotal
)
$ErrorActionPreference = "Stop"
$env:__CI_HARNESS_IN_CHILD = '1'
$emptySearch = Join-Path $PSScriptRoot '.pester-empty-module-search'
New-Item -ItemType Directory -Force -Path $emptySearch | Out-Null
$invokeScript = Join-Path $PSScriptRoot 'Invoke-WinHarnessPester.ps1'
$assertScript = Join-Path $PSScriptRoot 'Assert-WinHarnessPesterSuite.ps1'
if ($Mode -eq 'Assert') {
    & $assertScript -ExpectedTotal $ExpectedTotal -PesterModuleSearchPath $emptySearch
}
else {
    & $invokeScript -ExpectedTotal $ExpectedTotal -PesterModuleSearchPath $emptySearch
}
exit $LASTEXITCODE
