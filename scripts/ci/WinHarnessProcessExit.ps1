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
    foreach ($exitAst in $exitStmts) {
        $pipe = $exitAst.Pipeline
        if ($null -eq $pipe) { continue }
        $text = $pipe.Extent.Text
        foreach ($name in $AllowedCommandNames) {
            if ($text -match [regex]::Escape($name)) { return $true }
        }
        if ($text -match '\$script:FinalExitCode' -and $text -notmatch '^\s*0\s*$') { return $true }
    }
    return $false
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
