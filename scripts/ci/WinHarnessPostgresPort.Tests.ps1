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
