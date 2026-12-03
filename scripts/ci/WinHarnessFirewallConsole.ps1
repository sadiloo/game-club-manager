# Firewall / phase failure console echo (FR-R3).
$ErrorActionPreference = "Stop"

function Write-VstestFailureLinesToHost {
    param([string]$ConsoleLogPath)
    if ([string]::IsNullOrWhiteSpace($ConsoleLogPath) -or -not (Test-Path -LiteralPath $ConsoleLogPath)) {
        return
    }
    $matches = @(Select-String -Path $ConsoleLogPath -Pattern '(?m)^\s*Failed\s+' -ErrorAction SilentlyContinue)
    foreach ($m in $matches) {
        Write-Host "CI_FW_CONSOLE_FAIL $($m.Line.Trim())"
    }
}

function Assert-TestPhaseExitWithConsole {
    param(
        [string]$PhaseName,
        [int]$Exit,
        [string]$ConsoleLogPath = ""
    )
    if ($Exit -eq 124) {
        throw "CI_WATCHDOG_TIMEOUT $PhaseName exit=124"
    }
    if ($Exit -ne 0) {
        Write-VstestFailureLinesToHost -ConsoleLogPath $ConsoleLogPath
        throw "$PhaseName failed with exit code $Exit"
    }
}
