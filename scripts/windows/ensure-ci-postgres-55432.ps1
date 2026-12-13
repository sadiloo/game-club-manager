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
$log = Join-Path $data "server.log"
$psql = Join-Path $bin "psql.exe"

if (Test-CiPostgresPortListening -Port $port) {
    Write-Host "CI_POSTGRES_55432 already listening port=$port"
}
else {
    New-Item -ItemType Directory -Force -Path $data | Out-Null
    $initdb = Join-Path $bin "initdb.exe"
    $pgCtl = Join-Path $bin "pg_ctl.exe"
    if (-not (Test-Path $initdb)) { throw "CI_POSTGRES_55432 initdb not found at $initdb" }
    if (-not (Test-Path (Join-Path $data "PG_VERSION"))) {
        $pwFile = Join-Path $env:TEMP "pg55432_pw.txt"
        Set-Content -LiteralPath $pwFile -Value "gameclub" -Encoding ascii -NoNewline
        & $initdb -D $data -U gameclub -A scram-sha-256 --pwfile=$pwFile -E UTF8 --locale=C
        if ($LASTEXITCODE -ne 0) {
            throw "CI_POSTGRES_55432 initdb failed rc=$LASTEXITCODE data=$data"
        }
        Remove-Item -LiteralPath $pwFile -Force -ErrorAction SilentlyContinue
        Add-Content -LiteralPath (Join-Path $data "postgresql.conf") -Value (Get-CiHarnessPostgresConfPortLine -Port $port)
    }
    $pgPortOpt = Get-CiHarnessPostgresPgCtlPortOption -Port $port
    & $pgCtl -D $data -l $log -o $pgPortOpt start
    if (-not (Test-CiPostgresPortListening -Port $port)) {
        throw "CI_POSTGRES_55432 failed to start listener on port $port"
    }
    Write-Host "CI_POSTGRES_55432 started data=$data port=$port"
}

$db = Get-CiHarnessDatabaseNameFromConnectionEnv
if ($db) {
    Assert-CiHarness55432DatabaseProvisioned -DatabaseName $db -PsqlExecutable $psql -Port $port
}
else {
    Write-Host "CI_POSTGRES_55432 no GAMECLUB_TEST_DATABASE name; skipped database create"
}
