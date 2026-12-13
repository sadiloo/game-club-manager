# FR-R6 phase inventory gate (discovered=0 and assert policy).
$ErrorActionPreference = "Stop"
if (-not (Get-Command -Name Write-PhaseInventory -ErrorAction SilentlyContinue)) {
    . (Join-Path $PSScriptRoot "WinHarnessInventory.ps1")
}

function Test-CiIntegrationTestPhaseName {
    param([string]$Name)
    if ([string]::IsNullOrWhiteSpace($Name)) { return $false }
    return $Name -like 'dotnet-test-*'
}

function Test-CiShouldRunPhaseInventoryGate {
    param(
        [string]$PhaseName,
        [int]$Discovered,
        [switch]$BuildPhaseOnly
    )
    $isTestPhase = Test-CiIntegrationTestPhaseName -Name $PhaseName
    return ($isTestPhase -or $Discovered -gt 0 -or $BuildPhaseOnly)
}

function Invoke-CiHarnessPhaseInventoryIfScheduled {
    param(
        [string]$PhaseName,
        [int]$Discovered,
        [int]$Executed,
        [int]$Passed,
        [int]$Failed,
        [int]$Skipped,
        [switch]$BuildPhaseOnly,
        [scriptblock]$LogHost = { param($l) Write-Host $l },
        [scriptblock]$LogPhase = { param($l) }
    )
    if (-not (Test-CiShouldRunPhaseInventoryGate -PhaseName $PhaseName -Discovered $Discovered -BuildPhaseOnly:$BuildPhaseOnly)) {
        return
    }
    Invoke-CiPhaseInventoryGate -Name $PhaseName -Discovered $Discovered -Executed $Executed -Passed $Passed `
        -Failed $Failed -Skipped $Skipped -BuildPhaseOnly:$BuildPhaseOnly -LogHost $LogHost -LogPhase $LogPhase
}

function Invoke-CiPhaseInventoryGate {
    param(
        [string]$Name,
        [int]$Discovered,
        [int]$Executed,
        [int]$Passed,
        [int]$Failed,
        [int]$Skipped,
        [switch]$BuildPhaseOnly,
        [scriptblock]$LogHost = { param($l) Write-Host $l },
        [scriptblock]$LogPhase = { param($l) }
    )
    Write-PhaseInventory -Name $Name -Discovered $Discovered -Executed $Executed -Passed $Passed `
        -Failed $Failed -Skipped $Skipped -LogHost $LogHost -LogPhase $LogPhase
    if ($BuildPhaseOnly) { return }
    if (Test-CiIntegrationTestPhaseName -Name $Name) {
        if ($Discovered -eq 0) {
            throw "CI_PHASE_INVENTORY name=$Name discovered=0"
        }
        Assert-PhaseInventory -Name $Name -Discovered $Discovered -Executed $Executed -BuildPhaseOnly:$false
        return
    }
    if ($Discovered -gt 0) {
        Assert-PhaseInventory -Name $Name -Discovered $Discovered -Executed $Executed -BuildPhaseOnly:$false
    }
}
