# Harness process exit resolution (integration + shell drivers) — AST audit.
$ErrorActionPreference = "Stop"
if (-not (Get-Command -Name Update-CiHarnessFinalExitCodeFromTest -ErrorAction SilentlyContinue)) {
    . (Join-Path $PSScriptRoot "WinHarnessShellExit.ps1")
}
if (-not (Get-Command -Name Invoke-CiHarnessDotNetPhase -ErrorAction SilentlyContinue)) {
    . (Join-Path $PSScriptRoot "WinHarnessDotNetPhase.ps1")
}
if (-not (Get-Command -Name Get-CiHarnessPhaseCapMs -ErrorAction SilentlyContinue)) {
    . (Join-Path $PSScriptRoot "WinHarnessSchedule.ps1")
}

function Get-CiHarnessIntegrationProcessExitCode {
    param([int]$FinalExitCode)
    return $FinalExitCode
}

function Write-CiHarnessIntegrationScriptExitAudit {
    param(
        [int]$FinalExitCode,
        [scriptblock]$LogPhase,
        [scriptblock]$LogHost = { param($l) Write-Host $l }
    )
    $line = "SCRIPT_EXIT FinalExitCode=$FinalExitCode LASTEXITCODE=$LASTEXITCODE"
    if ($null -ne $LogPhase) { & $LogPhase $line }
    & $LogHost "ci-integration.ps1 completed."
    return (Get-CiHarnessIntegrationProcessExitCode -FinalExitCode $FinalExitCode)
}

function Get-CiHarnessCommandAstFromPipeline {
    param([System.Management.Automation.Language.PipelineAst]$PipelineAst)
    if ($null -eq $PipelineAst) { return $null }
    $node = $PipelineAst
    while ($true) {
        if ($node -is [System.Management.Automation.Language.ParenExpressionAst]) {
            $node = $node.Pipeline
            continue
        }
        break
    }
    if ($node -is [System.Management.Automation.Language.PipelineAst]) {
        if ($node.PipelineElements.Count -ne 1) { return $null }
        $el = $node.PipelineElements[0]
        if ($el -is [System.Management.Automation.Language.CommandAst]) { return $el }
        if ($el -is [System.Management.Automation.Language.CommandExpressionAst]) {
            $innerCmd = $el.Expression
            if ($innerCmd -is [System.Management.Automation.Language.CommandAst]) { return $innerCmd }
        }
    }
    return $null
}

function Get-CiHarnessVariableExpressionFromCondition {
    param($ConditionAst)
    if ($null -eq $ConditionAst) { return $null }
    if ($ConditionAst -is [System.Management.Automation.Language.VariableExpressionAst]) { return $ConditionAst }
    if ($ConditionAst -is [System.Management.Automation.Language.ParenExpressionAst]) {
        return (Get-CiHarnessVariableExpressionFromCondition -ConditionAst $ConditionAst.Pipeline)
    }
    if ($ConditionAst -is [System.Management.Automation.Language.PipelineAst]) {
        if ($ConditionAst.PipelineElements.Count -ne 1) { return $null }
        $el = $ConditionAst.PipelineElements[0]
        if ($el -is [System.Management.Automation.Language.CommandExpressionAst]) {
            return $el.Expression
        }
    }
    if ($ConditionAst -is [System.Management.Automation.Language.CommandExpressionAst]) {
        return $ConditionAst.Expression
    }
    return $null
}

function Test-CiHarnessIfConditionIsExactlyEntrySmoke {
    param([System.Management.Automation.Language.IfStatementAst]$IfAst)
    if ($IfAst.Clauses.Count -lt 1) { return $false }
    $var = Get-CiHarnessVariableExpressionFromCondition -ConditionAst $IfAst.Clauses[0].Condition
    if ($var -is [System.Management.Automation.Language.VariableExpressionAst] -and
        $var.VariablePath.UserPath -eq 'EntrySmoke') {
        return $true
    }
    $cond = $IfAst.Clauses[0].Condition
    if ($null -eq $cond) { return $false }
    $condText = $cond.Extent.Text.Trim()
    return ($condText -eq '$EntrySmoke' -or $condText -eq '($EntrySmoke)')
}

