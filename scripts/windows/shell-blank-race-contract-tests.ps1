# Behavioral contract / mutant-killer tests for shell-blank race scripts.
$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
Set-Location $repoRoot
. (Join-Path $PSScriptRoot "shell-blank-race-outcome.ps1")
. (Join-Path $PSScriptRoot "shell-blank-race-trx.ps1")

function Write-MutantResult {
    param([string] $Name, [string] $Phase, [bool] $Pass)
    $status = if ($Pass) { "GREEN" } else { "RED" }
    Write-Host "MUTANT-$status name=$Name phase=$Phase"
    if (-not $Pass) {
        throw "mutant contract failed: $Name ($Phase)"
    }
}

function New-ShellBlankRaceShardReport {
    param([bool] $ShardCompleted = $true)
    return [ordered]@{
        shardCompleted = $ShardCompleted
        pass           = 1
        testFail       = 0
        infraFail      = 0
        validTestRuns  = 1
    } | ConvertTo-Json -Compress
}

function Install-ShellBlankRaceAggregateFixture {
    param(
        [string] $WorkspaceRoot,
        [int] $ShardCount = 29,
        [int[]] $OmitShardIndexes = @(),
        [int] $IncompleteShardIndex = -1,
        [switch] $AddExtraShardCompleteFile
    )

    $raceRoot = Join-Path $WorkspaceRoot "artifacts/shell-blank-race"
    if (Test-Path $raceRoot) {
        Remove-Item -Recurse -Force $raceRoot
    }

    foreach ($cpu in @("false", "true")) {
        for ($i = 0; $i -lt $ShardCount; $i++) {
            if ($OmitShardIndexes -contains $i) {
                continue
            }

            $dir = Join-Path $raceRoot "shard-$i-cpuLoad=$cpu"
            New-Item -ItemType Directory -Force -Path $dir | Out-Null
            $complete = ($i -ne $IncompleteShardIndex)
            $report = New-ShellBlankRaceShardReport -ShardCompleted $complete
            Set-Content -Path (Join-Path $dir "shard-complete.json") -Value $report -Encoding UTF8
        }
    }

    if ($AddExtraShardCompleteFile) {
        $extraDir = Join-Path $raceRoot "shard-extra-cpuLoad=false"
        New-Item -ItemType Directory -Force -Path $extraDir | Out-Null
        $report = New-ShellBlankRaceShardReport -ShardCompleted $true
        Set-Content -Path (Join-Path $extraDir "shard-complete.json") -Value $report -Encoding UTF8
    }
}

function Invoke-ShellBlankRaceAggregate {
    param(
        [string] $WorkspaceRoot,
        [int] $ShardCount = 29
    )

    $env:GCM_SHELL_RACE_SHARD_COUNT = "$ShardCount"
    $env:GITHUB_WORKSPACE = $WorkspaceRoot
    & pwsh -NoProfile -File (Join-Path $repoRoot "scripts/windows/shell-blank-race-aggregate.ps1") | Out-Null
    return $LASTEXITCODE
}

function Invoke-WithProductionMutant {
    param(
        [string] $RelativePath,
        [scriptblock] $ApplyMutant,
        [string] $Name,
        [scriptblock] $RedAssertion,
        [scriptblock] $GreenAssertion,
        [switch] $ReloadDotSourceAfterMutate
    )

    $path = Join-Path $repoRoot $RelativePath
    $original = [System.IO.File]::ReadAllText($path)
    try {
        $mutated = & $ApplyMutant $original
        [System.IO.File]::WriteAllText($path, $mutated)
        Write-Host "MUTANT-APPLY name=$Name path=$RelativePath"
        if ($ReloadDotSourceAfterMutate) {
            . $path
        }

        Write-MutantResult $Name "RED" (& $RedAssertion)
    }
    finally {
        [System.IO.File]::WriteAllText($path, $original)
        if ($ReloadDotSourceAfterMutate) {
            . $path
        }
    }

    Write-MutantResult $Name "GREEN" (& $GreenAssertion)
}

