# Emit test-ledger.tsv from Pester discovery (R13).
param(
    [string]$RepoRoot = (git rev-parse --show-toplevel),
    [string]$OutPath,
    [string]$R6NamesPath
)
$ErrorActionPreference = "Stop"
Import-Module Pester -MinimumVersion 5.0 -ErrorAction Stop
$cfg = New-PesterConfiguration
$cfg.Run.Path = @(Get-ChildItem -Path $PSScriptRoot -Filter 'WinHarness*.Tests.ps1' -File | Sort-Object Name | ForEach-Object { $_.FullName })
$cfg.Run.PassThru = $true
$cfg.Output.Verbosity = 'None'
$r = Invoke-Pester -Configuration $cfg
$head = "TREE=$(git rev-parse HEAD^{tree}) HEAD=$(git rev-parse HEAD) TotalCount=$($r.TotalCount)"
Write-Output $head
$discovered = @{}
foreach ($tr in $r.Tests) {
    $file = Split-Path -Leaf $tr.ScriptBlock.File
    $name = $tr.Name.Trim()
    $key = "$file::$name"
    if (-not $discovered.ContainsKey($key)) { $discovered[$key] = $file }
}
$lines = New-Object System.Collections.Generic.List[string]
$lines.Add("discovered_total`t$($r.TotalCount)")
$r6Names = @(Get-Content -LiteralPath $R6NamesPath | Where-Object { $_ -match '\S' })
$missing = @()
foreach ($entry in $r6Names) {
    if ($entry -notmatch '^(?<file>[^:]+)::(?<name>.+)$') { continue }
    $file = $Matches['file']
    $name = $Matches['name']
    $found = $false
    foreach ($k in $discovered.Keys) {
        if ($k -like "$file::$name*" -or ($k -like "*$name*")) {
            $found = $true
            $lines.Add("r6`t$entry`t$k")
            break
        }
    }
    if (-not $found) { $missing += $entry }
}
$lines.Add("r6_missing`t$($missing.Count)")
foreach ($k in ($discovered.Keys | Sort-Object)) {
    if ($lines -notmatch [regex]::Escape($k)) {
        $lines.Add("added`t$k")
    }
}
$text = ($lines -join "`n") + "`n"
if ($OutPath) {
    Set-Content -LiteralPath $OutPath -Value $text -Encoding utf8
}
$text
