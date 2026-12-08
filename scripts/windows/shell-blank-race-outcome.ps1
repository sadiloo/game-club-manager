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
        [int] $TestExit
    )

    if ($Executed -ne $ExpectedExecuted) {
        return "INFRA_FAIL"
    }

    if ($FailedInTrx -gt 0) {
        return "TEST_FAIL"
    }

    if ($TestExit -ne 0) {
        return "TEST_FAIL"
    }

    return "PASS"
}

function Test-ShellBlankRaceShardReportComplete {
    param($ShardReport)

    if ($null -eq $ShardReport) {
        return $false
    }

    if (-not ($ShardReport.PSObject.Properties.Name -contains "shardCompleted")) {
        return $false
    }

    $value = $ShardReport.shardCompleted
    return ($value -is [bool] -and $value)
}

function Get-ShellBlankRaceArtifactSecondaryNote {
    param([string] $ConsoleText)

    if ([string]::IsNullOrWhiteSpace($ConsoleText)) {
        return $null
    }

    $matches = [regex]::Matches($ConsoleText, 'SHELL-BLANK-RACE-ARTIFACT-NOTE:\s*(.+)', 'Multiline')
    if ($matches.Count -lt 1) {
        return $null
    }

    return $matches[$matches.Count - 1].Groups[1].Value.Trim()
}

function Resolve-ShellBlankRaceFinalOutcome {
    param(
        [string] $BaseOutcome,
        [int] $Executed,
        [int] $ExpectedExecuted,
        [int] $FailedInTrx,
        [int] $TestExit,
        [string] $ConsoleText
    )

    $hasInfra = $ConsoleText -match 'SHELL-BLANK-RACE-ARTIFACT-INFRA:'
    $secondaryNote = Get-ShellBlankRaceArtifactSecondaryNote -ConsoleText $ConsoleText
    $outcome = $BaseOutcome

    if ($hasInfra) {
        $trxClean = ($Executed -eq $ExpectedExecuted -and $FailedInTrx -eq 0)
        if ($trxClean -and $BaseOutcome -eq "PASS") {
            $outcome = "INFRA_FAIL"
        } elseif ($trxClean -and $TestExit -ne 0) {
            $outcome = "INFRA_FAIL"
        }
    }

    return [ordered]@{
        outcome          = $outcome
        artifactSecondary = $secondaryNote
    }
}
