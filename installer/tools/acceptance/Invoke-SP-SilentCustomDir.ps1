param([string] $ServerSetup, [string] $AccountsFile, [string] $LogsDir)
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "Invoke-AcceptanceCommon.ps1")
Ensure-AcceptanceCiLogDir | Out-Null
$custom = "C:\Checkpoint Custom Path & Test (x86)"
$log = Join-Path (Ensure-AcceptanceCiLogDir) "acceptance-setup-sp-custom.log"
$result = Start-CheckpointServerSetup -LegLabel "sp-custom" -Exe $ServerSetup -ArgumentList @(
    "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/DIR=`"$custom`"", "/ACCOUNTS=$AccountsFile", "/LOG=`"$log`""
) -LogPath $log
if ($result.ExitCode -ne 0) { throw "SP-SilentCustomDir: exit $($result.ExitCode)" }
$layout = Get-AcceptanceInstallLayout
if ($layout.InstallRoot -ne $custom) { throw "SP-SilentCustomDir: InstallLocation $($layout.InstallRoot)" }
foreach ($rel in @("Server\GameClub.Server.exe", "PostgreSQL\bin\postgres.exe", "config\server.json", "pgdata\PG_VERSION", "backups", "logs", "tools\backup-daily.ps1")) {
    if (-not (Test-Path -LiteralPath (Join-Path $custom $rel))) { throw "SP-SilentCustomDir: missing $rel" }
}
if (Test-Path -LiteralPath "C:\Program Files\Checkpoint\PostgreSQL\bin\postgres.exe") { throw "SP-SilentCustomDir: PG in Program Files" }
if (Test-Path -LiteralPath "C:\ProgramData\Checkpoint\config\server.json") { throw "SP-SilentCustomDir: data in ProgramData" }
$svc = & sc.exe qc CheckpointServer | Out-String
if ($LASTEXITCODE -ne 0) { throw "SP-SilentCustomDir: sc qc CheckpointServer exit $LASTEXITCODE" }
if ($svc -notmatch [regex]::Escape((Join-Path $custom "Server\GameClub.Server.exe"))) { throw "SP-SilentCustomDir: binPath $svc" }
$pg = & sc.exe qc CheckpointPostgres | Out-String
if ($LASTEXITCODE -ne 0) { throw "SP-SilentCustomDir: sc qc CheckpointPostgres exit $LASTEXITCODE" }
if ($pg -notmatch [regex]::Escape((Join-Path $custom "pgdata"))) { throw "SP-SilentCustomDir: pg -D $pg" }
Assert-InstallerServerServicesRunning
Wait-InstallerServerApiPort
Write-Host "SP-SilentCustomDir: ok"
