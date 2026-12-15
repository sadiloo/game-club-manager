#Requires -Modules Pester
BeforeAll {
    . (Join-Path $PSScriptRoot "WinHarnessKioskIntegrationInventory.ps1")
}

Describe "core firewall discovery project" {
    It "Get-CiKioskIntegrationListTestProject returns Core.Tests for core-firewall phase" {
        Get-CiKioskIntegrationListTestProject -PhaseName 'dotnet-test-pc-internet-firewall-core' |
            Should -Be 'tests/GameClub.Kiosk.Core.Tests/GameClub.Kiosk.Core.Tests.csproj'
    }
    It "Get-CiKioskIntegrationListTestProject returns IntegrationTests for default phases" {
        Get-CiKioskIntegrationListTestProject -PhaseName 'dotnet-test-net10-server' |
            Should -Be 'tests/GameClub.Kiosk.Windows.IntegrationTests/GameClub.Kiosk.Windows.IntegrationTests.csproj'
    }
}
