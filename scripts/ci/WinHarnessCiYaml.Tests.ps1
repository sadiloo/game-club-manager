#Requires -Modules Pester
BeforeAll {
    $repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
    . (Join-Path $PSScriptRoot "WinHarnessCiYaml.ps1")
    $script:WorkflowPath = Join-Path $repoRoot ".github/workflows/ci.yml"
}

Describe "CI workflow YAML parse (PyYAML)" {
    It "Assert-CiHarnessWorkflowYamlPrereq requires python3 and PyYAML (fail not skip)" {
        { Assert-CiHarnessWorkflowYamlPrereq } | Should -Not -Throw
    }
    It "parses linux harness Pester step from ci.yml" {
        $step = Get-CiWorkflowStepByName -WorkflowPath $script:WorkflowPath -JobId 'linux' -StepName 'win harness pester self-tests'
        $step | Should -Not -BeNullOrEmpty
        Get-CiHarnessPesterExpectedTotalFromWorkflow -WorkflowPath $script:WorkflowPath | Should -BeGreaterThan 0
    }
    It "linux job pins python3 PyYAML before harness parse (S7h)" {
        Test-CiHarnessLinuxPyYamlPinStepPresent -WorkflowPath $script:WorkflowPath | Should -Be $true
    }
    It "M7 Test-CiWorkflowStepRunsStrict rejects continue-on-error" {
        Test-CiWorkflowStepRunsStrict -Step @{
            name                = 'x'
            'continue-on-error' = $true
            run                 = 'echo ok'
        } | Should -Be $false
    }
    It "M7 Test-CiWorkflowStepRunsStrict rejects continue-on-error expression" {
        Test-CiWorkflowStepRunsStrict -Step @{
            name                = 'x'
            'continue-on-error' = '${{ true }}'
            run                 = 'echo ok'
        } | Should -Be $false
    }
    It "M7 Test-CiWorkflowStepRunsStrict rejects if false" {
        Test-CiWorkflowStepRunsStrict -Step @{
            name = 'x'
            if   = 'false'
            run  = 'echo ok'
        } | Should -Be $false
    }
    It "M7 Test-CiWorkflowStepRunsStrict rejects if false expression" {
        Test-CiWorkflowStepRunsStrict -Step @{
            name = 'x'
            if   = '${{ false }}'
            run  = 'echo ok'
        } | Should -Be $false
    }
    It "M7 Test-CiWorkflowStepRunsStrict rejects trailing semicolon exit 0" {
        Test-CiWorkflowStepRunsStrict -Step @{
            name = 'x'
            run  = "./scripts/ci/foo.ps1; exit 0"
        } | Should -Be $false
    }
    It "M7 Test-CiWorkflowStepRunsStrict rejects multiline run with exit 0" {
        Test-CiWorkflowStepRunsStrict -Step @{
            name = 'x'
            run  = @"
line1
exit 0
"@
        } | Should -Be $false
    }
    It "M7 Test-CiWorkflowStepRunsStrict rejects bash or-exit pattern" {
        Test-CiWorkflowStepRunsStrict -Step @{
            name = 'x'
            run  = "./scripts/ci/foo.ps1 || exit 0"
        } | Should -Be $false
        Test-CiWorkflowStepRunsStrict -Step @{
            name = 'x'
            run  = "./scripts/ci/foo.ps1 || true"
        } | Should -Be $false
    }
}
