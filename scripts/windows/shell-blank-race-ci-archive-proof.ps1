# Windows CI proof for archive INFRA vs assert+archive NOTE (run from shell-blank-race-checks workflow).
$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
Set-Location $repoRoot

$trxDir = Join-Path $repoRoot "artifacts/shell-blank-race-ci-proof/trx"
$artifactRoot = Join-Path $repoRoot "artifacts/shell-blank-race-ci-proof/artifact-dirs"
New-Item -ItemType Directory -Force -Path $trxDir | Out-Null
New-Item -ItemType Directory -Force -Path $artifactRoot | Out-Null

function Invoke-ArchiveProofTest {
    param(
        [string] $Filter,
        [string] $Label
    )

    $trxPath = Join-Path $trxDir "$Label.trx"
    $consolePath = Join-Path $trxDir "$Label-console.log"
    $artifactDir = Join-Path $artifactRoot $Label
    if (Test-Path $artifactDir) {
        Remove-Item -Recurse -Force $artifactDir
    }

    New-Item -ItemType Directory -Force -Path $artifactDir | Out-Null
    $env:GCM_SHELL_BLANK_RACE_ARTIFACT_DIR = $artifactDir

    & dotnet build tests/GameClub.Shell.Windows.IntegrationTests/GameClub.Shell.Windows.IntegrationTests.csproj `
        -c Release -f net48 -p:EnableWindowsTargeting=true --nologo
    if ($LASTEXITCODE -ne 0) {
        throw "build integration tests failed"
    }

    $output = & dotnet test tests/GameClub.Shell.Windows.IntegrationTests/GameClub.Shell.Windows.IntegrationTests.csproj `
        -c Release -f net48 --no-build --nologo `
        --filter $Filter `
        --logger "console;verbosity=detailed" `
        --logger "trx;LogFileName=$trxPath" 2>&1
    $output | Set-Content -Path $consolePath -Encoding UTF8
    $testExit = $LASTEXITCODE
    $consoleText = $output | Out-String

    $classifyJson = & (Join-Path $PSScriptRoot "shell-blank-race-classify-test-run.ps1") `
        -TrxPath $trxPath -TestExit $testExit -ExpectedExecuted 1 -ConsoleText $consoleText
    $classify = $classifyJson | ConvertFrom-Json

    return [ordered]@{
        label             = $Label
        filter            = $Filter
        testExit          = $testExit
        outcome           = [string]$classify.outcome
        artifactSecondary = $classify.artifactSecondary
        consoleText       = $consoleText
        consolePath       = $consolePath
        trxPath           = $trxPath
        artifactDir       = $artifactDir
    }
}

$archiveOnly = Invoke-ArchiveProofTest `
    -Filter "FullyQualifiedName~shell_blank_race_ci_archive_only_emits_infra_marker" `
    -Label "archive-only"
$assertPrimary = Invoke-ArchiveProofTest `
    -Filter "FullyQualifiedName~shell_blank_race_ci_proof_primary_assert_with_archive_note" `
    -Label "assert-plus-archive"

Write-Host "SHELL-BLANK-RACE-CI-PROOF archive-only testExit=$($archiveOnly.testExit) outcome=$($archiveOnly.outcome) (expected testExit=0 INFRA_FAIL)"
Write-Host "SHELL-BLANK-RACE-CI-PROOF assert-plus-archive testExit=$($assertPrimary.testExit) outcome=$($assertPrimary.outcome) secondary=$($assertPrimary.artifactSecondary) (expected testExit!=0 TEST_FAIL)"

if ($archiveOnly.testExit -ne 0) {
    Write-Host "::error::archive-only: expected vstest exit 0 (Passed), got $($archiveOnly.testExit)"
    exit 1
}

if ($archiveOnly.consoleText -notmatch 'SHELL-BLANK-RACE-ARTIFACT-INFRA:') {
    Write-Host "::error::archive-only: console missing SHELL-BLANK-RACE-ARTIFACT-INFRA marker"
    exit 2
}

if ($archiveOnly.outcome -ne "INFRA_FAIL") {
    Write-Host "::error::archive-only proof failed outcome=$($archiveOnly.outcome)"
    exit 3
}

if ($assertPrimary.testExit -eq 0) {
    Write-Host "::error::assert-plus-archive: expected vstest failure exit, got 0"
    exit 4
}

. (Join-Path $PSScriptRoot "shell-blank-race-trx.ps1")
$assertTrx = Get-ShellBlankRaceTrxFirstUnitTestDetail -TrxPath $assertPrimary.trxPath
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

$noteHaystack = $assertTrx.combinedText + "`n" + $assertPrimary.consoleText
if ($noteHaystack -notmatch 'SHELL-BLANK-RACE-ARTIFACT-NOTE:') {
    Write-Host "::error::assert-plus-archive: trx/console missing archive NOTE"
    exit 8
}

if ($assertPrimary.outcome -ne "TEST_FAIL") {
    Write-Host "::error::assert-plus-archive proof failed outcome=$($assertPrimary.outcome)"
    exit 9
}

if ($assertPrimary.artifactSecondary -notmatch "missing logs") {
    Write-Host "::error::assert-plus-archive missing secondary archive note"
    exit 10
}

exit 0

