# Final-newline gate for harness PR diffs (fail-closed).
$ErrorActionPreference = "Stop"
if (-not (Get-Command -Name Get-CiHarnessPrMergeBaseCommit -ErrorAction SilentlyContinue)) {
    . (Join-Path $PSScriptRoot 'WinHarnessMergeBase.ps1')
}

$script:CiHarnessFinalNewlineSkipSuffixes = @(
    ".png", ".jpg", ".jpeg", ".gif", ".webp", ".ico", ".dll", ".exe", ".trx",
    ".woff", ".woff2", ".ttf", ".otf", ".eot"
)

function Test-CiHarnessFinalNewlineSkipBinary {
    param([byte[]] $Bytes)

    if ($Bytes.Length -ge 4) {
        $sig = [System.Text.Encoding]::ASCII.GetString($Bytes, 0, 4)
        if ($sig -eq "wOF2" -or $sig -eq "wOFF" -or $sig -eq "OTTO") {
            return $true
        }

        if ($Bytes[0] -eq 0 -and $Bytes[1] -eq 1 -and $Bytes[2] -eq 0 -and $Bytes[3] -eq 0) {
            return $true
        }
    }

    foreach ($b in $Bytes) {
        if ($b -eq 0) {
            return $true
        }
    }

    return $false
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
        if ($relNorm -match '(?i)packages\.lock\.json$') { continue }
        $skipExt = $false
        foreach ($s in $script:CiHarnessFinalNewlineSkipSuffixes) {
            if ($relNorm.EndsWith($s, [StringComparison]::OrdinalIgnoreCase)) {
                $skipExt = $true
                break
            }
        }
        if ($skipExt) { continue }
        $bytes = [System.IO.File]::ReadAllBytes($full)
        if (Test-CiHarnessFinalNewlineSkipBinary -Bytes $bytes) { continue }
        if (-not (Test-CiHarnessTextFileEndsWithNewline -Path $full)) {
            throw "CI_FINAL_NEWLINE missing path=$rel"
        }
    }
    return $true
}
