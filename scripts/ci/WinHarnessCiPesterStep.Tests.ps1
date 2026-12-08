#Requires -Modules Pester
BeforeAll {
    $repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
    . (Join-Path $PSScriptRoot "WinHarnessCiYaml.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessPesterCi.ps1")
    $script:WorkflowPath = Join-Path $repoRoot ".github/workflows/ci.yml"
    $script:AssertScript = Join-Path $PSScriptRoot "Assert-WinHarnessPesterSuite.ps1"
    $script:PesterPin = Get-CiHarnessPesterExpectedTotalFromWorkflow -WorkflowPath $script:WorkflowPath
}

Describe "CI runs harness Pester self-tests (H-1, S7, N3)" {
    It "linux job strict step runs Assert-WinHarnessPesterSuite.ps1" {
        $step = Get-CiWorkflowStepByName -WorkflowPath $script:WorkflowPath -JobId 'linux' -StepName 'win harness pester self-tests'
        $step | Should -Not -BeNullOrEmpty
        Test-CiWorkflowStepRunsStrict -Step $step | Should -Be $true
        $script:PesterPin | Should -BeGreaterThan 0
    }
    It "Invoke-WinHarnessPester fails on wrong test count (S7f)" {
        Mock Get-ChildItem { return @([pscustomobject]@{ FullName = '/tmp/fake.Tests.ps1' }) }
        Mock Import-Module { }
        Mock Invoke-Pester {
            return [pscustomobject]@{ TotalCount = 2; PassedCount = 2; FailedCount = 0; SkippedCount = 0 }
        }
        Mock Get-Module { return @([pscustomobject]@{ Path = 'x'; Version = [version]'5.0.0' }) }
        {
            . (Join-Path $PSScriptRoot "Invoke-WinHarnessPester.ps1")
            Invoke-WinHarnessPester -ExpectedTotal $script:PesterPin
        } | Should -Throw "*expected exactly $($script:PesterPin)*"
        Mock Invoke-Pester {
            return [pscustomobject]@{ TotalCount = ($script:PesterPin - 1); PassedCount = ($script:PesterPin - 1); FailedCount = 0; SkippedCount = 0 }
        }
        {
            . (Join-Path $PSScriptRoot "Invoke-WinHarnessPester.ps1")
            Invoke-WinHarnessPester -ExpectedTotal $script:PesterPin
        } | Should -Throw "*expected exactly $($script:PesterPin)*"
        Mock Invoke-Pester {
            return [pscustomobject]@{ TotalCount = ($script:PesterPin + 1); PassedCount = ($script:PesterPin + 1); FailedCount = 0; SkippedCount = 0 }
        }
        {
            . (Join-Path $PSScriptRoot "Invoke-WinHarnessPester.ps1")
            Invoke-WinHarnessPester -ExpectedTotal $script:PesterPin
        } | Should -Throw "*expected exactly $($script:PesterPin)*"
    }
    It "N3 missing Pester fails without auto-install" {
        Mock Get-Module { return @() }
        {
            . (Join-Path $PSScriptRoot "Invoke-WinHarnessPester.ps1")
            Invoke-WinHarnessPester -ExpectedTotal $script:PesterPin
        } | Should -Throw '*Pester module missing*'
    }
    It "Assert suite child pwsh with empty module search exits non-zero" -Tag 'ChildPwshRecursion' {
        Invoke-CiHarnessPesterChildProcess -Mode 'Assert' -ExpectedTotal $script:PesterPin | Should -Not -Be 0
    }
    It "pinned ExpectedTotal matches script defaults (A-Pester-count-changed-77)" {
        $pin = Get-CiHarnessPesterExpectedTotalFromWorkflow -WorkflowPath $script:WorkflowPath
        $pin | Should -Not -BeNullOrEmpty
        Get-CiHarnessPesterDefaultExpectedTotalFromScript -ScriptPath $script:AssertScript | Should -Be $pin
        Get-CiHarnessPesterDefaultExpectedTotalFromScript -ScriptPath (Join-Path $PSScriptRoot 'Invoke-WinHarnessPester.ps1') | Should -Be $pin
    }
    It "N3e Assert-WinHarnessPesterSuite exits non-zero when Invoke fails" {
        $empty = Join-Path $PSScriptRoot '.pester-empty-module-search-n3e'
        New-Item -ItemType Directory -Force -Path $empty | Out-Null
        $pwsh = (Get-Command pwsh -ErrorAction Stop).Source
        $proc = Start-Process -FilePath $pwsh -ArgumentList @(
            '-NoProfile', '-File', $script:AssertScript, '-ExpectedTotal', "$($script:PesterPin)", '-PesterModuleSearchPath', $empty
        ) -PassThru -Wait -NoNewWindow
        $proc.ExitCode | Should -Not -Be 0
        $proc.ExitCode | Should -Not -Be $null
    }
}
