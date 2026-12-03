#Requires -Modules Pester
BeforeAll {
    . (Join-Path $PSScriptRoot "WinHarnessSchedule.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessDeadman.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessShellExit.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessDotNetPhase.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessShellList.ps1")
}

Describe "ci-shell harness integration (F2, N1 behavioural)" {
    It "shell schedule cap table matches Assert-CiTimeoutScheduleValid sum" {
        { Assert-CiTimeoutScheduleValid -StepKey 'shell' } | Should -Not -Throw
        $sched = Get-CiHarnessStepSchedule -StepKey 'shell'
        $caps = Get-CiHarnessShellPhaseCapsS
        (Get-CiHarnessSumCapS -PhaseCaps $caps) | Should -Be $sched.SumCapS
    }
    It "deadman supervisor behavioural contract" {
        Mock Start-Process { return [pscustomobject]@{ Id = 4242; Handle = 1 } }
        $r = Start-CiHarnessDeadmanSupervisor -PwshExe 'pwsh' -ArgumentList @('-File', 'x') -WorkingDirectory (Get-Location).Path
        Test-CiHarnessDeadmanSupervisorStarted -StartResult $r | Should -Be $true
    }
    It "final exit maps failing test code (S3)" {
        Update-CiHarnessFinalExitCodeFromTest -TestExitCode 3 -CurrentFinal 0 | Should -Be 3
    }
    It "shell list helper emits per-test lines (N2)" {
        $out = @('SHELL_LIST_TEST one', 'SHELL_LIST_COUNT=1')
        $logged = [System.Collections.Generic.List[string]]::new()
        Write-CiShellInventoryDiscoveryLogs -InventoryOutput $out -LogHost { param($l) [void]$logged.Add($l) } | Should -Be 1
        $logged | Should -Contain 'SHELL_LIST_TEST one'
    }
}