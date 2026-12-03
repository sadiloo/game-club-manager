# Runs all WinHarness *.Tests.ps1 under scripts/ci (28 tests; 1 may Skip off Windows).
param(
    [string[]]$ExtraPath
)
$ErrorActionPreference = "Stop"
$repoRoot = git rev-parse --show-toplevel 2>$null
if (-not $repoRoot) {
    $repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
}
$tests = @(Get-ChildItem -Path $PSScriptRoot -Filter "WinHarness*.Tests.ps1" -File | Sort-Object Name | ForEach-Object { $_.FullName })
if ($ExtraPath) { $tests += @($ExtraPath) }
if ($tests.Count -eq 0) { throw "Invoke-WinHarnessPester: no WinHarness*.Tests.ps1 found" }

$pester = Get-Module -ListAvailable -Name Pester | Where-Object { $_.Version -ge [Version]"5.0.0" } |
    Sort-Object Version -Descending | Select-Object -First 1
if ($null -eq $pester) {
    Install-Module -Name Pester -MinimumVersion 5.0.0 -Scope CurrentUser -Force -SkipPublisherCheck
    $pester = Get-Module -ListAvailable -Name Pester | Sort-Object Version -Descending | Select-Object -First 1
}
Import-Module $pester.Path -Force

$cfg = New-PesterConfiguration
$cfg.Run.Path = $tests
$cfg.Run.PassThru = $true
$cfg.Run.Exit = $false
$cfg.Output.Verbosity = "Normal"
$r = Invoke-Pester -Configuration $cfg

$summary = "total=$($r.TotalCount) passed=$($r.PassedCount) failed=$($r.FailedCount) skipped=$($r.SkippedCount)"
Write-Host "Invoke-WinHarnessPester: $summary"
if ($r.FailedCount -gt 0 -or ($r.PassedCount + $r.SkippedCount) -ne $r.TotalCount) {
    throw "Invoke-WinHarnessPester: FAILED $summary"
}
if ($r.TotalCount -lt 28) {
    throw "Invoke-WinHarnessPester: expected at least 28 tests, got $($r.TotalCount)"
}
Write-Host "Invoke-WinHarnessPester: ok"