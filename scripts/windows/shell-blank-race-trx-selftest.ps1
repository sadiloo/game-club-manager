# Proves namespaced TRX requires local-name(); legacy //Counters finds no Counters on VSTest output.
$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
. (Join-Path $PSScriptRoot "shell-blank-race-trx.ps1")

$fixture = Join-Path $repoRoot "tests/fixtures/shell-blank-race/vstest-shell-blank-race.trx"
if (-not (Test-Path $fixture)) {
    Write-Host "::error::missing fixture $fixture"
    exit 2
}

$legacy = Get-ShellBlankRaceTrxCounters -TrxPath $fixture -UseLegacyXPath
$modern = Get-ShellBlankRaceTrxCounters -TrxPath $fixture

$legacyExecuted = if ($null -eq $legacy) { 0 } else { [int]$legacy.executed }
$modernExecuted = if ($null -eq $modern) { -1 } else { [int]$modern.executed }

Write-Host "TRX-SELFTEST fixture=$(Split-Path -Leaf $fixture) legacyExecuted=$legacyExecuted modernExecuted=$modernExecuted"

if ($legacyExecuted -ne 0) {
    Write-Host "::error::expected legacy //Counters effective executed=0 on namespaced TRX, got $legacyExecuted"
    exit 1
}

if ($modernExecuted -lt 1) {
    Write-Host "::error::expected local-name() Counters executed>=1, got $modernExecuted"
    exit 1
}

$viaHelper = Get-ShellBlankRaceTrxExecutedCount -TrxPath $fixture
if ($viaHelper -ne $modernExecuted) {
    Write-Host "::error::Get-ShellBlankRaceTrxExecutedCount expected $modernExecuted got $viaHelper"
    exit 1
}

$failFixture = Join-Path $repoRoot "tests/fixtures/shell-blank-race/vstest-single-fail.trx"
$detail = Get-ShellBlankRaceTrxFirstUnitTestDetail -TrxPath $failFixture
if ($null -eq $detail -or $detail.outcome -ne "Failed") {
    Write-Host "::error::Get-ShellBlankRaceTrxFirstUnitTestDetail expected Failed on fail fixture"
    exit 1
}

if ($detail.errorMessage -notmatch "SHELL-BLANK-RACE-FIXTURE-FAIL") {
    Write-Host "::error::trx ErrorInfo message missing fixture fail marker"
    exit 1
}

Write-Host "TRX-SELFTEST PASS executed=$modernExecuted fail_outcome=$($detail.outcome)"
exit 0
