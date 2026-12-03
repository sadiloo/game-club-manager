# Ensures PostgreSQL listens on 55432 for harness test traffic (5432 remains service install port).
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "../ci/WinHarnessPostgres.ps1")
if (Test-CiPostgresPortListening -Port 55432) {
    Write-Host "CI_POSTGRES_55432 already listening"
    exit 0
}
$pgRoot = "C:\Program Files\PostgreSQL\16"
$bin = Join-Path $pgRoot "bin"
$data = "C:\ProgramData\Checkpoint\pg55432"
$log = Join-Path $data "server.log"
New-Item -ItemType Directory -Force -Path $data | Out-Null
$initdb = Join-Path $bin "initdb.exe"
$pgCtl = Join-Path $bin "pg_ctl.exe"
$psql = Join-Path $bin "psql.exe"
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
if ($env:GAMECLUB_TEST_DATABASE -match 'Database=([^;]+)') {
    $db = $Matches[1]
    $env:PGPASSWORD = "gameclub"
    $createOut = & $psql -h 127.0.0.1 -p 55432 -U gameclub -d postgres -c "CREATE DATABASE `"$db`";" 2>&1
    $createCode = $LASTEXITCODE
    $outText = ($createOut | Out-String).Trim()
    if ($createCode -ne 0) {
        if ($outText -match 'already exists') {
            Write-Host "CI_POSTGRES_55432 database $db already exists"
        } else {
            throw "CI_POSTGRES_55432 CREATE DATABASE failed exit=$createCode db=$db output=$outText"
        }
    } else {
        Write-Host "CI_POSTGRES_55432 CREATE DATABASE ok db=$db"
    }
}
Write-Host "CI_POSTGRES_55432 started data=$data"