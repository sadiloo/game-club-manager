# Contract / mutant-killer tests for shell-blank race scripts (run in validate job).
$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
Set-Location $repoRoot
. (Join-Path $PSScriptRoot "shell-blank-race-outcome.ps1")
. (Join-Path $PSScriptRoot "shell-blank-race-trx.ps1")

function Write-MutantResult {
    param([string] $Name, [string] $Phase, [bool] $Pass)
    $status = if ($Pass) { "GREEN" } else { "RED" }
    Write-Host "MUTANT-$status name=$Name phase=$Phase"
    if (-not $Pass) {
        throw "mutant contract failed: $Name ($Phase)"
    }
}

# Baseline GREEN: executed==expected
Write-MutantResult "executed-equals-expected" "GREEN" (
    (Get-ShellBlankRaceRunOutcome -Executed 1 -ExpectedExecuted 1 -FailedInTrx 0 -TestExit 0) -eq "PASS"
)
Write-MutantResult "executed-equals-expected" "GREEN" (
    (Get-ShellBlankRaceRunOutcome -Executed 0 -ExpectedExecuted 1 -FailedInTrx 0 -TestExit 0) -eq "INFRA_FAIL"
)

# Mutant RED: drop executed==expected check
Write-MutantResult "drop-executed-check" "RED" (
    (Get-ShellBlankRaceRunOutcome -Executed 0 -ExpectedExecuted 1 -FailedInTrx 0 -TestExit 0 -SkipExecutedCheck) -ne "INFRA_FAIL"
)
Write-MutantResult "drop-executed-check" "GREEN" (
    (Get-ShellBlankRaceRunOutcome -Executed 0 -ExpectedExecuted 1 -FailedInTrx 0 -TestExit 0 -SkipExecutedCheck) -eq "PASS"
)

# Baseline GREEN: failedInTrx==0 path
Write-MutantResult "failed-in-trx-zero" "GREEN" (
    (Get-ShellBlankRaceRunOutcome -Executed 1 -ExpectedExecuted 1 -FailedInTrx 1 -TestExit 0) -eq "TEST_FAIL"
)

# Mutant RED: drop failed==0 check
Write-MutantResult "drop-failed-check" "RED" (
    (Get-ShellBlankRaceRunOutcome -Executed 1 -ExpectedExecuted 1 -FailedInTrx 1 -TestExit 0 -SkipFailedInTrxCheck) -ne "TEST_FAIL"
)
Write-MutantResult "drop-failed-check" "GREEN" (
    (Get-ShellBlankRaceRunOutcome -Executed 1 -ExpectedExecuted 1 -FailedInTrx 1 -TestExit 0 -SkipFailedInTrxCheck) -eq "PASS"
)

# shardCompleted -ne $true
Write-MutantResult "shard-completed-required" "GREEN" (Test-ShellBlankRaceShardReportComplete -ShardReport ([pscustomobject]@{ shardCompleted = $true }))
Write-MutantResult "shard-completed-required" "GREEN" (-not (Test-ShellBlankRaceShardReportComplete -ShardReport ([pscustomobject]@{ shardCompleted = $false })))
Write-MutantResult "shard-completed-required" "GREEN" (-not (Test-ShellBlankRaceShardReportComplete -ShardReport ([pscustomobject]@{})))

function Test-OldShardCompletedLogic {
    param($ShardReport)
    return ($ShardReport.shardCompleted -eq $false)
}

# Mutant RED: old aggregate treated missing shardCompleted as complete
$oldTreatsMissingAsComplete = -not (Test-OldShardCompletedLogic -ShardReport ([pscustomobject]@{}))
Write-MutantResult "shard-completed-missing-field" "RED" ($oldTreatsMissingAsComplete)
Write-MutantResult "shard-completed-missing-field" "GREEN" (-not (Test-ShellBlankRaceShardReportComplete -ShardReport ([pscustomobject]@{})))

# Workflow aggregate job-level if: always()
$workflow = Get-Content -Path (Join-Path $repoRoot ".github/workflows/shell-blank-race.yml") -Raw
$aggregateJobAlways = '(?ms)race_aggregate:\r?\n    name: aggregate matrix\r?\n    needs: \[validate, race_shard\]\r?\n    if: always\(\)'
Write-MutantResult "aggregate-if-always" "GREEN" ($workflow -match $aggregateJobAlways)
$brokenWorkflow = $workflow -replace '(?ms)(  race_aggregate:\r?\n    name: aggregate matrix\r?\n    needs: \[validate, race_shard\]\r?\n)    if: always\(\)', '$1'
Write-MutantResult "drop-aggregate-if-always" "RED" (-not ($brokenWorkflow -match $aggregateJobAlways))
Write-MutantResult "drop-aggregate-if-always" "GREEN" ($workflow -match $aggregateJobAlways)

# Missing shard count check in aggregate script
$aggregate = Get-Content -Path (Join-Path $PSScriptRoot "shell-blank-race-aggregate.ps1") -Raw
Write-MutantResult "missing-shard-count-check" "GREEN" ($aggregate -match 'expectedMatrices')
$brokenAggregate = $aggregate -replace 'if \(\$shardFiles\.Count -ne \$expectedMatrices\)[\s\S]*?exit 2', ''
Write-MutantResult "drop-missing-shard-count" "RED" ($brokenAggregate -match 'expectedMatrices')
Write-MutantResult "drop-missing-shard-count" "GREEN" (-not ($brokenAggregate -match 'shardFiles\.Count -ne \$expectedMatrices'))

Write-Host "SHELL-BLANK-RACE-CONTRACT-TESTS PASS"
exit 0