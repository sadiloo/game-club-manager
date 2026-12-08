$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
Set-Location $repoRoot

$patterns = @(
    ".github/workflows/shell-blank-race.yml",
    ".github/workflows/shell-blank-race-checks.yml",
    "scripts/windows/shell-blank-race*.ps1",
    "tests/fixtures/shell-blank-race/*.trx",
    "tests/GameClub.Shell.Tests/ShellBlankRace*.cs",
    "tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj",
    "src/GameClub.Shell/Shell/ShellBlankRace*.cs"
)

$files = New-Object System.Collections.Generic.List[string]
foreach ($pattern in $patterns) {
    $resolved = Get-ChildItem -Path (Join-Path $repoRoot $pattern) -File -ErrorAction SilentlyContinue
    foreach ($f in $resolved) {
        if (-not $files.Contains($f.FullName)) {
            $files.Add($f.FullName) | Out-Null
        }
    }
}

$missing = New-Object System.Collections.Generic.List[string]
foreach ($path in ($files | Sort-Object)) {
    if (-not (Test-Path $path)) {
        continue
    }

    $bytes = [System.IO.File]::ReadAllBytes($path)
    if ($bytes.Length -eq 0) {
        $missing.Add("$path (empty file)") | Out-Null
        continue
    }

    if ($bytes[$bytes.Length - 1] -ne 0x0A) {
        $missing.Add($path) | Out-Null
    }
}

if ($missing.Count -gt 0) {
    Write-Host "::error::files missing final newline:"
    $missing | ForEach-Object { Write-Host "  $_" }
    exit 1
}

Write-Host "SHELL-BLANK-RACE-NEWLINE-CHECK PASS files=$($files.Count)"
exit 0
