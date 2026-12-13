# AST checks that harness runners do not mask failures (R11, R9-2).
$ErrorActionPreference = "Stop"

function Test-CiHarnessScriptHasNoCatchExitZero {
    param([string]$ScriptPath)
    return (Test-CiHarnessScriptHasNoSwallowingCatch -ScriptPath $ScriptPath)
}

function Test-CiHarnessScriptHasNoSwallowingCatch {
    param([string]$ScriptPath)
    $tokens = $null
    $parseErrors = $null
    if ([string]::IsNullOrWhiteSpace($ScriptPath) -or -not (Test-Path -LiteralPath $ScriptPath -PathType Leaf)) {
        return $false
    }
    $raw = Get-Content -LiteralPath $ScriptPath -Raw -ErrorAction SilentlyContinue
    if ([string]::IsNullOrWhiteSpace($raw)) {
        return $false
    }
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($ScriptPath, [ref]$tokens, [ref]$parseErrors)
    if ($null -eq $ast -or ($null -ne $parseErrors -and $parseErrors.Count -gt 0)) {
        return $false
    }

    $traps = @($ast.FindAll({ $args[0] -is [System.Management.Automation.Language.TrapStatementAst] }, $true))
    if ($traps.Count -gt 0) {
        return $false
    }

    $tries = @($ast.FindAll({ $args[0] -is [System.Management.Automation.Language.TryStatementAst] }, $true))
    foreach ($tryAst in $tries) {
        foreach ($handler in $tryAst.CatchClauses) {
            $body = $handler.Body
            $throws = @($body.FindAll({ $args[0] -is [System.Management.Automation.Language.ThrowStatementAst] }, $true))
            $catchExits = @($body.FindAll({ $args[0] -is [System.Management.Automation.Language.ExitStatementAst] }, $true))
            $hasNonZeroIntExit = $false
            foreach ($ex in $catchExits) {
                $expr = $null
                if ($ex.Pipeline -is [System.Management.Automation.Language.PipelineAst] -and $ex.Pipeline.PipelineElements.Count -eq 1) {
                    $el = $ex.Pipeline.PipelineElements[0]
                    if ($el -is [System.Management.Automation.Language.CommandExpressionAst]) {
                        $expr = $el.Expression
                    }
                }
                if ($expr -is [System.Management.Automation.Language.ConstantExpressionAst] -and ($expr.Value -is [int]) -and $expr.Value -ne 0) {
                    $hasNonZeroIntExit = $true
                }
                else {
                    return $false
                }
            }
            # [Environment]::Exit(n) / [System.Environment]::Exit(n) bypasses trap { exit 0 } (Option A / G21).
            $envExits = @($body.FindAll({
                $args[0] -is [System.Management.Automation.Language.InvokeMemberExpressionAst] -and
                $args[0].Member -is [System.Management.Automation.Language.StringConstantExpressionAst] -and
                $args[0].Member.Value -eq 'Exit' -and
                $args[0].Expression.Extent.Text -match 'Environment'
            }, $true))
            $hasNonZeroEnvExit = $false
            foreach ($im in $envExits) {
                if ($null -eq $im.Arguments -or $im.Arguments.Count -lt 1) { return $false }
                $a = $im.Arguments[0]
                if ($a -is [System.Management.Automation.Language.ConstantExpressionAst] -and ($a.Value -is [int]) -and $a.Value -ne 0) {
                    $hasNonZeroEnvExit = $true
                }
                else {
                    return $false
                }
            }
            if ($throws.Count -eq 0 -and -not $hasNonZeroIntExit -and -not $hasNonZeroEnvExit) {
                return $false
            }
        }
    }

    $topStmts = if ($null -ne $ast.EndBlock) { @($ast.EndBlock.Statements) } else { @() }
    $lastTopStmt = if ($topStmts.Count -gt 0) { $topStmts[$topStmts.Count - 1] } else { $null }

    $exits = @($ast.FindAll({ $args[0] -is [System.Management.Automation.Language.ExitStatementAst] }, $true))
    foreach ($ex in $exits) {
        $expr = $null
        if ($ex.Pipeline -is [System.Management.Automation.Language.PipelineAst] -and $ex.Pipeline.PipelineElements.Count -eq 1) {
            $el = $ex.Pipeline.PipelineElements[0]
            if ($el -is [System.Management.Automation.Language.CommandExpressionAst]) {
                $expr = $el.Expression
            }
        }
        if (-not ($expr -is [System.Management.Automation.Language.ConstantExpressionAst] -and ($expr.Value -is [int]))) {
            return $false
        }
        if ($expr.Value -eq 0) {
            if ($ex -ne $lastTopStmt) {
                return $false
            }
        }
    }

    $cmds = @($ast.FindAll({ $args[0] -is [System.Management.Automation.Language.CommandAst] }, $true))
    foreach ($cmd in $cmds) {
        if ($cmd.Extent.Text -notmatch 'Invoke-WinHarnessPester\.ps1|Invoke-Pester') { continue }
        $elems = $cmd.CommandElements
        for ($i = 0; $i -lt $elems.Count; $i++) {
            if ($elems[$i] -is [System.Management.Automation.Language.CommandParameterAst] -and $elems[$i].ParameterName -match '^(ErrorAction|EA)$') {
                $val = $null
                if ($null -ne $elems[$i].Argument) { $val = $elems[$i].Argument.Extent.Text }
                elseif (($i + 1) -lt $elems.Count) { $val = $elems[$i + 1].Extent.Text }
                if ($val -match '(?i)SilentlyContinue|Ignore') {
                    return $false
                }
            }
        }
    }

    return $true
}
