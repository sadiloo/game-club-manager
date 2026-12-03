# CI entry: require Pester on PATH, run suite, enforce exact total (N3).
param(
    [int]$ExpectedTotal = 111
)
$ErrorActionPreference = "Stop"
& (Join-Path $PSScriptRoot "Invoke-WinHarnessPester.ps1") -ExpectedTotal $ExpectedTotal
exit $LASTEXITCODE
