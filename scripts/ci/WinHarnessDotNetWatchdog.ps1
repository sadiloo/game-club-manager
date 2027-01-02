# Bounded dotnet phase waits: progress-stall detection for redirected console logs (FW hang fix).
$ErrorActionPreference = "Stop"

# Slightly above vstest --blame-hang 5m so blame fires first when applicable; stall catches no-console hangs.
$script:CiHarnessDefaultVstestConsoleStallMs = 360000

function Get-CiHarnessVstestConsoleStallMs {
    param([string]$PhaseName = "")
    if ($env:CI_HARNESS_VSTEST_STALL_MS -match '^\d+$') {
        return [int]$env:CI_HARNESS_VSTEST_STALL_MS
    }
    if ($PhaseName -eq "dotnet-test-pc-internet-firewall") {
        return $script:CiHarnessDefaultVstestConsoleStallMs
    }
    return 0
}

function Get-CiHarnessStdoutLogState {
    param([string]$LogPath)
  $state = @{
        Exists          = $false
        Length          = [long]0
        LastWriteUtc    = $null
    }
    if ([string]::IsNullOrWhiteSpace($LogPath)) { return $state }
    if (-not (Test-Path -LiteralPath $LogPath)) { return $state }
    $item = Get-Item -LiteralPath $LogPath
    $state.Exists = $true
    $state.Length = [long]$item.Length
    $state.LastWriteUtc = $item.LastWriteTimeUtc
    return $state
}

function Test-CiHarnessDotNetConsoleLogStalled {
    param(
        [string]$StdoutLogPath,
        [datetime]$PhaseWaitStartUtc,
        [datetime]$LastLogActivityUtc,
        [int]$StallThresholdMs,
        [long]$PreviousLength,
        [long]$CurrentLength
    )
    if ($StallThresholdMs -le 0) { return $false }
    $now = (Get-Date).ToUniversalTime()
    $graceMs = 120000
    if ($env:CI_HARNESS_STALL_GRACE_MS -match '^\d+$') {
        $graceMs = [int]$env:CI_HARNESS_STALL_GRACE_MS
    }
    if (($now - $PhaseWaitStartUtc).TotalMilliseconds -lt $graceMs) { return $false }
    if ($CurrentLength -gt $PreviousLength) { return $false }
    if (($now - $LastLogActivityUtc) -lt [TimeSpan]::FromMilliseconds($StallThresholdMs)) { return $false }
    return $true
}

function Get-CiPhaseLogStartUtc {
    param(
        [string]$PhaseLogPath,
        [string]$StartToken
    )
    if (-not (Test-Path -LiteralPath $PhaseLogPath)) { return $null }
    $lines = @(Get-Content -LiteralPath $PhaseLogPath -Tail 400 -ErrorAction SilentlyContinue)
    for ($i = $lines.Count - 1; $i -ge 0; $i--) {
        $line = [string]$lines[$i]
        if ($line -notmatch [regex]::Escape($StartToken)) { continue }
        if ($line -match '^(\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}Z)\s+') {
            return [datetime]::Parse($Matches[1], $null, [Globalization.DateTimeStyles]::AssumeUniversal)
        }
    }
    return $null
}

function Get-CiHarnessFirewallConsoleLogPath {
    param([string]$RepoRoot)
    $root = if ($env:GITHUB_WORKSPACE) { $env:GITHUB_WORKSPACE } else { $RepoRoot }
    return Join-Path $root "artifacts/kiosk-windows-pc-internet-firewall-console.log"
}

function Get-CiHarnessGameClubVstestRelatedPids {
    $pids = [System.Collections.Generic.HashSet[int]]::new()
    foreach ($proc in @(Get-CimInstance Win32_Process -ErrorAction SilentlyContinue)) {
        if (-not $proc.CommandLine) { continue }
        $cmd = $proc.CommandLine
        $name = $proc.Name
        if ($name -match '^(testhost|vstest)\.(exe)?$' -and $cmd -match 'GameClub') {
            [void]$pids.Add([int]$proc.ProcessId)
        }
    }
    return @($pids)
}

function Test-CiHarnessDotNetRootExitedWithOrphanVstest {
    param(
        [int]$RootProcessId,
        [bool]$RootHasExited
    )
    if (-not $RootHasExited) { return $false }
    $orphans = @(Get-CiHarnessGameClubVstestRelatedPids)
    return ($orphans.Count -gt 0)
}
