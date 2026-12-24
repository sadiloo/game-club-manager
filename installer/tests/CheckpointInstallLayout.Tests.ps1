$ErrorActionPreference = "Stop"
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
Import-Module (Join-Path $root "installer/tools/CheckpointInstall.Common.psm1") -Force

$tmp = Join-Path ([IO.Path]::GetTempPath()) ("ckpt-layout-" + [guid]::NewGuid().ToString("N"))
$tools = Join-Path $tmp "tools"
New-Item -ItemType Directory -Force -Path (Join-Path $tmp "config") | Out-Null
New-Item -ItemType Directory -Force -Path $tools | Out-Null
$marker = @{
    layout = "unified"
    installRoot = $tmp
    serverDir = (Join-Path $tmp "Server")
    pgRoot = (Join-Path $tmp "PostgreSQL")
    dataRoot = $tmp
} | ConvertTo-Json
Set-Content -LiteralPath (Join-Path $tmp "config\install-layout.json") -Value $marker -Encoding UTF8
$layout = Get-CheckpointInstallLayout -ToolsRoot $tools
if ($layout.Layout -ne "unified") { throw "CheckpointInstallLayout: expected unified" }
if ($layout.DataRoot -ne $tmp) { throw "CheckpointInstallLayout: data root $($layout.DataRoot)" }
if ($layout.PgRoot -ne (Join-Path $tmp "PostgreSQL")) { throw "CheckpointInstallLayout: pgRoot $($layout.PgRoot)" }

. (Join-Path $root "installer/tools/CheckpointDbConfig.ps1")
$threw = $false
try { Get-CheckpointPgExecutable -Name "pg_dump" | Out-Null } catch { $threw = $true }
if (-not $threw) { throw "CheckpointInstallLayout: missing pgRoot must throw, not fall back to PATH" }

Remove-Item -LiteralPath $tmp -Recurse -Force
Write-Host "CheckpointInstallLayout: ok"
