# CI Pester entry child-process checks (empty PSModulePath).
$ErrorActionPreference = "Stop"

function Invoke-CiHarnessPesterChildProcess {
    param(
        [string]$ScriptPath,
        [string[]]$ScriptArguments = @()
    )
    $argList = @('-NoProfile', '-File', $ScriptPath) + $ScriptArguments
    $proc = Start-Process -FilePath 'pwsh' -ArgumentList $argList -PassThru -NoNewWindow -Environment @{
        PSModulePath              = ''
        __CI_HARNESS_BLOCK_PESTER = '1'
    }
    $null = $proc.WaitForExit(600000)
    return $proc.ExitCode
}
