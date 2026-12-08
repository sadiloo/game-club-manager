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

Write-Host "TRX-SELFTEST PASS executed=$modernExecuted"
exit 0
