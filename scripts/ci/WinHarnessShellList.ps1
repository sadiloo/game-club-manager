# Parse / log shell WindowsShell inventory output (N2).
$ErrorActionPreference = "Stop"

function Get-CiShellListTestsFromInventoryOutput {
    param([string[]]$Lines)
    $tests = [System.Collections.Generic.List[string]]::new()
    foreach ($line in $Lines) {
        if ($line -match '^SHELL_LIST_TEST\s+(.+)$') {
            $tests.Add($Matches[1].Trim())
        }
    }
    return @($tests)
}

function Get-CiShellListCountFromInventoryOutput {
    param([string[]]$Lines)
    foreach ($line in $Lines) {
        if ($line -match '^SHELL_LIST_COUNT=(\d+)$') {
            return [int]$Matches[1]
        }
    }
    return 0
}

function Test-CiShellUsesShellInventoryDiscoveryLogs {
    param([string]$ShellScriptText)
    if ([string]::IsNullOrWhiteSpace($ShellScriptText)) { return $false }
    return ($ShellScriptText -match 'Write-CiShellInventoryDiscoveryLogs')
}

function Write-CiShellInventoryDiscoveryLogs {
    param(
        [string[]]$InventoryOutput,
        [scriptblock]$LogHost = { param($l) Write-Host $l },
        [scriptblock]$LogPhase = { param($l) }
    )
    $tests = Get-CiShellListTestsFromInventoryOutput -Lines $InventoryOutput
    foreach ($name in $tests) {
        & $LogHost "SHELL_LIST_TEST $name"
        & $LogPhase "SHELL_LIST_TEST $name"
    }
    $count = Get-CiShellListCountFromInventoryOutput -Lines $InventoryOutput
    & $LogHost "SHELL_LIST_COUNT=$count"
    & $LogPhase "SHELL_LIST discovered=$count"
    return $count
}