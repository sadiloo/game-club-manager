$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
$checksPath = if ([string]::IsNullOrWhiteSpace($env:GCM_SHELL_RACE_CHECKS_YAML)) {
    Join-Path $repoRoot ".github/workflows/shell-blank-race-checks.yml"
} else {
    $env:GCM_SHELL_RACE_CHECKS_YAML
}
$checks = Get-Content -Path $checksPath -Raw

$pathsMatch = [regex]::Match($checks, '(?ms)pull_request:\s*\r?\n\s*paths:\s*\r?\n((?:\s+-\s[^\r\n]*\r?\n)+)')
if (-not $pathsMatch.Success) {
    Write-Host "::error::shell-blank-race-checks.yml missing pull_request paths list"
    exit 2
}

$pathsBlock = $pathsMatch.Groups[1].Value

$required = @(
    "scripts/windows/shell-blank-race*.ps1",
    "scripts/windows/ci-shell.ps1",
    "scripts/windows/ci-shell-integration-filter.ps1",
    ".github/workflows/shell-blank-race.yml",
    "tests/GameClub.Shell.Windows.IntegrationTests/Wpf/ShellPanelNavigationFailureTests.cs",
    "tests/GameClub.Shell.Windows.IntegrationTests/Wpf/ShellBlankRaceCiProofTests.cs",
    "src/GameClub.Shell/MainWindow.xaml.cs",
    "src/GameClub.Shell/Shell/ShellBlankRace*.cs"
)

$missing = New-Object System.Collections.Generic.List[string]
foreach ($entry in $required) {
    if ($pathsBlock -notmatch [regex]::Escape($entry)) {
        $missing.Add($entry) | Out-Null
    }
}

if ($missing.Count -gt 0) {
    Write-Host "::error::shell-blank-race-checks.yml paths filter missing: $($missing -join ', ')"
    exit 1
}

Write-Host "SHELL-BLANK-RACE-PR-PATHS-GUARD PASS"
exit 0

