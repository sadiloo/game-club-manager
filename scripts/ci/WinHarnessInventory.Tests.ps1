#Requires -Modules Pester
BeforeAll {
    . (Join-Path $PSScriptRoot "WinHarnessInventory.ps1")
}

Describe "PHASE_INVENTORY format" {
    It "emits required fields" {
        $line = Format-PhaseInventoryLine -Name "dotnet-test-net10-server" -Discovered 10 -Executed 10 -Passed 9 -Failed 1 -Skipped 0
        $line | Should -Match '^PHASE_INVENTORY name=dotnet-test-net10-server discovered=10 executed=10 passed=9 failed=1 skipped=0$'
    }
    It "fails when executed=0" {
        { Assert-PhaseInventory -Name "x" -Discovered 5 -Executed 0 } | Should -Throw '*executed=0*'
    }
    It "fails when executed < discovered" {
        { Assert-PhaseInventory -Name "x" -Discovered 5 -Executed 3 } | Should -Throw '*early_stop*'
    }
    It "build phases log-only (no throw on zero executed)" {
        { Assert-PhaseInventory -Name "dotnet-build-1" -Discovered 0 -Executed 0 -BuildPhaseOnly } | Should -Not -Throw
    }
}