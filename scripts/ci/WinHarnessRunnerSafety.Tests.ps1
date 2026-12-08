#Requires -Modules Pester
BeforeAll {
    . (Join-Path $PSScriptRoot 'WinHarnessRunnerSafety.ps1')
    $script:AssertScript = Join-Path $PSScriptRoot 'Assert-WinHarnessPesterSuite.ps1'
    $script:InvokeScript = Join-Path $PSScriptRoot 'Invoke-WinHarnessPester.ps1'
}

Describe "Pester runner must not mask failures (R11, G10)" {
    It "Assert-WinHarnessPesterSuite has no catch that exits 0" {
        Test-CiHarnessScriptHasNoSwallowingCatch -ScriptPath $script:AssertScript | Should -Be $true
    }
    It "Invoke-WinHarnessPester has no catch that exits 0" {
        Test-CiHarnessScriptHasNoSwallowingCatch -ScriptPath $script:InvokeScript | Should -Be $true
    }
}
