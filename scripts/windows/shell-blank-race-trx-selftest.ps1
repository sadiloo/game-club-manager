# Proves namespaced TRX requires local-name(); legacy //Counters returns no counters on real VSTest output.
$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
. (Join-Path $PSScriptRoot "shell-blank-race-trx.ps1")

$fixture = Join-Path $repoRoot "tests/fixtures/shell-blank-race/three-executed.trx"
if (-not (Test-Path $fixture)) {
    Write-Host "::error::missing fixture $fixture"
    exit 2
}

$legacy = Get-ShellBlankRaceTrxCounters -TrxPath $fixture -UseLegacyXPath
$modern = Get-ShellBlankRaceTrxCounters -TrxPath $fixture

$legacyExecuted = if ($null -eq $legacy) { -1 } else { $legacy.executed }
$modernExecuted = if ($null -eq $modern) { -1 } else { $modern.executed }

Write-Host "TRX-SELFTEST fixture=$(Split-Path -Leaf $fixture) legacyExecuted=$legacyExecuted modernExecuted=$modernExecuted"

if ($legacyExecuted -ne 0) {
    Write-Host "::error::expected legacy //Counters to find 0 executed on namespaced TRX, got $legacyExecuted"
    exit 1
}

if ($modernExecuted -ne 3) {
    Write-Host "::error::expected local-name() Counters executed=3, got $modernExecuted"
    exit 1
}

if ((Get-ShellBlankRaceTrxExecutedCount -TrxPath $fixture) -ne 3) {
    Write-Host "::error::Get-ShellBlankRaceTrxExecutedCount expected 3"
    exit 1
}

Write-Host "TRX-SELFTEST PASS"
exit 0
