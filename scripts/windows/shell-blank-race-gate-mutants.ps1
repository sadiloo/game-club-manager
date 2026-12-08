# Gate mutant set (mutants.diff + mutants-2e overlap) — temp copies, RED then GREEN per mutant.
param(
    [string] $RepoRoot = ""
)

$ErrorActionPreference = "Stop"
if ([string]::IsNullOrWhiteSpace($RepoRoot)) {
    $RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
}

$script:RepoRoot = $RepoRoot
Set-Location $RepoRoot
. (Join-Path $PSScriptRoot "shell-blank-race-contract-lib.ps1")
. (Join-Path $PSScriptRoot "shell-blank-race-outcome.ps1")
. (Join-Path $PSScriptRoot "shell-blank-race-trx.ps1")

function Invoke-GateMutant {
    param(
        [string] $Name,
        [scriptblock] $ApplyRed,
        [scriptblock] $AssertRed,
        [scriptblock] $AssertGreen
    )

    Write-Host "MUTANT-APPLY name=$Name"
    $restore = & $ApplyRed
    try {
        Write-ShellBlankRaceMutantResult -Name $Name -Phase "RED" -Pass (& $AssertRed)
    }
    finally {
        if ($null -ne $restore) {
            & $restore
        }
    }

    Write-ShellBlankRaceMutantResult -Name $Name -Phase "GREEN" -Pass (& $AssertGreen)
}

$passTrx = Join-Path $RepoRoot "tests/fixtures/shell-blank-race/vstest-single-pass.trx"
$infraConsole = "SHELL-BLANK-RACE-ARTIFACT-INFRA: missing logs dir" + [Environment]::NewLine

& (Join-Path $PSScriptRoot "shell-blank-race-mutant-suite.ps1") -RepoRoot $RepoRoot

Write-Host "SHELL-BLANK-RACE-GATE-MUTANTS PASS"
exit 0

