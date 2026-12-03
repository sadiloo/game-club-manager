#Requires -Modules Pester
BeforeAll {
    $repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
    . (Join-Path $PSScriptRoot "WinHarnessKioskIntegrationInventory.ps1")
    $script:IntegrationSource = Get-Content -Raw -LiteralPath (Join-Path $repoRoot "scripts/windows/ci-integration.ps1")
    $script:CoreArgs = Get-CiIntegrationVariableArrayText -IntegrationScriptText $script:IntegrationSource -VarName '$coreFwArgs'
}

Describe "core firewall discovery project" {
    It "Get-CiKioskIntegrationListTestProject returns Core.Tests for core-firewall phase" {
        Get-CiKioskIntegrationListTestProject -PhaseName 'dotnet-test-pc-internet-firewall-core' |
            Should -Be 'tests/GameClub.Kiosk.Core.Tests/GameClub.Kiosk.Core.Tests.csproj'
    }
    It "lists and runs pc-internet-firewall-core against Kiosk.Core.Tests" {
        Test-CiCoreFirewallListUsesCoreProject -IntegrationScriptText $script:IntegrationSource -CoreFirewallArgsBlock $script:CoreArgs |
            Should -Be $true
    }
}
