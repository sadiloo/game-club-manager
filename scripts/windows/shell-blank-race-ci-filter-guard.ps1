# Behavioural guard: ci-shell filter must list WindowsShell tests and exclude CI proof tests.
$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
Set-Location $repoRoot
. (Join-Path $PSScriptRoot "ci-shell-integration-filter.ps1")

$racePs1 = [System.IO.File]::ReadAllText((Join-Path $repoRoot "scripts/windows/shell-blank-race.ps1"))
if ($racePs1 -match 'ShellBlankRaceCiProof') {
    Write-Host "::error::shell-blank-race.ps1 must not reference ShellBlankRaceCiProof in shard filters"
    exit 3
}

$proofScript = [System.IO.File]::ReadAllText((Join-Path $repoRoot "scripts/windows/shell-blank-race-ci-archive-proof.ps1"))
if ($proofScript -notmatch '\$env:GCM_SHELL_BLANK_RACE_ARTIFACT_DIR\s*=\s*\$artifactDir') {
    Write-Host "::error::ci-archive-proof.ps1 must set GCM_SHELL_BLANK_RACE_ARTIFACT_DIR before dotnet test"
    exit 4
}

$list = Invoke-CiShellIntegrationTestRun -RepoRoot $repoRoot -ListOnly
if ($list.ok) {
    $validation = Test-CiShellIntegrationFilterListResult -ListResult $list
    if (-not $validation.pass) {
        foreach ($err in $validation.errors) {
            Write-Host "::error::$err"
        }

        exit 1
    }

    Write-Host "SHELL-BLANK-RACE-CI-FILTER-GUARD PASS mode=vstest-list count=$($list.names.Count)"
    exit 0
}

Write-Host "SHELL-BLANK-RACE-CI-FILTER-GUARD vstest-list unavailable: $($list.reason) (toolingError=$($list.toolingError))"

if ($list.reason -match 'integration build failed') {
    Write-Host "::error::ci-filter-guard fail-closed on integration build failure (refuse stale metadata probe)"
    exit 5
}

$integrationProj = Get-CiShellIntegrationTestProject -RepoRoot $repoRoot
& dotnet build $integrationProj -c Release -f net48 -p:EnableWindowsTargeting=true --nologo 2>&1 | Out-Null
if ($LASTEXITCODE -ne 0) {
    Write-Host "::error::metadata probe requires successful integration build exit=$LASTEXITCODE"
    exit 5
}

$probeOutput = @(& dotnet test (Join-Path $repoRoot "tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj") `
    -c Release -f net10.0 --no-restore --nologo `
    --logger "console;verbosity=detailed" `
    --filter "FullyQualifiedName~ci_shell_integration_filter_metadata_probe" 2>&1)
$probeExit = $LASTEXITCODE
$probeText = $probeOutput | Out-String

if ($probeExit -ne 0) {
    Write-Host $probeText
    Write-Host "::error::metadata probe failed exit=$probeExit while vstest list failed: $($list.reason)"
    exit 2
}

if ($probeText -notmatch "CI-SHELL-FILTER-PROBE PASS") {
    Write-Host $probeText
    Write-Host "::error::metadata probe missing CI-SHELL-FILTER-PROBE PASS"
    exit 2
}

Write-Host "SHELL-BLANK-RACE-CI-FILTER-GUARD PASS mode=metadata-probe (linux/net48 list unavailable)"
exit 0
