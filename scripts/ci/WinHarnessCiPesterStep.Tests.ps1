#Requires -Modules Pester
BeforeAll {
    $repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
    . (Join-Path $PSScriptRoot "WinHarnessCiYaml.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessPesterCi.ps1")
    $script:WorkflowPath = Join-Path $repoRoot ".github/workflows/ci.yml"
    $script:AssertScript = Join-Path $PSScriptRoot "Assert-WinHarnessPesterSuite.ps1"
}

Describe "CI runs harness Pester self-tests (H-1, S7, N3)" {
    It "linux job strict step runs Assert-WinHarnessPesterSuite.ps1" {
        $step = Get-CiWorkflowStepByName -WorkflowPath $script:WorkflowPath -JobId 'linux' -StepName 'win harness pester self-tests'
        $step | Should -Not -BeNullOrEmpty
        Test-CiWorkflowStepRunsStrict -Step $step | Should -Be $true
        Get-CiHarnessPesterExpectedTotalFromWorkflow -WorkflowPath $script:WorkflowPath | Should -Be 112
    }
    It "Invoke-WinHarnessPester fails on wrong test count" {
        Mock Get-ChildItem { return @([pscustomobject]@{ FullName = '/tmp/fake.Tests.ps1' }) }
        Mock Import-Module { }
        Mock Invoke-Pester {
            return [pscustomobject]@{ TotalCount = 2; PassedCount = 2; FailedCount = 0; SkippedCount = 0 }
        }
        Mock Get-Module { return @([pscustomobject]@{ Path = 'x'; Version = [version]'5.0.0' }) }
        {
            . (Join-Path $PSScriptRoot "Invoke-WinHarnessPester.ps1")
            Invoke-WinHarnessPester -ExpectedTotal 112
        } | Should -Throw '*expected exactly 112*'
    }
    It "N3 missing Pester fails without auto-install" {
        Mock Get-Module { return @() }
        {
            . (Join-Path $PSScriptRoot "Invoke-WinHarnessPester.ps1")
            Invoke-WinHarnessPester -ExpectedTotal 112
        } | Should -Throw '*Pester module missing*'
    }
    It "Assert suite child pwsh with empty PSModulePath exits non-zero" {
        Invoke-CiHarnessPesterChildProcess -ScriptPath $script:AssertScript -ScriptArguments @('-ExpectedTotal', '112') |
            Should -Not -Be 0
    }
}
