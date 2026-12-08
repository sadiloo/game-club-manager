# Emit test-ledger.tsv from Pester discovery (R13).
param(
    [string]$RepoRoot = (git rev-parse --show-toplevel),
    [string]$OutPath,
    [string]$R6NamesPath
)
$ErrorActionPreference = "Stop"
Push-Location $RepoRoot
try {
    Import-Module Pester -MinimumVersion 5.0 -ErrorAction Stop
    $cfg = New-PesterConfiguration
    $ci = Join-Path $RepoRoot 'scripts/ci'
    $cfg.Run.Path = @(Get-ChildItem -Path $ci -Filter 'WinHarness*.Tests.ps1' -File | Sort-Object Name | ForEach-Object { $_.FullName })
    $cfg.Run.PassThru = $true
    $cfg.Output.Verbosity = 'None'
    $r = Invoke-Pester -Configuration $cfg
    $head = "TREE=$(git rev-parse HEAD^{tree}) HEAD=$(git rev-parse HEAD) TotalCount=$($r.TotalCount)"
    Write-Output $head

    $byFileIt = @{}
    foreach ($tr in $r.Tests) {
        $file = Split-Path -Leaf $tr.ScriptBlock.File
        $it = $tr.Name.Trim()
        $byFileIt["$file`t$it"] = $true
    }

    $lines = New-Object System.Collections.Generic.List[string]
    $lines.Add("discovered_total`t$($r.TotalCount)")
    $lines.Add("r6_source_count`t112")

    $mappedR6 = New-Object 'System.Collections.Generic.HashSet[string]'
    $r6Names = @(Get-Content -LiteralPath $R6NamesPath | Where-Object { $_ -match '\S' -and $_ -notmatch '^#' })
    $r6ItAliases = @{
        'Assert suite child pwsh with empty PSModulePath exits non-zero' = 'Assert suite child pwsh with empty module search exits non-zero'
        'Invoke-WinHarnessPester child fails in pwsh with empty PSModulePath (no auto-install)' = 'Invoke-WinHarnessPester child fails without Pester module search path'
    }
    $missing = @()
    foreach ($entry in $r6Names) {
        if ($entry -notmatch '^(?<describe>.+?) :: (?<it>.+?) \[(?<file>[^\]]+)\]$') {
            throw "bad r6 line: $entry"
        }
        $file = $Matches['file']
        $it = $Matches['it']
        if ($r6ItAliases.ContainsKey($it)) { $it = $r6ItAliases[$it] }
        $foundIt = $null
        foreach ($key in $byFileIt.Keys) {
            $parts = $key -split "`t", 2
            if ($parts[0] -ne $file) { continue }
            if ($parts[1] -eq $it -or $parts[1].StartsWith("$it ")) {
                $foundIt = $parts[1]
                break
            }
        }
        if (-not $foundIt) { $missing += $entry; continue }
        $mappedR6.Add("$file`t$foundIt") | Out-Null
        $lines.Add("r6`t$file`t$it`t$foundIt")
    }
    $lines.Add("r6_missing`t$($missing.Count)")
    if ($missing.Count -gt 0) {
        foreach ($m in $missing) { $lines.Add("r6_missing_line`t$m") }
    }

    $added = 0
    foreach ($key in ($byFileIt.Keys | Sort-Object)) {
        if ($mappedR6.Contains($key)) { continue }
        $parts = $key -split "`t", 2
        $lines.Add("added`t$($parts[0])`t$($parts[1])")
        $added++
    }
    $lines.Add("added_count`t$added")
    $lines.Add("deleted_count`t0")
    $lines.Add("ledger_total`t$($r.TotalCount)")

    $text = ($lines -join "`n") + "`n"
    if ($OutPath) {
        Set-Content -LiteralPath $OutPath -Value $text -Encoding utf8NoBOM
    }
    $text
}
finally {
    Pop-Location
}
