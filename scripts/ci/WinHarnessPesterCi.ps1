# CI Pester entry child-process checks (isolated module search + recursion guard).
$ErrorActionPreference = "Stop"

function Invoke-CiHarnessPesterChildProcess {
    param(
        [ValidateSet('Invoke', 'Assert')]
        [string]$Mode = 'Invoke',
        [int]$ExpectedTotal = 123
    )
    $probe = Join-Path $PSScriptRoot 'WinHarnessPesterChildProbe.ps1'
    $argList = @('-NoProfile', '-File', $probe, '-Mode', $Mode, '-ExpectedTotal', "$ExpectedTotal")
    $proc = Start-Process -FilePath (Get-Command pwsh -ErrorAction Stop).Source -ArgumentList $argList -PassThru -NoNewWindow -Environment @{
        __CI_HARNESS_IN_CHILD = '1'
    }
    $null = $proc.WaitForExit(600000)
    return $proc.ExitCode
}
