# Phase inventory helpers (FR-R6).
$ErrorActionPreference = "Stop"

function Format-PhaseInventoryLine {
    param(
        [string]$Name,
        [int]$Discovered,
        [int]$Executed,
        [int]$Passed,
        [int]$Failed,
        [int]$Skipped
    )
    return "PHASE_INVENTORY name=$Name discovered=$Discovered executed=$Executed passed=$Passed failed=$Failed skipped=$Skipped"
}

function Write-PhaseInventory {
    param(
        [string]$Name,
        [int]$Discovered,
        [int]$Executed,
        [int]$Passed,
        [int]$Failed,
        [int]$Skipped,
        [scriptblock]$LogHost = { param($l) Write-Host $l },
        [scriptblock]$LogPhase = { param($l) }
    )
    $line = Format-PhaseInventoryLine -Name $Name -Discovered $Discovered -Executed $Executed `
        -Passed $Passed -Failed $Failed -Skipped $Skipped
    & $LogHost $line
    & $LogPhase $line
}

function Get-VstestConsoleResultCounts {
    param([string]$ConsoleLogPath)

    if ([string]::IsNullOrWhiteSpace($ConsoleLogPath) -or -not (Test-Path -LiteralPath $ConsoleLogPath)) {
        return @{ Executed = 0; Failed = 0; Passed = 0; Skipped = 0 }
    }

    $passed = @(Select-String -Path $ConsoleLogPath -Pattern '(?m)^\s*Passed\s+' -ErrorAction SilentlyContinue).Count
    $failed = @(Select-String -Path $ConsoleLogPath -Pattern '(?m)^\s*Failed\s+' -ErrorAction SilentlyContinue).Count
    $executed = $passed + $failed
    return @{ Executed = $executed; Failed = $failed; Passed = $passed; Skipped = 0 }
}

function Get-VstestTrxResultCounts {
    param([string]$TrxPath)

    if ([string]::IsNullOrWhiteSpace($TrxPath) -or -not (Test-Path -LiteralPath $TrxPath)) {
        return @{ Executed = 0; Failed = 0; Passed = 0; Skipped = 0 }
    }

    $results = @(Select-Xml -Path $TrxPath -XPath "//*[local-name()='UnitTestResult']" -ErrorAction SilentlyContinue)
    $executed = 0
    $failed = 0
    $passed = 0
    $skipped = 0
    foreach ($row in $results) {
        $name = $row.Node.testName
        if ([string]::IsNullOrWhiteSpace($name)) { continue }
        $outcome = [string]$row.Node.outcome
        switch ($outcome) {
            'Failed' { $failed++; $executed++ }
            'Passed' { $passed++; $executed++ }
            'Skipped' { $skipped++ }
            'NotExecuted' { }
            default { $passed++; $executed++ }
        }
    }
    return @{ Executed = $executed; Failed = $failed; Passed = $passed; Skipped = $skipped }
}

function Resolve-VstestTrxPathFromDotNetArgs {
    param(
        [string[]]$ArgumentList,
        [string]$ResultsDirectory
    )
    if ([string]::IsNullOrWhiteSpace($ResultsDirectory)) { return "" }
    for ($i = 0; $i -lt $ArgumentList.Count; $i++) {
        $arg = [string]$ArgumentList[$i]
        if ($arg -match 'LogFileName=([^;\s"]+\.trx)') {
            return Join-Path $ResultsDirectory $Matches[1]
        }
        if ($arg -eq '--logger' -and ($i + 1) -lt $ArgumentList.Count) {
            $next = [string]$ArgumentList[$i + 1]
            if ($next -match 'LogFileName=([^;\s"]+\.trx)') {
                return Join-Path $ResultsDirectory $Matches[1]
            }
        }
    }
    return ""
}

function Get-PhaseVstestResultCounts {
    param(
        [string]$ConsoleLogPath,
        [string]$TrxPath
    )
    $trx = Get-VstestTrxResultCounts -TrxPath $TrxPath
    if ($trx.Executed -gt 0) { return $trx }
    return Get-VstestConsoleResultCounts -ConsoleLogPath $ConsoleLogPath
}

function Assert-PhaseInventory {
    param(
        [string]$Name,
        [int]$Discovered,
        [int]$Executed,
        [switch]$BuildPhaseOnly
    )
    if ($BuildPhaseOnly) { return }
    if ($Executed -eq 0) {
        throw "CI_PHASE_INVENTORY name=$Name executed=0 discovered=$Discovered"
    }
    if ($Executed -lt $Discovered) {
        throw "CI_PHASE_INVENTORY name=$Name executed=$Executed discovered=$Discovered reason=early_stop"
    }
}
