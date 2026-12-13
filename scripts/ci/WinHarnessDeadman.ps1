# Harness wall-clock deadman supervisor start (S2 behavioural).
$ErrorActionPreference = "Stop"

function Start-CiHarnessDeadmanSupervisor {
    param(
        [string]$PwshExe,
        [string[]]$ArgumentList,
        [string]$WorkingDirectory
    )
    if ([string]::IsNullOrWhiteSpace($PwshExe)) {
        throw "CI_DEADMAN start failed reason=missing_pwsh"
    }
    $proc = Start-Process -FilePath $PwshExe -ArgumentList $ArgumentList -PassThru -NoNewWindow -WorkingDirectory $WorkingDirectory
    if (-not $proc -or $proc.Id -le 0) {
        throw "CI_DEADMAN start failed reason=invalid_supervisor_pid"
    }
    $null = $proc.Handle
    return @{
        Process        = $proc
        SupervisorPid  = $proc.Id
    }
}

function Invoke-CiHarnessShellDeadmanArm {
    param(
        [string]$PwshExe,
        [string[]]$ArgumentList,
        [string]$WorkingDirectory,
        [scriptblock]$LogPhase,
        [string]$StepLabel = 'shell-integration'
    )
    $deadmanStart = Start-CiHarnessDeadmanSupervisor -PwshExe $PwshExe -ArgumentList $ArgumentList -WorkingDirectory $WorkingDirectory
    if (-not (Test-CiHarnessDeadmanSupervisorStarted -StartResult $deadmanStart)) {
        throw "CI_DEADMAN arm failed step=$StepLabel"
    }
    $line = "CI_DEADMAN armed step=$StepLabel pid=$($deadmanStart.SupervisorPid)"
    if ($null -ne $LogPhase) { & $LogPhase $line }
    Write-Host $line
    return $deadmanStart
}

function Test-CiHarnessDeadmanSupervisorStarted {
    param([hashtable]$StartResult)
    if ($null -eq $StartResult) { return $false }
    if (-not $StartResult.ContainsKey('SupervisorPid')) { return $false }
    return ($StartResult.SupervisorPid -gt 0)
}
