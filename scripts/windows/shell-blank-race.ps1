# Reads configuration from environment variables only.
# Required: GCM_SHELL_RACE_TEST_METHODS (semicolon-separated method names), shard env vars.

$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
Set-Location $repoRoot
. (Join-Path $PSScriptRoot "shell-blank-race-trx.ps1")
. (Join-Path $PSScriptRoot "shell-blank-race-outcome.ps1")

function Get-EnvRequired([string] $Name) {
    $v = [Environment]::GetEnvironmentVariable($Name)
    if ([string]::IsNullOrWhiteSpace($v)) { throw "shell-blank-race: missing env $Name" }
    return $v
}

$testMethodsRaw = Get-EnvRequired "GCM_SHELL_RACE_TEST_METHODS"
$testMethods = $testMethodsRaw.Split(";", [System.StringSplitOptions]::RemoveEmptyEntries)
if ($testMethods.Count -lt 1) {
    throw "shell-blank-race: GCM_SHELL_RACE_TEST_METHODS must list at least one test method"
}

$expectedExecutedPerRun = 1
$shardIndex = [int](Get-EnvRequired "GCM_SHELL_RACE_SHARD_INDEX")
$shardCount = [int](Get-EnvRequired "GCM_SHELL_RACE_SHARD_COUNT")
$standardPerShard = [int](Get-EnvRequired "GCM_SHELL_RACE_ITERATIONS_PER_SHARD")
$remainderShardIndex = [int](Get-EnvRequired "GCM_SHELL_RACE_REMAINDER_SHARD_INDEX")
$remainderIterations = [int](Get-EnvRequired "GCM_SHELL_RACE_REMAINDER_ITERATIONS")
$refUnderTest = [Environment]::GetEnvironmentVariable("GCM_SHELL_REF_UNDER_TEST")
$cpuLoadRaw = [Environment]::GetEnvironmentVariable("GCM_SHELL_RACE_CPU_LOAD")
$cpuLoadLabel = Get-ShellBlankRaceCpuLoadLabel -CpuLoad ($cpuLoadRaw -eq "true" -or $cpuLoadRaw -eq "1" -or $cpuLoadRaw -eq "True")
$cpuLoad = $cpuLoadLabel -eq "true"

if ($shardIndex -eq $remainderShardIndex) {
    $iterPerShard = $remainderIterations
} else {
    $iterPerShard = $standardPerShard
}

$artifactRoot = if ([string]::IsNullOrWhiteSpace($env:GITHUB_WORKSPACE)) { $repoRoot } else { $env:GITHUB_WORKSPACE }
$outcomeDir = [Environment]::GetEnvironmentVariable("GCM_SHELL_RACE_OUTCOME_DIR")
if ([string]::IsNullOrWhiteSpace($outcomeDir)) {
    $outcomeDir = Join-Path $artifactRoot "artifacts/shell-blank-race/shard-$shardIndex-cpuLoad=$cpuLoadLabel"
}
New-Item -ItemType Directory -Force -Path $outcomeDir | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $outcomeDir "console") | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $outcomeDir "trx") | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $outcomeDir "shell-logs") | Out-Null

