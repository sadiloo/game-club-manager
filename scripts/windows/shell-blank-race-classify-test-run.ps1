param(
    [Parameter(Mandatory = $true)]
    [string] $TrxPath,
    [Parameter(Mandatory = $true)]
    [int] $TestExit,
    [Parameter(Mandatory = $true)]
    [int] $ExpectedExecuted,
    [string] $ConsoleText = ""
)

$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "shell-blank-race-trx.ps1")
. (Join-Path $PSScriptRoot "shell-blank-race-outcome.ps1")

$executed = Get-ShellBlankRaceTrxExecutedCount -TrxPath $TrxPath
$counters = Get-ShellBlankRaceTrxCounters -TrxPath $TrxPath
$failedInTrx = if ($null -eq $counters) { -1 } else { [int]$counters.failed }
$baseOutcome = Get-ShellBlankRaceRunOutcome -Executed $executed -ExpectedExecuted $ExpectedExecuted -FailedInTrx $failedInTrx -TestExit $TestExit
$resolved = Resolve-ShellBlankRaceFinalOutcome -BaseOutcome $baseOutcome -Executed $executed -ExpectedExecuted $ExpectedExecuted -FailedInTrx $failedInTrx -TestExit $TestExit -ConsoleText $ConsoleText
$resolved | ConvertTo-Json -Compress
