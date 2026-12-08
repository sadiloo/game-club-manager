# Harness process exit resolution (integration + shell drivers).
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

function Test-CiHarnessIfStatementMentionsEntrySmoke {
    param([System.Management.Automation.Language.IfStatementAst]$IfAst)
    if ($null -eq $IfAst) { return $false }
    if ($IfAst.Extent.Text -match 'EntrySmoke') { return $true }
    foreach ($clause in $IfAst.Clauses) {
        if ($null -ne $clause.Item1 -and $clause.Item1.Extent.Text -match 'EntrySmoke') { return $true }
    }
    return $false
}

function Test-CiHarnessExitZeroAllowedInEntrySmoke {
    param([System.Management.Automation.Language.ExitStatementAst]$ExitAst)
    $parent = $ExitAst.Parent
    while ($null -ne $parent) {
        if ($parent -is [System.Management.Automation.Language.IfStatementAst]) {
            if (Test-CiHarnessIfStatementMentionsEntrySmoke -IfAst $parent) { return $true }
        }
        $parent = $parent.Parent
    }
    return $false
}

function Test-CiHarnessExitStatementAllowed {
    param(
        [string]$ExitPipelineText,
        [string[]]$AllowedCommandNames,
        [System.Management.Automation.Language.ExitStatementAst]$ExitAst
    )
    $text = $ExitPipelineText.Trim()
    if ($text -match '^0\s*$') {
        return (Test-CiHarnessExitZeroAllowedInEntrySmoke -ExitAst $ExitAst)
    }
    if ($text -match '^\d+\s*$' -and $text -ne '') { return $false }
    foreach ($name in $AllowedCommandNames) {
        if ($text -match [regex]::Escape($name)) { return $true }
    }
    if ($text -match '^\$script:FinalExitCode\s*$') { return $true }
    return $false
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
        if ($null -eq $pipe) { return $false }
        if (-not (Test-CiHarnessExitStatementAllowed -ExitPipelineText $pipe.Extent.Text -AllowedCommandNames $AllowedCommandNames -ExitAst $exitAst)) {
            return $false
        }
    }
    $assigns = $ast.FindAll({
        $args[0] -is [System.Management.Automation.Language.AssignmentStatementAst] -and
        $args[0].Left.Extent.Text -match '\$script:FinalExitCode'
    }, $true)
    $zeroAssignCount = 0
    foreach ($assign in $assigns) {
        $rhs = $assign.Right.Extent.Text.Trim()
        if ($rhs -eq '0') {
            $zeroAssignCount++
            if ($zeroAssignCount -gt 1) { return $false }
            continue
        }
        if ($rhs -match 'Write-CiHarnessIntegrationScriptExitAudit') { continue }
        if ($rhs -match 'Complete-CiHarnessShellJob') { continue }
        if ($rhs -match 'Update-CiHarnessFinalExitCodeFromTest') { continue }
        if ($rhs -match '\$proc\.ExitCode') { continue }
        if ($rhs -match '^\$\w+\.ExitCode') { continue }
        if ($rhs -match '^\$\w+$') { continue }
        if ($rhs -match '^\d+$') { continue }
        return $false
    }
    return $true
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
