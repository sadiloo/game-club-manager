param(
    [int]$Iteration = 0
)

$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
Set-Location $repoRoot

. (Join-Path $repoRoot "scripts/ci/WinHarnessPostgres.ps1")

function Write-SetupFailed([string]$reason) {
    $line = "SETUP_FAILED iteration=$Iteration reason=$reason"
    Write-Host $line
    exit 2
}

function Ensure-CiScratchPostgresBinaries {
    param([int]$TimeoutSec = 360)
    $pgRoot = "C:\Program Files\PostgreSQL\16"
    $initdb = Join-Path $pgRoot "bin\initdb.exe"
    if (Test-Path -LiteralPath $initdb) {
        Write-Host "CI_FW_LOOP_PG_BINARIES present path=$initdb"
        return
    }

    if (-not (Get-Command choco -ErrorAction SilentlyContinue)) {
        Write-SetupFailed "choco_missing"
    }

    & choco install postgresql16 --params '/Password:postgres' -y --no-progress
    if ($LASTEXITCODE -ne 0) {
        Write-SetupFailed "choco_postgresql16_exit=$LASTEXITCODE"
    }

    $deadline = (Get-Date).AddSeconds($TimeoutSec)
    while ((Get-Date) -lt $deadline) {
        if (Test-Path -LiteralPath $initdb) {
            Write-Host "CI_FW_LOOP_PG_BINARIES ready path=$initdb"
            return
        }
        Start-Sleep -Seconds 3
    }

    Write-SetupFailed "postgresql16_binaries_timeout_sec=$TimeoutSec"
}

function Ensure-CiScratchHarnessPostgresListener {
    param([int]$WaitSec = 300)
    $ensure = Join-Path $repoRoot "scripts/windows/ensure-ci-postgres-55432.ps1"
    if (-not (Test-Path -LiteralPath $ensure)) {
        Write-SetupFailed "ensure_script_missing path=$ensure"
    }

    try {
        & $ensure
    } catch {
        Write-SetupFailed "ensure_ci_postgres_55432 error=$($_.Exception.Message)"
    }

    if ($LASTEXITCODE -ne 0) {
        Write-SetupFailed "ensure_ci_postgres_55432 exit=$LASTEXITCODE"
    }

    $port = Get-CiHarnessPostgresTestPort
    if (-not (Wait-CiHarnessPostgresPortReady -Port $port -TimeoutSec $WaitSec -PollMs 2000)) {
        Write-SetupFailed "postgres_port_not_ready port=$port wait_sec=$WaitSec"
    }

    try {
        Assert-CiPostgresHarnessPort
    } catch {
        Write-SetupFailed "assert_harness_port error=$($_.Exception.Message)"
    }

    Write-Host "CI_FW_LOOP_POSTGRES_READY port=$port iteration=$Iteration"
}

if ($env:GITHUB_ACTIONS -eq "true") {
    Ensure-CiScratchPostgresBinaries
    Ensure-CiScratchHarnessPostgresListener
}

$integration = Join-Path $repoRoot "scripts/windows/ci-integration.ps1"
& $integration -PcInternetFirewallOnly
$testExit = $LASTEXITCODE
if ($null -eq $testExit) { $testExit = 0 }

if ($testExit -eq 124) {
    Write-Host "FW_LOOP_HANG iteration=$Iteration exit=124"
    exit 124
}

if ($testExit -ne 0) {
    Write-Host "FW_LOOP_FAIL iteration=$Iteration exit=$testExit"
    exit $testExit
}

Write-Host "FW_LOOP_PASS iteration=$Iteration"
exit 0