# --- Outcome classification (behavioral) ---
Write-MutantResult "executed-not-expected" "GREEN" (
    (Get-ShellBlankRaceRunOutcome -Executed 0 -ExpectedExecuted 1 -FailedInTrx 0 -TestExit 0) -eq "INFRA_FAIL"
)
Write-MutantResult "failed-in-trx" "GREEN" (
    (Get-ShellBlankRaceRunOutcome -Executed 1 -ExpectedExecuted 1 -FailedInTrx 1 -TestExit 0) -eq "TEST_FAIL"
)

$trxFixture = Join-Path $repoRoot "tests/fixtures/shell-blank-race/vstest-shell-blank-race.trx"
$trxExecuted = Get-ShellBlankRaceTrxExecutedCount -TrxPath $trxFixture
if ($trxExecuted -lt 1) {
    throw "fixture trx must report executed>=1"
}

# --- Strict shardCompleted bool ---
Write-MutantResult "shard-bool-strict" "GREEN" (Test-ShellBlankRaceShardReportComplete -ShardReport ([pscustomobject]@{ shardCompleted = $true }))
foreach ($case in @(
        @{ label = "false"; value = $false },
        @{ label = "string-true"; value = "true" },
        @{ label = "string-True"; value = "True" },
        @{ label = "int-1"; value = 1 },
        @{ label = "missing"; value = $null; missing = $true }
    )) {
    $report = if ($case.missing) { [pscustomobject]@{} } else { [pscustomobject]@{ shardCompleted = $case.value } }
    Write-MutantResult "shard-bool-strict-$($case.label)" "GREEN" (-not (Test-ShellBlankRaceShardReportComplete -ShardReport $report))
}

# --- Artifact secondary / infra resolution ---
$resTestFail = Resolve-ShellBlankRaceFinalOutcome -BaseOutcome "TEST_FAIL" -Executed 1 -ExpectedExecuted 1 -FailedInTrx 1 -TestExit 1 -ConsoleText "assert`nSHELL-BLANK-RACE-ARTIFACT-NOTE: missing logs"
Write-MutantResult "artifact-with-test-fail" "GREEN" ($resTestFail.outcome -eq "TEST_FAIL" -and $resTestFail.artifactSecondary -match "missing logs")

$resInfraOnly = Resolve-ShellBlankRaceFinalOutcome -BaseOutcome "PASS" -Executed 1 -ExpectedExecuted 1 -FailedInTrx 0 -TestExit 1 -ConsoleText "SHELL-BLANK-RACE-ARTIFACT-INFRA: missing logs"
Write-MutantResult "artifact-infra-alone" "GREEN" ($resInfraOnly.outcome -eq "INFRA_FAIL")

$classifyPass = & (Join-Path $PSScriptRoot "shell-blank-race-classify-test-run.ps1") -TrxPath $trxFixture -TestExit 0 -ExpectedExecuted $trxExecuted -ConsoleText "" | ConvertFrom-Json
Write-MutantResult "classify-fixture-pass" "GREEN" ($classifyPass.outcome -eq "PASS")

# --- Aggregate behavioral fixtures ---
$wsAll = Join-Path ([IO.Path]::GetTempPath()) ("gcm-race-agg-all-" + [Guid]::NewGuid().ToString("N"))
Install-ShellBlankRaceAggregateFixture -WorkspaceRoot $wsAll -ShardCount 29
Write-MutantResult "aggregate-58-present" "GREEN" ((Invoke-ShellBlankRaceAggregate -WorkspaceRoot $wsAll -ShardCount 29) -eq 0)

$wsMissing = Join-Path ([IO.Path]::GetTempPath()) ("gcm-race-agg-miss-" + [Guid]::NewGuid().ToString("N"))
Install-ShellBlankRaceAggregateFixture -WorkspaceRoot $wsMissing -ShardCount 29 -OmitShardIndexes @(3)
Write-MutantResult "aggregate-one-missing" "GREEN" ((Invoke-ShellBlankRaceAggregate -WorkspaceRoot $wsMissing -ShardCount 29) -ne 0)

$wsIncomplete = Join-Path ([IO.Path]::GetTempPath()) ("gcm-race-agg-inc-" + [Guid]::NewGuid().ToString("N"))
Install-ShellBlankRaceAggregateFixture -WorkspaceRoot $wsIncomplete -ShardCount 29 -IncompleteShardIndex 5
Write-MutantResult "aggregate-one-incomplete" "GREEN" ((Invoke-ShellBlankRaceAggregate -WorkspaceRoot $wsIncomplete -ShardCount 29) -ne 0)

