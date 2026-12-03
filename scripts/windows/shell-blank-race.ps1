# Reads configuration from environment variables only (no workflow string interpolation here).
# Required: GCM_SHELL_TEST_FILTER, GCM_SHELL_RACE_SHARD_INDEX, GCM_SHELL_RACE_SHARD_COUNT, GCM_SHELL_RACE_ITERATIONS_PER_SHARD
# Optional: GCM_SHELL_REF_UNDER_TEST, GCM_SHELL_RACE_CPU_LOAD, GCM_SHELL_RACE_OUTCOME_DIR

$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
Set-Location $repoRoot

function Get-EnvRequired([string] $Name) {
    $v = [Environment]::GetEnvironmentVariable($Name)
    if ([string]::IsNullOrWhiteSpace($v)) { throw "shell-blank-race: missing env $Name" }
    return $v
}

$testFilter = Get-EnvRequired "GCM_SHELL_TEST_FILTER"
$shardIndex = [int](Get-EnvRequired "GCM_SHELL_RACE_SHARD_INDEX")
$shardCount = [int](Get-EnvRequired "GCM_SHELL_RACE_SHARD_COUNT")
$iterPerShard = [int](Get-EnvRequired "GCM_SHELL_RACE_ITERATIONS_PER_SHARD")
$refUnderTest = [Environment]::GetEnvironmentVariable("GCM_SHELL_REF_UNDER_TEST")
$cpuLoadRaw = [Environment]::GetEnvironmentVariable("GCM_SHELL_RACE_CPU_LOAD")
$cpuLoad = $cpuLoadRaw -eq "true" -or $cpuLoadRaw -eq "1"

$artifactRoot = if ([string]::IsNullOrWhiteSpace($env:GITHUB_WORKSPACE)) { $repoRoot } else { $env:GITHUB_WORKSPACE }
$outcomeDir = [Environment]::GetEnvironmentVariable("GCM_SHELL_RACE_OUTCOME_DIR")
if ([string]::IsNullOrWhiteSpace($outcomeDir)) {
    $outcomeDir = Join-Path $artifactRoot "artifacts/shell-blank-race/shard-$shardIndex-cpuLoad=$cpuLoad"
}
New-Item -ItemType Directory -Force -Path $outcomeDir | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $outcomeDir "console") | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $outcomeDir "trx") | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $outcomeDir "shell-logs") | Out-Null

$cpuLoadJobs = @()
if ($cpuLoad) {
    $cores = [Math]::Max(1, [Environment]::ProcessorCount - 1)
    for ($c = 0; $c -lt $cores; $c++) {
        $cpuLoadJobs += Start-Job -ScriptBlock {
            $sw = [Diagnostics.Stopwatch]::StartNew()
            while ($sw.Elapsed.TotalSeconds -lt 7200) { [void](1 + 1) }
        }
    }
    Write-Host "shell-blank-race: CPU load jobs=$($cpuLoadJobs.Count)"
}

$env:GCM_SHELL_BLANK_RACE = "1"

$wv2 = (Get-ItemProperty "HKLM:\SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}" -ErrorAction SilentlyContinue).pv
if (-not $wv2) {
    choco install microsoft-edge-webview2-runtime -y --no-progress
}

& dotnet build src/GameClub.Shell/GameClub.Shell.csproj -c Release -f net48 -p:EnableWindowsTargeting=true --nologo
if ($LASTEXITCODE -ne 0) {
    Write-Host "SHELL-BLANK-RACE-OUTCOME outcome=INFRA_FAIL phase=build-shell exit=$LASTEXITCODE"
    exit 2
}
& dotnet build tests/GameClub.Shell.Windows.IntegrationTests/GameClub.Shell.Windows.IntegrationTests.csproj -c Release -f net48 -p:EnableWindowsTargeting=true --nologo
if ($LASTEXITCODE -ne 0) {
    Write-Host "SHELL-BLANK-RACE-OUTCOME outcome=INFRA_FAIL phase=build-tests exit=$LASTEXITCODE"
    exit 2
}

function Get-TrxExecutedCount([string] $trxPath) {
    if (-not (Test-Path $trxPath)) { return 0 }
    try {
        [xml]$doc = Get-Content -Path $trxPath
        $node = $doc.SelectSingleNode("//Counters")
        if ($null -eq $node) { return 0 }
        $executed = $node.GetAttribute("executed")
        if ([string]::IsNullOrWhiteSpace($executed)) { return 0 }
        return [int]$executed
    } catch {
        return 0
    }
}

