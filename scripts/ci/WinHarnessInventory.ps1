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