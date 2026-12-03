#Requires -Modules Pester
BeforeAll {
    . (Join-Path $PSScriptRoot "WinHarnessPostgres.ps1")
}

Describe "Postgres 55432 policy (S4/S5/S8 behavioural)" {
    It "S8 Get-CiHarnessPostgres55432DataRoot uses RUNNER_TEMP when set" {
        $prior = $env:RUNNER_TEMP
        $sentinel = Join-Path ([IO.Path]::GetTempPath()) "gcm-ci-sentinel-r5"
        New-Item -ItemType Directory -Force -Path $sentinel | Out-Null
        $env:RUNNER_TEMP = $sentinel
        try {
            $root = Get-CiHarnessPostgres55432DataRoot
            $root | Should -Match ([regex]::Escape($sentinel))
            $root | Should -Not -Match 'ProgramData\\Checkpoint'
        }
        finally {
            if ($null -eq $prior) { Remove-Item Env:RUNNER_TEMP -ErrorAction SilentlyContinue }
            else { $env:RUNNER_TEMP = $prior }
        }
    }
    It "S5 policy rejects harness DB on 5432" {
        Test-CiGameClubTestDatabasePolicy -ConnectionString 'Host=localhost;Port=5432;Database=gameclub_test_runner;Username=x' |
            Should -Be $false
    }
}