$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
Set-Location $repoRoot

$artifactRoot = if ([string]::IsNullOrWhiteSpace($env:GITHUB_WORKSPACE)) { $repoRoot } else { $env:GITHUB_WORKSPACE }
$raceRoot = Join-Path $artifactRoot "artifacts/shell-blank-race"
if (-not (Test-Path $raceRoot)) {
    Write-Host "::error::shell-blank-race aggregate: no artifacts at $raceRoot"
    exit 2
}

$shardFiles = Get-ChildItem -Path $raceRoot -Recurse -Filter "matrix-shard.json" -ErrorAction SilentlyContinue
if ($shardFiles.Count -eq 0) {
    Write-Host "::error::shell-blank-race aggregate: no matrix-shard.json files"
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
    $valid += [int]$j.validIterations
}

$expectedPerShard = [int]([Environment]::GetEnvironmentVariable("GCM_SHELL_RACE_ITERATIONS_PER_SHARD"))
$expectedShardCount = [int]([Environment]::GetEnvironmentVariable("GCM_SHELL_RACE_SHARD_COUNT"))
$cpuCells = @("False", "True")
$expectedMatrices = $expectedShardCount * $cpuCells.Count

if ($shardFiles.Count -ne $expectedMatrices) {
    Write-Host "::warning::expected $expectedMatrices shard matrices, found $($shardFiles.Count)"
}

$rate = if ($valid -gt 0) { [Math]::Round(100.0 * $testFail / $valid, 4) } else { 0 }
$aggregate = [ordered]@{
    pass                     = $pass
    testFail                 = $testFail
    infraFail                = $infraFail
    validIterations          = $valid
    testFailRatePercentValid = $rate
    shardCount               = $shardFiles.Count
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
    Write-Host "::error::SHELL-BLANK-RACE aggregate zero valid iterations"
    exit 2
}

if ($rate -ge 1.0) {
    Write-Host "::error::SHELL-BLANK-RACE failure rate $rate% >= 1% (defect threshold)"
    exit 1
}

exit 0