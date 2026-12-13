#Requires -Modules Pester
BeforeAll {
    $repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
    . (Join-Path $PSScriptRoot "WinHarnessDriverWiring.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessProcessExit.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessKioskIntegrationInventory.ps1")
    $script:IntegrationPath = Join-Path $repoRoot "scripts/windows/ci-integration.ps1"
    $script:ShellPath = Join-Path $repoRoot "scripts/windows/ci-shell.ps1"
    $script:IntegrationText = Get-Content -LiteralPath $script:IntegrationPath -Raw
}

Describe "Driver wiring AST (R7 blocker 2)" {
    It "integration inventory call is not nested inside if (S1)" {
        Test-CiHarnessInvokePhaseInventoryNotNestedInIf -ScriptPath $script:IntegrationPath | Should -Be $true
    }
    It "integration deadman pid comes from Start-CiHarnessDeadmanSupervisor (S2)" {
        Test-CiIntegrationDeadmanStartFromSupervisor -ScriptPath $script:IntegrationPath | Should -Be $true
    }
    It "core firewall list passes -testProject (F1cf)" {
        Test-CiIntegrationCoreFirewallListPassesTestProject -ScriptPath $script:IntegrationPath | Should -Be $true
        Test-CiCoreFirewallListUsesCoreProject -IntegrationScriptText $script:IntegrationText -CoreFirewallArgsBlock $script:IntegrationText |
            Should -Be $true
    }
    It "integration exit paths use audited resolver (M8)" {
        Test-CiHarnessDriverScriptExitUsesFinalResolver -ScriptPath $script:IntegrationPath `
            -AllowedCommandNames @('Write-CiHarnessIntegrationScriptExitAudit') | Should -Be $true
    }
    It "shell dotnet test uses helper and wires testExitCode (N1/N2/S3)" {
        Test-CiShellDotNetTestUsesHelperNotBareDotnet -ScriptPath $script:ShellPath | Should -Be $true
        Test-CiShellTestExitCodeWiredToCompleteJob -ScriptPath $script:ShellPath | Should -Be $true
        Test-CiShellInventoryHelperInvokedWithPhaseLog -ScriptPath $script:ShellPath | Should -Be $true
    }
    It "shell exit uses Complete-CiHarnessShellJob and FinalExitCode (F2/S3)" {
        Test-CiHarnessDriverScriptExitUsesFinalResolver -ScriptPath $script:ShellPath `
            -AllowedCommandNames @('Complete-CiHarnessShellJob', '$script:FinalExitCode') | Should -Be $true
    }
}
