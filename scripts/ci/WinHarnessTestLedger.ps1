# Testable exact-match ledger functions for harness Pester discovery (R9-6).
$ErrorActionPreference = "Stop"

function Get-CiHarnessR6AliasMap {
    return @{
        "WinHarnessCiPesterStep.Tests.ps1`tAssert suite child pwsh with empty PSModulePath exits non-zero" = 'Assert suite child pwsh with empty module search exits non-zero'
        "WinHarnessCiPesterStep.Tests.ps1`tInvoke-WinHarnessPester fails on wrong test count" = 'Invoke-WinHarnessPester fails on wrong test count (S7f)'
        "WinHarnessDriverBehavior.Tests.ps1`tInvoke-WinHarnessPester child fails in pwsh with empty PSModulePath (no auto-install)" = 'Invoke-WinHarnessPester child fails without Pester module search path'
        "WinHarnessCiSurvivors.Tests.ps1`tM5 policy requires Port=55432 for harness DB" = 'M5 policy requires Port=55432 for harness DB (S5a/S5b)'
    }
}

function Get-CiHarnessR8AliasMap {
    return @{
        "WinHarnessRunnerSafety.Tests.ps1`tAssert-WinHarnessPesterSuite throws when swallowing-catch audit fails (G10)" = 'Assert-WinHarnessPesterSuite has no trap or catch and passes the swallowing-catch audit (G10, Option A)'
    }
}

function ConvertFrom-CiHarnessR6NamesLines {
    param([string[]]$Lines)
    $entries = [System.Collections.Generic.List[object]]::new()
    foreach ($line in $Lines) {
        if ([string]::IsNullOrWhiteSpace($line) -or $line.StartsWith('#')) { continue }
        if ($line -notmatch '^(?<describe>.+?) :: (?<it>.+?) \[(?<file>[^\]]+)\]$') {
            throw "CI_TEST_LEDGER_BAD_R6_LINE: $line"
        }
        $entries.Add([pscustomobject]@{
            File = $Matches['file'].Trim()
            Name = $Matches['it'].Trim()
        })
    }
    return @($entries)
}

function ConvertFrom-CiHarnessR8BaselineLines {
    param([string[]]$Lines)
    $entries = [System.Collections.Generic.List[object]]::new()
    foreach ($line in $Lines) {
        if ([string]::IsNullOrWhiteSpace($line) -or $line.StartsWith('#')) { continue }
        $parts = $line -split "`t", 3
        if ($parts.Count -lt 3) {
            throw "CI_TEST_LEDGER_BAD_R8_LINE: $line"
        }
        $entries.Add([pscustomobject]@{
            File = $parts[1].Trim()
            Name = $parts[2].Trim()
        })
    }
    return @($entries)
}

