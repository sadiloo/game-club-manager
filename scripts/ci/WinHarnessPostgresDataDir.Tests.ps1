#Requires -Modules Pester
BeforeAll {
    $repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
    . (Join-Path $PSScriptRoot "WinHarnessPostgres.ps1")
    $script:EnsureSource = Get-Content -Raw -LiteralPath (Join-Path $repoRoot "scripts/windows/ensure-ci-postgres-55432.ps1")
}

Describe "Postgres 55432 data directory (H-6, S5, S8)" {
    It "S8 Get-CiHarnessPostgres55432DataRoot honors RUNNER_TEMP" {
        $prior = $env:RUNNER_TEMP
        $sentinel = Join-Path ([IO.Path]::GetTempPath()) "gcm-ci-h6-sentinel"
        New-Item -ItemType Directory -Force -Path $sentinel | Out-Null
        $env:RUNNER_TEMP = $sentinel
        try {
            $p = Get-CiHarnessPostgres55432DataRoot
            $p | Should -Match ([regex]::Escape($sentinel))
            $p | Should -Not -Match '\\ProgramData\\Checkpoint'
        }
        finally {
            if ($null -eq $prior) { Remove-Item Env:RUNNER_TEMP -ErrorAction SilentlyContinue }
            else { $env:RUNNER_TEMP = $prior }
        }
    }
    It "ensure-ci-postgres-55432 does not use ProgramData\Checkpoint for PG data" {
        $script:EnsureSource | Should -Not -Match 'ProgramData\\Checkpoint\\pg55432'
        $script:EnsureSource | Should -Match 'Get-CiHarnessPostgres55432DataRoot'
    }
    It "S5 policy rejects harness DB on Port=5432" {
        Test-CiGameClubTestDatabasePolicy -ConnectionString 'Host=localhost;Port=5432;Database=gameclub_test_runner;Username=x' |
            Should -Be $false
    }
}
