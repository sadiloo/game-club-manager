#Requires -Modules Pester
BeforeAll {
    $repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
    . (Join-Path $PSScriptRoot "WinHarnessCiYaml.ps1")
    $script:WorkflowPath = Join-Path $repoRoot ".github/workflows/ci.yml"
    $script:InvokeScript = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot "Invoke-WinHarnessPester.ps1")
    $script:AssertScript = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot "Assert-WinHarnessPesterSuite.ps1")
}

Describe "CI runs harness Pester self-tests (H-1, S7, N3)" {
    It "linux job strict step runs Assert-WinHarnessPesterSuite.ps1" {
        $step = Get-CiWorkflowStepByName -WorkflowPath $script:WorkflowPath -JobId 'linux' -StepName 'win harness pester self-tests'
        $step | Should -Not -BeNullOrEmpty
        Test-CiWorkflowStepRunsStrict -Step $step | Should -Be $true
        [string]$step.run | Should -Match 'Assert-WinHarnessPesterSuite\.ps1'
    }
    It "Invoke-WinHarnessPester fails on wrong test count" {
        $script:InvokeScript | Should -Match 'ExpectedTotal'
        $script:InvokeScript | Should -Match 'throw "Invoke-WinHarnessPester'
        $script:InvokeScript | Should -Not -Match 'Install-Module'
    }
    It "N3 missing Pester fails without auto-install" {
        Mock Get-Module { return @() }
        {
            . $script:InvokeScript
            Invoke-WinHarnessPester -ExpectedTotal 1
        } | Should -Throw '*Pester module missing*'
    }
    It "Assert suite delegates to Invoke with ExpectedTotal" {
        $script:AssertScript | Should -Match 'Invoke-WinHarnessPester\.ps1'
        $script:AssertScript | Should -Match 'ExpectedTotal'
        $script:AssertScript | Should -Not -Match 'Install-Module'
    }
}