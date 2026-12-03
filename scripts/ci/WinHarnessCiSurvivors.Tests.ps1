#Requires -Modules Pester
BeforeAll {
    $repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
    . (Join-Path $PSScriptRoot "WinHarnessInventory.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessPostgres.ps1")
    $script:CiYaml = Get-Content -Raw -LiteralPath (Join-Path $repoRoot ".github/workflows/ci.yml")
    $script:IntegrationSource = Get-Content -Raw -LiteralPath (Join-Path $repoRoot "scripts/windows/ci-integration.ps1")
}

Describe "QA survivor gates" {
    It "M3 Assert-PhaseInventory rejects executed=0 for test phases" {
        { Assert-PhaseInventory -Name 'dotnet-test-x' -Discovered 3 -Executed 0 } | Should -Throw '*executed=0*'
    }
    It "M7 firewall integration step has no continue-on-error" {
        if ($script:CiYaml -match '(?ms)name: pc internet firewall integration[^\n]*\n\s+continue-on-error:\s*true') {
            throw 'M7: firewall step must not use continue-on-error'
        }
        $true | Should -Be $true
    }
    It "M8 ci-integration exits FinalExitCode not unconditional exit 0" {
        if ($script:IntegrationSource -match '(?m)^exit\s+0\s*$') {
            throw 'M8: ci-integration must not unconditional exit 0'
        }
        $script:IntegrationSource | Should -Match 'exit\s+\$script:FinalExitCode'
    }
    It "M4 GAMECLUB_TEST_DATABASE policy rejects 5432 gameclub_test_ci" {
        Test-CiGameClubTestDatabasePolicy -ConnectionString 'Host=localhost;Port=5432;Database=gameclub_test_ci;Username=x' |
            Should -Be $false
    }
    It "M5 policy requires Port=55432 for harness DB" {
        Test-CiGameClubTestDatabasePolicy -ConnectionString 'Host=localhost;Port=55432;Database=gameclub_test_abc;Username=x' |
            Should -Be $true
    }
}
