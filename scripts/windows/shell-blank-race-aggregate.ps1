$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
Set-Location $repoRoot
. (Join-Path $PSScriptRoot "shell-blank-race-outcome.ps1")

$artifactRoot = if ([string]::IsNullOrWhiteSpace($env:GITHUB_WORKSPACE)) { $repoRoot } else { $env:GITHUB_WORKSPACE }
$raceRoot = Join-Path $artifactRoot "artifacts/shell-blank-race"
if (-not (Test-Path $raceRoot)) {
    Write-Host "::error::shell-blank-race aggregate: no artifacts at $raceRoot"
    exit 2
}

$expectedShardCount = [int]([Environment]::GetEnvironmentVariable("GCM_SHELL_RACE_SHARD_COUNT"))
$cpuLoads = @("false", "true")
$missingShards = New-Object System.Collections.Generic.List[string]

foreach ($cpuLabel in $cpuLoads) {
    for ($i = 0; $i -lt $expectedShardCount; $i++) {
        $dirName = "shard-$i-cpuLoad=$cpuLabel"
        $complete = Join-Path $raceRoot "$dirName/shard-complete.json"
        $matrix = Join-Path $raceRoot "$dirName/matrix-shard.json"
        if (-not (Test-Path $complete) -and -not (Test-Path $matrix)) {
            $missingShards.Add($dirName) | Out-Null
            continue
        }

        $path = if (Test-Path $complete) { $complete } else { $matrix }
        $j = Get-Content $path -Raw | ConvertFrom-Json
        if (-not (Test-ShellBlankRaceShardReportComplete -ShardReport $j)) {
            $missingShards.Add("$dirName incomplete") | Out-Null
        }
    }
}

if ($missingShards.Count -gt 0) {
    Write-Host "::error::shell-blank-race aggregate missing or incomplete shards: $($missingShards -join ', ')"
    exit 2
}

$shardFiles = Get-ChildItem -Path $raceRoot -Recurse -Filter "shard-complete.json" -ErrorAction SilentlyContinue
if ($shardFiles.Count -eq 0) {
    $shardFiles = Get-ChildItem -Path $raceRoot -Recurse -Filter "matrix-shard.json" -ErrorAction SilentlyContinue
}

$expectedMatrices = $expectedShardCount * $cpuLoads.Count
if ($shardFiles.Count -ne $expectedMatrices) {
    Write-Host "::error::expected $expectedMatrices shard reports, found $($shardFiles.Count)"
    exit 2
}

$pass = 0
$testFail = 0
$infraFail = 0
$valid = 0
$shards = @()

foreach ($f in $shardFiles) {
    $j = Get-Content $f.FullName -Raw | ConvertFrom-Json
    $shards += $j
    $pass += [int]$j.pass
    $testFail += [int]$j.testFail
    $infraFail += [int]$j.infraFail
    if ($null -ne $j.validTestRuns) {
        $valid += [int]$j.validTestRuns
    } else {
        $valid += [int]$j.validIterations
    }
}

$rate = if ($valid -gt 0) { [Math]::Round(100.0 * $testFail / $valid, 4) } else { 0 }
$aggregate = [ordered]@{
    pass                     = $pass
    testFail                 = $testFail
    infraFail                = $infraFail
    validTestRuns            = $valid
    testFailRatePercentValid = $rate
    shardReports             = $shardFiles.Count
    expectedShardReports     = $expectedMatrices
    shards                   = $shards
    refUnderTest             = [Environment]::GetEnvironmentVariable("GCM_SHELL_REF_UNDER_TEST")
}
$aggregatePath = Join-Path $raceRoot "matrix-aggregate.json"
$aggregate | ConvertTo-Json -Depth 8 | Set-Content -Path $aggregatePath -Encoding UTF8
Write-Host "SHELL-BLANK-RACE-AGGREGATE rate=$rate% valid=$valid testFail=$testFail infraFail=$infraFail"

if ($infraFail -gt 0) {
    Write-Host "::error::SHELL-BLANK-RACE aggregate INFRA_FAIL total=$infraFail"
    exit 3
}

if ($valid -eq 0) {
    Write-Host "::error::SHELL-BLANK-RACE aggregate zero valid test runs"
    exit 2
}

if ($rate -ge 1.0) {
    Write-Host "::error::SHELL-BLANK-RACE failure rate $rate% >= 1% (defect threshold)"
    exit 1
}

exit 0
