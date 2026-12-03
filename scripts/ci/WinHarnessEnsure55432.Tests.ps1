#Requires -Modules Pester
BeforeAll {
    . (Join-Path $PSScriptRoot "WinHarnessPostgres.ps1")
}

Describe "55432 database provision helpers" {
    It "Test-CiHarness55432CreateDatabaseOutputAcceptable accepts exit 0" {
        Test-CiHarness55432CreateDatabaseOutputAcceptable -Output "" -ExitCode 0 | Should -Be $true
    }
    It "Test-CiHarness55432CreateDatabaseOutputAcceptable accepts already exists" {
        Test-CiHarness55432CreateDatabaseOutputAcceptable -Output "ERROR: database already exists" -ExitCode 1 | Should -Be $true
    }
    It "Test-CiHarness55432CreateDatabaseOutputAcceptable rejects other failures" {
        Test-CiHarness55432CreateDatabaseOutputAcceptable -Output "FATAL: permission denied" -ExitCode 1 | Should -Be $false
    }
    It "Assert-CiHarness55432DatabaseProvisioned throws when database missing after create" {
        Mock Invoke-CiHarness55432DatabaseCreateCli {
            return @{ ExitCode = 0; Output = "" }
        }
        Mock Invoke-CiHarness55432DatabaseExistsCli { return $false }
        {
            Assert-CiHarness55432DatabaseProvisioned -DatabaseName "gameclub_test_missing" -PsqlExecutable "psql" -Port (Get-CiHarnessPostgresTestPort)
        } | Should -Throw '*database missing*'
    }
    It "database provision uses harness test port from Assert-CiHarnessPostgresTestPort" {
        $port = Assert-CiHarnessPostgresTestPort
        Mock Invoke-CiHarness55432DatabaseCreateCli { return @{ ExitCode = 0; Output = "" } }
        Mock Invoke-CiHarness55432DatabaseExistsCli { return $true }
        { Assert-CiHarness55432DatabaseProvisioned -DatabaseName 'gameclub_test_x' -PsqlExecutable 'psql' -Port $port } |
            Should -Not -Throw
        Should -Invoke Invoke-CiHarness55432DatabaseCreateCli -ParameterFilter { $Port -eq $port }
    }
}
