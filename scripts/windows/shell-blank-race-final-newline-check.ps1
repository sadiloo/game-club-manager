$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
Set-Location $repoRoot

$baseRef = if ([string]::IsNullOrWhiteSpace($env:GCM_SHELL_RACE_NEWLINE_BASE_REF)) { "0af6267abfe993dccb9369e08ddf2e0fd16df162" } else { $env:GCM_SHELL_RACE_NEWLINE_BASE_REF }
$changed = @(git diff --name-only "${baseRef}...HEAD")
if ($changed.Count -lt 1) {
    Write-Host "SHELL-BLANK-RACE-NEWLINE-CHECK PASS files=0 (no diff)"
    exit 0
}

$skipSuffixes = @(".png", ".jpg", ".jpeg", ".gif", ".webp", ".ico", ".dll", ".exe", ".trx")
$missing = New-Object System.Collections.Generic.List[string]

foreach ($rel in ($changed | Sort-Object)) {
    if ([string]::IsNullOrWhiteSpace($rel)) {
        continue
    }

    $path = Join-Path $repoRoot $rel
    if (-not (Test-Path $path -PathType Leaf)) {
        continue
    }

    $skip = $false
    foreach ($s in $skipSuffixes) {
        if ($rel.EndsWith($s, [StringComparison]::OrdinalIgnoreCase)) {
            $skip = $true
            break
        }
    }

    if ($skip) {
        continue
    }

    $bytes = [System.IO.File]::ReadAllBytes($path)
    if ($bytes.Length -eq 0) {
        $missing.Add("$rel (empty file)") | Out-Null
        continue
    }

    if ($bytes[$bytes.Length - 1] -ne 0x0A) {
        $missing.Add($rel) | Out-Null
    }
}

if ($missing.Count -gt 0) {
    Write-Host "::error::touched files missing final newline (git diff ${baseRef}...HEAD):"
    $missing | ForEach-Object { Write-Host "  $_" }
    exit 1
}

Write-Host "SHELL-BLANK-RACE-NEWLINE-CHECK PASS files=$($changed.Count)"
exit 0
