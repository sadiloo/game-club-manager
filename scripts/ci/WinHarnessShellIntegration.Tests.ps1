#Requires -Modules Pester
BeforeAll {
    $repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
    $script:ShellSource = Get-Content -Raw -LiteralPath (Join-Path $repoRoot "scripts/windows/ci-shell.ps1")
}

Describe "ci-shell harness integration (F2)" {
    It "dot-sources WinHarnessInventory and phase inventory gate" {
        $script:ShellSource | Should -Match 'WinHarnessInventory\.ps1'
        $script:ShellSource | Should -Match 'WinHarnessPhaseInventoryGate\.ps1'
    }
    It "arms CI_DEADMAN for shell schedule" {
        $script:ShellSource | Should -Match 'CI_DEADMAN armed'
        $script:ShellSource | Should -Match 'ci-integration-deadman\.ps1'
    }
    It "records dotnet-test-windows-shell discovery and emits PHASE_INVENTORY" {
        $script:ShellSource | Should -Match 'dotnet-test-windows-shell'
        $script:ShellSource | Should -Match 'PHASE_INVENTORY|Invoke-CiPhaseInventoryGate'
        $script:ShellSource | Should -Match 'SHELL_LIST_COUNT'
    }
    It "exits FinalExitCode" {
        $script:ShellSource | Should -Match 'exit\s+\$script:FinalExitCode'
    }
}
