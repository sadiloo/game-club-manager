#Requires -Modules Pester
BeforeAll {
    $repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
    . (Join-Path $PSScriptRoot "WinHarnessDotNetWatchdog.ps1")
}

Describe "WinHarnessDotNetWatchdog stall helpers" {
    It "detects stalled console when log age exceeds threshold" {
        $start = (Get-Date).ToUniversalTime().AddMinutes(-10)
        $last = (Get-Date).ToUniversalTime().AddMinutes(-7)
        Test-CiHarnessDotNetConsoleLogStalled -StdoutLogPath "x.log" -PhaseWaitStartUtc $start `
            -LastLogActivityUtc $last -StallThresholdMs 360000 -PreviousLength 100 -CurrentLength 100 |
            Should -Be $true
    }
    It "does not stall during grace period" {
        $start = (Get-Date).ToUniversalTime().AddSeconds(-30)
        $last = (Get-Date).ToUniversalTime().AddSeconds(-30)
        Test-CiHarnessDotNetConsoleLogStalled -StdoutLogPath "x.log" -PhaseWaitStartUtc $start `
            -LastLogActivityUtc $last -StallThresholdMs 360000 -PreviousLength 0 -CurrentLength 0 |
            Should -Be $false
    }
    It "clears stall when stdout grows" {
        $start = (Get-Date).ToUniversalTime().AddMinutes(-10)
        $last = (Get-Date).ToUniversalTime().AddMinutes(-7)
        Test-CiHarnessDotNetConsoleLogStalled -StdoutLogPath "x.log" -PhaseWaitStartUtc $start `
            -LastLogActivityUtc $last -StallThresholdMs 360000 -PreviousLength 10 -CurrentLength 20 |
            Should -Be $false
    }
    It "uses firewall console log path under artifacts" {
        $p = Get-CiHarnessFirewallConsoleLogPath -RepoRoot $repoRoot
        $p | Should -Match 'artifacts[\\/]kiosk-windows-pc-internet-firewall-console\.log$'
    }
}
