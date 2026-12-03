# Process-tree stop for harness watchdog (FR-R2 shell + integration).
$ErrorActionPreference = "Stop"

function Stop-CiHarnessProcessTree {
    param([int]$RootProcessId)
    if ($RootProcessId -le 0) { return }
    if ($IsWindows -or $env:OS -match 'Windows') {
        & taskkill.exe /T /F /PID $RootProcessId 2>$null | Out-Null
        $global:LASTEXITCODE = 0
        return
    }
    & kill -TERM -- "-$RootProcessId" 2>$null
    Start-Sleep -Milliseconds 200
    & kill -KILL -- "-$RootProcessId" 2>$null
}

function Test-CiHarnessProcessTreeHasNoChildren {
    param([int]$RootProcessId)
    if ($RootProcessId -le 0) { return $true }
    if ($IsWindows -or $env:OS -match 'Windows') {
        $children = @(Get-CimInstance Win32_Process -ErrorAction SilentlyContinue | Where-Object { $_.ParentProcessId -eq $RootProcessId })
        return ($children.Count -eq 0)
    }
    $pgrep = Get-Command pgrep -ErrorAction SilentlyContinue
    if (-not $pgrep) {
        return $true
    }
    $kids = & pgrep -P $RootProcessId 2>$null
    return ([string]::IsNullOrWhiteSpace(($kids | Out-String).Trim()))
}
