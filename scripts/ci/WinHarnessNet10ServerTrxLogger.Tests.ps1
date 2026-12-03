#Requires -Modules Pester
BeforeAll {
    $repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
    . (Join-Path $PSScriptRoot "WinHarnessKioskIntegrationInventory.ps1")
    $script:IntegrationSource = Get-Content -Raw -LiteralPath (Join-Path $repoRoot "scripts/windows/ci-integration.ps1")
}

Describe "dotnet-test-net10-server trx logger wiring (DROPLOG guard)" {
    It "serverTestArgs passed to Invoke-DotNetWithWatchdog includes trx logger for kiosk-windows-server.trx" {
        Test-CiIntegrationNet10ServerArgsIncludeTrxLogger -IntegrationScriptText $script:IntegrationSource | Should -Be $true
    }
}
