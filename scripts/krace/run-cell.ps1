# KRACE cell runner (Windows): fixed iteration count, optional CPU-load sidecar.
param(
    [Parameter(Mandatory = $true)][string]$Cell,
    [int]$Runs = 200,
    [ValidateSet('net10.0', 'net48')][string]$Tfm = 'net10.0',
    [switch]$Load
)

$ErrorActionPreference = 'Stop'
$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$FilterOriginal = 'FullyQualifiedName=GameClub.Kiosk.Core.Tests.KioskRuntimeInternetApplyTests.PcInternet_command_offered_after_worker_exit_decision_applied_by_new_worker_without_overlap'
$FilterTrace = 'FullyQualifiedName=GameClub.Kiosk.Core.Tests.Krace.KraceInternetApplyReproTests.PcInternet_command_offered_after_worker_exit_decision_applied_by_new_worker_without_overlap'
$Proj = Join-Path $RepoRoot 'tests\GameClub.Kiosk.Core.Tests\GameClub.Kiosk.Core.Tests.csproj'

$loadJobs = @()
if ($Load) {
    $cpus = [Environment]::ProcessorCount
    1..$cpus | ForEach-Object {
        $loadJobs += Start-Job { while ($true) { [void](1 + 1) } }
    }
}

try {
    if ($Tfm -eq 'net48') {
        dotnet build (Join-Path $RepoRoot 'src\GameClub.Kiosk.Core\GameClub.Kiosk.Core.csproj') -c Release -f netstandard2.0 --nologo
        $TestTfm = 'net10.0'
    }
    else {
        $TestTfm = $Tfm
    }

    $listed = @(dotnet test $Proj -c Release -f $TestTfm --nologo --list-tests --filter $FilterOriginal |
        Select-String 'PcInternet_command_offered_after_worker_exit_decision_applied_by_new_worker_without_overlap').Count
    if ($listed -lt 1) {
        Write-Output 'KRACE_TEST_DISCOVERY_COUNT 0'
        exit 1
    }

    $fails = 0
    for ($i = 1; $i -le $Runs; $i++) {
        $env:KRACE_DIAG = '0'
        dotnet test $Proj -c Release -f $TestTfm --nologo `
            --filter $FilterOriginal `
            --logger 'console;verbosity=quiet'
        if ($LASTEXITCODE -ne 0) {
            $fails++
            Write-Output "KRACE_FAIL iteration=$i cell=$Cell"
            $env:KRACE_DIAG = '1'
            $env:KRACE_CELL = $Cell
            dotnet test $Proj -c Release -f $TestTfm --nologo `
                --filter $FilterTrace `
                --logger 'console;verbosity=normal'
        }
    }

    Write-Output "KRACE cell=$Cell runs=$Runs fail=$fails"
    if ($fails -gt 0) { exit 1 }
}
finally {
    $loadJobs | ForEach-Object { Stop-Job $_ -ErrorAction SilentlyContinue; Remove-Job $_ -Force -ErrorAction SilentlyContinue }
}