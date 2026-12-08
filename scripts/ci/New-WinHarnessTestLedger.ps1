# Emit test-ledger.tsv from Pester discovery (R9-6).
param(
    [string]$RepoRoot = (git rev-parse --show-toplevel),
    [string]$OutPath,
    [Parameter(Mandatory)]
    [string]$R6NamesPath,
    [string]$R8BaselinePath
)
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot 'WinHarnessTestLedger.ps1')

Push-Location $RepoRoot
try {
    Import-Module Pester -MinimumVersion 5.0 -ErrorAction Stop
    $cfg = New-PesterConfiguration
    $ci = Join-Path $RepoRoot 'scripts/ci'
    $cfg.Run.Path = @(Get-ChildItem -Path $ci -Filter 'WinHarness*.Tests.ps1' -File | Sort-Object Name | ForEach-Object { $_.FullName })
    $cfg.Run.PassThru = $true
    $cfg.Run.SkipRun = $true
    $cfg.Output.Verbosity = 'None'
    $r = Invoke-Pester -Configuration $cfg
    $headSha = (git rev-parse HEAD).Trim()
    $treeSha = (git rev-parse 'HEAD^{tree}').Trim()
    $header = "HEAD=$headSha TREE=$treeSha TotalCount=$($r.TotalCount)"

    $discovered = @($r.Tests | ForEach-Object {
        [pscustomobject]@{
            File = (Split-Path -Leaf $_.ScriptBlock.File)
            Name = $_.Name.Trim()
        }
    })
    $r6Entries = ConvertFrom-CiHarnessR6NamesLines -Lines (Get-Content -LiteralPath $R6NamesPath)
    $r8Entries = if (-not [string]::IsNullOrWhiteSpace($R8BaselinePath)) {
        ConvertFrom-CiHarnessR8BaselineLines -Lines (Get-Content -LiteralPath $R8BaselinePath)
    } else { @() }

    $ledger = Build-CiHarnessTestLedger -DiscoveredTests $discovered -R6Entries $r6Entries -R8Entries $r8Entries -AliasMap (Get-CiHarnessR6AliasMap) -R8AliasMap (Get-CiHarnessR8AliasMap)
    $allLines = @($header) + @($ledger.Lines)
    $text = ($allLines -join "`n") + "`n"
    if ($OutPath) {
        Set-Content -LiteralPath $OutPath -Value $text -NoNewline -Encoding utf8NoBOM
    }
    $text
}
finally {
    Pop-Location
}
