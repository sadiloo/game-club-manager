# Simulated vstest hang for RED demo: production stall watchdog must exit 124 quickly.
$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
Set-Location $repoRoot
. (Join-Path $repoRoot "scripts/ci/WinHarnessProcessTree.ps1")
. (Join-Path $repoRoot "scripts/ci/WinHarnessDotNetWatchdog.ps1")

$stallMs = 12000
if ($env:CI_HARNESS_VSTEST_STALL_MS -match '^\d+$') {
    $stallMs = [int]$env:CI_HARNESS_VSTEST_STALL_MS
}

$logDir = Join-Path $repoRoot "artifacts/red-demo"
New-Item -ItemType Directory -Force -Path $logDir | Out-Null
$consoleLog = Join-Path $logDir "simulated-vstest-console.log"
"" | Set-Content -LiteralPath $consoleLog -Encoding UTF8

Write-Host "CI_FW_WATCHDOG_RED_DEMO start stall_ms=$stallMs log=$consoleLog"
# R4: use cmd.exe (not pwsh) for the simulated hung child process.
$proc = Start-Process -FilePath "cmd.exe" -ArgumentList @("/c", "timeout /t 99999 /nobreak") -PassThru -NoNewWindow `
    -RedirectStandardOutput $consoleLog -RedirectStandardError ($consoleLog + ".err")
$null = $proc.Handle

$phaseWaitStartUtc = (Get-Date).ToUniversalTime()
$logState = Get-CiHarnessStdoutLogState -LogPath $consoleLog
$lastLogActivityUtc = $logState.LastWriteUtc
if (-not $lastLogActivityUtc) { $lastLogActivityUtc = $phaseWaitStartUtc }
$previousLogLength = $logState.Length
$deadline = (Get-Date).AddMinutes(3)

while (-not $proc.HasExited -and (Get-Date) -lt $deadline) {
    Start-Sleep -Seconds 2
    $logState = Get-CiHarnessStdoutLogState -LogPath $consoleLog
    if ($logState.Length -gt $previousLogLength) {
        $lastLogActivityUtc = $logState.LastWriteUtc
        if (-not $lastLogActivityUtc) { $lastLogActivityUtc = (Get-Date).ToUniversalTime() }
        $previousLogLength = $logState.Length
    }
    if (Test-CiHarnessDotNetConsoleLogStalled -StdoutLogPath $consoleLog -PhaseWaitStartUtc $phaseWaitStartUtc `
            -LastLogActivityUtc $lastLogActivityUtc -StallThresholdMs $stallMs `
            -PreviousLength $previousLogLength -CurrentLength $logState.Length) {
        Write-Host "CI_WATCHDOG_CONSOLE_STALL CI_FW_WATCHDOG_RED_DEMO after $([int]($stallMs/1000))s"
        Stop-CiHarnessProcessTree -RootProcessId $proc.Id
        exit 124
    }
}

Write-Host "CI_FW_WATCHDOG_RED_DEMO_FAIL stall gate did not trip before demo deadline"
Stop-CiHarnessProcessTree -RootProcessId $proc.Id
exit 1
