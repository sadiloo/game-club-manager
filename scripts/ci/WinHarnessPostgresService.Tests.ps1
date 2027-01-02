#Requires -Modules Pester
BeforeAll {
    . (Join-Path $PSScriptRoot "WinHarnessPostgres.ps1")
    $repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
    $script:EnsurePath = Join-Path $repoRoot "scripts/windows/ensure-ci-postgres-55432.ps1"
}

Describe "CI PostgreSQL 55432 Windows service helpers" {
    It "Register-CiHarnessPostgres55432WindowsService skips when service already registered" {
        Mock Test-CiHarnessPostgres55432ServiceRegistered { return $true }
        Mock Invoke-CiHarnessPostgres55432NativePgCtl { throw 'pg_ctl register should not run when service already registered' }
        $res = Register-CiHarnessPostgres55432WindowsService -PgCtlExecutable 'pg_ctl' -DataRoot 'C:\data' -Port (Get-CiHarnessPostgresTestPort)
        $res.Skipped | Should -Be $true
        $res.ExitCode | Should -Be 0
    }
    It "Register-CiHarnessPostgres55432WindowsService invokes pg_ctl register when not registered" {
        Mock Test-CiHarnessPostgres55432ServiceRegistered { return $false }
        Mock Invoke-CiHarnessPostgres55432NativePgCtl { return 0 }
        $res = Register-CiHarnessPostgres55432WindowsService -PgCtlExecutable 'C:\bin\pg_ctl.exe' -DataRoot 'C:\data' -Port (Get-CiHarnessPostgresTestPort)
        $res.Skipped | Should -Be $false
        $res.Registered | Should -Be $true
        Should -Invoke Invoke-CiHarnessPostgres55432NativePgCtl -ParameterFilter {
            $PgCtlExecutable -eq 'C:\bin\pg_ctl.exe' -and $ArgumentList -contains 'register'
        } -Times 1 -Exactly
    }
    It "Get-CiHarnessPostgres55432LogTailText returns trailing server.log lines" {
        $dir = Join-Path $TestDrive 'pgdata'
        New-Item -ItemType Directory -Force -Path $dir | Out-Null
        $log = Join-Path $dir 'server.log'
        Set-Content -LiteralPath $log -Value @('line-one', 'line-two-last') -Encoding ascii
        Get-CiHarnessPostgres55432LogTailText -LogPath $log -TailLines 5 | Should -Match 'line-two-last'
    }
    It "Wait-CiPostgresPortListening returns false when port stays closed" {
        Mock Test-CiPostgresPortListening { return $false }
        Wait-CiPostgresPortListening -Port (Get-CiHarnessPostgresTestPort) -TimeoutSeconds 1 -PollIntervalSeconds 1 | Should -Be $false
    }
    It "Assert-CiHarnessPostgres55432ServiceReady dumps diagnostics and throws when register fails" {
        Mock Set-CiHarnessPostgres55432DataDirAcl {}
        Mock Register-CiHarnessPostgres55432WindowsService {
            return @{ Registered = $false; ExitCode = 3; Skipped = $false }
        }
        Mock Write-CiHarnessPostgres55432FailureDiagnostics {}
        {
            Assert-CiHarnessPostgres55432ServiceReady -PgCtlExecutable 'pg_ctl' -DataRoot 'C:\data' -Port (Get-CiHarnessPostgresTestPort) -ReadyTimeoutSeconds 1
        } | Should -Throw '*CI_POSTGRES_55432_SERVICE_REGISTER_FAILED*'
        Should -Invoke Write-CiHarnessPostgres55432FailureDiagnostics -Times 1 -Exactly
    }
}

Describe "ensure-ci-postgres-55432.ps1 service wiring (TASK-2026-CI-D)" {
    It "ensure script uses harness service readiness helper instead of pg_ctl start" {
        $text = Get-Content -LiteralPath $script:EnsurePath -Raw
        $text | Should -Match 'Assert-CiHarnessPostgres55432ServiceReady'
        $text | Should -Not -Match 'pg_ctl\s+-D\s+\$data\s+-l'
    }
    It "ensure script wiring guards still pass after service migration" {
        Test-CiEnsurePostgres55432ScriptWiring -EnsureScriptPath $script:EnsurePath | Should -Be $true
        Test-CiEnsurePostgres55432ScriptHasNoForbiddenLiterals -EnsureScriptPath $script:EnsurePath | Should -Be $true
    }
}
