#Requires -Modules Pester
BeforeAll {
    . (Join-Path $PSScriptRoot "WinHarnessInventory.ps1")
}

Describe "TRX skipped and NotExecuted" {
    It "does not count Skipped toward executed" {
        $trx = [System.IO.Path]::GetTempFileName() + ".trx"
        $xml = @'
<?xml version="1.0" encoding="utf-8"?>
<TestRun>
  <Results>
    <UnitTestResult testName="A" outcome="Skipped" />
    <UnitTestResult testName="B" outcome="Skipped" />
  </Results>
</TestRun>
'@
        try {
            Set-Content -LiteralPath $trx -Value $xml -Encoding UTF8
            $counts = Get-VstestTrxResultCounts -TrxPath $trx
            $counts.Executed | Should -Be 0
            $counts.Skipped | Should -Be 2
            { Assert-PhaseInventory -Name 'dotnet-test-x' -Discovered 2 -Executed $counts.Executed } | Should -Throw '*executed=0*'
        } finally {
            Remove-Item -LiteralPath $trx -Force -ErrorAction SilentlyContinue
        }
    }
    It "does not count NotExecuted toward executed" {
        $trx = [System.IO.Path]::GetTempFileName() + ".trx"
        $xml = @'
<?xml version="1.0" encoding="utf-8"?>
<TestRun>
  <Results>
    <UnitTestResult testName="A" outcome="NotExecuted" />
  </Results>
</TestRun>
'@
        try {
            Set-Content -LiteralPath $trx -Value $xml -Encoding UTF8
            (Get-VstestTrxResultCounts -TrxPath $trx).Executed | Should -Be 0
        } finally {
            Remove-Item -LiteralPath $trx -Force -ErrorAction SilentlyContinue
        }
    }
}
