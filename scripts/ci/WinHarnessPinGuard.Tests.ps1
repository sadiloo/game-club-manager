#Requires -Modules Pester
BeforeAll {
    $repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
    . (Join-Path $PSScriptRoot 'WinHarnessCiYaml.ps1')
    . (Join-Path $PSScriptRoot 'WinHarnessPinGuard.ps1')
    $script:WorkflowPath = Join-Path $repoRoot '.github/workflows/ci.yml'
    $script:AssertScript = Join-Path $PSScriptRoot 'Assert-WinHarnessPesterSuite.ps1'
    $script:InvokeScript = Join-Path $PSScriptRoot 'Invoke-WinHarnessPester.ps1'
}

Describe "Pester suite pin guard (R14)" {
    It "all eight pin sites share the same literal ExpectedTotal" {
        $yamlPin = Get-CiHarnessPesterExpectedTotalFromWorkflow -WorkflowPath $script:WorkflowPath
        $yamlPin | Should -Not -BeNullOrEmpty
        $assertDefault = Get-CiHarnessPesterDefaultExpectedTotalFromScript -ScriptPath $script:AssertScript
        $invokeDefaults = @(Get-CiHarnessAllScriptExpectedTotalDefaults -ScriptPath $script:InvokeScript)
        $assertDefault | Should -Be $yamlPin
        $invokeDefaults.Count | Should -Be 2
        $invokeDefaults[0] | Should -Be $yamlPin
        $invokeDefaults[1] | Should -Be $yamlPin
        Get-CiHarnessPesterPinLiteralFromTestFile -TestFilePath (Join-Path $PSScriptRoot 'WinHarnessCiPesterStep.Tests.ps1') | Should -Be $yamlPin
        Get-CiHarnessPesterPinLiteralFromTestFile -TestFilePath (Join-Path $PSScriptRoot 'WinHarnessCiSurvivors.Tests.ps1') | Should -Be $yamlPin
        Get-CiHarnessPesterPinLiteralFromTestFile -TestFilePath (Join-Path $PSScriptRoot 'WinHarnessCiYaml.Tests.ps1') | Should -Be $yamlPin
        Get-CiHarnessPesterPinLiteralFromTestFile -TestFilePath (Join-Path $PSScriptRoot 'WinHarnessDriverBehavior.Tests.ps1') | Should -Be $yamlPin
    }
}
