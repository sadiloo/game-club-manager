#Requires -Modules Pester
BeforeAll {
    $repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
    . (Join-Path $PSScriptRoot "WinHarnessPhaseInventoryGate.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessInventory.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessPostgres.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessCiYaml.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessProcessExit.ps1")
    $script:WorkflowPath = Join-Path $repoRoot ".github/workflows/ci.yml"
    $script:IntegrationPath = Join-Path $repoRoot "scripts/windows/ci-integration.ps1"
}

Describe "QA survivor gates (behavioural)" {
    It "S1 Test-CiShouldRunPhaseInventoryGate true for dotnet-test with discovered=0" {
        Test-CiShouldRunPhaseInventoryGate -PhaseName 'dotnet-test-net10-server' -Discovered 0 | Should -Be $true
    }
    It "S1 still runs gate for build-only phases" {
        Test-CiShouldRunPhaseInventoryGate -PhaseName 'dotnet-build-3' -Discovered 0 -BuildPhaseOnly | Should -Be $true
    }
    It "M3 Assert-PhaseInventory rejects executed=0 for test phases" {
        { Assert-PhaseInventory -Name 'dotnet-test-x' -Discovered 3 -Executed 0 } | Should -Throw '*executed=0*'
    }
    It "M4 GAMECLUB_TEST_DATABASE policy rejects 5432 gameclub_test_ci" {
        Test-CiGameClubTestDatabasePolicy -ConnectionString 'Host=localhost;Port=5432;Database=gameclub_test_ci;Username=x' |
            Should -Be $false
    }
    It "M5 policy requires Port=55432 for harness DB (S5a/S5b)" {
        Test-CiGameClubTestDatabasePolicy -ConnectionString 'Host=localhost;Port=5432;Database=gameclub_test_abc;Username=x' |
            Should -Be $false
        Test-CiGameClubTestDatabasePolicy -ConnectionString 'Host=localhost;Port=6543;Database=gameclub_test_abc;Username=x' |
            Should -Be $false
        Test-CiGameClubTestDatabasePolicy -ConnectionString 'Host=localhost;Port=5123;Database=gameclub_test_abc;Username=x' |
            Should -Be $false
        Test-CiGameClubTestDatabasePolicy -ConnectionString 'Host=localhost;Port=554321;Database=gameclub_test_abc;Username=x' |
            Should -Be $false
        Test-CiGameClubTestDatabasePolicy -ConnectionString 'Host=localhost;Port=55432;Database=gameclub_test_abc;Username=x' |
            Should -Be $true
    }
    It "S4 Get-CiHarnessPostgresTestPort is exactly 55432" {
        Get-CiHarnessPostgresTestPort | Should -Be 55432
        Assert-CiHarnessPostgresTestPort | Should -Be 55432
    }
    It "S6/M7 firewall integration step is strict YAML" {
        $step = Get-CiWorkflowStepByName -WorkflowPath $script:WorkflowPath -JobId 'windows-kiosk-integration' -StepName 'pc internet firewall integration'
        $step | Should -Not -BeNullOrEmpty
        Test-CiWorkflowStepRunsStrict -Step $step | Should -Be $true
    }
    It "S7 harness Pester CI step is strict in linux job YAML" {
        $step = Get-CiWorkflowStepByName -WorkflowPath $script:WorkflowPath -JobId 'linux' -StepName 'win harness pester self-tests'
        $step | Should -Not -BeNullOrEmpty
        Test-CiWorkflowStepRunsStrict -Step $step | Should -Be $true
        Get-CiHarnessPesterExpectedTotalFromWorkflow -WorkflowPath $script:WorkflowPath | Should -BeGreaterThan 0
    }
    It "windows shell integration step is strict YAML" {
        $step = Get-CiWorkflowStepByName -WorkflowPath $script:WorkflowPath -JobId 'windows-shell' -StepName 'windows shell integration'
        $step | Should -Not -BeNullOrEmpty
        Test-CiWorkflowStepRunsStrict -Step $step | Should -Be $true
    }
    It "M8 ci-integration exits via harness audit helper not unconditional exit 0" {
        Test-CiHarnessDriverScriptExitUsesFinalResolver -ScriptPath $script:IntegrationPath `
            -AllowedCommandNames @('Write-CiHarnessIntegrationScriptExitAudit') | Should -Be $true
        Write-CiHarnessIntegrationScriptExitAudit -FinalExitCode 7 -LogPhase { param($l) } | Should -Be 7
    }
}
