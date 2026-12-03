# Ensures PostgreSQL listens on 55432 for harness test traffic (5432 remains service install port).
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "../ci/WinHarnessPostgres.ps1")
Assert-CiHarnessPostgresTestPort | Out-Null

$pgRoot = "C:\Program Files\PostgreSQL\16"
$bin = Join-Path $pgRoot "bin"
$data = Get-CiHarnessPostgres55432DataRoot
$log = Join-Path $data "server.log"
$psql = Join-Path $bin "psql.exe"

if (Test-CiPostgresPortListening -Port 55432) {
    Write-Host "CI_POSTGRES_55432 already listening"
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
        Remove-Item -LiteralPath $pwFile -Force -ErrorAction SilentlyContinue
        Add-Content -LiteralPath (Join-Path $data "postgresql.conf") -Value "port = 55432"
    }
    & $pgCtl -D $data -l $log -o "-p 55432" start
    if (-not (Test-CiPostgresPortListening -Port 55432)) {
        throw "CI_POSTGRES_55432 failed to start listener on port 55432"
    }
    Write-Host "CI_POSTGRES_55432 started data=$data"
}

$db = Get-CiHarnessDatabaseNameFromConnectionEnv
if ($db) {
    Assert-CiHarness55432DatabaseProvisioned -DatabaseName $db -PsqlExecutable $psql -Port 55432
}
else {
    Write-Host "CI_POSTGRES_55432 no GAMECLUB_TEST_DATABASE name; skipped database create"
}
