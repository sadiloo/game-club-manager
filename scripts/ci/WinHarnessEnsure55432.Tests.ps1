#Requires -Modules Pester
BeforeAll {
    $repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
    . (Join-Path $PSScriptRoot "WinHarnessPostgres.ps1")
    $script:EnsurePath = Join-Path $repoRoot "scripts/windows/ensure-ci-postgres-55432.ps1"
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

Describe "ensure-ci-postgres-55432.ps1 wiring (R4)" {
    It "ensure script assigns port and data only via harness helpers" {
        Test-CiEnsurePostgres55432ScriptWiring -EnsureScriptPath $script:EnsurePath | Should -Be $true
        Test-CiEnsurePostgres55432ScriptHasNoForbiddenLiterals -EnsureScriptPath $script:EnsurePath | Should -Be $true
    }
    It "ensure script does not use ProgramData\Checkpoint for PG data (S8c)" {
        $text = Get-Content -LiteralPath $script:EnsurePath -Raw
        $text | Should -Not -Match 'ProgramData\\Checkpoint'
        $text | Should -Match 'Get-CiHarnessPostgres55432DataRoot'
        $text | Should -Match 'Test-CiHarnessPostgresDataRootAllowed'
    }
    It "ensure script provisions database when port already listening (S4e)" {
        $text = Get-Content -LiteralPath $script:EnsurePath -Raw
        $text | Should -Match 'Test-CiPostgresPortListening\s+-Port\s+\$port'
        $text | Should -Match 'Assert-CiHarness55432DatabaseProvisioned'
    }
    It "ensure-ci-postgres-55432 must not exit 0 before database provision when port already listening" {
        $tokens = $null
        $parseErrors = $null
        $ast = [System.Management.Automation.Language.Parser]::ParseFile($script:EnsurePath, [ref]$tokens, [ref]$parseErrors)
        Test-CiEnsurePostgres55432ScriptListeningBranchHasNoExitReturn -Ast $ast | Should -Be $true
    }
}
