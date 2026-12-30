# Final-newline gate for harness PR diffs (fail-closed).
$ErrorActionPreference = "Stop"
if (-not (Get-Command -Name Get-CiHarnessPrMergeBaseCommit -ErrorAction SilentlyContinue)) {
    . (Join-Path $PSScriptRoot 'WinHarnessMergeBase.ps1')
}

function Test-CiHarnessTextFileEndsWithNewline {
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) { return $false }
    $bytes = [System.IO.File]::ReadAllBytes($Path)
    if ($bytes.Length -eq 0) { return $true }
    $last = $bytes[$bytes.Length - 1]
    return ($last -eq 10 -or $last -eq 13)
}

function Test-CiHarnessGitObjectExists {
    param(
        [string]$RepoRoot,
        [string]$Objectish
    )
    & git -C $RepoRoot rev-parse --verify --quiet "${Objectish}^{commit}" 1>$null 2>$null
    return ($LASTEXITCODE -eq 0)
}

function Test-CiHarnessPrDiffPathsEndWithNewline {
    param(
        [string]$RepoRoot,
        [string]$MergeBaseCommit = (Get-CiHarnessPrMergeBaseCommit)
    )
    if ([string]::IsNullOrWhiteSpace($MergeBaseCommit)) {
        throw 'CI_FINAL_NEWLINE merge base commit required'
    }
    if (-not (Test-CiHarnessGitObjectExists -RepoRoot $RepoRoot -Objectish $MergeBaseCommit)) {
        throw "CI_FINAL_NEWLINE merge base missing commit=$MergeBaseCommit"
    }
    $names = @(git -C $RepoRoot diff --name-only --diff-filter=d "${MergeBaseCommit}...HEAD" 2>&1)
            if ($LASTEXITCODE -ne 0) {
                throw "CI_FINAL_NEWLINE git diff failed rc=$LASTEXITCODE"
            }
    if ($names.Count -eq 0) {
        throw 'CI_FINAL_NEWLINE empty diff file list'
    }
    foreach ($rel in $names) {
        if ([string]::IsNullOrWhiteSpace($rel)) { continue }
        $full = Join-Path $RepoRoot $rel
        if (-not (Test-Path -LiteralPath $full -PathType Leaf)) { continue }
        $numstat = git -C $RepoRoot diff --numstat "${MergeBaseCommit}...HEAD" -- "$rel" 2>&1
        if ($LASTEXITCODE -ne 0) {
            throw "CI_FINAL_NEWLINE git diff numstat failed path=$rel rc=$LASTEXITCODE"
        }
        $line = ($numstat | Select-Object -First 1)
        if ($line -match '^-\s+-\s+') { continue }
        # CI-059a-1: pinned brand SVGs are copied byte-for-byte and end at </svg> with no trailing LF.
        $relNorm = $rel -replace '\\', '/'
        if ($relNorm -like 'src/GameClub.Server/wwwroot/operator/brand/*.svg') { continue }
        if (-not (Test-CiHarnessTextFileEndsWithNewline -Path $full)) {
            throw "CI_FINAL_NEWLINE missing path=$rel"
        }
    }
    return $true
}
