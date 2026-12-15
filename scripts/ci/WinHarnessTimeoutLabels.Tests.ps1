#Requires -Modules Pester
BeforeAll {
    $repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
    . (Join-Path $PSScriptRoot "WinHarnessSchedule.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessWallDeadmanMessage.ps1")
    $integration = Join-Path $repoRoot "scripts/windows/ci-integration.ps1"
    $script:IntegrationSource = if (Test-Path $integration) { Get-Content -Raw -LiteralPath $integration } else { "" }
}

Describe "Timeout label strings in harness" {
    It "deadman supervisor uses New-CiWallDeadmanMarkerMessage" {
        $deadman = Join-Path (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path "scripts/windows/ci-integration-deadman.ps1"
        $src = Get-Content -Raw -LiteralPath $deadman
        $src | Should -Match 'New-CiWallDeadmanMarkerMessage'
    }
    It "defines CI_WATCHDOG_TIMEOUT in integration driver" {
        $script:IntegrationSource | Should -Match 'CI_WATCHDOG_TIMEOUT'
    }
    It "defines CI_GLOBAL_DEADLINE in integration driver" {
        $script:IntegrationSource | Should -Match 'CI_GLOBAL_DEADLINE'
    }
}
