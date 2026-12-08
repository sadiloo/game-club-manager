param(
    [Parameter(Mandatory = $true)]
    [string] $TrxPath,
    [Parameter(Mandatory = $true)]
    [string] $ConsoleText,
    [Parameter(Mandatory = $true)]
    [string] $ClassifyOutcome,
    [Parameter(Mandatory = $true)]
    [string] $ClassifySecondary
)

$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "shell-blank-race-trx.ps1")

$assertTrx = Get-ShellBlankRaceTrxFirstUnitTestDetail -TrxPath $TrxPath
if ($null -eq $assertTrx) {
    Write-Host "::error::assert-plus-archive: missing trx UnitTestResult"
    exit 5
}

if ($assertTrx.outcome -ne "Failed") {
    Write-Host "::error::assert-plus-archive: trx outcome must be Failed, got $($assertTrx.outcome)"
    exit 6
}

if ($assertTrx.errorMessage -notmatch 'SHELL-BLANK-RACE-PRIMARY-ASSERT') {
    Write-Host "::error::assert-plus-archive: trx ErrorInfo must contain SHELL-BLANK-RACE-PRIMARY-ASSERT"
    exit 7
}

$noteHaystack = $assertTrx.combinedText + "`n" + $ConsoleText
if ($noteHaystack -notmatch 'SHELL-BLANK-RACE-ARTIFACT-NOTE:') {
    Write-Host "::error::assert-plus-archive: trx/console missing archive NOTE"
    exit 8
}

if ($ClassifyOutcome -ne "TEST_FAIL") {
    Write-Host "::error::assert-plus-archive proof failed outcome=$ClassifyOutcome"
    exit 9
}

if ($ClassifySecondary -notmatch "missing logs") {
    Write-Host "::error::assert-plus-archive missing secondary archive note"
    exit 10
}

exit 0
