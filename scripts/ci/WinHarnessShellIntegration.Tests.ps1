#Requires -Modules Pester
BeforeAll {
    $repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
    . (Join-Path $PSScriptRoot "WinHarnessSchedule.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessDeadman.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessShellExit.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessDotNetPhase.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessShellList.ps1")
    $script:ShellSource = Get-Content -Raw -LiteralPath (Join-Path $repoRoot "scripts/windows/ci-shell.ps1")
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
    It "shell phase cap table includes dotnet-test-windows-shell" {
        $caps = Get-CiHarnessShellPhaseCapsS
        $caps.Contains('dotnet-test-windows-shell') | Should -Be $true
        Get-CiHarnessPhaseCapMs -PhaseName 'dotnet-test-windows-shell' -PhaseCapTable $caps -FallbackMs 999 | Should -Be 3184000
    }
    It "F2 ci-shell arms deadman via Start-CiHarnessDeadmanSupervisor" {
        Test-CiShellScriptArmsDeadmanSupervisor -ShellScriptText $script:ShellSource | Should -Be $true
    }
    It "F2 ci-shell propagates test exit via Update-CiHarnessFinalExitCodeFromTest" {
        Test-CiShellPropagatesTestExit -ShellScriptText $script:ShellSource | Should -Be $true
    }
    It "F2 ci-shell logs inventory via Write-CiShellInventoryDiscoveryLogs" {
        Test-CiShellUsesShellInventoryDiscoveryLogs -ShellScriptText $script:ShellSource | Should -Be $true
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