$wsCount = Join-Path ([IO.Path]::GetTempPath()) ("gcm-race-agg-ct-" + [Guid]::NewGuid().ToString("N"))
Install-ShellBlankRaceAggregateFixture -WorkspaceRoot $wsCount -ShardCount 29 -OmitShardIndexes @(28)
Write-MutantResult "aggregate-wrong-count" "GREEN" ((Invoke-ShellBlankRaceAggregate -WorkspaceRoot $wsCount -ShardCount 29) -ne 0)

# --- Real production script mutants ---
Invoke-WithProductionMutant -RelativePath "scripts/windows/shell-blank-race-outcome.ps1" -ReloadDotSourceAfterMutate -Name "drop-executed-check" -ApplyMutant {
    param($text)
    $text -replace 'if \(\$Executed -ne \$ExpectedExecuted\) \{\s*return "INFRA_FAIL"\s*\}', ''
} -RedAssertion {
    (Get-ShellBlankRaceRunOutcome -Executed 0 -ExpectedExecuted 1 -FailedInTrx 0 -TestExit 0) -eq "PASS"
} -GreenAssertion {
    (Get-ShellBlankRaceRunOutcome -Executed 0 -ExpectedExecuted 1 -FailedInTrx 0 -TestExit 0) -eq "INFRA_FAIL"
}

Invoke-WithProductionMutant -RelativePath "scripts/windows/shell-blank-race-outcome.ps1" -ReloadDotSourceAfterMutate -Name "drop-failed-check" -ApplyMutant {
    param($text)
    $text -replace 'if \(\$FailedInTrx -gt 0\) \{\s*return "TEST_FAIL"\s*\}', ''
} -RedAssertion {
    (Get-ShellBlankRaceRunOutcome -Executed 1 -ExpectedExecuted 1 -FailedInTrx 1 -TestExit 0) -eq "PASS"
} -GreenAssertion {
    (Get-ShellBlankRaceRunOutcome -Executed 1 -ExpectedExecuted 1 -FailedInTrx 1 -TestExit 0) -eq "TEST_FAIL"
}

Invoke-WithProductionMutant -RelativePath "scripts/windows/shell-blank-race-outcome.ps1" -ReloadDotSourceAfterMutate -Name "loosen-bool-check" -ApplyMutant {
    param($text)
    $text -replace 'return \(\$value -is \[bool\] -and \$value\)', 'return ($ShardReport.shardCompleted -eq $true)'
} -RedAssertion {
    Test-ShellBlankRaceShardReportComplete -ShardReport ([pscustomobject]@{ shardCompleted = "true" })
} -GreenAssertion {
    -not (Test-ShellBlankRaceShardReportComplete -ShardReport ([pscustomobject]@{ shardCompleted = "true" }))
}

Invoke-WithProductionMutant -RelativePath "scripts/windows/shell-blank-race-aggregate.ps1" -Name "drop-missing-shard-check" -ApplyMutant {
    param($text)
    $text -replace '(?ms)\r?\nif \(\$missingShards\.Count -gt 0\) \{.*?\r?\n\}\r?\n', "`n"
} -RedAssertion {
    $ws = Join-Path ([IO.Path]::GetTempPath()) ("gcm-mut-miss-" + [Guid]::NewGuid().ToString("N"))
    Install-ShellBlankRaceAggregateFixture -WorkspaceRoot $ws -ShardCount 29 -IncompleteShardIndex 2
    (Invoke-ShellBlankRaceAggregate -WorkspaceRoot $ws -ShardCount 29) -eq 0
} -GreenAssertion {
    $ws = Join-Path ([IO.Path]::GetTempPath()) ("gcm-mut-miss-g-" + [Guid]::NewGuid().ToString("N"))
    Install-ShellBlankRaceAggregateFixture -WorkspaceRoot $ws -ShardCount 29 -IncompleteShardIndex 2
    (Invoke-ShellBlankRaceAggregate -WorkspaceRoot $ws -ShardCount 29) -ne 0
}

