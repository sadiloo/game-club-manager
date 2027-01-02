param(
    [Parameter(Mandatory = $true)][string]$DeadlineUtcIso,
    [Parameter(Mandatory = $true)][string]$CancelFilePath,
    [Parameter(Mandatory = $true)][string]$MarkerPath,
    [Parameter(Mandatory = $true)][string]$SupervisorLogPath,
    [Parameter(Mandatory = $true)][string]$PhaseLogPath,
    [Parameter(Mandatory = $true)][string]$HeartbeatLogPath,
    [Parameter(Mandatory = $true)][string]$LogDir,
    [Parameter(Mandatory = $true)][string]$RepoRoot
)

$ErrorActionPreference = "Continue"

$deadmanRepoRoot = if ($RepoRoot) { $RepoRoot } else { (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path }
. (Join-Path $deadmanRepoRoot "scripts/ci/WinHarnessWallDeadmanMessage.ps1")
. (Join-Path $deadmanRepoRoot "scripts/ci/WinHarnessDotNetWatchdog.ps1")

function Write-SupervisorLog([string]$message) {
    $line = "{0:u}  {1}" -f (Get-Date), $message
    try { Add-Content -Path $SupervisorLogPath -Value $line -Encoding UTF8 } catch { }
    Write-Host $line
}

function Get-LastLineOfFile([string]$path) {
    if (-not (Test-Path $path)) { return "" }
    try {
        $lines = Get-Content -Path $path -Tail 20 -ErrorAction SilentlyContinue | Where-Object { -not [string]::IsNullOrWhiteSpace($_) }
        if (-not $lines -or $lines.Count -eq 0) { return "" }
        return [string]$lines[-1]
    } catch {
        return ""
    }
}

function Get-NewestVstestDiagLastLine([string]$dir) {
    if (-not (Test-Path $dir)) { return "" }
    try {
        $newest = Get-ChildItem -Path $dir -Filter "vstest-diag-*.log" -File -ErrorAction SilentlyContinue |
            Sort-Object LastWriteTime -Descending |
            Select-Object -First 1
        if (-not $newest) { return "" }
        return Get-LastLineOfFile -path $newest.FullName
    } catch {
        return ""
    }
}

function Get-LastVstestConsoleProgressLine([string]$repoRoot) {
    $artifactRoot = if ($env:GITHUB_WORKSPACE) { $env:GITHUB_WORKSPACE } else { $repoRoot }
    $consoleLog = Get-CiHarnessFirewallConsoleLogPath -RepoRoot $repoRoot
    if (-not (Test-Path $consoleLog)) { return "" }
    try {
        $lines = Get-Content -Path $consoleLog -Tail 40 -ErrorAction SilentlyContinue | Where-Object {
            $_ -match '\[(PASS|FAIL|SKIP)\]' -or $_ -match '^\s*Passed ' -or $_ -match 'CI_PHASE_PROGRESS'
        }
        if (-not $lines -or $lines.Count -eq 0) { return "" }
        return [string]$lines[-1]
    } catch {
        return ""
    }
}

function Write-HeartbeatLine {
    $utc = (Get-Date).ToUniversalTime().ToString("u")
    $phaseTail = Get-LastLineOfFile -path $PhaseLogPath
    $diagTail = Get-NewestVstestDiagLastLine -dir $LogDir
    $vstestTail = ""
    $phaseText = ""
    if (Test-Path $PhaseLogPath) {
        $phaseText = [string]::Join("`n", @(Get-Content -Path $PhaseLogPath -Tail 200 -ErrorAction SilentlyContinue))
    }
    $fwOpen = ($phaseText -match 'START dotnet-test-pc-internet-firewall') -and ($phaseText -notmatch 'END dotnet-test-pc-internet-firewall')
    if ($fwOpen) {
        $vstestTail = Get-LastVstestConsoleProgressLine -repoRoot $deadmanRepoRoot
    }
    $line = if ([string]::IsNullOrWhiteSpace($vstestTail)) {
        "HEARTBEAT utc=$utc lastPhase=$phaseTail lastDiag=$diagTail"
    } else {
        "HEARTBEAT utc=$utc lastPhase=$phaseTail lastVstest=$vstestTail lastDiag=$diagTail"
    }
    try { Add-Content -Path $HeartbeatLogPath -Value $line -Encoding UTF8 } catch { }
    Write-Host $line
}

function Stop-CiDeadmanProcessTargets {
    $selfId = $PID
    $protected = [System.Collections.Generic.HashSet[int]]::new()
    [void]$protected.Add($selfId)
    foreach ($runnerName in @("Runner.Worker", "Runner.Listener")) {
        Get-Process -Name $runnerName -ErrorAction SilentlyContinue | ForEach-Object {
            [void]$protected.Add($_.Id)
        }
    }
    Get-Process -ErrorAction SilentlyContinue | Where-Object {
        if ($protected.Contains($_.Id)) { return $false }
        $n = $_.ProcessName
        return ($n -eq "dotnet") -or ($n -like "testhost*") -or ($n -like "GameClub*") -or ($n -like "*Guard*") -or ($n -like "Kiosk*") `
            -or ($n -eq "powershell") -or ($n -eq "pwsh")
    } | ForEach-Object {
        & taskkill.exe /T /F /PID $_.Id 2>$null | Out-Null
    }
}

function Invoke-CiDeadmanFirewallRestoreBounded {
    param(
        [string]$RepoRoot,
        [string]$LogDir,
        [string]$FirewallLog,
        [int]$TimeoutSec = 120
    )
    $restoreScript = Join-Path $PSScriptRoot "ci-firewall-restore.ps1"
    $firewallConsole = Join-Path $RepoRoot "scripts/ci/WinHarnessFirewallConsole.ps1"
    $job = Start-Job -ArgumentList $firewallConsole, $restoreScript, $LogDir, $FirewallLog -ScriptBlock {
        param($consolePath, $restorePath, $innerLogDir, $innerFirewallLog)
        $ErrorActionPreference = "Continue"
        . $consolePath
        . $restorePath
        Save-CiFirewallInitialState -LogDir $innerLogDir | Out-Null
        Invoke-CiFirewallRestore -LogDir $innerLogDir -FirewallLog $innerFirewallLog
        Write-CiFirewallEvidence -Path $innerFirewallLog -Label "deadman"
    }
    $waited = Wait-Job -Job $job -Timeout $TimeoutSec
    if (-not $waited) {
        Write-SupervisorLog "deadman firewall restore timed out after ${TimeoutSec}s; stopping job"
        Stop-Job -Job $job -Force -ErrorAction SilentlyContinue
        Remove-Job -Job $job -Force -ErrorAction SilentlyContinue
        return
    }
    Receive-Job -Job $job -ErrorAction SilentlyContinue | ForEach-Object { Write-SupervisorLog $_ }
    Remove-Job -Job $job -Force -ErrorAction SilentlyContinue
}

$deadlineUtc = [datetime]::Parse($DeadlineUtcIso, $null, [Globalization.DateTimeStyles]::RoundtripKind)
$firewallLog = Join-Path $LogDir "ci-firewall.log"

Write-SupervisorLog "deadman supervisor started deadline=$DeadlineUtcIso self=$PID"

. (Join-Path $PSScriptRoot "ci-firewall-restore.ps1")

while ($true) {
    if (Test-Path $CancelFilePath) {
        Write-SupervisorLog "deadman cancel file present; exiting 0"
        exit 0
    }

    if ((Get-Date).ToUniversalTime() -ge $deadlineUtc) {
        $lastPhase = Get-LastLineOfFile -path $PhaseLogPath
        $markerMsg = New-CiWallDeadmanMarkerMessage -LastPhase $lastPhase -WhenUtc (Get-Date).ToUniversalTime()
        Write-SupervisorLog $markerMsg
        try { Add-Content -Path $MarkerPath -Value $markerMsg -Encoding UTF8 } catch { }
        try { Add-Content -Path $PhaseLogPath -Value $markerMsg -Encoding UTF8 } catch { }
        Stop-CiDeadmanProcessTargets
        try {
            Invoke-CiDeadmanFirewallRestoreBounded -RepoRoot $deadmanRepoRoot -LogDir $LogDir -FirewallLog $firewallLog -TimeoutSec 120
            Write-CiEgressToLogs -FirewallLog $firewallLog -WritePhase { param($l) Add-Content -Path $PhaseLogPath -Value ("{0:u}  {1}" -f (Get-Date), $l) -Encoding UTF8 }
        } catch { }
        exit 124
    }

    $phaseText = ""
    if (Test-Path $PhaseLogPath) {
        $phaseText = [string]::Join("`n", @(Get-Content -Path $PhaseLogPath -Tail 200 -ErrorAction SilentlyContinue))
    }
    $fwOpen = ($phaseText -match 'START dotnet-test-pc-internet-firewall') -and ($phaseText -notmatch 'END dotnet-test-pc-internet-firewall')
    if ($fwOpen) {
        $consoleLog = Get-CiHarnessFirewallConsoleLogPath -RepoRoot $deadmanRepoRoot
        $stallMs = Get-CiHarnessVstestConsoleStallMs -PhaseName "dotnet-test-pc-internet-firewall"
        $logState = Get-CiHarnessStdoutLogState -LogPath $consoleLog
        $fwStartUtc = Get-CiPhaseLogStartUtc -PhaseLogPath $PhaseLogPath -StartToken "START dotnet-test-pc-internet-firewall"
        if (-not $fwStartUtc) {
            $fwStartUtc = (Get-Date).ToUniversalTime()
        }
        $lastActivity = if ($logState.LastWriteUtc) { $logState.LastWriteUtc } else { $fwStartUtc }
        if (Test-CiHarnessDotNetConsoleLogStalled -StdoutLogPath $consoleLog -PhaseWaitStartUtc $fwStartUtc `
                -LastLogActivityUtc $lastActivity -StallThresholdMs $stallMs `
                -PreviousLength $logState.Length -CurrentLength $logState.Length) {
            $stallSec = [int]($stallMs / 1000)
            $markerMsg = "CI_DEADMAN_FW_CONSOLE_STALL no_progress_${stallSec}s log=$consoleLog"
            Write-SupervisorLog $markerMsg
            try { Add-Content -Path $MarkerPath -Value $markerMsg -Encoding UTF8 } catch { }
            try { Add-Content -Path $PhaseLogPath -Value $markerMsg -Encoding UTF8 } catch { }
            Stop-CiDeadmanProcessTargets
            try {
                Invoke-CiDeadmanFirewallRestoreBounded -RepoRoot $deadmanRepoRoot -LogDir $LogDir -FirewallLog $firewallLog -TimeoutSec 120
            } catch { }
            exit 124
        }
    }

    Write-HeartbeatLine
    Start-Sleep -Seconds 30
}
