# KRACE cell runner (Windows): sharded iteration count, optional CPU-load sidecar.
param(
    [Parameter(Mandatory = $true)][string]$Cell,
    [int]$Runs = 200,
    [int]$RunOffset = 0,
    [ValidateSet('net10.0', 'net48')][string]$Tfm = 'net10.0',
    [switch]$Load,
    [string]$SummaryFile = ''
)

$ErrorActionPreference = 'Stop'
$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$FilterOriginal = 'FullyQualifiedName=GameClub.Kiosk.Core.Tests.KioskRuntimeInternetApplyTests.PcInternet_command_offered_after_worker_exit_decision_applied_by_new_worker_without_overlap'
$FilterTrace = 'FullyQualifiedName=GameClub.Kiosk.Core.Tests.Krace.KraceInternetApplyReproTests.PcInternet_command_offered_after_worker_exit_decision_applied_by_new_worker_without_overlap'
$Proj = Join-Path $RepoRoot 'tests\GameClub.Kiosk.Core.Tests\GameClub.Kiosk.Core.Tests.csproj'
$TestTfm = $Tfm

function Test-KraceIterationLog {
    param([string]$LogPath)
    $text = Get-Content -Raw -Path $LogPath
    $fwMatch = [regex]::Match($text, '(?m)^KRACE_TEST_FRAMEWORK (.+)$')
    if (-not $fwMatch.Success) {
        return @{ Ok = $false; Reason = 'missing_framework_line' }
    }
    $fw = $fwMatch.Groups[1].Value.Trim()
    if ($Tfm -eq 'net48' -and $fw -notlike '.NET Framework 4.8*') {
        return @{ Ok = $false; Reason = "framework_mismatch:$fw" }
    }
    if ($Tfm -eq 'net10.0' -and $fw -notlike '.NET 10*') {
        return @{ Ok = $false; Reason = "framework_mismatch:$fw" }
    }
    $executed = 0
    $passed = 0
    $failed = 0
    if ($text -match 'Total tests:\s+(\d+)') { $executed = [int]$Matches[1] }
    if ($text -match 'Passed:\s+(\d+)') { $passed = [int]$Matches[1] }
    if ($text -match 'Failed:\s+(\d+)') { $failed = [int]$Matches[1] }
    if ($executed -ne 1 -or $passed -ne 1 -or $failed -ne 0) {
        return @{ Ok = $false; Reason = "test_count executed=$executed passed=$passed failed=$failed" }
    }
    return @{ Ok = $true; Framework = $fw }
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
    $validated = 0
    $lastFw = ''
    $end = $RunOffset + $Runs
    for ($i = $RunOffset + 1; $i -le $end; $i++) {
        $log = Join-Path $env:TEMP "krace-run-$i.log"
        $env:KRACE_DIAG = '0'
        dotnet test $Proj -c Release -f $TestTfm --nologo `
            --filter $FilterOriginal `
            --logger 'console;verbosity=normal' 2>&1 | Tee-Object -FilePath $log
        if ($LASTEXITCODE -ne 0) {
            $fails++
            Write-Output "KRACE_FAIL iteration=$i cell=$Cell offset=$RunOffset tfm=$TestTfm"
            $env:KRACE_DIAG = '1'
            $env:KRACE_CELL = $Cell
            dotnet test $Proj -c Release -f $TestTfm --nologo `
                --filter $FilterTrace `
                --logger 'console;verbosity=normal'
        }
        else {
            $check = Test-KraceIterationLog -LogPath $log
            if ($check.Ok) {
                $validated++
                $lastFw = $check.Framework
            }
            else {
                $fails++
                Write-Output "KRACE_FAIL iteration=$i cell=$Cell offset=$RunOffset tfm=$TestTfm reason=$($check.Reason)"
            }
        }
    }

    $summary = "KRACE_SHARD_SUMMARY cell=$Cell shard_offset=$RunOffset validated=$validated executed=$validated passed=$validated failed=$fails framework=$lastFw"
    Write-Output $summary
    Write-Output "KRACE cell=$Cell runs=$Runs offset=$RunOffset fail=$fails validated=$validated tfm=$TestTfm"
    if ($SummaryFile) {
        Add-Content -Path $SummaryFile -Value $summary
    }
    if ($fails -gt 0 -or $validated -ne $Runs) { exit 1 }
}
finally {
    $loadJobs | ForEach-Object { Stop-Job $_ -ErrorAction SilentlyContinue; Remove-Job $_ -Force -ErrorAction SilentlyContinue }
}