Invoke-WithProductionMutant -RelativePath "scripts/windows/shell-blank-race-aggregate.ps1" -Name "drop-shard-count-check" -ApplyMutant {
    param($text)
    $text -replace '(?ms)\r?\nif \(\$shardFiles\.Count -ne \$expectedMatrices\) \{.*?\r?\n\}\r?\n', "`n"
} -RedAssertion {
    $ws = Join-Path ([IO.Path]::GetTempPath()) ("gcm-mut-ct-" + [Guid]::NewGuid().ToString("N"))
    Install-ShellBlankRaceAggregateFixture -WorkspaceRoot $ws -ShardCount 29 -AddExtraShardCompleteFile
    (Invoke-ShellBlankRaceAggregate -WorkspaceRoot $ws -ShardCount 29) -eq 0
} -GreenAssertion {
    $ws = Join-Path ([IO.Path]::GetTempPath()) ("gcm-mut-ct-g-" + [Guid]::NewGuid().ToString("N"))
    Install-ShellBlankRaceAggregateFixture -WorkspaceRoot $ws -ShardCount 29 -AddExtraShardCompleteFile
    (Invoke-ShellBlankRaceAggregate -WorkspaceRoot $ws -ShardCount 29) -ne 0
}

Invoke-WithProductionMutant -RelativePath ".github/workflows/shell-blank-race.yml" -Name "drop-aggregate-if-always" -ApplyMutant {
    param($text)
    $text -replace '(?ms)(  race_aggregate:\r?\n    name: aggregate matrix\r?\n    needs: \[validate, race_shard\]\r?\n)    if: always\(\)', '$1'
} -RedAssertion {
    & pwsh -NoProfile -File (Join-Path $repoRoot "scripts/windows/shell-blank-race-workflow-guard.ps1") | Out-Null
    $LASTEXITCODE -ne 0
} -GreenAssertion {
    & pwsh -NoProfile -File (Join-Path $repoRoot "scripts/windows/shell-blank-race-workflow-guard.ps1") | Out-Null
    $LASTEXITCODE -eq 0
}

Invoke-WithProductionMutant -RelativePath "scripts/windows/shell-blank-race.ps1" -Name "miswire-executed-call-site" -ApplyMutant {
    param($text)
    $text -replace '-ExpectedExecuted \$expectedExecutedPerRun', '-ExpectedExecuted $testExit'
} -RedAssertion {
    $race = [System.IO.File]::ReadAllText((Join-Path $repoRoot "scripts/windows/shell-blank-race.ps1"))
    if ($race -notmatch '-ExpectedExecuted\s+\$testExit') {
        return $false
    }

    $missingTrx = Join-Path ([IO.Path]::GetTempPath()) ("gcm-mut-trx-" + [Guid]::NewGuid().ToString("N") + ".trx")
    Set-Content -Path $missingTrx -Value "<TestRun xmlns=`"http://microsoft.com/schemas/VisualStudio/TeamTest/2010`"><Results /></TestRun>" -Encoding UTF8
    $json = & (Join-Path $PSScriptRoot "shell-blank-race-classify-test-run.ps1") -TrxPath $missingTrx -TestExit 0 -ExpectedExecuted 0 -ConsoleText "" | ConvertFrom-Json
    $json.outcome -eq "PASS"
} -GreenAssertion {
    $race = [System.IO.File]::ReadAllText((Join-Path $repoRoot "scripts/windows/shell-blank-race.ps1"))
    $missingTrx = Join-Path ([IO.Path]::GetTempPath()) ("gcm-mut-trx-g-" + [Guid]::NewGuid().ToString("N") + ".trx")
    Set-Content -Path $missingTrx -Value "<TestRun xmlns=`"http://microsoft.com/schemas/VisualStudio/TeamTest/2010`"><Results /></TestRun>" -Encoding UTF8
    ($race -match '-ExpectedExecuted\s+\$expectedExecutedPerRun') -and `
        (($(& (Join-Path $PSScriptRoot "shell-blank-race-classify-test-run.ps1") -TrxPath $missingTrx -TestExit 0 -ExpectedExecuted 1 -ConsoleText "" | ConvertFrom-Json).outcome) -eq "INFRA_FAIL")
}

& pwsh -NoProfile -File (Join-Path $repoRoot "scripts/windows/shell-blank-race-workflow-guard.ps1") | Out-Null
if ($LASTEXITCODE -ne 0) { throw "workflow guard failed on clean tree" }

Write-Host "SHELL-BLANK-RACE-CONTRACT-TESTS PASS"
exit 0

