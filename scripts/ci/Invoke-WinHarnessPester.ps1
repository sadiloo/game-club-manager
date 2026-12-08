# Runs all WinHarness *.Tests.ps1 under scripts/ci (Linux: pass + 1 skip = total).
param(
    [string[]]$ExtraPath,
    [int]$ExpectedTotal = 182,
    [string]$PesterModuleSearchPath
)

function Get-CiHarnessPesterExcludeTags {
    if ($env:__CI_HARNESS_IN_CHILD -eq '1') {
        return @('ChildPwshRecursion')
    }
    return @()
}

function Get-CiHarnessPesterListAvailable {
    param([string]$SearchPath)
    if ([string]::IsNullOrWhiteSpace($SearchPath)) {
        return @(Get-Module -ListAvailable -Name Pester)
    }
    $roots = @($SearchPath)
    $found = @()
    foreach ($root in $roots) {
        if (-not (Test-Path -LiteralPath $root)) { continue }
        $psd1 = Get-ChildItem -LiteralPath $root -Recurse -Filter 'Pester.psd1' -File -ErrorAction SilentlyContinue
        foreach ($f in $psd1) {
            $dir = $f.Directory.FullName
            $manifest = Import-PowerShellDataFile -Path $f.FullName
            $ver = [version]$manifest.ModuleVersion
            $found += [pscustomobject]@{ Path = (Join-Path $dir 'Pester.psm1'); Version = $ver }
        }
    }
    return $found
}

function Invoke-WinHarnessPester {
    param(
        [string[]]$ExtraPath,
        [int]$ExpectedTotal = 182,
        [string]$PesterModuleSearchPath
    )
    $ErrorActionPreference = "Stop"
    $repoRoot = git rev-parse --show-toplevel 2>$null
    if (-not $repoRoot) {
        $repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
    }
    $tests = @(Get-ChildItem -Path $PSScriptRoot -Filter "WinHarness*.Tests.ps1" -File | Sort-Object Name | ForEach-Object { $_.FullName })
    if ($ExtraPath) { $tests += @($ExtraPath) }
    if ($tests.Count -eq 0) { throw "Invoke-WinHarnessPester: no WinHarness*.Tests.ps1 found" }

    $pesterCandidates = @(Get-CiHarnessPesterListAvailable -SearchPath $PesterModuleSearchPath) |
        Where-Object { $_.Version -ge [Version]"5.0.0" } |
        Sort-Object Version -Descending
    $pester = $pesterCandidates | Select-Object -First 1
    if ($null -eq $pester) {
        throw "Invoke-WinHarnessPester: Pester module missing (no auto-install)"
    }
    Import-Module $pester.Path -Force

    $cfg = New-PesterConfiguration
    $cfg.Run.Path = $tests
    $cfg.Run.PassThru = $true
    $cfg.Run.Exit = $false
    # Fail fast so a single RED assert cannot burn the wall clock on later ChildPwsh nests (R10-4).
    $cfg.Run.SkipRemainingOnFailure = 'All'
    $cfg.Output.Verbosity = "Normal"
    $exclude = @(Get-CiHarnessPesterExcludeTags)
    if ($exclude.Count -gt 0) {
        $cfg.Filter.ExcludeTag = $exclude
    }
    $r = Invoke-Pester -Configuration $cfg

    $summary = "total=$($r.TotalCount) passed=$($r.PassedCount) failed=$($r.FailedCount) skipped=$($r.SkippedCount)"
    if (-not [string]::IsNullOrWhiteSpace($env:CI_HARNESS_PESTER_RESULT)) {
        $artifact = @(
            "total=$($r.TotalCount)",
            "passed=$($r.PassedCount)",
            "failed=$($r.FailedCount)",
            "skipped=$($r.SkippedCount)"
        )
        Set-Content -LiteralPath $env:CI_HARNESS_PESTER_RESULT -Value (($artifact -join "`n") + "`n") -NoNewline -Encoding utf8NoBOM
    }
    Write-Host "Invoke-WinHarnessPester: $summary"
    if ($r.FailedCount -gt 0 -or ($r.PassedCount + $r.SkippedCount) -ne $r.TotalCount) {
        throw "Invoke-WinHarnessPester: FAILED $summary"
    }
    if ($r.TotalCount -ne $ExpectedTotal) {
        throw "Invoke-WinHarnessPester: expected exactly $ExpectedTotal tests, got $($r.TotalCount)"
    }
    Write-Host "Invoke-WinHarnessPester: ok"
}

if ($MyInvocation.InvocationName -ne '.') {
    try {
        Invoke-WinHarnessPester -ExtraPath $ExtraPath -ExpectedTotal $ExpectedTotal -PesterModuleSearchPath $PesterModuleSearchPath
    }
    catch {
        Write-Host $_
        # Hard process exit so a caller trap { exit 0 } cannot mask failures (R9-2 / G21 / Option A).
        [Environment]::Exit(1)
    }
}
