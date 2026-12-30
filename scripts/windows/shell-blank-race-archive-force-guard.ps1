# FORCE archive hook must verify GCM_SHELL_BLANK_RACE_ARTIFACT_DIR before returning forced error.
$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path

$files = @(
    "tests/GameClub.Shell.Windows.IntegrationTests/Wpf/ShellBlankRaceCiProofTests.cs",
    "tests/GameClub.Shell.Windows.IntegrationTests/Wpf/ShellPanelNavigationFailureTests.cs"
)

$patterns = @(
    '(?ms)GCM_SHELL_BLANK_RACE_TEST_FORCE_ARCHIVE_ERROR[\s\S]{0,400}GCM_SHELL_BLANK_RACE_ARTIFACT_DIR[\s\S]{0,220}IsNullOrWhiteSpace\(\$destRoot\)',
    '(?ms)GCM_SHELL_BLANK_RACE_TEST_FORCE_ARCHIVE_ERROR[\s\S]{0,400}GCM_SHELL_BLANK_RACE_ARTIFACT_DIR[\s\S]{0,220}string\.IsNullOrWhiteSpace\(destRoot\)'
)
foreach ($rel in $files) {
    $path = Join-Path $repoRoot $rel
    $content = [System.IO.File]::ReadAllText($path)
    $matched = $false
    foreach ($pattern in $patterns) {
        if ($content -match $pattern) {
            $matched = $true
            break
        }
    }

    if (-not $matched) {
        Write-Host "::error::$rel must read GCM_SHELL_BLANK_RACE_ARTIFACT_DIR before honoring FORCE archive error"
        exit 1
    }
}

Write-Host "SHELL-BLANK-RACE-ARCHIVE-FORCE-GUARD PASS"
exit 0
