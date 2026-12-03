# Shell CI final exit code mapping (S3 behavioural).
$ErrorActionPreference = "Stop"

function Test-CiShellPropagatesTestExit {
    param([string]$ShellScriptText)
    if ([string]::IsNullOrWhiteSpace($ShellScriptText)) { return $false }
    return ($ShellScriptText -match 'Update-CiHarnessFinalExitCodeFromTest')
}

function Update-CiHarnessFinalExitCodeFromTest {
    param(
        [int]$TestExitCode,
        [int]$CurrentFinal = 0
    )
    if ($TestExitCode -ne 0) { return $TestExitCode }
    return $CurrentFinal
}