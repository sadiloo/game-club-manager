#Requires -Modules Pester
BeforeAll {
    $repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
    . (Join-Path $PSScriptRoot "WinHarnessSchedule.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessDeadman.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessShellExit.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessDotNetPhase.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessShellList.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessProcessExit.ps1")
}

Describe "ci-shell harness integration (F2, N1 behavioural)" {
    It "shell schedule cap table matches Assert-CiTimeoutScheduleValid sum" {
        { Assert-CiTimeoutScheduleValid -StepKey 'shell' } | Should -Not -Throw
        $sched = Get-CiHarnessStepSchedule -StepKey 'shell'
        $caps = Get-CiHarnessShellPhaseCapsS
        (Get-CiHarnessSumCapS -PhaseCaps $caps) | Should -Be $sched.SumCapS
    }
    It "Get-CiHarnessGlobalEffectiveTimeoutMs clamps to global deadline" {
        $deadline = (Get-Date).AddMinutes(5)
        $cap = 60 * 60 * 1000
        $eff = Get-CiHarnessGlobalEffectiveTimeoutMs -PhaseCapMs $cap -GlobalDeadline $deadline
        $eff | Should -BeLessThan $cap
        $eff | Should -BeGreaterThan 0
    }
    It "Get-CiHarnessGlobalEffectiveTimeoutMs returns zero when deadline passed" {
        $deadline = (Get-Date).AddMinutes(-5)
        Get-CiHarnessGlobalEffectiveTimeoutMs -PhaseCapMs 900000 -GlobalDeadline $deadline | Should -Be 0
    }
    It "shell phase cap table includes dotnet-test-windows-shell" {
        $caps = Get-CiHarnessShellPhaseCapsS
        $caps.Contains('dotnet-test-windows-shell') | Should -Be $true
        Get-CiHarnessPhaseCapMs -PhaseName 'dotnet-test-windows-shell' -PhaseCapTable $caps -FallbackMs 999 | Should -Be 3184000
    }
    It "F2 deadman supervisor behavioural contract" {
        Mock Start-Process { return [pscustomobject]@{ Id = 4242; Handle = 1 } }
        $r = Start-CiHarnessDeadmanSupervisor -PwshExe 'pwsh' -ArgumentList @('-File', 'x') -WorkingDirectory (Get-Location).Path
        Test-CiHarnessDeadmanSupervisorStarted -StartResult $r | Should -Be $true
    }
    It "final exit maps failing test code (S3)" {
        Update-CiHarnessFinalExitCodeFromTest -TestExitCode 3 -CurrentFinal 0 | Should -Be 3
        Complete-CiHarnessShellJob -TestExitCode 3 -CurrentFinalExitCode 0 | Should -Be 3
    }
    It "shell list helper emits per-test lines and phase count (N2)" {
        $hostLog = [System.Collections.Generic.List[string]]::new()
        $phaseLog = [System.Collections.Generic.List[string]]::new()
        $out = @('SHELL_LIST_TEST one', 'SHELL_LIST_COUNT=1')
        Write-CiShellInventoryDiscoveryLogs -InventoryOutput $out `
            -LogHost { param($l) [void]$hostLog.Add($l) } -LogPhase { param($l) [void]$phaseLog.Add($l) } | Should -Be 1
        $hostLog | Should -Contain 'SHELL_LIST_TEST one'
        $phaseLog | Should -Contain 'SHELL_LIST discovered=1'
        $phaseLog | Should -Contain 'SHELL_LIST_TEST one'
    }
}
