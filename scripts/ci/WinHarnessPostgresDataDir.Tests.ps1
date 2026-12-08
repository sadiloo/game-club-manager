#Requires -Modules Pester
BeforeAll {
    . (Join-Path $PSScriptRoot "WinHarnessPostgres.ps1")
}

Describe "Postgres 55432 data directory (H-6, S5, S8)" {
    It "S8 Get-CiHarnessPostgres55432DataRoot honors RUNNER_TEMP" {
        $prior = $env:RUNNER_TEMP
        $priorPd = $env:ProgramData
        $sentinel = Join-Path ([IO.Path]::GetTempPath()) "gcm-ci-h6-sentinel"
        New-Item -ItemType Directory -Force -Path $sentinel | Out-Null
        $env:RUNNER_TEMP = $sentinel
        if ([string]::IsNullOrWhiteSpace($env:ProgramData)) {
            $env:ProgramData = Join-Path ([IO.Path]::GetTempPath()) 'gcm-ci-fake-programdata'
        }
        New-Item -ItemType Directory -Force -Path $env:ProgramData | Out-Null
        try {
            $p = Get-CiHarnessPostgres55432DataRoot
            $p | Should -Match ([regex]::Escape($sentinel))
            ($p -like "*$sentinel*") | Should -Be $true
            Test-CiHarnessPostgresDataRootAllowed -DataRoot $p | Should -Be $true
            ($p.Contains('ProgramData')) | Should -Be $false
            $p | Should -Not -Match 'Checkpoint[\\/]'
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
