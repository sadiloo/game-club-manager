#Requires -Modules Pester
BeforeAll {
    . (Join-Path $PSScriptRoot "WinHarnessShellList.ps1")
}

Describe "Write-CiShellInventoryDiscoveryLogs (N2)" {
    It "logs every SHELL_LIST_TEST line to host and phase" {
        $hostLines = [System.Collections.Generic.List[string]]::new()
        $phaseLines = [System.Collections.Generic.List[string]]::new()
        $inv = @(
            'SHELL_LIST_TEST Alpha',
            'SHELL_LIST_TEST Beta',
            'SHELL_LIST_COUNT=2'
        )
        $count = Write-CiShellInventoryDiscoveryLogs -InventoryOutput $inv `
            -LogHost { param($l) [void]$hostLines.Add($l) } `
            -LogPhase { param($l) [void]$phaseLines.Add($l) }
        $count | Should -Be 2
        ($hostLines | Where-Object { $_ -match '^SHELL_LIST_TEST ' }).Count | Should -Be 2
        ($phaseLines | Where-Object { $_ -match '^SHELL_LIST_TEST ' }).Count | Should -Be 2
        $hostLines | Should -Contain 'SHELL_LIST_COUNT=2'
    }
}