function Build-CiHarnessTestLedger {
    param(
        [object[]]$DiscoveredTests,
        [object[]]$R6Entries,
        [object[]]$R8Entries = @(),
        [hashtable]$AliasMap = (Get-CiHarnessR6AliasMap),
        [hashtable]$R8AliasMap = (Get-CiHarnessR8AliasMap)
    )
    $discSet = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)
    foreach ($t in $DiscoveredTests) {
        $key = "$($t.File.Trim())`t$($t.Name.Trim())"
        if (-not $discSet.Add($key)) {
            throw "CI_TEST_LEDGER_DUPLICATE_DISCOVERED: $key"
        }
    }

    $mappedR6Keys = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)
    $r6Rows = [System.Collections.Generic.List[object]]::new()
    $r6Missing = [System.Collections.Generic.List[string]]::new()

    foreach ($r6 in $R6Entries) {
        $file = $r6.File.Trim()
        $r6Name = $r6.Name.Trim()
        $aliasKey = "$file`t$r6Name"
        $targetName = if ($null -ne $AliasMap -and $AliasMap.ContainsKey($aliasKey)) { $AliasMap[$aliasKey] } else { $r6Name }
        $discKey = "$file`t$targetName"
        if (-not $discSet.Contains($discKey)) {
            $r6Missing.Add("$file`t$r6Name")
            continue
        }
        if (-not $mappedR6Keys.Add($discKey)) {
            throw "CI_TEST_LEDGER_COLLISION: multiple r6 entries map to $discKey"
        }
        $r6Rows.Add([pscustomobject]@{
            File        = $file
            R6Name      = $r6Name
            CurrentName = $targetName
        })
    }

    $r8Missing = [System.Collections.Generic.List[string]]::new()
    foreach ($r8 in $R8Entries) {
        $file = $r8.File.Trim()
        $r8Name = $r8.Name.Trim()
        $aliasKey = "$file`t$r8Name"
        $targetName = if ($null -ne $R8AliasMap -and $R8AliasMap.ContainsKey($aliasKey)) { $R8AliasMap[$aliasKey] } else { $r8Name }
        $key = "$file`t$targetName"
        if (-not $discSet.Contains($key)) {
            $r8Missing.Add("$file`t$r8Name")
        }
    }

    $addedRows = [System.Collections.Generic.List[object]]::new()
    foreach ($key in ($discSet | Sort-Object)) {
        if ($mappedR6Keys.Contains($key)) { continue }
        $parts = $key -split "`t", 2
        $addedRows.Add([pscustomobject]@{
            File = $parts[0]
            Name = $parts[1]
        })
    }

    $r6SourceCount = @($R6Entries).Count
    $r8BaselineCount = @($R8Entries).Count
    $r6MissingCount = $r6Missing.Count
    $r8MissingCount = $r8Missing.Count
    $deletedCount = $r6MissingCount + $r8MissingCount
    $addedCount = $addedRows.Count
    $ledgerTotal = $r6Rows.Count + $addedCount

    if ($r6MissingCount -gt 0) {
        throw "CI_TEST_LEDGER_R6_MISSING count=${r6MissingCount}: $($r6Missing -join '; ')"
    }
    if ($r8MissingCount -gt 0) {
        throw "CI_TEST_LEDGER_R8_MISSING count=${r8MissingCount}: $($r8Missing -join '; ')"
    }
    if ($ledgerTotal -ne @($DiscoveredTests).Count) {
        throw "CI_TEST_LEDGER_COUNT_MISMATCH ledger=${ledgerTotal} discovered=$(@($DiscoveredTests).Count)"
    }

    $lines = [System.Collections.Generic.List[string]]::new()
    $lines.Add("discovered_total`t$(@($DiscoveredTests).Count)")
    $lines.Add("r6_source_count`t$r6SourceCount")
    $lines.Add("r8_baseline_count`t$r8BaselineCount")
    foreach ($row in $r6Rows) {
        $lines.Add("r6`t$($row.File)`t$($row.R6Name)`t$($row.CurrentName)")
    }
    $lines.Add("r6_missing`t$r6MissingCount")
    $lines.Add("r8_missing`t$r8MissingCount")
    foreach ($row in $addedRows) {
        $lines.Add("added`t$($row.File)`t$($row.Name)")
    }
    $lines.Add("added_count`t$addedCount")
    $lines.Add("deleted_count`t$deletedCount")
    $lines.Add("ledger_total`t$ledgerTotal")

    return [pscustomobject]@{
        DiscoveredTotal = @($DiscoveredTests).Count
        R6SourceCount   = $r6SourceCount
        R8BaselineCount = $r8BaselineCount
        R6MissingCount  = $r6MissingCount
        R8MissingCount  = $r8MissingCount
        DeletedCount    = $deletedCount
        AddedCount      = $addedCount
        LedgerTotal     = $ledgerTotal
        R6Rows          = @($r6Rows)
        AddedRows       = @($addedRows)
        Lines           = @($lines)
    }
}
