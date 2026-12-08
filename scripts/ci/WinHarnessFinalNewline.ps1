# Final-newline gate for harness PR diffs (R7 blocker 8).
$ErrorActionPreference = "Stop"

function Test-CiHarnessTextFileEndsWithNewline {
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) { return $false }
    $bytes = [System.IO.File]::ReadAllBytes($Path)
    if ($bytes.Length -eq 0) { return $true }
    $last = $bytes[$bytes.Length - 1]
    return ($last -eq 10 -or $last -eq 13)
}

function Test-CiHarnessPrDiffPathsEndWithNewline {
    param(
        [string]$RepoRoot,
        [string]$MergeBaseCommit
    )
    $names = @(git -C $RepoRoot diff --name-only "${MergeBaseCommit}...HEAD" 2>$null)
    foreach ($rel in $names) {
        if ([string]::IsNullOrWhiteSpace($rel)) { continue }
        $full = Join-Path $RepoRoot $rel
        if (-not (Test-Path -LiteralPath $full -PathType Leaf)) { continue }
        $ext = [IO.Path]::GetExtension($full).ToLowerInvariant()
        $binaryExt = @('.png', '.jpg', '.jpeg', '.gif', '.ico', '.zip', '.bundle', '.tgz', '.pdf')
        if ($binaryExt -contains $ext) { continue }
        if (-not (Test-CiHarnessTextFileEndsWithNewline -Path $full)) {
            throw "CI_FINAL_NEWLINE missing path=$rel"
        }
    }
    return $true
}
