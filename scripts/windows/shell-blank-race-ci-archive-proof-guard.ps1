$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path

$proofPath = Join-Path $repoRoot "scripts/windows/shell-blank-race-ci-archive-proof.ps1"
$proofText = [System.IO.File]::ReadAllText($proofPath)
if ($proofText -notmatch 'shell-blank-race-ci-archive-proof-validate\.ps1') {
    Write-Host "::error::ci-archive-proof.ps1 must delegate assert+archive trx checks to shell-blank-race-ci-archive-proof-validate.ps1"
    exit 1
}

$failTrx = Join-Path $repoRoot "tests/fixtures/shell-blank-race/vstest-single-fail.trx"
if (-not (Test-Path $failTrx)) {
    Write-Host "::error::missing fixture vstest-single-fail.trx"
    exit 2
}

$tempTrx = Join-Path ([IO.Path]::GetTempPath()) ("gcm-proof-guard-" + [Guid]::NewGuid().ToString("N") + ".trx")
try {
    $trxText = [System.IO.File]::ReadAllText($failTrx) -replace 'SHELL-BLANK-RACE-FIXTURE-FAIL', 'SHELL-BLANK-RACE-PRIMARY-ASSERT'
    [System.IO.File]::WriteAllText($tempTrx, $trxText)
}
catch {
    Write-Host "::error::failed preparing archive proof guard trx: $_"
    exit 2
}

$consoleText = "SHELL-BLANK-RACE-ARTIFACT-NOTE: missing logs dir" + [Environment]::NewLine
& (Join-Path $PSScriptRoot "shell-blank-race-ci-archive-proof-validate.ps1") `
    -TrxPath $tempTrx `
    -ConsoleText $consoleText `
    -ClassifyOutcome "TEST_FAIL" `
    -ClassifySecondary "missing logs"
if ($LASTEXITCODE -ne 0) {
    Write-Host "::error::archive proof validate fail-trx fixture must pass exit 0 got $LASTEXITCODE"
    exit 3
}

$passTrx = Join-Path $repoRoot "tests/fixtures/shell-blank-race/vstest-single-pass.trx"
& (Join-Path $PSScriptRoot "shell-blank-race-ci-archive-proof-validate.ps1") `
    -TrxPath $passTrx `
    -ConsoleText $consoleText `
    -ClassifyOutcome "TEST_FAIL" `
    -ClassifySecondary "missing logs"
if ($LASTEXITCODE -eq 0) {
    Write-Host "::error::archive proof validate must reject pass-trx fixture"
    exit 4
}

$lenientTrx = Join-Path ([IO.Path]::GetTempPath()) ("gcm-proof-guard-lenient-" + [Guid]::NewGuid().ToString("N") + ".trx")
try {
    $lenientText = [System.IO.File]::ReadAllText($failTrx) `
        -replace 'SHELL-BLANK-RACE-FIXTURE-FAIL', 'SHELL-BLANK-RACE-PRIMARY-ASSERT' `
        -replace 'outcome="Failed"', 'outcome="Passed"'
    [System.IO.File]::WriteAllText($lenientTrx, $lenientText)
    & (Join-Path $PSScriptRoot "shell-blank-race-ci-archive-proof-validate.ps1") `
        -TrxPath $lenientTrx `
        -ConsoleText $consoleText `
        -ClassifyOutcome "TEST_FAIL" `
        -ClassifySecondary "missing logs"
    if ($LASTEXITCODE -eq 0) {
        Write-Host "::error::archive proof validate must reject Passed trx containing PRIMARY assert"
        exit 5
    }
}
finally {
    Remove-Item -Force $lenientTrx -ErrorAction SilentlyContinue
}

$noNoteConsole = "SHELL-BLANK-RACE-PRIMARY-ASSERT only" + [Environment]::NewLine
& (Join-Path $PSScriptRoot "shell-blank-race-ci-archive-proof-validate.ps1") `
    -TrxPath $tempTrx `
    -ConsoleText $noNoteConsole `
    -ClassifyOutcome "TEST_FAIL" `
    -ClassifySecondary "missing logs"
if ($LASTEXITCODE -eq 0) {
    Write-Host "::error::archive proof validate must reject trx/console missing archive NOTE"
    exit 7
}

$noPrimaryTrx = Join-Path ([IO.Path]::GetTempPath()) ("gcm-proof-guard-noprimary-" + [Guid]::NewGuid().ToString("N") + ".trx")
try {
    $noPrimaryText = [System.IO.File]::ReadAllText($failTrx) -replace 'SHELL-BLANK-RACE-FIXTURE-FAIL', 'SHELL-BLANK-RACE-FIXTURE-NO-PRIMARY'
    [System.IO.File]::WriteAllText($noPrimaryTrx, $noPrimaryText)
    & (Join-Path $PSScriptRoot "shell-blank-race-ci-archive-proof-validate.ps1") `
        -TrxPath $noPrimaryTrx `
        -ConsoleText $consoleText `
        -ClassifyOutcome "TEST_FAIL" `
        -ClassifySecondary "missing logs"
    if ($LASTEXITCODE -eq 0) {
        Write-Host "::error::archive proof validate must reject Failed trx missing PRIMARY assert"
        exit 6
    }
}
finally {
    Remove-Item -Force $noPrimaryTrx -ErrorAction SilentlyContinue
}

Remove-Item -Force $tempTrx -ErrorAction SilentlyContinue
Write-Host "SHELL-BLANK-RACE-CI-ARCHIVE-PROOF-GUARD PASS"
exit 0
