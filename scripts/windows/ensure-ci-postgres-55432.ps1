# Ensures PostgreSQL listens on harness test port from Assert-CiHarnessPostgresTestPort.
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "../ci/WinHarnessPostgres.ps1")
$port = Assert-CiHarnessPostgresTestPort

$pgRoot = "C:\Program Files\PostgreSQL\16"
$bin = Join-Path $pgRoot "bin"
$data = Get-CiHarnessPostgres55432DataRoot
if (-not (Test-CiHarnessPostgresDataRootAllowed -DataRoot $data)) {
    throw "CI_POSTGRES_DATA_ROOT policy violation path=$data"
}
$log = Get-CiHarnessPostgres55432ServerLogPath -DataRoot $data
$psql = Join-Path $bin "psql.exe"

if (Test-CiPostgresPortListening -Port $port) {
    Write-Host "CI_POSTGRES_55432 already listening port=$port"
}
else {
    New-Item -ItemType Directory -Force -Path $data | Out-Null
    $initdb = Join-Path $bin "initdb.exe"
    # RED demo (TASK-2026-CI-D): invalid pg_ctl forces fast failure with diagnostics.
    $pgCtl = Join-Path $bin "pg_ctl-red-demo-missing.exe"
    if (-not (Test-Path $initdb)) { throw "CI_POSTGRES_55432 initdb not found at $initdb" }
    if (-not (Test-Path (Join-Path $data "PG_VERSION"))) {
        $pwFile = Join-Path $env:TEMP "pg55432_pw.txt"
        Set-Content -LiteralPath $pwFile -Value "gameclub" -Encoding ascii -NoNewline
        & $initdb -D $data -U gameclub -A scram-sha-256 --pwfile=$pwFile -E UTF8 --locale=C
        if ($LASTEXITCODE -ne 0) {
            throw "CI_POSTGRES_55432 initdb failed rc=$LASTEXITCODE data=$data"
        }
        Remove-Item -LiteralPath $pwFile -Force -ErrorAction SilentlyContinue
        Add-CiHarnessPostgres55432ClusterRuntimeConf -DataRoot $data -Port $port
    }
    Assert-CiHarnessPostgres55432ServiceReady -PgCtlExecutable $pgCtl -DataRoot $data -Port $port
    Write-Host "CI_POSTGRES_55432 started data=$data port=$port log=$log service=$(Get-CiHarnessPostgres55432ServiceName)"
}

$db = Get-CiHarnessDatabaseNameFromConnectionEnv
if ($db) {
    Assert-CiHarness55432DatabaseProvisioned -DatabaseName $db -PsqlExecutable $psql -Port $port
}
else {
    Write-Host "CI_POSTGRES_55432 no GAMECLUB_TEST_DATABASE name; skipped database create"
}
