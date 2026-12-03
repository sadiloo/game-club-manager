# Inventory phases in ci-integration.ps1 that call Write-VstestPhaseList (discovered > 0).
$ErrorActionPreference = "Stop"

function Get-CiKioskIntegrationInventoryPhaseNames {
    return @(
        'dotnet-test-pc-internet-firewall-core',
        'dotnet-test-pc-internet-firewall',
        'dotnet-test-net10-server',
        'dotnet-test-net48-live-checkpoint',
        'dotnet-test-net48-wpf-night',
        'dotnet-test-net48-host-timer-fail',
        'dotnet-test-net48-guard-wpf-host-timers',
        'dotnet-test-net48-guard-wpf-wpf-server',
        'dotnet-test-pc-special-band-oracle'
    )
}

function Test-CiIntegrationPhaseHasInventoryCountSource {
    param(
        [string]$IntegrationScriptText,
        [string]$PhaseName
    )
    $pattern = "(?s)Invoke-DotNetWithWatchdog\s+-PhaseName\s+`"$([regex]::Escape($PhaseName))`"[^;`r`n]*"
    $m = [regex]::Match($IntegrationScriptText, $pattern)
    if (-not $m.Success) { return $false }
    $call = $m.Value
    if ($call -match '-TrxPath|-StdOutLog') { return $true }
    $start = [Math]::Max(0, $m.Index - 2500)
    $len = [Math]::Min(2600, $IntegrationScriptText.Length - $start)
    $context = $IntegrationScriptText.Substring($start, $len)
    if ($context -match 'LogFileName=[^\s";]+\.trx') { return $true }
    return $false
}

function Test-CiIntegrationWatchdogAssertsInventory {
    param([string]$IntegrationScriptText)
    return $IntegrationScriptText -match 'Assert-PhaseInventory'
}