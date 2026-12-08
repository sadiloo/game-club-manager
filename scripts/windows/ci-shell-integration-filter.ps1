# Single source of truth for Windows shell integration vstest filter (ci-shell.ps1 and guards).
$ErrorActionPreference = "Stop"

function Get-CiShellIntegrationTestFilter {
    return "Category=WindowsShell&Category!=ShellBlankRaceCiProof"
}

function Get-CiShellIntegrationTestFilterForExecution {
    return Get-CiShellIntegrationTestFilter
}

function Get-CiShellIntegrationTestProject {
    param([string] $RepoRoot)
    return Join-Path $RepoRoot "tests/GameClub.Shell.Windows.IntegrationTests/GameClub.Shell.Windows.IntegrationTests.csproj"
}

function Invoke-CiShellIntegrationTestList {
    param(
        [string] $RepoRoot,
        [string] $Filter = "",
        [switch] $SkipBuild
    )

    if ([string]::IsNullOrWhiteSpace($Filter)) {
        $Filter = Get-CiShellIntegrationTestFilter
    }

    $testProj = Get-CiShellIntegrationTestProject -RepoRoot $RepoRoot
    if (-not $SkipBuild) {
        & dotnet build $testProj -c Release -f net48 -p:EnableWindowsTargeting=true --nologo 2>&1 | Out-Null
        if ($LASTEXITCODE -ne 0) {
            return [ordered]@{
                ok           = $false
                reason       = "integration build failed exit=$LASTEXITCODE"
                filter       = $Filter
                names        = @()
                rawLines     = @()
                dotnetExit   = $LASTEXITCODE
                toolingError = $true
            }
        }
    }

    $args = @(
        "test", $testProj,
        "-c", "Release",
        "-f", "net48",
        "--no-build",
        "--nologo",
        "--list-tests",
        "--filter", $Filter
    )

    $raw = @(& dotnet @args 2>&1 | ForEach-Object { $_.ToString() })
    $dotnetExit = $LASTEXITCODE

    $toolingPatterns = @(
        "Could not find 'mono' host",
        "FileNotFoundException",
        "TestPlatformException",
        "Failed to negotiate protocol",
        "NETSDK",
        "error MSB",
        "The test source file"
    )

    $toolingError = $false
    foreach ($line in $raw) {
        foreach ($pat in $toolingPatterns) {
            if ($line -match [regex]::Escape($pat) -or $line -like "*$pat*") {
                $toolingError = $true
                break
            }
        }
    }

    $started = $false
    $names = [System.Collections.Generic.List[string]]::new()
    foreach ($line in $raw) {
        if ($line -match '^The following Tests are available:') {
            $started = $true
            continue
        }

        if (-not $started) {
            continue
        }

        $trim = $line.Trim()
        if ([string]::IsNullOrWhiteSpace($trim)) {
            continue
        }

        if ($trim.StartsWith("Test run for")) {
            break
        }

        if ($trim.StartsWith("System.") -or $trim.StartsWith("Microsoft.")) {
            $toolingError = $true
            break
        }

        $names.Add($trim) | Out-Null
    }

    $ok = (-not $toolingError) -and ($names.Count -gt 0) -and ($dotnetExit -eq 0)

    return [ordered]@{
        ok           = $ok
        reason       = if ($toolingError) { "vstest list tooling error (exit=$dotnetExit)" } elseif ($names.Count -lt 1) { "vstest list returned zero tests (exit=$dotnetExit)" } else { "ok" }
        filter       = $Filter
        names        = $names.ToArray()
        rawLines     = $raw
        dotnetExit   = $dotnetExit
        toolingError = $toolingError
    }
}

function Invoke-CiShellIntegrationTestRun {
    param(
        [Parameter(Mandatory = $true)]
        [string] $RepoRoot,
        [switch] $ListOnly,
        [string] $ResultsDirectory = "",
        [string] $TrxFileName = ""
    )

    $integrationProj = Get-CiShellIntegrationTestProject -RepoRoot $RepoRoot
    $filter = Get-CiShellIntegrationTestFilterForExecution

    & dotnet build $integrationProj -c Release -f net48 -p:EnableWindowsTargeting=true --nologo 2>&1 | Out-Null
    if ($LASTEXITCODE -ne 0) {
        if ($ListOnly) {
            return [ordered]@{
                ok           = $false
                reason       = "integration build failed exit=$LASTEXITCODE"
                filter       = $filter
                names        = @()
                rawLines     = @()
                dotnetExit   = $LASTEXITCODE
                toolingError = $true
            }
        }

        throw "integration test build failed exit=$LASTEXITCODE"
    }

    if ($ListOnly) {
        return Invoke-CiShellIntegrationTestList -RepoRoot $RepoRoot -Filter $filter -SkipBuild
    }

    $args = @(
        "test", $integrationProj,
        "-c", "Release",
        "-f", "net48",
        "--no-build",
        "--nologo",
        "--filter", $filter
    )

    if (-not [string]::IsNullOrWhiteSpace($ResultsDirectory)) {
        $args += @("--results-directory", $ResultsDirectory)
    }

    if (-not [string]::IsNullOrWhiteSpace($TrxFileName)) {
        $args += @("--logger", "console;verbosity=normal")
        $args += @("--logger", "trx;LogFileName=$TrxFileName")
    }

    & dotnet @args | Out-Host
    return [int]$LASTEXITCODE
}

function Test-CiShellIntegrationFilterListResult {
    param(
        [Parameter(Mandatory = $true)]
        $ListResult
    )

    $proofNeedle = "shell_blank_race_ci_proof_primary_assert_with_archive_note"
    $errors = [System.Collections.Generic.List[string]]::new()

    if (-not $ListResult.ok) {
        $errors.Add("list failed: $($ListResult.reason)") | Out-Null
        return @{ pass = $false; errors = $errors.ToArray() }
    }

    $proofHits = @($ListResult.names | Where-Object { $_ -match $proofNeedle })
    if ($proofHits.Count -gt 0) {
        $errors.Add("proof test must be absent from ci-shell filter list; got: $($proofHits -join '; ')") | Out-Null
    }

    $windowsHits = @($ListResult.names | Where-Object { $_ -notmatch $proofNeedle })
    if ($windowsHits.Count -lt 1) {
        $errors.Add("expected at least one WindowsShell integration test in filter list, got 0") | Out-Null
    }

    return @{ pass = ($errors.Count -eq 0); errors = $errors.ToArray() }
}
