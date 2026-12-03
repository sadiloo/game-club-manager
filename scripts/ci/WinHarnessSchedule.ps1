# S51-C1 measured schedule (plan.md @ b348e23). Pure functions for tests + ci-integration.
$ErrorActionPreference = "Stop"

function Get-CiHarnessStepSchedule {
    param(
        [ValidateSet('main', 'firewall', 'shell')]
        [string]$StepKey
    )
    switch ($StepKey) {
        'main' {
            return @{
                StepKey              = 'main'
                SumCapS              = 4935
                DeadmanS             = 5160
                GlobalS              = 5220
                StepS                = 5280
                StepTimeoutMinutes   = 88
                JobTimeoutMinutes    = $null
            }
        }
        'firewall' {
            return @{
                StepKey              = 'firewall'
                SumCapS              = 2726
                DeadmanS             = 2940
                GlobalS              = 3000
                StepS                = 3060
                StepTimeoutMinutes   = 51
                JobTimeoutMinutes    = 161
            }
        }
        'shell' {
            return @{
                StepKey              = 'shell'
                SumCapS              = 4384
                DeadmanS             = 4620
                GlobalS              = 4680
                StepS                = 4740
                StepTimeoutMinutes   = 79
                JobTimeoutMinutes    = 91
            }
        }
    }
}

function Get-CiHarnessMainPhaseCapsS {
    return [ordered]@{
        'script-entry'                               = 128
        'dotnet-build-1'                             = 227
        'dotnet-build-2'                             = 123
        'dotnet-build-3'                             = 123
        'dotnet-build-4'                             = 123
        'dotnet-build-5'                             = 124
        'dotnet-build-6'                             = 125
        'dotnet-build-7'                             = 305
        'day-initial'                                = 331
        'dotnet-test-net10-server'                   = 315
        'dotnet-test-net48-live-checkpoint'          = 386
        'day-post-net10'                             = 329
        'night-wpf'                                  = 330
        'dotnet-test-net48-wpf-night'                = 318
        'day-post-night-wpf'                         = 307
        'dotnet-test-net48-host-timer-fail'          = 373
        'dotnet-test-net48-guard-wpf-host-timers'    = 310
        'dotnet-test-net48-guard-wpf-wpf-server'     = 356
        'dotnet-test-pc-special-band-oracle'         = 302
    }
}

function Get-CiHarnessFirewallPhaseCapsS {
    return [ordered]@{
        'script-entry'                             = 307
        'firewall-only'                            = 307
        'dotnet-test-pc-internet-firewall-core'    = 302
        'dotnet-test-pc-internet-firewall'         = 1810
    }
}

function Get-CiHarnessShellPhaseCapsS {
    return [ordered]@{
        'dotnet-publish-server'                    = 300
        'dotnet-build-shell'                       = 300
        'dotnet-build-shell-integration-tests'     = 300
        'shell-windowshell-inventory'              = 300
        'dotnet-test-windows-shell'                = 3184
    }
}

function Get-CiHarnessSumCapS {
    param([hashtable]$PhaseCaps)
    $sum = 0
    foreach ($k in $PhaseCaps.Keys) { $sum += [int]$PhaseCaps[$k] }
    return $sum
}

function Get-CiHarnessDeadmanS {
    param([int]$SumCapS)
    return [int]([Math]::Ceiling(($SumCapS + 180) / 60.0) * 60)
}

function Get-CiHarnessGlobalS {
    param([int]$DeadmanS)
    return $DeadmanS + 60
}

function Get-CiHarnessStepS {
    param([int]$GlobalS)
    return $GlobalS + 60
}

function Test-CiTimeoutScheduleChain {
    param(
        [int]$SumCapS,
        [int]$DeadmanS,
        [int]$GlobalS,
        [int]$StepS,
        [int]$StepTimeoutMinutes
    )
    $expectedDeadman = Get-CiHarnessDeadmanS -SumCapS $SumCapS
    $expectedGlobal = Get-CiHarnessGlobalS -DeadmanS $expectedDeadman
    $expectedStep = Get-CiHarnessStepS -GlobalS $expectedGlobal
    $expectedMin = [int][Math]::Ceiling($expectedStep / 60.0)
    if ($DeadmanS -ne $expectedDeadman) { return $false }
    if ($GlobalS -ne $expectedGlobal) { return $false }
    if ($StepS -ne $expectedStep) { return $false }
    if ($StepTimeoutMinutes -ne $expectedMin) { return $false }
    if ($DeadmanS -le ($SumCapS + 180)) { return $false }
    if ($GlobalS -ne ($DeadmanS + 60)) { return $false }
    if ($StepS -ne ($GlobalS + 60)) { return $false }
    return $true
}

function Assert-CiTimeoutScheduleValid {
    param(
        [ValidateSet('main', 'firewall', 'shell')]
        [string]$StepKey
    )
    $sched = Get-CiHarnessStepSchedule -StepKey $StepKey
    if (-not (Test-CiTimeoutScheduleChain -SumCapS $sched.SumCapS -DeadmanS $sched.DeadmanS -GlobalS $sched.GlobalS `
            -StepS $sched.StepS -StepTimeoutMinutes $sched.StepTimeoutMinutes)) {
        throw "CI_DEADMAN_SCHEDULE_INVALID step=$StepKey sum=$($sched.SumCapS) deadman=$($sched.DeadmanS)"
    }
    $caps = switch ($StepKey) {
        'main' { Get-CiHarnessMainPhaseCapsS }
        'firewall' { Get-CiHarnessFirewallPhaseCapsS }
        'shell' { Get-CiHarnessShellPhaseCapsS }
    }
    $sumFromCaps = Get-CiHarnessSumCapS -PhaseCaps $caps
    if ($sumFromCaps -ne $sched.SumCapS) {
        throw "CI_DEADMAN_SCHEDULE_INVALID step=$StepKey cap_table_sum=$sumFromCaps expected=$($sched.SumCapS)"
    }
}

function Initialize-CiHarnessPhaseCapTable {
    param([ValidateSet('main', 'firewall', 'shell')][string]$StepKey)
    $caps = switch ($StepKey) {
        'main' { Get-CiHarnessMainPhaseCapsS }
        'firewall' { Get-CiHarnessFirewallPhaseCapsS }
        'shell' { Get-CiHarnessShellPhaseCapsS }
    }
    return $caps
}

function Get-CiHarnessPhaseCapMs {
    param(
        [string]$PhaseName,
        [hashtable]$PhaseCapTable,
        [int]$FallbackMs
    )
    if ($null -ne $PhaseCapTable -and $PhaseCapTable.Contains($PhaseName)) {
        return [int]$PhaseCapTable[$PhaseName] * 1000
    }
    return $FallbackMs
}

function Get-CiHarnessKioskJobTimeoutMinutes {
    $main = Get-CiHarnessStepSchedule -StepKey 'main'
    $fw = Get-CiHarnessStepSchedule -StepKey 'firewall'
    $setupMin = 20
    return $main.StepTimeoutMinutes + $fw.StepTimeoutMinutes + $setupMin + 2
}

function Get-CiHarnessShellJobTimeoutMinutes {
    return (Get-CiHarnessStepSchedule -StepKey 'shell').JobTimeoutMinutes
}
