# Per-phase dotnet caps with global deadline clamp (shell + shared).
$ErrorActionPreference = "Stop"
if (-not (Get-Command -Name Get-CiHarnessPhaseCapMs -ErrorAction SilentlyContinue)) {
    . (Join-Path $PSScriptRoot "WinHarnessSchedule.ps1")
}
if (-not (Get-Command -Name Stop-CiHarnessProcessTree -ErrorAction SilentlyContinue)) {
    . (Join-Path $PSScriptRoot "WinHarnessProcessTree.ps1")
}

function Get-CiHarnessGlobalEffectiveTimeoutMs {
    param(
        [int]$PhaseCapMs,
        [datetime]$GlobalDeadline
    )
    $remaining = ($GlobalDeadline - (Get-Date)).TotalMilliseconds - 30000
    if ($remaining -lt 0) { $remaining = 0 }
    $cap = [long]$PhaseCapMs
    if ($remaining -le 0) { return 0 }
    if ($remaining -lt $cap) {
        return [int][Math]::Max(0, [int]$remaining)
    }
    return [int]$cap
}

function Invoke-CiHarnessDotNetPhase {
    param(
        [string]$PhaseName,
        [string[]]$ArgumentList,
        [int]$PhaseCapMs,
        [datetime]$GlobalDeadline,
        [hashtable]$PhaseCapTable,
        [scriptblock]$LogHost,
        [scriptblock]$LogPhase,
        [string]$WorkingDirectory
    )
    if ($null -eq $LogHost) { $LogHost = { param($l) Write-Host $l } }
    if ($null -eq $LogPhase) { $LogPhase = { param($l) } }
    $PhaseCapMs = Get-CiHarnessPhaseCapMs -PhaseName $PhaseName -PhaseCapTable $PhaseCapTable -FallbackMs $PhaseCapMs
    $timeoutMs = Get-CiHarnessGlobalEffectiveTimeoutMs -PhaseCapMs $PhaseCapMs -GlobalDeadline $GlobalDeadline
    if ($timeoutMs -le 0) {
        throw "CI_GLOBAL_DEADLINE $PhaseName"
    }
    & $LogPhase "START $PhaseName"
    $proc = Start-Process -FilePath "dotnet" -ArgumentList $ArgumentList -PassThru -NoNewWindow -WorkingDirectory $WorkingDirectory
    $null = $proc.Handle
    $exited = $proc.WaitForExit($timeoutMs)
    if (-not $exited) {
        & $LogPhase "CI_WATCHDOG_TIMEOUT $PhaseName"
        Stop-CiHarnessProcessTree -RootProcessId $proc.Id
        return 124
    }
    $code = $proc.ExitCode
    & $LogPhase "END $PhaseName exit=$code"
    return $code
}
