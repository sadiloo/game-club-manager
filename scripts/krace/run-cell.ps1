# KRACE cell runner (Windows): sharded iteration count, optional CPU-load sidecar.
param(
    [Parameter(Mandatory = $true)][string]$Cell,
    [int]$Runs = 200,
    [int]$RunOffset = 0,
    [ValidateSet('net10.0', 'net48')][string]$Tfm = 'net10.0',
    [switch]$Load
)

$ErrorActionPreference = 'Stop'
$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$FilterOriginal = 'FullyQualifiedName=GameClub.Kiosk.Core.Tests.KioskRuntimeInternetApplyTests.PcInternet_command_offered_after_worker_exit_decision_applied_by_new_worker_without_overlap'
$FilterTrace = 'FullyQualifiedName=GameClub.Kiosk.Core.Tests.Krace.KraceInternetApplyReproTests.PcInternet_command_offered_after_worker_exit_decision_applied_by_new_worker_without_overlap'
$Proj = Join-Path $RepoRoot 'tests\GameClub.Kiosk.Core.Tests\GameClub.Kiosk.Core.Tests.csproj'
$TestTfm = $Tfm

Write-Output "KRACE_FRAMEWORK $([System.Runtime.InteropServices.RuntimeInformation]::FrameworkDescription)"
if ($Tfm -eq 'net48' -and [System.Runtime.InteropServices.RuntimeInformation]::FrameworkDescription -notmatch '4\.8') {
    Write-Error "KRACE cell requires .NET Framework 4.8; got $([System.Runtime.InteropServices.RuntimeInformation]::FrameworkDescription)"
    exit 1
}

if ($Tfm -eq 'net48') {
    dotnet build (Join-Path $RepoRoot 'src\GameClub.Kiosk.Core\GameClub.Kiosk.Core.csproj') -c Release -f netstandard2.0 --nologo
}

$loadJobs = @()
if ($Load) {
    $cpus = [Environment]::ProcessorCount
    1..$cpus | ForEach-Object {
        $loadJobs += Start-Job { while ($true) { [void](1 + 1) } }
    }
}

try {
    $listed = @(dotnet test $Proj -c Release -f $TestTfm --nologo --list-tests --filter $FilterOriginal |
        Select-String 'PcInternet_command_offered_after_worker_exit_decision_applied_by_new_worker_without_overlap').Count
    if ($listed -lt 1) {
        Write-Output 'KRACE_TEST_DISCOVERY_COUNT 0'
        exit 1
    }

    $fails = 0
    $end = $RunOffset + $Runs
    for ($i = $RunOffset + 1; $i -le $end; $i++) {
        $env:KRACE_DIAG = '0'
        dotnet test $Proj -c Release -f $TestTfm --nologo `
            --filter $FilterOriginal `
            --logger 'console;verbosity=quiet'
        if ($LASTEXITCODE -ne 0) {
            $fails++
            Write-Output "KRACE_FAIL iteration=$i cell=$Cell offset=$RunOffset tfm=$TestTfm"
            $env:KRACE_DIAG = '1'
            $env:KRACE_CELL = $Cell
            dotnet test $Proj -c Release -f $TestTfm --nologo `
                --filter $FilterTrace `
                --logger 'console;verbosity=normal'
        }
    }

    Write-Output "KRACE cell=$Cell runs=$Runs offset=$RunOffset fail=$fails tfm=$TestTfm"
    if ($fails -gt 0) { exit 1 }
}
finally {
    $loadJobs | ForEach-Object { Stop-Job $_ -ErrorAction SilentlyContinue; Remove-Job $_ -Force -ErrorAction SilentlyContinue }
}