function Test-CiHarnessExitZeroIsEntrySmokeOnly {
    param([System.Management.Automation.Language.ExitStatementAst]$ExitAst)
    $parent = $ExitAst.Parent
    while ($null -ne $parent) {
        if ($parent -is [System.Management.Automation.Language.IfStatementAst]) {
            if (Test-CiHarnessIfConditionIsExactlyEntrySmoke -IfAst $parent) { return $true }
            $head = ($parent.Extent.Text -split '\{', 2)[0]
            if ($head -match 'if\s*\(\s*\$EntrySmoke\s*\)') { return $true }
        }
        if ($parent -is [System.Management.Automation.Language.FunctionDefinitionAst]) { break }
        $parent = $parent.Parent
    }
    return $false
}

function Get-CiHarnessExitPipelineLeaf {
    param($Pipeline)
    $node = $Pipeline
    while ($null -ne $node) {
        if ($node -is [System.Management.Automation.Language.ParenExpressionAst]) {
            $node = $node.Pipeline
            continue
        }
        if ($node -is [System.Management.Automation.Language.PipelineAst] -and $node.PipelineElements.Count -eq 1) {
            $node = $node.PipelineElements[0]
            continue
        }
        if ($node -is [System.Management.Automation.Language.CommandExpressionAst]) {
            $node = $node.Expression
            continue
        }
        break
    }
    return $node
}

function Test-CiHarnessExitPipelineAllowed {
    param(
        [System.Management.Automation.Language.StatementAst]$Pipeline,
        [string[]]$AllowedCommandNames,
        [System.Management.Automation.Language.ExitStatementAst]$ExitAst
    )
    if ($null -eq $Pipeline) { return $false }
    $leaf = Get-CiHarnessExitPipelineLeaf -Pipeline $Pipeline
    if ($leaf -is [System.Management.Automation.Language.ConstantExpressionAst]) {
        return ($leaf.Value -eq 0) -and (Test-CiHarnessExitZeroIsEntrySmokeOnly -ExitAst $ExitAst)
    }
    if ($leaf -is [System.Management.Automation.Language.VariableExpressionAst]) {
        return ($leaf.Extent.Text -eq '$script:FinalExitCode')
    }
    if ($leaf -is [System.Management.Automation.Language.CommandAst]) {
        return ($AllowedCommandNames -contains $leaf.GetCommandName())
    }
    return $false
}

function Get-CiHarnessCommandAstFromAssignRhs {
    param([System.Management.Automation.Language.StatementAst]$Rhs)
    $node = $Rhs
    if ($node -is [System.Management.Automation.Language.CommandExpressionAst]) {
        $node = $node.Expression
    }
    if ($node -is [System.Management.Automation.Language.CommandAst]) { return $node }
    if ($node -is [System.Management.Automation.Language.PipelineAst]) {
        $el = $node.PipelineElements | Select-Object -First 1
        if ($el -is [System.Management.Automation.Language.CommandAst]) { return $el }
    }
    return $null
}

function Test-CiHarnessAssignNestedInIf {
    param([System.Management.Automation.Language.AssignmentStatementAst]$AssignAst)
    $parent = $AssignAst.Parent
    while ($null -ne $parent) {
        if ($parent -is [System.Management.Automation.Language.IfStatementAst]) { return $true }
        if ($parent -is [System.Management.Automation.Language.CatchClauseAst]) { return $true }
        if ($parent -is [System.Management.Automation.Language.FunctionDefinitionAst]) { return $false }
        $parent = $parent.Parent
    }
    return $false
}

function Get-CiHarnessAstFromAssignRhs {
    param([System.Management.Automation.Language.StatementAst]$Rhs)
    $node = $Rhs
    if ($node -is [System.Management.Automation.Language.CommandExpressionAst]) {
        $node = $node.Expression
    }
    return $node
}

