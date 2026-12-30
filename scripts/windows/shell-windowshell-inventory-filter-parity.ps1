# Pins Role=Shell inventory filter to the same filter used by ci-shell execution.
$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
Set-Location $repoRoot

. (Join-Path $PSScriptRoot "ci-shell-integration-filter.ps1")
$runFilter = Get-CiShellIntegrationTestFilterForExecution

$inventoryPath = Join-Path $PSScriptRoot "shell-windowshell-inventory.ps1"
$inventoryText = [System.IO.File]::ReadAllText($inventoryPath)
$ciShellPath = Join-Path $PSScriptRoot "ci-shell.ps1"
$ciShellText = [System.IO.File]::ReadAllText($ciShellPath)

# Top-level script param block only (before first function).
$topParam = ""
if ($inventoryText -match '(?s)\A\s*param\s*\((.*?)\)\s*\$ErrorActionPreference') {
    $topParam = $Matches[1]
}

$usesRunFilterHelper = $inventoryText -match 'Get-CiShellIntegrationTestFilterForExecution'
$acceptsFilterParam = $topParam -match '\[string\]\s*\$Filter'
$listsShellWithHardcodedWindowsShellOnly = $inventoryText -match '(?s)"Shell"\s*\{[^}]*\$categoryFilter\s*=\s*"Category=WindowsShell"|\$categoryFilter\s*=\s*"Category=WindowsShell"[\s\S]*?"Shell"\s*\{'
# Simpler: hardcoded assignment used as the Shell-role list filter without run-filter helper.
$hardcodesListFilter = ($inventoryText -match '(?m)\$categoryFilter\s*=\s*"Category=WindowsShell"') -and (-not $usesRunFilterHelper)
$ciPassesFilter = $ciShellText -match '-Role\s+Shell\s+-Filter\s+\$shellFilter'

if ($hardcodesListFilter -or (-not $acceptsFilterParam -and -not $usesRunFilterHelper)) {
    Write-Host "::error::inventory Shell filter diverges from run filter '$runFilter' (discovered includes ShellBlankRaceCiProof while execution excludes it); inventory must use Get-CiShellIntegrationTestFilterForExecution / -Filter"
    exit 1
}

if (-not $ciPassesFilter) {
    Write-Host "::error::ci-shell.ps1 must pass -Filter `$shellFilter to shell-windowshell-inventory.ps1 -Role Shell"
    exit 1
}

if (-not [string]::Equals($runFilter, "Category=WindowsShell&Category!=ShellBlankRaceCiProof", [StringComparison]::Ordinal)) {
    Write-Host "::error::unexpected run filter '$runFilter'"
    exit 1
}

Write-Host "SHELL-WINDOWSHELL-INVENTORY-FILTER-PARITY PASS filter=$runFilter"
exit 0
