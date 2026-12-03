#Requires -Modules Pester
BeforeAll {
    . (Join-Path $PSScriptRoot "WinHarnessPhaseInventoryGate.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessInventory.ps1")
}

Describe "Kiosk integration inventory gate wiring (behavioural)" {
    It "Invoke-CiHarnessPhaseInventoryIfScheduled runs gate for dotnet-test when discovered=0" {
        {
            Invoke-CiHarnessPhaseInventoryIfScheduled -PhaseName 'dotnet-test-net10-server' -Discovered 0 `
                -Executed 0 -Passed 0 -Failed 0 -Skipped 0
        } | Should -Throw '*discovered=0*'
    }
    It "Invoke-CiHarnessPhaseInventoryIfScheduled does not skip inventory assert for zero discovered test phases" {
        Test-CiShouldRunPhaseInventoryGate -PhaseName 'dotnet-test-pc-internet-firewall-core' -Discovered 0 | Should -Be $true
    }
    It "inventory path records counts when executed matches discovered" {
        $hostOut = [System.Collections.Generic.List[string]]::new()
        {
            Invoke-CiPhaseInventoryGate -Name 'dotnet-test-net10-server' -Discovered 2 -Executed 2 -Passed 2 -Failed 0 -Skipped 0 `
                -LogHost { param($l) [void]$hostOut.Add($l) }
        } | Should -Not -Throw
        ($hostOut -join "`n") | Should -Match 'PHASE_INVENTORY'
    }
}
