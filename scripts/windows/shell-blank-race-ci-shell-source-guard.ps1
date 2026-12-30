# Behavioural guard: ci-shell.ps1 must route integration tests through the shared filter helper.
$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
$ciShellPath = Join-Path $repoRoot "scripts/windows/ci-shell.ps1"
$text = [System.IO.File]::ReadAllText($ciShellPath)

if ($text -match "--filter\s+[`"']Category=WindowsShell") {
    Write-Host "::error::ci-shell.ps1 must not use a literal Category=WindowsShell --filter"
    exit 1
}

if ($text -notmatch 'Invoke-CiShellIntegrationTestRun') {
    Write-Host "::error::ci-shell.ps1 must invoke integration tests via Invoke-CiShellIntegrationTestRun"
    exit 2
}

$tokens = $null
$errors = $null
[void][System.Management.Automation.Language.Parser]::ParseFile($ciShellPath, [ref]$tokens, [ref]$errors)
if ($errors.Count -gt 0) {
    Write-Host "::error::failed to parse ci-shell.ps1"
    exit 3
}

Write-Host "SHELL-BLANK-RACE-CI-SHELL-SOURCE-GUARD PASS"
exit 0
