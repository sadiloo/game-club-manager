param(
    [int] $Iterations = 200,
    [switch] $CpuLoad,
    [string] $TestFilter = "FullyQualifiedName~in_flight_operator_nav_shows_offline_data_not_about_blank",
    [string] $OutcomeDir = ""
)

$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
Set-Location $repoRoot

if ([string]::IsNullOrWhiteSpace($OutcomeDir)) {
    $artifactRoot = if ([string]::IsNullOrWhiteSpace($env:GITHUB_WORKSPACE)) { $repoRoot } else { $env:GITHUB_WORKSPACE }
    $OutcomeDir = Join-Path $artifactRoot "artifacts/shell-blank-race"
}
New-Item -ItemType Directory -Force -Path $OutcomeDir | Out-Null

$cpuLoadJobs = @()
if ($CpuLoad) {
    $cores = [Math]::Max(1, [Environment]::ProcessorCount - 1)
    for ($c = 0; $c -lt $cores; $c++) {
        $cpuLoadJobs += Start-Job -ScriptBlock {
            $sw = [Diagnostics.Stopwatch]::StartNew()
            while ($sw.Elapsed.TotalSeconds -lt 7200) {
                [void](1 + 1)
            }
        }
    }
    Write-Host "shell-blank-race: CPU load jobs=$($cpuLoadJobs.Count)"
}

$env:GCM_SHELL_BLANK_RACE = "1"

$wv2 = (Get-ItemProperty "HKLM:\SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}" -ErrorAction SilentlyContinue).pv
if (-not $wv2) {
    choco install microsoft-edge-webview2-runtime -y --no-progress
}

dotnet build src/GameClub.Shell/GameClub.Shell.csproj -c Release -f net48 --nologo
dotnet build tests/GameClub.Shell.Windows.IntegrationTests/GameClub.Shell.Windows.IntegrationTests.csproj -c Release -f net48 --nologo

$outcomePath = Join-Path $OutcomeDir ("outcomes-cpuLoad={0}.log" -f ([bool]$CpuLoad))
$matrixPath = Join-Path $OutcomeDir ("matrix-cpuLoad={0}.json" -f ([bool]$CpuLoad))
$passed = 0
$failed = 0
$failures = New-Object System.Collections.Generic.List[string]

for ($i = 1; $i -le $Iterations; $i++) {
    $utc = (Get-Date).ToUniversalTime().ToString("o")
    & dotnet test tests/GameClub.Shell.Windows.IntegrationTests/GameClub.Shell.Windows.IntegrationTests.csproj `
        -c Release -f net48 --no-build --nologo `
        --filter $TestFilter `
        --logger "console;verbosity=quiet" 2>&1 | Out-Null
    $exit = $LASTEXITCODE
  $line = "SHELL-BLANK-RACE-OUTCOME iter=$i utc=$utc exit=$exit cpuLoad=$([bool]$CpuLoad)"
    Add-Content -Path $outcomePath -Value $line
    Write-Host $line
    if ($exit -eq 0) {
        $passed++
    } else {
        $failed++
        $failures.Add($i) | Out-Null
    }
}

$rate = if ($Iterations -gt 0) { [Math]::Round(100.0 * $failed / $Iterations, 2) } else { 0 }
$matrix = [ordered]@{
    refUnderTest = $env:GITHUB_SHA
    iterations   = $Iterations
    cpuLoad      = [bool]$CpuLoad
    passed       = $passed
    failed       = $failed
    failureRatePercent = $rate
    failedIterations   = $failures
    testFilter   = $TestFilter
    outcomeLog   = (Split-Path -Leaf $outcomePath)
}
$matrix | ConvertTo-Json -Depth 6 | Set-Content -Path $matrixPath -Encoding UTF8

Write-Host "SHELL-BLANK-RACE-MATRIX rate=$rate% passed=$passed failed=$failed cpuLoad=$([bool]$CpuLoad)"
Write-Host "SHELL-BLANK-RACE-MATRIX-PATH $matrixPath"

if ($cpuLoadJobs.Count -gt 0) {
    foreach ($j in $cpuLoadJobs) {
        Stop-Job -Job $j -ErrorAction SilentlyContinue | Out-Null
        Remove-Job -Job $j -Force -ErrorAction SilentlyContinue | Out-Null
    }
}

if ($rate -ge 1.0) {
    Write-Host "::error::SHELL-BLANK-RACE failure rate $rate% >= 1% (defect threshold)"
    exit 1
}

exit 0