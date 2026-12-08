# Static guards: CI filters must never select ShellBlankRaceCiProof tests.
$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path

$ciShellPath = if (-not [string]::IsNullOrWhiteSpace($env:GCM_SHELL_RACE_CI_SHELL_GUARD_PATH)) {
    $env:GCM_SHELL_RACE_CI_SHELL_GUARD_PATH
} else {
    (Join-Path $repoRoot "scripts/windows/ci-shell.ps1")
}

$ciShell = [System.IO.File]::ReadAllText($ciShellPath)
if ($ciShell -notmatch 'Category=WindowsShell&Category!=ShellBlankRaceCiProof') {
    Write-Host "::error::ci-shell.ps1 must exclude Category=ShellBlankRaceCiProof from the WindowsShell filter"
    exit 1
}

if ($ciShell -match '--filter\s+"Category=WindowsShell"\s*`') {
    Write-Host "::error::ci-shell.ps1 WindowsShell filter must exclude ShellBlankRaceCiProof"
    exit 2
}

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

$beforeTest = ($proofScript -split '& dotnet test')[0]
if ($beforeTest -notmatch 'GCM_SHELL_BLANK_RACE_ARTIFACT_DIR') {
    Write-Host "::error::ci-archive-proof.ps1 must assign artifact dir env before dotnet test"
    exit 5
}

$integrationDir = Join-Path $repoRoot "tests/GameClub.Shell.Windows.IntegrationTests/Wpf"
$proofClassPath = Join-Path $integrationDir "ShellBlankRaceCiProofTests.cs"
if (-not (Test-Path $proofClassPath)) {
    Write-Host "::error::missing ShellBlankRaceCiProofTests.cs dedicated proof class"
    exit 6
}

$proofClassText = [System.IO.File]::ReadAllText($proofClassPath)
if ($proofClassText -match '\[Trait\("Category",\s*"WindowsShell"\)\]') {
    Write-Host "::error::ShellBlankRaceCiProofTests must not declare Category=WindowsShell"
    exit 7
}

if ($proofClassText -notmatch '\[Trait\("Category",\s*"ShellBlankRaceCiProof"\)\]') {
    Write-Host "::error::ShellBlankRaceCiProofTests must declare Category=ShellBlankRaceCiProof on the class"
    exit 8
}

if ($proofClassText -notmatch 'shell_blank_race_ci_proof_primary_assert_with_archive_note') {
    Write-Host "::error::ShellBlankRaceCiProofTests must host the primary assert proof test"
    exit 9
}

$navPath = Join-Path $integrationDir "ShellPanelNavigationFailureTests.cs"
$navText = [System.IO.File]::ReadAllText($navPath)
if ($navText -match 'shell_blank_race_ci_proof_primary_assert_with_archive_note') {
    Write-Host "::error::proof test must not remain in ShellPanelNavigationFailureTests (WindowsShell class trait inheritance)"
    exit 10
}

foreach ($archiveHost in @($navPath, $proofClassPath)) {
    $archiveText = [System.IO.File]::ReadAllText($archiveHost)
    if ($archiveText -notmatch '(?ms)GCM_SHELL_BLANK_RACE_TEST_FORCE_ARCHIVE_ERROR.*?GCM_SHELL_BLANK_RACE_ARTIFACT_DIR.*?return testForce') {
        Write-Host "::error::$([IO.Path]::GetFileName($archiveHost)) FORCE archive path must read artifact dir before returning testForce"
        exit 11
    }
}

Write-Host "SHELL-BLANK-RACE-CI-FILTER-GUARD PASS"
exit 0