$outcomePath = Join-Path $outcomeDir "outcomes.log"
$matrixPath = Join-Path $outcomeDir "matrix-shard.json"
$globalIterStart = $shardIndex * $iterPerShard + 1
$globalIterEnd = $globalIterStart + $iterPerShard - 1

$passCount = 0
$testFailCount = 0
$infraFailCount = 0
$validIterations = 0
$outcomeLines = New-Object System.Collections.Generic.List[string]

for ($local = 1; $local -le $iterPerShard; $local++) {
    $globalIter = $globalIterStart + $local - 1
    $utc = (Get-Date).ToUniversalTime().ToString("o")
    $iterDir = Join-Path $outcomeDir "shell-logs/iter-$('{0:D4}' -f $globalIter)"
    $consolePath = Join-Path $outcomeDir "console/iter-$('{0:D4}' -f $globalIter).log"
    $trxPath = Join-Path $outcomeDir "trx/iter-$('{0:D4}' -f $globalIter).trx"

    $env:GCM_SHELL_BLANK_RACE_ARTIFACT_DIR = $iterDir
    $testOutput = & dotnet test tests/GameClub.Shell.Windows.IntegrationTests/GameClub.Shell.Windows.IntegrationTests.csproj `
        -c Release -f net48 --no-build --nologo `
        --filter $testFilter `
        --logger "console;verbosity=normal" `
        --logger "trx;LogFileName=$trxPath" 2>&1
    $testOutput | Set-Content -Path $consolePath -Encoding UTF8
    $testExit = $LASTEXITCODE
    $executed = Get-TrxExecutedCount $trxPath

    $outcome = "INFRA_FAIL"
    if ($executed -le 0) {
        $outcome = "INFRA_FAIL"
        $infraFailCount++
    } elseif ($testExit -ne 0) {
        $outcome = "TEST_FAIL"
        $testFailCount++
        $validIterations++
    } else {
        $outcome = "PASS"
        $passCount++
        $validIterations++
    }

    $line = "SHELL-BLANK-RACE-OUTCOME globalIter=$globalIter shard=$shardIndex local=$local utc=$utc outcome=$outcome executed=$executed testExit=$testExit cpuLoad=$cpuLoad"
    $outcomeLines.Add($line) | Out-Null
    Add-Content -Path $outcomePath -Value $line
    Write-Host $line

    $partialRate = if ($validIterations -gt 0) { [Math]::Round(100.0 * $testFailCount / $validIterations, 4) } else { 0 }
    $partial = [ordered]@{
        refUnderTest            = $refUnderTest
        shardIndex              = $shardIndex
        shardCount              = $shardCount
        iterationsPerShard      = $iterPerShard
        globalIterRange         = "$globalIterStart-$globalIterEnd"
        cpuLoad                 = $cpuLoad
        testFilter              = $testFilter
        pass                    = $passCount
        testFail                = $testFailCount
        infraFail               = $infraFailCount
        validIterations         = $validIterations
        testFailRatePercentValid = $partialRate
        completedLocal          = $local
    }
    $partial | ConvertTo-Json -Depth 6 | Set-Content -Path $matrixPath -Encoding UTF8
}

if ($cpuLoadJobs.Count -gt 0) {
    foreach ($j in $cpuLoadJobs) {
        Stop-Job -Job $j -ErrorAction SilentlyContinue | Out-Null
        Remove-Job -Job $j -Force -ErrorAction SilentlyContinue | Out-Null
    }
}

$finalRate = if ($validIterations -gt 0) { [Math]::Round(100.0 * $testFailCount / $validIterations, 4) } else { 0 }
$matrix = [ordered]@{
    refUnderTest             = $refUnderTest
    shardIndex               = $shardIndex
    shardCount               = $shardCount
    iterationsPerShard       = $iterPerShard
    globalIterRange          = "$globalIterStart-$globalIterEnd"
    cpuLoad                  = $cpuLoad
    testFilter               = $testFilter
    pass                     = $passCount
    testFail                 = $testFailCount
    infraFail                = $infraFailCount
    validIterations          = $validIterations
    testFailRatePercentValid = $finalRate
    outcomeLog               = "outcomes.log"
}
$matrix | ConvertTo-Json -Depth 6 | Set-Content -Path $matrixPath -Encoding UTF8
Write-Host "SHELL-BLANK-RACE-SHARD-MATRIX $matrixPath testFailRate=$finalRate% infraFail=$infraFailCount valid=$validIterations"

if ($infraFailCount -gt 0) {
    Write-Host "::error::SHELL-BLANK-RACE shard $shardIndex has INFRA_FAIL count=$infraFailCount"
    exit 3
}

exit 0