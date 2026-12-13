#Requires -Modules Pester
BeforeAll {
    . (Join-Path $PSScriptRoot "WinHarnessPostgres.ps1")
}

Describe "Postgres 55432 data directory (H-6, S5, S8)" {
    It "S8 Get-CiHarnessPostgres55432DataRoot uses ProgramData gcm-ci-pg55432 on Windows (not RUNNER_TEMP/Checkpoint)" {
        $onWindows = [System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform(
            [System.Runtime.InteropServices.OSPlatform]::Windows)
        $prior = $env:RUNNER_TEMP
        $priorPd = $env:ProgramData
        try {
            if ($onWindows) {
                $env:ProgramData = 'C:\ProgramData'
                $env:RUNNER_TEMP = 'D:\a\_temp'
                $p = Get-CiHarnessPostgres55432DataRoot
                $p | Should -Be (Join-Path 'C:\ProgramData' 'gcm-ci-pg55432')
                $p | Should -Match 'gcm-ci-pg55432$'
                $p | Should -Not -Match 'Checkpoint[\\/]'
                $p | Should -Not -Match ([regex]::Escape($env:RUNNER_TEMP))
                Test-CiHarnessPostgresDataRootAllowed -DataRoot $p | Should -Be $true
            }
            else {
                # Linux/macOS harness keeps temp-based roots for agent/CI Linux runs.
                $sentinel = Join-Path ([IO.Path]::GetTempPath()) "gcm-ci-h6-sentinel"
                New-Item -ItemType Directory -Force -Path $sentinel | Out-Null
                $env:RUNNER_TEMP = $sentinel
                if ([string]::IsNullOrWhiteSpace($env:ProgramData)) {
                    $env:ProgramData = Join-Path ([IO.Path]::GetTempPath()) 'gcm-ci-fake-programdata'
                }
                New-Item -ItemType Directory -Force -Path $env:ProgramData | Out-Null
                $p = Get-CiHarnessPostgres55432DataRoot
                $p | Should -Match ([regex]::Escape($sentinel))
                ($p -like "*$sentinel*") | Should -Be $true
                Test-CiHarnessPostgresDataRootAllowed -DataRoot $p | Should -Be $true
                ($p.Contains('ProgramData')) | Should -Be $false
                $p | Should -Not -Match 'Checkpoint[\\/]'
            }
        }
        finally {
            if ($null -eq $prior) { Remove-Item Env:RUNNER_TEMP -ErrorAction SilentlyContinue }
            else { $env:RUNNER_TEMP = $prior }
            if ($null -eq $priorPd) { Remove-Item Env:ProgramData -ErrorAction SilentlyContinue }
            else { $env:ProgramData = $priorPd }
        }
    }
    It "ensure harness port plan uses asserted port helpers not literals" {
        $port = Assert-CiHarnessPostgresTestPort
        Get-CiHarnessPostgresConfPortLine -Port $port | Should -Be "port = $port"
        Get-CiHarnessPostgresPgCtlPortOption -Port $port | Should -Be "-p $port"
        Test-CiHarnessPostgresDataRootAllowed -DataRoot (Get-CiHarnessPostgres55432DataRoot) | Should -Be $true
    }
    It "S5 policy rejects harness DB on Port=5432" {
        Test-CiGameClubTestDatabasePolicy -ConnectionString 'Host=localhost;Port=5432;Database=gameclub_test_runner;Username=x' |
            Should -Be $false
    }
}
