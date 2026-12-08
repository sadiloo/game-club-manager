function Get-ShellBlankRaceCpuLoadLabel {
    param([bool] $CpuLoad)
    if ($CpuLoad) { return "true" }
    return "false"
}

function Get-ShellBlankRaceRunOutcome {
    param(
        [int] $Executed,
        [int] $ExpectedExecuted,
        [int] $FailedInTrx,
        [int] $TestExit,
        [switch] $SkipExecutedCheck,
        [switch] $SkipFailedInTrxCheck
    )

    if (-not $SkipExecutedCheck -and $Executed -ne $ExpectedExecuted) {
        return "INFRA_FAIL"
    }

    if (-not $SkipFailedInTrxCheck -and $FailedInTrx -gt 0) {
        return "TEST_FAIL"
    }

    if ($TestExit -ne 0) {
        return "TEST_FAIL"
    }

    return "PASS"
}

function Test-ShellBlankRaceShardReportComplete {
    param($ShardReport)

    return ($ShardReport.shardCompleted -eq $true)
}