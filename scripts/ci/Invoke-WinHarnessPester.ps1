# Runs all WinHarness *.Tests.ps1 under scripts/ci (Linux: 44 pass + 1 skip = 45 total).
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
$expectedTotal = 45
if ($r.TotalCount -ne $expectedTotal) {
    throw "Invoke-WinHarnessPester: expected exactly $expectedTotal tests, got $($r.TotalCount)"
}
Write-Host "Invoke-WinHarnessPester: ok"
