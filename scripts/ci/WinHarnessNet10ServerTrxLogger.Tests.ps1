#Requires -Modules Pester
BeforeAll {
    . (Join-Path $PSScriptRoot "WinHarnessKioskIntegrationInventory.ps1")
}

Describe "dotnet-test-net10-server trx logger wiring (DROPLOG guard)" {
    It "trx logger helper accepts kiosk-windows-server.trx pattern" {
        $arrayText = @'
$serverTestArgs = @(
  "test", "tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj",
  "--results-directory", "artifacts",
  "--logger", "trx;LogFileName=kiosk-windows-server.trx"
)
'@
        Test-CiIntegrationArgumentArrayIncludesTrxLogger -ArrayText $arrayText | Should -Be $true
    }
    It "trx logger helper rejects missing results-directory" {
        $arrayText = '$x = @("trx;LogFileName=foo.trx")'
        Test-CiIntegrationArgumentArrayIncludesTrxLogger -ArrayText $arrayText | Should -Be $false
    }
}
