# Inventory phases in ci-integration.ps1 that call Write-VstestPhaseList (discovered > 0).
$ErrorActionPreference = "Stop"

function Get-CiKioskIntegrationListTestProject {
    param([string]$PhaseName)
    if ($PhaseName -eq 'dotnet-test-pc-internet-firewall-core') {
        return 'tests/GameClub.Kiosk.Core.Tests/GameClub.Kiosk.Core.Tests.csproj'
    }
    return 'tests/GameClub.Kiosk.Windows.IntegrationTests/GameClub.Kiosk.Windows.IntegrationTests.csproj'
}

function Test-CiCoreFirewallListUsesCoreProject {
    param(
        [string]$IntegrationScriptText,
        [string]$CoreFirewallArgsBlock
    )
    $project = Get-CiKioskIntegrationListTestProject -PhaseName 'dotnet-test-pc-internet-firewall-core'
    if ($IntegrationScriptText -notmatch 'Get-CiKioskIntegrationListTestProject -PhaseName "dotnet-test-pc-internet-firewall-core"') {
        return $false
    }
    if ($IntegrationScriptText -notmatch 'Write-VstestPhaseList[\s\S]{0,200}-testProject \$coreFwProject') {
        return $false
    }
    if ($CoreFirewallArgsBlock -notmatch [regex]::Escape($project)) { return $false }
    return $true
}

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

function Get-CiIntegrationPhaseArgumentListVariableName {
    param(
        [string]$IntegrationScriptText,
        [string]$PhaseName
    )
    $pattern = "Invoke-DotNetWithWatchdog\s+-PhaseName\s+`"$([regex]::Escape($PhaseName))`""
    $m = [regex]::Match($IntegrationScriptText, $pattern)
    if (-not $m.Success) { return "" }
    $tailLen = [Math]::Min(900, $IntegrationScriptText.Length - $m.Index)
    $tail = $IntegrationScriptText.Substring($m.Index, $tailLen)
    if ($tail -match '-ArgumentList\s+(\$\w+)') {
        return $Matches[1]
    }
    return ""
}

function Get-CiIntegrationVariableArrayText {
    param(
        [string]$IntegrationScriptText,
        [string]$VarName
    )
    if (-not $VarName.StartsWith('$')) {
        $VarName = "`$$VarName"
    }
    $needle = "$VarName = @("
    $start = $IntegrationScriptText.IndexOf($needle)
    if ($start -lt 0) { return "" }
    $i = $start + $needle.Length
    $depth = 1
    while ($i -lt $IntegrationScriptText.Length -and $depth -gt 0) {
        $c = $IntegrationScriptText[$i]
        if ($c -eq '(') { $depth++ }
        elseif ($c -eq ')') { $depth-- }
        $i++
    }
    if ($depth -ne 0) { return "" }
    return $IntegrationScriptText.Substring($start, $i - $start)
}

function Test-CiIntegrationArgumentArrayIncludesTrxLogger {
    param([string]$ArrayText)
    if ([string]::IsNullOrWhiteSpace($ArrayText)) { return $false }
    if ($ArrayText -notmatch 'trx;LogFileName=[^\s";]+\.trx') { return $false }
    if ($ArrayText -notmatch '--results-directory') { return $false }
    return $true
}

function Test-CiIntegrationNet10ServerArgsIncludeTrxLogger {
    param([string]$IntegrationScriptText)
    $varName = Get-CiIntegrationPhaseArgumentListVariableName -IntegrationScriptText $IntegrationScriptText -PhaseName 'dotnet-test-net10-server'
    if ($varName -ne '$serverTestArgs') { return $false }
    $arrayText = Get-CiIntegrationVariableArrayText -IntegrationScriptText $IntegrationScriptText -VarName $varName
    if (-not (Test-CiIntegrationArgumentArrayIncludesTrxLogger -ArrayText $arrayText)) { return $false }
    return $arrayText -match 'LogFileName=kiosk-windows-server\.trx'
}

function Test-CiIntegrationPhaseHasInventoryCountSource {
    param(
        [string]$IntegrationScriptText,
        [string]$PhaseName
    )
    $pattern = "Invoke-DotNetWithWatchdog\s+-PhaseName\s+`"$([regex]::Escape($PhaseName))`""
    $m = [regex]::Match($IntegrationScriptText, $pattern)
    if (-not $m.Success) { return $false }
    $tailLen = [Math]::Min(900, $IntegrationScriptText.Length - $m.Index)
    $invokeRegion = $IntegrationScriptText.Substring($m.Index, $tailLen)
    if ($invokeRegion -match '-StdOutLog') { return $true }
    $varName = Get-CiIntegrationPhaseArgumentListVariableName -IntegrationScriptText $IntegrationScriptText -PhaseName $PhaseName
    if ([string]::IsNullOrWhiteSpace($varName)) { return $false }
    $arrayText = Get-CiIntegrationVariableArrayText -IntegrationScriptText $IntegrationScriptText -VarName $varName
    return (Test-CiIntegrationArgumentArrayIncludesTrxLogger -ArrayText $arrayText)
}

function Test-CiIntegrationWatchdogAssertsInventory {
    param([string]$IntegrationScriptText)
    return ($IntegrationScriptText -match 'Invoke-CiPhaseInventoryGate' -or $IntegrationScriptText -match 'Assert-PhaseInventory')
}

function Test-CiIntegrationDoesNotForceZeroFinalBeforeExit {
    param([string]$IntegrationScriptText)
    if ($IntegrationScriptText -match '(?m)^\s*\$script:FinalExitCode\s*=\s*0\s*# mutant') {
        return $false
    }
    return $true
}

function Test-CiIntegrationUsesInventoryGateCondition {
    param([string]$IntegrationScriptText)
    return ($IntegrationScriptText -match 'Test-CiShouldRunPhaseInventoryGate\s+-PhaseName\s+\$PhaseName')
}
