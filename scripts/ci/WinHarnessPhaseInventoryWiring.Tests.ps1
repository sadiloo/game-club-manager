#Requires -Modules Pester
BeforeAll {
    $repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
    . (Join-Path $PSScriptRoot "WinHarnessKioskIntegrationInventory.ps1")
    $script:IntegrationSource = Get-Content -Raw -LiteralPath (Join-Path $repoRoot "scripts/windows/ci-integration.ps1")
}

Describe "Kiosk integration inventory wiring" {
    It "Invoke-DotNetWithWatchdog asserts phase inventory when tests discovered" {
        Test-CiIntegrationWatchdogAssertsInventory -IntegrationScriptText $script:IntegrationSource | Should -Be $true
    }
    It "F1 call-site uses Test-CiShouldRunPhaseInventoryGate not discovered-only" {
        Test-CiIntegrationUsesInventoryGateCondition -IntegrationScriptText $script:IntegrationSource | Should -Be $true
    }
    It "every listed test phase provides trx path or console log or trx logger" {
        $phases = Get-CiKioskIntegrationInventoryPhaseNames
        $missing = @()
        foreach ($p in $phases) {
            if (-not (Test-CiIntegrationPhaseHasInventoryCountSource -IntegrationScriptText $script:IntegrationSource -PhaseName $p)) {
                $missing += $p
            }
        }
        $missing | Should -BeNullOrEmpty
    }
}
