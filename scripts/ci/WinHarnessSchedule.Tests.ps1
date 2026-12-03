#Requires -Modules Pester
BeforeAll {
    $repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
    . (Join-Path $PSScriptRoot "WinHarnessSchedule.ps1")
}

Describe "WinHarnessSchedule main step" {
    It "sum 4935 chain 5160/5220/5280 88 min" {
        $s = Get-CiHarnessStepSchedule -StepKey 'main'
        $s.SumCapS | Should -Be 4935
        Test-CiTimeoutScheduleChain -SumCapS $s.SumCapS -DeadmanS $s.DeadmanS -GlobalS $s.GlobalS `
            -StepS $s.StepS -StepTimeoutMinutes $s.StepTimeoutMinutes | Should -Be $true
        $s.DeadmanS | Should -Be 5160
        $s.GlobalS | Should -Be 5220
        $s.StepS | Should -Be 5280
        $s.StepTimeoutMinutes | Should -Be 88
    }
    It "main cap table sums to 4935" {
        $caps = Get-CiHarnessMainPhaseCapsS
        Get-CiHarnessSumCapS -PhaseCaps $caps | Should -Be 4935
    }
    It "fail when deadman <= sum+180" {
        Test-CiTimeoutScheduleChain -SumCapS 4935 -DeadmanS 5135 -GlobalS 5195 -StepS 5255 -StepTimeoutMinutes 88 |
            Should -Be $false
    }
}

Describe "WinHarnessSchedule firewall step" {
    It "sum 2726 chain 2940/3000/3060 51 min" {
        $s = Get-CiHarnessStepSchedule -StepKey 'firewall'
        $s.SumCapS | Should -Be 2726
        Test-CiTimeoutScheduleChain -SumCapS $s.SumCapS -DeadmanS $s.DeadmanS -GlobalS $s.GlobalS `
            -StepS $s.StepS -StepTimeoutMinutes $s.StepTimeoutMinutes | Should -Be $true
        $s.StepTimeoutMinutes | Should -Be 51
    }
    It "kiosk job budget 161" {
        Get-CiHarnessKioskJobTimeoutMinutes | Should -Be 161
    }
}

Describe "WinHarnessSchedule shell step" {
    It "sum 4384 chain 4620/4680/4740 79 min" {
        $s = Get-CiHarnessStepSchedule -StepKey 'shell'
        $s.SumCapS | Should -Be 4384
        Test-CiTimeoutScheduleChain -SumCapS $s.SumCapS -DeadmanS $s.DeadmanS -GlobalS $s.GlobalS `
            -StepS $s.StepS -StepTimeoutMinutes $s.StepTimeoutMinutes | Should -Be $true
        $s.StepTimeoutMinutes | Should -Be 79
    }
    It "shell job budget 91" {
        Get-CiHarnessShellJobTimeoutMinutes | Should -Be 91
    }
}

Describe "Assert-CiTimeoutScheduleValid" {
    It "passes main firewall shell" {
        { Assert-CiTimeoutScheduleValid -StepKey 'main' } | Should -Not -Throw
        { Assert-CiTimeoutScheduleValid -StepKey 'firewall' } | Should -Not -Throw
        { Assert-CiTimeoutScheduleValid -StepKey 'shell' } | Should -Not -Throw
    }
    It "throws CI_DEADMAN_SCHEDULE_INVALID on broken chain" {
        Mock Get-CiHarnessStepSchedule { return @{ SumCapS = 100; DeadmanS = 100; GlobalS = 160; StepS = 220; StepTimeoutMinutes = 4 } }
        { Assert-CiTimeoutScheduleValid -StepKey 'main' } | Should -Throw '*CI_DEADMAN_SCHEDULE_INVALID*'
    }
}

Describe "phase cap lookup" {
    It "dotnet-build-1 cap is 227s" {
        $caps = Get-CiHarnessMainPhaseCapsS
        $caps['dotnet-build-1'] | Should -Be 227
    }
    It "Get-CiHarnessPhaseCapMs uses table over fallback" {
        $caps = Get-CiHarnessMainPhaseCapsS
        Get-CiHarnessPhaseCapMs -PhaseName 'dotnet-build-1' -PhaseCapTable $caps -FallbackMs 999000 | Should -Be 227000
    }
}

Describe "global equality invariants" {
    It "global = deadman+60 and step = global+60 for main" {
        $s = Get-CiHarnessStepSchedule -StepKey 'main'
        $s.GlobalS | Should -Be ($s.DeadmanS + 60)
        $s.StepS | Should -Be ($s.GlobalS + 60)
    }
}
