# CQ-2 / ADJ-7: installed footprint (incl. PostgreSQL + initial pgdata) must be < 2048 MiB.
param([string] $LogsDir)
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "Invoke-AcceptanceCommon.ps1")

$maxBytes = [int64]2147483648

function Get-DirectoryByteSum {
    param([string] $Path)
    if (-not (Test-Path -LiteralPath $Path)) { return [int64]0 }
    $sum = (Get-ChildItem -LiteralPath $Path -Recurse -File -ErrorAction SilentlyContinue |
        Measure-Object -Property Length -Sum).Sum
    if ($null -eq $sum) { return [int64]0 }
    return [int64]$sum
}

$layout = Get-AcceptanceInstallLayout
$root = $layout.InstallRoot
if (-not (Test-Path -LiteralPath $root)) {
    throw "SP-InstallDiskBudget: install root missing: $root"
}

$total = Get-DirectoryByteSum -Path $root
$breakdown = [ordered]@{
    InstallRoot = $total
}

if ($layout.DataRoot -ne $root) {
    $dataOnly = Get-DirectoryByteSum -Path $layout.DataRoot
    $breakdown["DataRoot"] = $dataOnly
}

$pgRoot = $layout.PgRoot
if ($pgRoot -and (Test-Path -LiteralPath $pgRoot)) {
    $breakdown["PostgreSQL"] = (Get-DirectoryByteSum -Path $pgRoot)
}

$pgdata = Join-Path $layout.DataRoot "pgdata"
if (Test-Path -LiteralPath $pgdata) {
    $breakdown["pgdata"] = (Get-DirectoryByteSum -Path $pgdata)
}

if ([string]::IsNullOrWhiteSpace($LogsDir)) {
    $LogsDir = Ensure-AcceptanceCiLogDir
}
New-Item -ItemType Directory -Force -Path $LogsDir | Out-Null
$reportPath = Join-Path $LogsDir "sp-install-disk-budget.json"
@{
    MaxBytes   = "$maxBytes"
    TotalBytes = "$total"
    Layout     = $layout.Layout
    InstallRoot = $root
    Breakdown  = $breakdown
} | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $reportPath -Encoding UTF8

Write-Host "SP-InstallDiskBudget: InstallRoot=$root TotalBytes=$total MaxBytes=$maxBytes"
foreach ($k in $breakdown.Keys) {
    Write-Host "SP-InstallDiskBudget: breakdown $k=$($breakdown[$k])"
}

if ($total -ge $maxBytes) {
    throw "SP-InstallDiskBudget: installed size $total bytes >= $maxBytes (2048 MiB); escalate CQ-2 to product"
}

Write-Host "SP-InstallDiskBudget: ok"