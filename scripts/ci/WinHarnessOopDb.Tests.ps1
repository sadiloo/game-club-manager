#Requires -Modules Pester
BeforeAll {
    . (Join-Path $PSScriptRoot "WinHarnessPostgres.ps1")
}

Describe "OOP DB connection policy" {
    It "rejects shared gameclub_test_ci on 5432" {
        $bad = "Host=localhost;Port=5432;Database=gameclub_test_ci;Username=postgres;Password=postgres"
        Test-CiGameClubTestDatabasePolicy -ConnectionString $bad | Should -Be $false
    }
    It "accepts unique gameclub_test_* on 55432" {
        $good = "Host=localhost;Port=55432;Database=gameclub_test_42_win;Username=gameclub;Password=gameclub"
        Test-CiGameClubTestDatabasePolicy -ConnectionString $good | Should -Be $true
    }
}
