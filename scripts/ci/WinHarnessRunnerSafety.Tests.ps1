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
    It "Assert-WinHarnessPesterSuite has no try/catch around Invoke (N3e)" {
        $tokens = $null
        $parseErrors = $null
        $ast = [System.Management.Automation.Language.Parser]::ParseFile($script:AssertScript, [ref]$tokens, [ref]$parseErrors)
        $catches = $ast.FindAll({ $args[0] -is [System.Management.Automation.Language.CatchClauseAst] }, $true)
        $catches.Count | Should -Be 0
    }
    It "Assert-WinHarnessPesterSuite throws when swallowing-catch audit fails (G10)" {
        $text = Get-Content -LiteralPath $script:AssertScript -Raw
        $text | Should -Match "throw 'CI_ASSERT_RUNNER_SWALLOWS_FAILURES'"
        $text | Should -Not -Match "Write-Warning 'ignored'"
    }
}
