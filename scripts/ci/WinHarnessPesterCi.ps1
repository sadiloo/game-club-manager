# CI Pester entry child-process checks (isolated module search + recursion guard).
$ErrorActionPreference = "Stop"
if (-not (Get-Command -Name Stop-CiHarnessProcessTree -ErrorAction SilentlyContinue)) {
    . (Join-Path $PSScriptRoot 'WinHarnessProcessTree.ps1')
}

function Start-CiHarnessTestPwshProcess {
    param(
        [string[]]$ArgumentList,
        [hashtable]$Environment = @{},
        [int]$DeadlineMs = 120000
    )
    $pwsh = (Get-Command pwsh -ErrorAction Stop).Source
    $envTable = @{}
    foreach ($k in $Environment.Keys) { $envTable[$k] = $Environment[$k] }
    if (-not $envTable.ContainsKey('__CI_HARNESS_IN_CHILD')) {
        $envTable['__CI_HARNESS_IN_CHILD'] = '1'
    }
    $proc = Start-Process -FilePath $pwsh -ArgumentList $ArgumentList -PassThru -NoNewWindow -Environment $envTable
    $exited = $proc.WaitForExit($DeadlineMs)
    if (-not $exited) {
        Stop-CiHarnessProcessTree -RootProcessId $proc.Id
        return @{ ExitCode = 124; TimedOut = $true; Process = $proc }
    }
    return @{ ExitCode = $proc.ExitCode; TimedOut = $false; Process = $proc }
}

function Invoke-CiHarnessPesterChildProcess {
    param(
        [ValidateSet('Invoke', 'Assert')]
        [string]$Mode = 'Invoke',
        [int]$ExpectedTotal = 123,
        [int]$DeadlineMs = 120000
    )
    $probe = Join-Path $PSScriptRoot 'WinHarnessPesterChildProbe.ps1'
    $argList = @('-NoProfile', '-File', $probe, '-Mode', $Mode, '-ExpectedTotal', "$ExpectedTotal")
    $run = Start-CiHarnessTestPwshProcess -ArgumentList $argList -DeadlineMs $DeadlineMs
    return $run.ExitCode
}
