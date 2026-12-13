# Process-tree stop for harness watchdog (FR-R2 shell + integration).
$ErrorActionPreference = "Stop"

function Wait-CiHarnessRecordedPidsExited {
    param(
        [int[]]$ProcessIds,
        [int]$DeadlineMs = 2000,
        [int]$PollMs = 50
    )
    $deadline = (Get-Date).AddMilliseconds($DeadlineMs)
    while ((Get-Date) -lt $deadline) {
        $alive = @($ProcessIds | Where-Object { $_ -gt 0 } | Where-Object {
            $null -ne (Get-Process -Id $_ -ErrorAction SilentlyContinue)
        })
        if ($alive.Count -eq 0) { return $true }
        Start-Sleep -Milliseconds $PollMs
    }
    return $false
}

function Get-CiHarnessLinuxDescendantPids {
    param([int]$ParentProcessId)
    $pgrep = Get-Command pgrep -ErrorAction SilentlyContinue
    if (-not $pgrep) { throw 'CI_PROCESS_TREE_PGREP_MISSING' }
    $kids = @(& pgrep -P $ParentProcessId 2>$null | ForEach-Object { [int]$_ })
    $all = [System.Collections.Generic.List[int]]::new()
    foreach ($kid in $kids) {
        if ($kid -le 0) { continue }
        $all.Add($kid)
        foreach ($desc in (Get-CiHarnessLinuxDescendantPids -ParentProcessId $kid)) {
            $all.Add($desc)
        }
    }
    return @($all)
}

function Stop-CiHarnessLinuxProcess {
    param([int]$ProcessId, [string]$Signal)
    & kill $Signal $ProcessId 2>$null
}

function Stop-CiHarnessProcessDescendants {
    param(
        [int]$RootProcessId,
        [int]$DeadlineMs = 2000,
        [int]$PollMs = 50
    )
    if ($RootProcessId -le 0) { return }
    $descendants = @(Get-CiHarnessLinuxDescendantPids -ParentProcessId $RootProcessId)
    if ($descendants.Count -eq 0) { return }
    foreach ($childPid in ($descendants | Sort-Object -Descending)) {
        Stop-CiHarnessLinuxProcess -ProcessId $childPid -Signal '-TERM'
    }
    $null = Wait-CiHarnessRecordedPidsExited -ProcessIds $descendants -DeadlineMs $DeadlineMs -PollMs $PollMs
    foreach ($childPid in ($descendants | Sort-Object -Descending)) {
        Stop-CiHarnessLinuxProcess -ProcessId $childPid -Signal '-KILL'
    }
}

function Stop-CiHarnessProcessTree {
    param([int]$RootProcessId)
    if ($RootProcessId -le 0) { return }
    if ($IsWindows -or $env:OS -match 'Windows') {
        & taskkill.exe /T /F /PID $RootProcessId 2>$null | Out-Null
        $global:LASTEXITCODE = 0
        return
    }
    Stop-CiHarnessProcessDescendants -RootProcessId $RootProcessId
    Stop-CiHarnessLinuxProcess -ProcessId $RootProcessId -Signal '-TERM'
    $null = Wait-CiHarnessRecordedPidsExited -ProcessIds @($RootProcessId) -DeadlineMs 2000 -PollMs 50
    Stop-CiHarnessLinuxProcess -ProcessId $RootProcessId -Signal '-KILL'
}

function Test-CiHarnessProcessTreeHasNoChildren {
    param([int]$RootProcessId)
    if ($RootProcessId -le 0) { return $true }
    if ($IsWindows -or $env:OS -match 'Windows') {
        $children = @(Get-CimInstance Win32_Process -ErrorAction SilentlyContinue | Where-Object { $_.ParentProcessId -eq $RootProcessId })
        return ($children.Count -eq 0)
    }
    $kids = Get-CiHarnessLinuxDescendantPids -ParentProcessId $RootProcessId
    return ($kids.Count -eq 0)
}
