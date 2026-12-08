# AST checks that harness runners do not mask failures (R11).
$ErrorActionPreference = "Stop"

function Test-CiHarnessScriptHasNoCatchExitZero {
    param([string]$ScriptPath)
    return (Test-CiHarnessScriptHasNoSwallowingCatch -ScriptPath $ScriptPath)
}

function Test-CiHarnessScriptHasNoSwallowingCatch {
    param([string]$ScriptPath)
    $tokens = $null
    $parseErrors = $null
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($ScriptPath, [ref]$tokens, [ref]$parseErrors)
    $tries = $ast.FindAll({ $args[0] -is [System.Management.Automation.Language.TryStatementAst] }, $true)
    foreach ($tryAst in $tries) {
        foreach ($handler in $tryAst.CatchClauses) {
            $body = $handler.Body
            $exits = $body.FindAll({ $args[0] -is [System.Management.Automation.Language.ExitStatementAst] }, $true)
            foreach ($exit in $exits) {
                $pipe = $exit.Pipeline
                if ($pipe -is [System.Management.Automation.Language.PipelineAst]) {
                    $elem = $pipe.PipelineElements[0]
                    if ($elem -is [System.Management.Automation.Language.CommandExpressionAst]) {
                        $pipe = $elem.Expression
                    }
                }
                if ($pipe -is [System.Management.Automation.Language.CommandExpressionAst]) {
                    $pipe = $pipe.Expression
                }
                if ($pipe -is [System.Management.Automation.Language.ConstantExpressionAst] -and $pipe.Value -eq 0) {
                    return $false
                }
            }
        }
    }
    return $true
}
