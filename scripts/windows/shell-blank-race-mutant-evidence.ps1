# Regenerate mutant evidence (2e–2i suite + gate) on current tree.
param(
    [string] $RepoRoot = "",
    [string] $LogPath = ""
)

$ErrorActionPreference = "Stop"
if ([string]::IsNullOrWhiteSpace($RepoRoot)) {
    $RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
}

if ([string]::IsNullOrWhiteSpace($LogPath)) {
    $LogPath = Join-Path $RepoRoot "artifacts/shell-blank-race/mutant-evidence.log"
}

$logDir = Split-Path $LogPath -Parent
New-Item -ItemType Directory -Force -Path $logDir | Out-Null

$tree = (git -C $RepoRoot rev-parse HEAD^{tree})
$head = (git -C $RepoRoot rev-parse HEAD)
$header = "tree=$tree head=$head started=$(Get-Date -Format o)"
Set-Content -Path $LogPath -Value $header -Encoding UTF8

function Invoke-EvidenceStep {
    param([string] $Label, [scriptblock] $Block)

    Add-Content -Path $LogPath -Value "" -Encoding UTF8
    Add-Content -Path $LogPath -Value "=== $Label ===" -Encoding UTF8
    & $Block 2>&1 | Tee-Object -FilePath $LogPath -Append | Out-Null
    Add-Content -Path $LogPath -Value "exit=$LASTEXITCODE" -Encoding UTF8
    if ($LASTEXITCODE -ne 0) {
        throw "$Label failed exit=$LASTEXITCODE"
    }
}

Set-Location $RepoRoot
$env:GITHUB_ACTIONS = "true"
$env:GCM_SHELL_RACE_REPO_ROOT = $RepoRoot

Invoke-EvidenceStep -Label "contract-tests" {
    & pwsh -NoProfile -File (Join-Path $RepoRoot "scripts/windows/shell-blank-race-contract-tests.ps1")
}

Write-Host "SHELL-BLANK-RACE-MUTANT-EVIDENCE PASS log=$LogPath tree=$tree"
exit 0
