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
    It "no other script under scripts/ci carries a literal ExpectedTotal default (R9-5)" {
        $allowed = @('Assert-WinHarnessPesterSuite.ps1', 'Invoke-WinHarnessPester.ps1')
        $stale = [System.Collections.Generic.List[string]]::new()
        foreach ($f in (Get-ChildItem -Path $PSScriptRoot -Filter '*.ps1' -File)) {
            if ($f.Name -in $allowed) { continue }
            $defs = @(Get-CiHarnessAllScriptExpectedTotalDefaults -ScriptPath $f.FullName)
            if ($defs.Count -gt 0) {
                $stale.Add("$($f.Name):$($defs -join ',')")
            }
        }
        $stale | Should -BeNullOrEmpty
    }
}
