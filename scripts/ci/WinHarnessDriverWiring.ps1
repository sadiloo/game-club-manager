# AST wiring checks for ci-integration.ps1 and ci-shell.ps1 (R7 blocker 2).
$ErrorActionPreference = "Stop"

function Test-CiHarnessAstCommandCallExists {
    param(
        [System.Management.Automation.Language.CommandAst[]]$CommandAsts,
        [string]$CommandName
    )
    foreach ($cmd in $CommandAsts) {
        if ($cmd.GetCommandName() -eq $CommandName) { return $true }
    }
    return $false
}

function Test-CiHarnessInvokePhaseInventoryNotNestedInIf {
    param([string]$ScriptPath)
    $tokens = $null
    $parseErrors = $null
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($ScriptPath, [ref]$tokens, [ref]$parseErrors)
    if ($parseErrors.Count -gt 0) { return $false }
    $calls = $ast.FindAll({
        $args[0] -is [System.Management.Automation.Language.CommandAst] -and
        $args[0].GetCommandName() -eq 'Invoke-CiHarnessPhaseInventoryIfScheduled'
    }, $true)
    foreach ($call in $calls) {
        $parent = $call.Parent
        while ($null -ne $parent) {
            if ($parent -is [System.Management.Automation.Language.IfStatementAst]) { return $false }
            $parent = $parent.Parent
        }
    }
    return ($calls.Count -gt 0)
}

function Test-CiIntegrationDeadmanStartFromSupervisor {
    param([string]$ScriptPath)
    $text = Get-Content -LiteralPath $ScriptPath -Raw
  return ($text -match '\$deadmanStart\s*=\s*Start-CiHarnessDeadmanSupervisor\b')
}

function Test-CiIntegrationCoreFirewallListPassesTestProject {
    param([string]$ScriptPath)
    $text = Get-Content -LiteralPath $ScriptPath -Raw
    if ($text -notmatch 'Write-VstestPhaseList[\s\S]{0,240}-testProject\s+\$coreFwProject') {
        return $false
    }
    return ($text -match 'Get-CiKioskIntegrationListTestProject\s+-PhaseName\s+"dotnet-test-pc-internet-firewall-core"')
}

function Test-CiShellDotNetTestUsesHelperNotBareDotnet {
    param([string]$ScriptPath)
    $text = Get-Content -LiteralPath $ScriptPath -Raw
    if ($text -match '(?m)^\s*&?\s*dotnet\s+test\b') { return $false }
    if ($text -notmatch 'Invoke-CiHarnessShellDotNetTestPhase') { return $false }
    return $true
}

function Test-CiShellTestExitCodeWiredToCompleteJob {
    param([string]$ScriptPath)
    $text = Get-Content -LiteralPath $ScriptPath -Raw
    if ($text -notmatch '\$testExitCode\s*=\s*Invoke-CiHarnessShellDotNetTestPhase\b') { return $false }
    if ($text -notmatch 'Complete-CiHarnessShellJob\s+-TestExitCode\s+\$testExitCode\b') { return $false }
    return $true
}

function Test-CiShellInventoryHelperInvokedWithPhaseLog {
    param([string]$ScriptPath)
    $text = Get-Content -LiteralPath $ScriptPath -Raw
    return ($text -match 'Write-CiShellInventoryDiscoveryLogs[\s\S]{0,200}-LogPhase\s+\{\s*param\(\$l\)\s*Write-PhaseLog')
}