function Test-CiHarnessFinalExitCodeAssignRhsAllowed {
    param([System.Management.Automation.Language.AssignmentStatementAst]$AssignAst)
    $rhs = Get-CiHarnessAstFromAssignRhs -Rhs $AssignAst.Right
    $cmd = Get-CiHarnessCommandAstFromAssignRhs -Rhs $AssignAst.Right
    if ($null -ne $cmd) {
        $n = $cmd.GetCommandName()
        if ($n -in @('Complete-CiHarnessShellJob', 'Update-CiHarnessFinalExitCodeFromTest')) {
            return 'allowed'
        }
        return 'rejected'
    }
    if ($rhs -is [System.Management.Automation.Language.ConstantExpressionAst]) {
        if ($rhs.Value -eq 0) { return 'init-zero' }
        if ($rhs.Value -is [valuetype]) {
            if (Test-CiHarnessAssignNestedInIf -AssignAst $AssignAst) { return 'allowed' }
            return 'rejected'
        }
        return 'rejected'
    }
    if ($rhs -is [System.Management.Automation.Language.MemberExpressionAst]) {
        if ($rhs.Extent.Text -match '\.ExitCode$') {
            if (Test-CiHarnessAssignNestedInIf -AssignAst $AssignAst) { return 'allowed' }
        }
        return 'rejected'
    }
    if ($rhs -is [System.Management.Automation.Language.VariableExpressionAst]) {
        if (Test-CiHarnessAssignNestedInIf -AssignAst $AssignAst) { return 'allowed' }
        return 'rejected'
    }
    return 'rejected'
}

function Test-CiHarnessDriverScriptExitUsesFinalResolver {
    param(
        [string]$ScriptPath,
        [string[]]$AllowedCommandNames
    )
    if (-not (Test-Path -LiteralPath $ScriptPath)) { return $false }
    $tokens = $null
    $parseErrors = $null
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($ScriptPath, [ref]$tokens, [ref]$parseErrors)
    if ($parseErrors.Count -gt 0) { return $false }
    $exitStmts = $ast.FindAll({ $args[0] -is [System.Management.Automation.Language.ExitStatementAst] }, $true)
    if ($exitStmts.Count -eq 0) { return $false }
    foreach ($exitAst in $exitStmts) {
        $pipe = $exitAst.Pipeline
        if (-not (Test-CiHarnessExitPipelineAllowed -Pipeline $pipe -AllowedCommandNames $AllowedCommandNames -ExitAst $exitAst)) {
            return $false
        }
    }
    $assigns = @($ast.FindAll({
        $args[0] -is [System.Management.Automation.Language.AssignmentStatementAst] -and
        $args[0].Left.Extent.Text -match '\$script:FinalExitCode'
    }, $true) | Sort-Object { $_.Extent.StartOffset })
    $seenInitZero = $false
    foreach ($assign in $assigns) {
        $kind = Test-CiHarnessFinalExitCodeAssignRhsAllowed -AssignAst $assign
        if ($kind -ceq 'init-zero') {
            if ($seenInitZero) { return $false }
            $seenInitZero = $true
            continue
        }
        if ($kind -ceq 'rejected') { return $false }
        if (-not $seenInitZero) { return $false }
    }
    return $seenInitZero
}

function Complete-CiHarnessShellJob {
    param(
        [int]$TestExitCode,
        [int]$CurrentFinalExitCode
    )
    return (Update-CiHarnessFinalExitCodeFromTest -TestExitCode $TestExitCode -CurrentFinal $CurrentFinalExitCode)
}

function Invoke-CiHarnessShellDotNetTestPhase {
    param(
        [string]$PhaseName,
        [string[]]$ArgumentList,
        [hashtable]$PhaseCapTable,
        [datetime]$GlobalDeadline,
        [scriptblock]$LogHost,
        [scriptblock]$LogPhase,
        [string]$WorkingDirectory
    )
    $capMs = Get-CiHarnessPhaseCapMs -PhaseName $PhaseName -PhaseCapTable $PhaseCapTable -FallbackMs 0
    if ($capMs -le 0) { throw "CI_PHASE_CAP missing name=$PhaseName" }
    return (Invoke-CiHarnessDotNetPhase -PhaseName $PhaseName -ArgumentList $ArgumentList -PhaseCapMs $capMs `
        -GlobalDeadline $GlobalDeadline -PhaseCapTable $PhaseCapTable -LogHost $LogHost -LogPhase $LogPhase `
        -WorkingDirectory $WorkingDirectory)
}
