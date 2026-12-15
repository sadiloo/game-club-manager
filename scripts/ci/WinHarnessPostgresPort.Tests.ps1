#Requires -Modules Pester
BeforeAll {
    . (Join-Path $PSScriptRoot "WinHarnessPostgres.ps1")
}

Describe "Postgres harness port policy" {
    It "throws when test port not listening" {
        Mock Test-CiPostgresPortListening { return $false }
        { Assert-CiPostgresHarnessPort } | Should -Throw '*CI_POSTGRES_PORT*'
    }
    It "passes when 55432 listener is intended" {
        Mock Test-CiPostgresPortListening { return $true }
        { Assert-CiPostgresHarnessPort } | Should -Not -Throw
    }
}

Describe "Initialize-CiHarnessTestDatabaseEnv (S4d)" {
    It "sets GAMECLUB_TEST_DATABASE and GAMECLUB_DATABASE to Port=55432 gameclub_test_* when unset" {
        $origTest = [Environment]::GetEnvironmentVariable('GAMECLUB_TEST_DATABASE')
        $origDb = [Environment]::GetEnvironmentVariable('GAMECLUB_DATABASE')
        try {
            [Environment]::SetEnvironmentVariable('GAMECLUB_TEST_DATABASE', $null)
            [Environment]::SetEnvironmentVariable('GAMECLUB_DATABASE', $null)
            { Initialize-CiHarnessTestDatabaseEnv } | Should -Not -Throw
            $env:GAMECLUB_TEST_DATABASE | Should -Match 'Port=55432;'
            $env:GAMECLUB_TEST_DATABASE | Should -Match 'Database=gameclub_test_'
            $env:GAMECLUB_TEST_DATABASE | Should -Not -Match 'Port=5432;'
            $env:GAMECLUB_DATABASE | Should -Be $env:GAMECLUB_TEST_DATABASE
        }
        finally {
            [Environment]::SetEnvironmentVariable('GAMECLUB_TEST_DATABASE', $origTest)
            [Environment]::SetEnvironmentVariable('GAMECLUB_DATABASE', $origDb)
        }
    }
    It "replaces preset policy-violating Port=5432 value with Port=55432" {
        $origTest = [Environment]::GetEnvironmentVariable('GAMECLUB_TEST_DATABASE')
        $origDb = [Environment]::GetEnvironmentVariable('GAMECLUB_DATABASE')
        try {
            $bad = 'Host=localhost;Port=5432;Database=gameclub_test_bad;Username=gameclub;Password=gameclub'
            [Environment]::SetEnvironmentVariable('GAMECLUB_TEST_DATABASE', $bad)
            [Environment]::SetEnvironmentVariable('GAMECLUB_DATABASE', $bad)
            { Initialize-CiHarnessTestDatabaseEnv } | Should -Not -Throw
            $env:GAMECLUB_TEST_DATABASE | Should -Match 'Port=55432;'
            $env:GAMECLUB_TEST_DATABASE | Should -Match 'Database=gameclub_test_'
            $env:GAMECLUB_TEST_DATABASE | Should -Not -Match 'Port=5432;'
            $env:GAMECLUB_DATABASE | Should -Be $env:GAMECLUB_TEST_DATABASE
        }
        finally {
            [Environment]::SetEnvironmentVariable('GAMECLUB_TEST_DATABASE', $origTest)
            [Environment]::SetEnvironmentVariable('GAMECLUB_DATABASE', $origDb)
        }
    }
    It "keeps preset valid Port=55432 value unchanged" {
        $origTest = [Environment]::GetEnvironmentVariable('GAMECLUB_TEST_DATABASE')
        $origDb = [Environment]::GetEnvironmentVariable('GAMECLUB_DATABASE')
        try {
            $valid = 'Host=localhost;Port=55432;Database=gameclub_test_preset;Username=gameclub;Password=gameclub'
            [Environment]::SetEnvironmentVariable('GAMECLUB_TEST_DATABASE', $valid)
            [Environment]::SetEnvironmentVariable('GAMECLUB_DATABASE', $valid)
            { Initialize-CiHarnessTestDatabaseEnv } | Should -Not -Throw
            $env:GAMECLUB_TEST_DATABASE | Should -Be $valid
            $env:GAMECLUB_DATABASE | Should -Be $valid
        }
        finally {
            [Environment]::SetEnvironmentVariable('GAMECLUB_TEST_DATABASE', $origTest)
            [Environment]::SetEnvironmentVariable('GAMECLUB_DATABASE', $origDb)
        }
    }
}
