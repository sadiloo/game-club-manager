#Requires -Modules Pester
BeforeAll {
    $repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
    . (Join-Path $PSScriptRoot "WinHarnessPostgres.ps1")
    $script:EnsureScript = Join-Path $repoRoot "scripts/windows/ensure-ci-postgres-55432.ps1"
    $script:EnsureSource = Get-Content -Raw -LiteralPath $script:EnsureScript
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
            Assert-CiHarness55432DatabaseProvisioned -DatabaseName "gameclub_test_missing" -PsqlExecutable "psql"
        } | Should -Throw '*database missing*'
    }
    It "ensure-ci-postgres-55432 provisions database when port already listening" {
        $script:EnsureSource | Should -Match 'Assert-CiHarness55432DatabaseProvisioned'
        if ($script:EnsureSource -match '(?ms)if \(Test-CiPostgresPortListening[^\)]+\)\s*\{\s*Write-Host[^\}]+exit\s+0') {
            throw 'ensure-ci-postgres-55432 must not exit 0 before database provision when port already listening'
        }
    }
}
