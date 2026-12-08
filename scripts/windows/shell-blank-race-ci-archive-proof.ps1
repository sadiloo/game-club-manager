# Windows CI proof for archive INFRA vs assert+archive NOTE (run from shell-blank-race-checks workflow).
$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
Set-Location $repoRoot

$trxDir = Join-Path $repoRoot "artifacts/shell-blank-race-ci-proof/trx"
New-Item -ItemType Directory -Force -Path $trxDir | Out-Null

function Invoke-ArchiveProofTest {
    param(
        [string] $Filter,
        [string] $Label
    )

    $trxPath = Join-Path $trxDir "$Label.trx"
    $consolePath = Join-Path $trxDir "$Label-console.log"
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
        label           = $Label
        filter          = $Filter
        testExit        = $testExit
        outcome         = [string]$classify.outcome
        artifactSecondary = $classify.artifactSecondary
        consolePath     = $consolePath
        trxPath         = $trxPath
    }
}

$archiveOnly = Invoke-ArchiveProofTest -Filter "FullyQualifiedName~shell_blank_race_ci_archive_only_emits_infra_marker" -Label "archive-only"
$assertPrimary = Invoke-ArchiveProofTest -Filter "FullyQualifiedName~shell_blank_race_ci_primary_assert_stays_primary" -Label "assert-plus-archive"

Write-Host "SHELL-BLANK-RACE-CI-PROOF archive-only testExit=$($archiveOnly.testExit) outcome=$($archiveOnly.outcome) (expected INFRA_FAIL)"
Write-Host "SHELL-BLANK-RACE-CI-PROOF assert-plus-archive testExit=$($assertPrimary.testExit) outcome=$($assertPrimary.outcome) secondary=$($assertPrimary.artifactSecondary) (expected TEST_FAIL)"

if ($archiveOnly.outcome -ne "INFRA_FAIL") {
    Write-Host "::error::archive-only proof failed outcome=$($archiveOnly.outcome)"
    exit 1
}

if ($assertPrimary.outcome -ne "TEST_FAIL") {
    Write-Host "::error::assert-plus-archive proof failed outcome=$($assertPrimary.outcome)"
    exit 2
}

if ($assertPrimary.artifactSecondary -notmatch "missing logs") {
    Write-Host "::error::assert-plus-archive missing secondary archive note"
    exit 3
}

exit 0