$cpuLoadJobs = @()
if ($cpuLoad) {
    $cpuStartUtc = (Get-Date).ToUniversalTime().ToString("o")
    Write-Host "SHELL-BLANK-RACE-CPU-LOAD-START utc=$cpuStartUtc shard=$shardIndex"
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

$outcomePath = Join-Path $outcomeDir "outcomes.log"
$matrixPath = Join-Path $outcomeDir "matrix-shard.json"
$globalIterStart = $shardIndex * $standardPerShard + 1
$globalIterEnd = $globalIterStart + $iterPerShard - 1

$passCount = 0
$testFailCount = 0
$infraFailCount = 0
$validRuns = 0
$testRunCount = 0

for ($local = 1; $local -le $iterPerShard; $local++) {
    $globalIter = $globalIterStart + $local - 1
    foreach ($method in $testMethods) {
        $testRunCount++
        $utc = (Get-Date).ToUniversalTime().ToString("o")
        $iterDir = Join-Path $outcomeDir "shell-logs/iter-$('{0:D4}' -f $globalIter)-$method"
        $consolePath = Join-Path $outcomeDir "console/iter-$('{0:D4}' -f $globalIter)-$method.log"
        $trxPath = Join-Path $outcomeDir "trx/iter-$('{0:D4}' -f $globalIter)-$method.trx"
        $filter = "FullyQualifiedName~$method"

        $env:GCM_SHELL_BLANK_RACE_ARTIFACT_DIR = $iterDir
        $testOutput = & dotnet test tests/GameClub.Shell.Windows.IntegrationTests/GameClub.Shell.Windows.IntegrationTests.csproj `
            -c Release -f net48 --no-build --nologo `
            --filter $filter `
            --logger "console;verbosity=normal" `
            --logger "trx;LogFileName=$trxPath" 2>&1
        $testOutput | Set-Content -Path $consolePath -Encoding UTF8
        $testExit = $LASTEXITCODE
        $consoleText = ($testOutput | Out-String)
        $classifyJson = & (Join-Path $PSScriptRoot "shell-blank-race-classify-test-run.ps1") `
            -TrxPath $trxPath -TestExit $testExit -ExpectedExecuted $expectedExecutedPerRun -ConsoleText $consoleText
        $classify = $classifyJson | ConvertFrom-Json
        $outcome = [string]$classify.outcome
        $artifactSecondary = $classify.artifactSecondary
        $executed = Get-ShellBlankRaceTrxExecutedCount -TrxPath $trxPath
        $counters = Get-ShellBlankRaceTrxCounters -TrxPath $trxPath
        $failedInTrx = if ($null -eq $counters) { -1 } else { [int]$counters.failed }

        switch ($outcome) {
            "INFRA_FAIL" { $infraFailCount++ }
            "TEST_FAIL" { $testFailCount++; $validRuns++ }
            default { $passCount++; $validRuns++ }
        }

        $secondarySuffix = if ([string]::IsNullOrWhiteSpace($artifactSecondary)) { "" } else { " artifactSecondary=$artifactSecondary" }
        $line = "SHELL-BLANK-RACE-OUTCOME globalIter=$globalIter shard=$shardIndex local=$local test=$method utc=$utc outcome=$outcome executed=$executed expected=$expectedExecutedPerRun failedInTrx=$failedInTrx testExit=$testExit cpuLoad=$cpuLoadLabel$secondarySuffix"
        Add-Content -Path $outcomePath -Value $line
        Write-Host $line

        $partialRate = if ($validRuns -gt 0) { [Math]::Round(100.0 * $testFailCount / $validRuns, 4) } else { 0 }
        $partial = [ordered]@{
            refUnderTest               = $refUnderTest
            shardIndex                 = $shardIndex
            shardCount                 = $shardCount
            iterationsPerShard         = $iterPerShard
            standardIterationsPerShard = $standardPerShard
            remainderShardIndex        = $remainderShardIndex
            remainderIterations        = $remainderIterations
            globalIterRange            = "$globalIterStart-$globalIterEnd"
            cpuLoad                    = $cpuLoadLabel
            testMethods                = @($testMethods)
            pass                       = $passCount
            testFail                   = $testFailCount
            infraFail                  = $infraFailCount
            validTestRuns              = $validRuns
            testRunOutcomes            = $testRunCount
            testFailRatePercentValid   = $partialRate
            completedLocal             = $local
            shardCompleted             = $false
        }
        $partial | ConvertTo-Json -Depth 6 | Set-Content -Path $matrixPath -Encoding UTF8
    }
}

if ($cpuLoadJobs.Count -gt 0) {
    $cpuStopUtc = (Get-Date).ToUniversalTime().ToString("o")
    foreach ($j in $cpuLoadJobs) {
        Stop-Job -Job $j -ErrorAction SilentlyContinue | Out-Null
        Remove-Job -Job $j -Force -ErrorAction SilentlyContinue | Out-Null
    }
    Write-Host "SHELL-BLANK-RACE-CPU-LOAD-STOP utc=$cpuStopUtc shard=$shardIndex"
}

$finalRate = if ($validRuns -gt 0) { [Math]::Round(100.0 * $testFailCount / $validRuns, 4) } else { 0 }
$matrix = [ordered]@{
    refUnderTest               = $refUnderTest
    shardIndex                 = $shardIndex
    shardCount                 = $shardCount
    iterationsPerShard         = $iterPerShard
    standardIterationsPerShard = $standardPerShard
    remainderShardIndex        = $remainderShardIndex
    remainderIterations        = $remainderIterations
    globalIterRange            = "$globalIterStart-$globalIterEnd"
    cpuLoad                    = $cpuLoadLabel
    testMethods                = @($testMethods)
    pass                       = $passCount
    testFail                   = $testFailCount
    infraFail                  = $infraFailCount
    validTestRuns              = $validRuns
    testRunOutcomes            = $testRunCount
    testFailRatePercentValid   = $finalRate
    outcomeLog                 = "outcomes.log"
    shardCompleted             = $true
}
$matrix | ConvertTo-Json -Depth 6 | Set-Content -Path $matrixPath -Encoding UTF8
$completePath = Join-Path $outcomeDir "shard-complete.json"
$matrix | ConvertTo-Json -Depth 6 | Set-Content -Path $completePath -Encoding UTF8

Write-Host "SHELL-BLANK-RACE-SHARD-MATRIX $matrixPath testFailRate=$finalRate% infraFail=$infraFailCount validRuns=$validRuns"

if ($testRunCount -le 0) {
    Write-Host "::error::SHELL-BLANK-RACE shard $shardIndex executed zero test runs"
    exit 2
}

if ($infraFailCount -gt 0) {
    Write-Host "::error::SHELL-BLANK-RACE shard $shardIndex has INFRA_FAIL count=$infraFailCount"
    exit 3
}

exit 0
