# SHELL-BLANK r17: 20-iteration stability loop for P7 closed-core + held OnNavCompleted tests.
# IntegrationTests project TFM is net48 (same as ci-shell.ps1 / close-abort mutant suite).
# Also runs Shell.Tests closed-abort source guards 20x on net10.0 (Linux/Windows unit TFM).
# Any failed iteration fails the job (no retry / || true / continue-on-error).
param(
    [string] $RepoRoot = "",
    [int] $Iterations = 20
)

$ErrorActionPreference = "Stop"
if ([string]::IsNullOrWhiteSpace($RepoRoot)) {
    $RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
}
Set-Location $RepoRoot

$integrationProj = Join-Path $RepoRoot "tests/GameClub.Shell.Windows.IntegrationTests/GameClub.Shell.Windows.IntegrationTests.csproj"
$unitProj = Join-Path $RepoRoot "tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj"
$integrationFilter = @(
    "FullyQualifiedName~shell_closed_core_navigate_is_cancelled_without_pending_or_loopback",
    "FullyQualifiedName~shell_held_operator_navigation_completed_after_close_is_noop"
) -join "|"
$unitFilter = "FullyQualifiedName~ShellEnsureWebViewClosedAbortTests"

$failures = New-Object System.Collections.Generic.List[string]

function Invoke-StabilityIterations {
    param(
        [string] $Label,
        [string] $Project,
        [string] $Tfm,
        [string] $Filter,
        [int] $ExpectedPassedMin,
        [string] $NameRegex
    )

    Write-Host "=== BUILD label=$Label tfm=$Tfm ==="
    & dotnet build $Project -c Release -f $Tfm --nologo -p:EnableWindowsTargeting=true
    if ($LASTEXITCODE -ne 0) {
        throw "stability-loop build failed label=$Label tfm=$Tfm"
    }

    for ($i = 1; $i -le $Iterations; $i++) {
        Write-Host "=== STABILITY label=$Label iter=$i/$Iterations tfm=$Tfm ==="
        $out = & dotnet test $Project -c Release -f $Tfm --no-build --nologo `
            --filter $Filter `
            --logger "console;verbosity=detailed" 2>&1 | ForEach-Object { $_.ToString() }
        $text = $out -join [Environment]::NewLine
        $exit = $LASTEXITCODE

        $passedNames = [regex]::Matches($text, "(?m)^\s*Passed\s+(\S*$NameRegex\S*)") |
            ForEach-Object { $_.Groups[1].Value }
        $failedNames = [regex]::Matches($text, "(?m)^\s*Failed\s+(\S*$NameRegex\S*)") |
            ForEach-Object { $_.Groups[1].Value }

        if ($passedNames.Count -eq 0 -and $failedNames.Count -eq 0) {
            if ($text -match 'Passed!\s+- Failed:\s+(\d+),\s+Passed:\s+(\d+)') {
                $failedCount = [int]$Matches[1]
                $passedCount = [int]$Matches[2]
                Write-Host "STABILITY_ITER label=$Label tfm=$Tfm i=$i exit=$exit passedCount=$passedCount failedCount=$failedCount (summary)"
                if ($exit -ne 0 -or $failedCount -ne 0 -or $passedCount -lt $ExpectedPassedMin) {
                    $failures.Add("label=$Label tfm=$Tfm iter=$i exit=$exit passed=$passedCount failed=$failedCount")
                    Write-Host $text
                    throw "STABILITY_FAIL label=$Label tfm=$Tfm iter=$i exit=$exit passed=$passedCount failed=$failedCount"
                }
                continue
            }

            Write-Host $text
            throw "STABILITY_FAIL label=$Label tfm=$Tfm iter=$i could not parse test names or summary"
        }

        foreach ($n in $passedNames) {
            Write-Host "STABILITY_PASS label=$Label tfm=$Tfm i=$i test=$n"
        }
        foreach ($n in $failedNames) {
            Write-Host "STABILITY_FAIL label=$Label tfm=$Tfm i=$i test=$n"
            $failures.Add("label=$Label tfm=$Tfm iter=$i test=$n")
        }

        if ($exit -ne 0 -or $failedNames.Count -gt 0 -or $passedNames.Count -lt $ExpectedPassedMin) {
            Write-Host $text
            throw ("STABILITY_FAIL label=$Label tfm=$Tfm iter=$i exit=$exit passed=[" + ($passedNames -join ',') + "] failed=[" + ($failedNames -join ',') + "]")
        }
    }
}

Write-Host "=== SHELL-CLOSE-ABORT STABILITY LOOP iterations=$Iterations ==="
Write-Host "integration filter=$integrationFilter"
Write-Host "unit filter=$unitFilter"

# Behavioural P7 + held OnNavCompleted (WebView2) — IntegrationTests TFM is net48 only.
Invoke-StabilityIterations `
    -Label "p7-held-integration" `
    -Project $integrationProj `
    -Tfm "net48" `
    -Filter $integrationFilter `
    -ExpectedPassedMin 2 `
    -NameRegex "shell_(?:closed_core_navigate_is_cancelled_without_pending_or_loopback|held_operator_navigation_completed_after_close_is_noop)"

# net10 half: closed-abort source guards (incl. Stop-absent + OnNavCompleted-_closed text) on Shell.Tests.
Invoke-StabilityIterations `
    -Label "closed-abort-unit" `
    -Project $unitProj `
    -Tfm "net10.0" `
    -Filter $unitFilter `
    -ExpectedPassedMin 1 `
    -NameRegex "ShellEnsureWebViewClosedAbortTests"

if ($failures.Count -gt 0) {
    throw ("STABILITY_FAIL count=" + $failures.Count + " " + ($failures -join '; '))
}

Write-Host "SHELL-CLOSE-ABORT STABILITY LOOP PASS iterations=$Iterations frameworks=net48(integration),net10.0(unit)"
exit 0
