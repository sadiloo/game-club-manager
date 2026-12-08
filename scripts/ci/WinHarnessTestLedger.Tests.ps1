#Requires -Modules Pester
BeforeAll {
    $ledgerLib = Join-Path $PSScriptRoot 'WinHarnessTestLedger.ps1'
    if (Test-Path -LiteralPath $ledgerLib) {
        . $ledgerLib
    }
}

Describe "Test ledger exact matching and derived counts (R9-6)" {
    It "maps prefix-collision pair X and X expression exactly with added_count 0" {
        Get-Command Build-CiHarnessTestLedger -ErrorAction SilentlyContinue | Should -Not -BeNullOrEmpty
        $r6 = @(
            [pscustomobject]@{ File = 'Foo.Tests.ps1'; Name = 'X' },
            [pscustomobject]@{ File = 'Foo.Tests.ps1'; Name = 'X expression' }
        )
        $disc = @(
            [pscustomobject]@{ File = 'Foo.Tests.ps1'; Name = 'X' },
            [pscustomobject]@{ File = 'Foo.Tests.ps1'; Name = 'X expression' }
        )
        $res = Build-CiHarnessTestLedger -DiscoveredTests $disc -R6Entries $r6 -R8Entries $disc -AliasMap @{}
        $res.R6SourceCount | Should -Be 2
        $res.R8BaselineCount | Should -Be 2
        $res.R6MissingCount | Should -Be 0
        $res.R8MissingCount | Should -Be 0
        $res.DeletedCount | Should -Be 0
        $res.AddedCount | Should -Be 0
        $res.LedgerTotal | Should -Be 2
        $res.R6Rows.Count | Should -Be 2
        ($res.R6Rows | Where-Object { $_.R6Name -eq 'X' }).CurrentName | Should -Be 'X'
        ($res.R6Rows | Where-Object { $_.R6Name -eq 'X expression' }).CurrentName | Should -Be 'X expression'
    }

    It "throws when an r6 or r8 baseline test is missing from discovered tests" {
        Get-Command Build-CiHarnessTestLedger -ErrorAction SilentlyContinue | Should -Not -BeNullOrEmpty
        $r6 = @(
            [pscustomobject]@{ File = 'Foo.Tests.ps1'; Name = 'Keep' },
            [pscustomobject]@{ File = 'Foo.Tests.ps1'; Name = 'DeletedR6' }
        )
        $disc = @(
            [pscustomobject]@{ File = 'Foo.Tests.ps1'; Name = 'Keep' }
        )
        { Build-CiHarnessTestLedger -DiscoveredTests $disc -R6Entries $r6 -R8Entries @() -AliasMap @{} } |
            Should -Throw '*CI_TEST_LEDGER_R6_MISSING*'

        $r8 = @(
            [pscustomobject]@{ File = 'Foo.Tests.ps1'; Name = 'Keep' },
            [pscustomobject]@{ File = 'Foo.Tests.ps1'; Name = 'DeletedR8' }
        )
        { Build-CiHarnessTestLedger -DiscoveredTests $disc -R6Entries @($r6[0]) -R8Entries $r8 -AliasMap @{} } |
            Should -Throw '*CI_TEST_LEDGER_R8_MISSING*'
    }

    It "throws when discovered tests contain a duplicate file and name" {
        Get-Command Build-CiHarnessTestLedger -ErrorAction SilentlyContinue | Should -Not -BeNullOrEmpty
        $r6 = @([pscustomobject]@{ File = 'Foo.Tests.ps1'; Name = 'Dup' })
        $disc = @(
            [pscustomobject]@{ File = 'Foo.Tests.ps1'; Name = 'Dup' },
            [pscustomobject]@{ File = 'Foo.Tests.ps1'; Name = 'Dup' }
        )
        { Build-CiHarnessTestLedger -DiscoveredTests $disc -R6Entries $r6 -R8Entries @() -AliasMap @{} } |
            Should -Throw '*CI_TEST_LEDGER_DUPLICATE_DISCOVERED*'
    }

    It "maps the 4 explicit r6 aliases 1:1 while preserving exact r6 names" {
        Get-Command Get-CiHarnessR6AliasMap -ErrorAction SilentlyContinue | Should -Not -BeNullOrEmpty
        $aliases = Get-CiHarnessR6AliasMap
        $aliases.Count | Should -Be 4
        $r6 = @(
            [pscustomobject]@{ File = 'WinHarnessCiPesterStep.Tests.ps1'; Name = 'Invoke-WinHarnessPester fails on wrong test count' }
        )
        $disc = @(
            [pscustomobject]@{ File = 'WinHarnessCiPesterStep.Tests.ps1'; Name = 'Invoke-WinHarnessPester fails on wrong test count (S7f)' }
        )
        $res = Build-CiHarnessTestLedger -DiscoveredTests $disc -R6Entries $r6 -R8Entries $disc -AliasMap $aliases
        $res.R6Rows.Count | Should -Be 1
        $res.R6Rows[0].R6Name | Should -Be 'Invoke-WinHarnessPester fails on wrong test count'
        $res.R6Rows[0].CurrentName | Should -Be 'Invoke-WinHarnessPester fails on wrong test count (S7f)'
        $res.AddedCount | Should -Be 0
    }
}
