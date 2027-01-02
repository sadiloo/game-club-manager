param(
    [string] $RepoRootParam = "",
    [string] $BaseRefParam = ""
)

$ErrorActionPreference = "Stop"
if ($env:GITHUB_ACTIONS -eq "true" -or $env:GITHUB_ACTIONS -eq "True") {
    if (-not [string]::IsNullOrWhiteSpace($env:GCM_SHELL_RACE_NEWLINE_REPO_ROOT)) {
        Write-Host "::error::shell-blank-race newline check: GCM_SHELL_RACE_NEWLINE_REPO_ROOT is not allowed in CI"
        exit 1
    }

    if (-not [string]::IsNullOrWhiteSpace($env:GCM_SHELL_RACE_NEWLINE_BASE_REF)) {
        Write-Host "::error::shell-blank-race newline check: GCM_SHELL_RACE_NEWLINE_BASE_REF is not allowed in CI"
        exit 1
    }

    if (-not [string]::IsNullOrWhiteSpace($RepoRootParam)) {
        Write-Host "::error::shell-blank-race newline check: -RepoRootParam is not allowed in CI"
        exit 1
    }

    if (-not [string]::IsNullOrWhiteSpace($BaseRefParam)) {
        Write-Host "::error::shell-blank-race newline check: -BaseRefParam is not allowed in CI"
        exit 1
    }
}

$repoRoot = if (-not [string]::IsNullOrWhiteSpace($RepoRootParam)) {
    (Resolve-Path $RepoRootParam).Path
} elseif (-not [string]::IsNullOrWhiteSpace($env:GCM_SHELL_RACE_NEWLINE_REPO_ROOT)) {
    (Resolve-Path $env:GCM_SHELL_RACE_NEWLINE_REPO_ROOT).Path
} else {
    (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
}
Set-Location $repoRoot

$defaultBase = "0af6267abfe993dccb9369e08ddf2e0fd16df162"
$baseRef = if (-not [string]::IsNullOrWhiteSpace($BaseRefParam)) {
    $BaseRefParam
} elseif (-not [string]::IsNullOrWhiteSpace($env:GCM_SHELL_RACE_NEWLINE_BASE_REF)) {
    $env:GCM_SHELL_RACE_NEWLINE_BASE_REF
} else {
    $defaultBase
}

git rev-parse --verify "${baseRef}^{commit}" 1>$null 2>$null
if ($LASTEXITCODE -ne 0) {
    Write-Host "::error::shell-blank-race newline check: cannot resolve base commit ${baseRef}"
    exit 1
}

$diffLines = @(git diff --name-only "${baseRef}...HEAD" 2>&1)
if ($LASTEXITCODE -ne 0) {
    Write-Host "::error::git diff --name-only ${baseRef}...HEAD failed (shallow checkout?):"
    $diffLines | ForEach-Object { Write-Host $_ }
    exit 1
}

$changed = @($diffLines | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
if ($changed.Count -lt 1) {
    Write-Host "::error::shell-blank-race newline check: zero files in git diff ${baseRef}...HEAD"
    exit 1
}

$skipSuffixes = @(
    ".png", ".jpg", ".jpeg", ".gif", ".webp", ".ico", ".dll", ".exe", ".trx",
    ".woff", ".woff2", ".ttf", ".otf", ".eot"
)

function Test-ShellBlankRaceNewlineSkipBinary {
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

$missing = New-Object System.Collections.Generic.List[string]

foreach ($rel in ($changed | Sort-Object)) {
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

    $relNorm = $rel -replace '\\', '/'
    if ($relNorm -match '^src/GameClub\.Server/wwwroot/operator/brand/[^/]+\.svg$') {
        continue
    }

    if ($relNorm -match '(?i)packages\.lock\.json$') {
        continue
    }

    $bytes = [System.IO.File]::ReadAllBytes($path)
    if ($bytes.Length -eq 0) {
        $missing.Add("$rel (empty file)") | Out-Null
        continue
    }

    if (Test-ShellBlankRaceNewlineSkipBinary -Bytes $bytes) {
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
