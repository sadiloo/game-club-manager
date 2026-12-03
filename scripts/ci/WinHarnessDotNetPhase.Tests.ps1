#Requires -Modules Pester
BeforeAll {
    . (Join-Path $PSScriptRoot "WinHarnessDotNetPhase.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessSchedule.ps1")
}

Describe "Invoke-CiHarnessDotNetPhase (N1)" {
    It "Get-CiHarnessGlobalEffectiveTimeoutMs clamps to global deadline" {
        $deadline = (Get-Date).AddMinutes(5)
        $cap = 60 * 60 * 1000
        $eff = Get-CiHarnessGlobalEffectiveTimeoutMs -PhaseCapMs $cap -GlobalDeadline $deadline
        $eff | Should -BeLessThan $cap
        $eff | Should -BeGreaterThan 0
    }
    It "Get-CiHarnessGlobalEffectiveTimeoutMs returns zero when deadline passed" {
        $deadline = (Get-Date).AddMinutes(-1)
        Get-CiHarnessGlobalEffectiveTimeoutMs -PhaseCapMs 60000 -GlobalDeadline $deadline | Should -Be 0
    }
    It "shell phase cap table includes dotnet-test-windows-shell" {
        $caps = Get-CiHarnessShellPhaseCapsS
        $caps.Contains('dotnet-test-windows-shell') | Should -Be $true
        Get-CiHarnessPhaseCapMs -PhaseName 'dotnet-test-windows-shell' -PhaseCapTable $caps -FallbackMs 999 | Should -Be 3184000
    }
}