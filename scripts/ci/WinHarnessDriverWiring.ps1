# AST wiring checks for ci-integration.ps1 and ci-shell.ps1.
$ErrorActionPreference = "Stop"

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
    $tokens = $null
    $parseErrors = $null
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($ScriptPath, [ref]$tokens, [ref]$parseErrors)
    if ($parseErrors.Count -gt 0) { return $false }
    $assigns = @($ast.FindAll({
        $args[0] -is [System.Management.Automation.Language.AssignmentStatementAst] -and
        $args[0].Left.Extent.Text.Trim() -eq '$deadmanStart'
    }, $true))
    if ($assigns.Count -ne 1) { return $false }
    $rhs = $assigns[0].Right
    if ($rhs -is [System.Management.Automation.Language.CommandAst]) {
        return ($rhs.GetCommandName() -eq 'Start-CiHarnessDeadmanSupervisor')
    }
    if ($rhs -is [System.Management.Automation.Language.PipelineAst]) {
        $el = $rhs.PipelineElements | Select-Object -First 1
        if ($el -is [System.Management.Automation.Language.CommandAst]) {
            return ($el.GetCommandName() -eq 'Start-CiHarnessDeadmanSupervisor')
        }
    }
    return $false
}

function Test-CiCommandAstHasBoundVariableParam {
    param(
        [System.Management.Automation.Language.CommandAst]$CommandAst,
        [string]$ParameterName,
        [string]$VariableName
    )
    foreach ($arg in $CommandAst.CommandElements) {
        if ($arg -is [System.Management.Automation.Language.CommandParameterAst]) {
            if ($arg.ParameterName -ne $ParameterName) { continue }
            $expr = $arg.Argument
            if ($expr -is [System.Management.Automation.Language.VariableExpressionAst]) {
                return ($expr.Extent.Text.Trim() -eq $VariableName)
            }
        }
    }
    return $false
}

function Test-CiIntegrationCoreFirewallListPassesTestProject {
    param([string]$ScriptPath)
    $tokens = $null
    $parseErrors = $null
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($ScriptPath, [ref]$tokens, [ref]$parseErrors)
    if ($parseErrors.Count -gt 0) { return $false }
    $coreAssigns = @($ast.FindAll({
        $args[0] -is [System.Management.Automation.Language.AssignmentStatementAst] -and
        $args[0].Left.Extent.Text.Trim() -eq '$coreFwProject'
    }, $true))
    if ($coreAssigns.Count -ne 1) { return $false }
    $rhs = $coreAssigns[0].Right
    if ($rhs -is [System.Management.Automation.Language.CommandExpressionAst]) {
        $rhs = $rhs.Expression
    }
    if ($rhs -is [System.Management.Automation.Language.PipelineAst]) {
        $el = $rhs.PipelineElements | Select-Object -First 1
        if ($el -is [System.Management.Automation.Language.CommandAst]) { $rhs = $el }
        if ($el -is [System.Management.Automation.Language.CommandExpressionAst]) { $rhs = $el.Expression }
    }
    if (-not ($rhs -is [System.Management.Automation.Language.CommandAst])) { return $false }
    if ($rhs.GetCommandName() -ne 'Get-CiKioskIntegrationListTestProject') { return $false }
    $writes = $ast.FindAll({
        $args[0] -is [System.Management.Automation.Language.CommandAst] -and
        $args[0].GetCommandName() -eq 'Write-VstestPhaseList'
    }, $true)
    foreach ($w in $writes) {
        $text = $w.Extent.Text
        if ($text -notmatch 'dotnet-test-pc-internet-firewall-core') { continue }
        if ($text.Contains('-testProject $coreFwProject')) { return $true }
        if (Test-CiCommandAstHasBoundVariableParam -CommandAst $w -ParameterName 'testProject' -VariableName '$coreFwProject') {
            return $true
        }
    }
    return $false
}

function Test-CiCommandAstIsDotnetTestInvocation {
    param([System.Management.Automation.Language.CommandAst]$CommandAst)
    $name = $CommandAst.GetCommandName()
    if ($name -eq 'dotnet') {
        foreach ($el in $CommandAst.CommandElements) {
            if ($el -is [System.Management.Automation.Language.StringConstantExpressionAst]) {
                if ($el.Value -eq 'test') { return $true }
            }
        }
    }
    if ($name -eq '&') {
        $str = $CommandAst.Extent.Text
        if ($str -match 'dotnet(\.exe)?' -and $str -match '\btest\b') { return $true }
    }
    return $false
}

function Test-CiShellDotNetTestUsesHelperNotBareDotnet {
    param([string]$ScriptPath)
    $tokens = $null
    $parseErrors = $null
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($ScriptPath, [ref]$tokens, [ref]$parseErrors)
    if ($parseErrors.Count -gt 0) { return $false }
    $cmds = $ast.FindAll({ $args[0] -is [System.Management.Automation.Language.CommandAst] }, $true)
    $hasHelper = $false
    foreach ($cmd in $cmds) {
        if ($cmd.GetCommandName() -eq 'Invoke-CiHarnessShellDotNetTestPhase') { $hasHelper = $true }
        if (Test-CiCommandAstIsDotnetTestInvocation -CommandAst $cmd) { return $false }
    }
    return $hasHelper
}

function Test-CiShellTestExitCodeWiredToCompleteJob {
    param([string]$ScriptPath)
    $tokens = $null
    $parseErrors = $null
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($ScriptPath, [ref]$tokens, [ref]$parseErrors)
    if ($parseErrors.Count -gt 0) { return $false }
    $invokeAssigns = @($ast.FindAll({
        if ($args[0] -isnot [System.Management.Automation.Language.AssignmentStatementAst]) { return $false }
        if ($args[0].Left.Extent.Text.Trim() -ne '$testExitCode') { return $false }
        $r = $args[0].Right
        if ($r -is [System.Management.Automation.Language.CommandExpressionAst]) { $r = $r.Expression }
        if ($r -is [System.Management.Automation.Language.PipelineAst]) {
            $el = $r.PipelineElements | Select-Object -First 1
            if ($el -is [System.Management.Automation.Language.CommandAst]) { $r = $el }
            if ($el -is [System.Management.Automation.Language.CommandExpressionAst]) { $r = $el.Expression }
        }
        return ($r -is [System.Management.Automation.Language.CommandAst] -and
            $r.GetCommandName() -eq 'Invoke-CiHarnessShellDotNetTestPhase')
    }, $true))
    if ($invokeAssigns.Count -ne 1) { return $false }
    $text = Get-Content -LiteralPath $ScriptPath -Raw
    return ($text -match 'Complete-CiHarnessShellJob[\s\S]{0,120}-TestExitCode\s+\$testExitCode\b')
}

function Test-CiShellInventoryHelperInvokedWithPhaseLog {
    param([string]$ScriptPath)
    $tokens = $null
    $parseErrors = $null
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($ScriptPath, [ref]$tokens, [ref]$parseErrors)
    if ($parseErrors.Count -gt 0) { return $false }
    $calls = $ast.FindAll({
        $args[0] -is [System.Management.Automation.Language.CommandAst] -and
        $args[0].GetCommandName() -eq 'Write-CiShellInventoryDiscoveryLogs'
    }, $true)
    foreach ($call in $calls) {
        foreach ($arg in $call.CommandElements) {
            if ($arg -is [System.Management.Automation.Language.CommandParameterAst] -and $arg.ParameterName -eq 'LogPhase') {
                return $true
            }
        }
    }
    return $false
}
