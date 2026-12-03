#Requires -Modules Pester
BeforeAll {
    . (Join-Path $PSScriptRoot "WinHarnessInventory.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessPhaseInventoryGate.ps1")
}

Describe "Invoke-CiPhaseInventoryGate" {
    It "fails when dotnet-test phase has discovered=0" {
        {
            Invoke-CiPhaseInventoryGate -Name 'dotnet-test-net10-server' -Discovered 0 -Executed 0 `
                -Passed 0 -Failed 0 -Skipped 0
        } | Should -Throw '*discovered=0*'
    }
    It "does not require discovery for dotnet-build phases" {
        {
            Invoke-CiPhaseInventoryGate -Name 'dotnet-build-1' -Discovered 0 -Executed 0 `
                -Passed 0 -Failed 0 -Skipped 0 -BuildPhaseOnly
        } | Should -Not -Throw
    }
    It "emits PHASE_INVENTORY for test phases" {
        $captured = $null
        {
            Invoke-CiPhaseInventoryGate -Name 'dotnet-test-net10-server' -Discovered 2 -Executed 2 `
                -Passed 2 -Failed 0 -Skipped 0 -LogHost { param($l) $script:captured = $l }
        } | Should -Not -Throw
        $script:captured | Should -Match '^PHASE_INVENTORY '
    }
}
