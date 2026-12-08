#Requires -Modules Pester
BeforeAll {
    . (Join-Path $PSScriptRoot "WinHarnessDeadman.ps1")
}

Describe "Start-CiHarnessDeadmanSupervisor (S2)" {
    It "Test-CiHarnessDeadmanSupervisorStarted requires positive pid" {
        Test-CiHarnessDeadmanSupervisorStarted -StartResult @{ SupervisorPid = 4242 } | Should -Be $true
        Test-CiHarnessDeadmanSupervisorStarted -StartResult @{ SupervisorPid = 0 } | Should -Be $false
        Test-CiHarnessDeadmanSupervisorStarted -StartResult $null | Should -Be $false
    }
    It "Start-CiHarnessDeadmanSupervisor throws when Start-Process yields no pid" {
        Mock Start-Process { return [pscustomobject]@{ Id = 0 } }
        {
            Start-CiHarnessDeadmanSupervisor -PwshExe 'pwsh' -ArgumentList @('-File', 'x') -WorkingDirectory (Get-Location).Path
        } | Should -Throw '*invalid_supervisor_pid*'
    }
    It "Start-CiHarnessDeadmanSupervisor returns pid from Start-Process" {
        Mock Start-Process { return [pscustomobject]@{ Id = 9999; Handle = 1 } }
        $r = Start-CiHarnessDeadmanSupervisor -PwshExe 'pwsh' -ArgumentList @('-File', 'x') -WorkingDirectory (Get-Location).Path
        Test-CiHarnessDeadmanSupervisorStarted -StartResult $r | Should -Be $true
        $r.SupervisorPid | Should -Be 9999
    }
}
