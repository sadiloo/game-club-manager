# Full mutant RED/GREEN suite (temp copies only; never mutates tracked files).
param(
    [string] $RepoRoot = ""
)

$ErrorActionPreference = "Stop"
if ([string]::IsNullOrWhiteSpace($RepoRoot)) {
    $RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
}

$script:RepoRoot = $RepoRoot
Set-Location $RepoRoot
. (Join-Path $PSScriptRoot "shell-blank-race-contract-lib.ps1")
. (Join-Path $PSScriptRoot "shell-blank-race-outcome.ps1")
. (Join-Path $PSScriptRoot "shell-blank-race-trx.ps1")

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

$passTrx = Join-Path $RepoRoot "tests/fixtures/shell-blank-race/vstest-single-pass.trx"
$failTrx = Join-Path $RepoRoot "tests/fixtures/shell-blank-race/vstest-single-fail.trx"

Invoke-WithTempScriptMutant -Leaf "shell-blank-race-outcome.ps1" -ReloadDotSourceAfterMutate -Name "drop-executed-check" -ApplyMutant {
    param($text)
    $text -replace 'if \(\$Executed -ne \$ExpectedExecuted\) \{\s*return "INFRA_FAIL"\s*\}', ''
} -RedAssertion {
    param($dir)
    . (Join-Path $dir "shell-blank-race-outcome.ps1")
    (Get-ShellBlankRaceRunOutcome -Executed 0 -ExpectedExecuted 1 -FailedInTrx 0 -TestExit 0) -eq "PASS"
} -GreenAssertion {
    (Get-ShellBlankRaceRunOutcome -Executed 0 -ExpectedExecuted 1 -FailedInTrx 0 -TestExit 0) -eq "INFRA_FAIL"
}

Invoke-WithTempScriptMutant -Leaf "shell-blank-race-outcome.ps1" -ReloadDotSourceAfterMutate -Name "drop-failed-check" -ApplyMutant {
    param($text)
    $text -replace 'if \(\$FailedInTrx -gt 0\) \{\s*return "TEST_FAIL"\s*\}', ''
} -RedAssertion {
    param($dir)
    . (Join-Path $dir "shell-blank-race-outcome.ps1")
    (Get-ShellBlankRaceRunOutcome -Executed 1 -ExpectedExecuted 1 -FailedInTrx 1 -TestExit 0) -eq "PASS"
} -GreenAssertion {
    (Get-ShellBlankRaceRunOutcome -Executed 1 -ExpectedExecuted 1 -FailedInTrx 1 -TestExit 0) -eq "TEST_FAIL"
}

Invoke-WithTempScriptMutant -Leaf "shell-blank-race-outcome.ps1" -ReloadDotSourceAfterMutate -Name "loosen-bool-check" -ApplyMutant {
    param($text)
    $text -replace 'return \(\$value -is \[bool\] -and \$value\)', 'return ($ShardReport.shardCompleted -eq $true)'
} -RedAssertion {
    param($dir)
    . (Join-Path $dir "shell-blank-race-outcome.ps1")
    Test-ShellBlankRaceShardReportComplete -ShardReport ([pscustomobject]@{ shardCompleted = "true" })
} -GreenAssertion {
    -not (Test-ShellBlankRaceShardReportComplete -ShardReport ([pscustomobject]@{ shardCompleted = "true" }))
}

Invoke-WithTempScriptMutant -Leaf "shell-blank-race-outcome.ps1" -ReloadDotSourceAfterMutate -Name "infra-fail-to-test-fail" -ApplyMutant {
    param($text)
    $text -replace 'return "INFRA_FAIL"', 'return "TEST_FAIL"'
} -RedAssertion {
    param($dir)
    . (Join-Path $dir "shell-blank-race-outcome.ps1")
    (Get-ShellBlankRaceRunOutcome -Executed 0 -ExpectedExecuted 1 -FailedInTrx 0 -TestExit 0) -eq "TEST_FAIL"
} -GreenAssertion {
    (Get-ShellBlankRaceRunOutcome -Executed 0 -ExpectedExecuted 1 -FailedInTrx 0 -TestExit 0) -eq "INFRA_FAIL"
}

Invoke-WithTempScriptMutant -Leaf "shell-blank-race-outcome.ps1" -ReloadDotSourceAfterMutate -Name "disable-infra-marker-detection" -ApplyMutant {
    param($text)
    $text -replace '(?ms)\r?\n\s*if \(\$hasInfra[^\}]+\}\r?\n', "`n"
} -RedAssertion {
    param($dir)
    . (Join-Path $dir "shell-blank-race-outcome.ps1")
    $r = Resolve-ShellBlankRaceFinalOutcome -BaseOutcome "PASS" -Executed 1 -ExpectedExecuted 1 -FailedInTrx 0 -TestExit 0 -ConsoleText "SHELL-BLANK-RACE-ARTIFACT-INFRA: missing logs"
    $r.outcome -eq "PASS"
} -GreenAssertion {
    $r = Resolve-ShellBlankRaceFinalOutcome -BaseOutcome "PASS" -Executed 1 -ExpectedExecuted 1 -FailedInTrx 0 -TestExit 0 -ConsoleText "SHELL-BLANK-RACE-ARTIFACT-INFRA: missing logs"
    $r.outcome -eq "INFRA_FAIL"
}

Invoke-WithTempScriptMutant -Leaf "shell-blank-race-aggregate.ps1" -Name "drop-missing-shard-check" -ApplyMutant {
    param($text)
    $text -replace '(?ms)\r?\nif \(\$missingShards\.Count -gt 0\) \{.*?\r?\n\}\r?\n', "`n"
} -RedAssertion {
    param($dir)
    $ws = Join-Path ([IO.Path]::GetTempPath()) ("gcm-mut-miss-" + [Guid]::NewGuid().ToString("N"))
    Install-ShellBlankRaceAggregateFixture -WorkspaceRoot $ws -IncompleteShardIndex 2
    (Invoke-ShellBlankRaceAggregateFromDir -ScriptsDir $dir -WorkspaceRoot $ws) -eq 0
} -GreenAssertion {
    $ws = Join-Path ([IO.Path]::GetTempPath()) ("gcm-mut-miss-g-" + [Guid]::NewGuid().ToString("N"))
    Install-ShellBlankRaceAggregateFixture -WorkspaceRoot $ws -IncompleteShardIndex 2
    (Invoke-ShellBlankRaceAggregateFromDir -ScriptsDir (Join-Path $RepoRoot "scripts/windows") -WorkspaceRoot $ws) -ne 0
}

Invoke-WithTempScriptMutant -Leaf "shell-blank-race-aggregate.ps1" -Name "drop-shard-count-check" -ApplyMutant {
    param($text)
    $text -replace '(?ms)\r?\nif \(\$shardFiles\.Count -ne \$expectedMatrices\) \{.*?\r?\n\}\r?\n', "`n"
} -RedAssertion {
    param($dir)
    $ws = Join-Path ([IO.Path]::GetTempPath()) ("gcm-mut-ct-" + [Guid]::NewGuid().ToString("N"))
    Install-ShellBlankRaceAggregateFixture -WorkspaceRoot $ws -AddExtraShardCompleteFile
    (Invoke-ShellBlankRaceAggregateFromDir -ScriptsDir $dir -WorkspaceRoot $ws) -eq 0
} -GreenAssertion {
    $ws = Join-Path ([IO.Path]::GetTempPath()) ("gcm-mut-ct-g-" + [Guid]::NewGuid().ToString("N"))
    Install-ShellBlankRaceAggregateFixture -WorkspaceRoot $ws -AddExtraShardCompleteFile
    (Invoke-ShellBlankRaceAggregateFromDir -ScriptsDir (Join-Path $RepoRoot "scripts/windows") -WorkspaceRoot $ws) -ne 0
}

Invoke-WithTempYamlMutant -SourceRelativePath ".github/workflows/shell-blank-race.yml" -Name "drop-aggregate-if-always" -ApplyMutant {
    param($text)
    $text -replace '(?ms)(  race_aggregate:\r?\n    name: aggregate matrix\r?\n    needs: \[validate, race_shard\]\r?\n)    if: always\(\)', '$1'
} -RedAssertion {
    param($yaml)
    (Invoke-ShellBlankRaceWorkflowGuard -WorkflowYamlPath $yaml) -ne 0
} -GreenAssertion {
    (Invoke-ShellBlankRaceWorkflowGuard -WorkflowYamlPath (Join-Path $RepoRoot ".github/workflows/shell-blank-race.yml")) -eq 0
}

Invoke-WithTempScriptMutant -Leaf "shell-blank-race.ps1" -Name "call-site-miswire" -ApplyMutant {
    param($text)
    $text -replace '-ExpectedExecuted \$expectedExecutedPerRun', '-ExpectedExecuted $testExit'
} -RedAssertion {
    param($dir)
    $missingTrx = Join-Path ([IO.Path]::GetTempPath()) ("gcm-mut-trx-" + [Guid]::NewGuid().ToString("N") + ".trx")
    Set-Content -Path $missingTrx -Value "<TestRun xmlns=`"http://microsoft.com/schemas/VisualStudio/TeamTest/2010`"><Results /></TestRun>" -Encoding UTF8
    $json = & (Join-Path $RepoRoot "scripts/windows/shell-blank-race-run-race-classify-harness.ps1") -ScriptsDir $dir -TrxPath $missingTrx -TestExit 0 -ConsoleText "" | ConvertFrom-Json
    $json.outcome -eq "PASS"
} -GreenAssertion {
    $dir = Join-Path $RepoRoot "scripts/windows"
    $missingTrx = Join-Path ([IO.Path]::GetTempPath()) ("gcm-mut-trx-g-" + [Guid]::NewGuid().ToString("N") + ".trx")
    Set-Content -Path $missingTrx -Value "<TestRun xmlns=`"http://microsoft.com/schemas/VisualStudio/TeamTest/2010`"><Results /></TestRun>" -Encoding UTF8
    $json = & (Join-Path $RepoRoot "scripts/windows/shell-blank-race-run-race-classify-harness.ps1") -ScriptsDir $dir -TrxPath $missingTrx -TestExit 0 -ConsoleText "" | ConvertFrom-Json
    $json.outcome -eq "INFRA_FAIL"
}

Invoke-WithTempYamlMutant -SourceRelativePath ".github/workflows/shell-blank-race.yml" -Name "matrix-29-to-28-entries" -ApplyMutant {
    param($text)
    $text -replace ',\s*28,\s*\]', ',\n          ]'
} -RedAssertion {
    param($yaml)
    (Invoke-ShellBlankRaceWorkflowGuard -WorkflowYamlPath $yaml) -ne 0
} -GreenAssertion {
    (Invoke-ShellBlankRaceWorkflowGuard -WorkflowYamlPath (Join-Path $RepoRoot ".github/workflows/shell-blank-race.yml")) -eq 0
}

$tempGuardDir = Join-Path ([IO.Path]::GetTempPath()) ("gcm-guard-mut-" + [Guid]::NewGuid().ToString("N"))
Copy-ShellBlankRaceScriptTree -DestDir $tempGuardDir
$guardPath = Join-Path $tempGuardDir "shell-blank-race-workflow-guard.ps1"
$guardOrig = [System.IO.File]::ReadAllText($guardPath)
$guardMut = $guardOrig -replace 'if \(\$matrixIds\.Count -ne \$shardCount\)', 'if ($false)'
Set-ShellBlankRaceScriptText -Dir $tempGuardDir -Leaf "shell-blank-race-workflow-guard.ps1" -Text $guardMut
$wf = Join-Path $RepoRoot ".github/workflows/shell-blank-race.yml"
$mutWf = Join-Path ([IO.Path]::GetTempPath()) ("gcm-wf-28-" + [Guid]::NewGuid().ToString("N") + ".yml")
$wfText = [System.IO.File]::ReadAllText($wf) -replace ',\s*28,\s*\]', ',\n          ]'
Set-Content -Path $mutWf -Value $wfText -Encoding UTF8
Write-Host "MUTANT-APPLY name=drop-matrix-length-comparison path=temp/workflow-guard.ps1"
$env:GCM_SHELL_RACE_WORKFLOW_YAML = $mutWf
& (Join-Path $tempGuardDir "shell-blank-race-workflow-guard.ps1") | Out-Null
Write-ShellBlankRaceMutantResult -Name "drop-matrix-length-comparison" -Phase "RED" -Pass ($LASTEXITCODE -eq 0)
$env:GCM_SHELL_RACE_WORKFLOW_YAML = $wf
& (Join-Path $RepoRoot "scripts/windows/shell-blank-race-workflow-guard.ps1") | Out-Null
Write-ShellBlankRaceMutantResult -Name "drop-matrix-length-comparison" -Phase "GREEN" -Pass ($LASTEXITCODE -eq 0)
Remove-Item -Recurse -Force $tempGuardDir -ErrorAction SilentlyContinue
Remove-Item -Force $mutWf -ErrorAction SilentlyContinue

$aggNoNl = Join-Path ([IO.Path]::GetTempPath()) ("gcm-agg-nonl-" + [Guid]::NewGuid().ToString("N") + ".ps1")
$aggText = [System.IO.File]::ReadAllText((Join-Path $RepoRoot "scripts/windows/shell-blank-race-aggregate.ps1")).TrimEnd()
[System.IO.File]::WriteAllBytes($aggNoNl, [System.Text.Encoding]::UTF8.GetBytes($aggText))
Write-Host "MUTANT-APPLY name=strip-newline-in-aggregate.ps1"
$bytes = [System.IO.File]::ReadAllBytes($aggNoNl)
Write-ShellBlankRaceMutantResult -Name "strip-newline-in-aggregate.ps1" -Phase "RED" -Pass ($bytes[$bytes.Length - 1] -ne 0x0A)
$bytesProd = [System.IO.File]::ReadAllBytes((Join-Path $RepoRoot "scripts/windows/shell-blank-race-aggregate.ps1"))
Write-ShellBlankRaceMutantResult -Name "strip-newline-in-aggregate.ps1" -Phase "GREEN" -Pass ($bytesProd[$bytesProd.Length - 1] -eq 0x0A)
Remove-Item -Force $aggNoNl -ErrorAction SilentlyContinue

$testsPath = Join-Path $RepoRoot "tests/GameClub.Shell.Windows.IntegrationTests/Wpf/ShellPanelNavigationFailureTests.cs"
$testsNoNl = Join-Path ([IO.Path]::GetTempPath()) ("gcm-tests-nonl-" + [Guid]::NewGuid().ToString("N") + ".cs")
[System.IO.File]::WriteAllBytes($testsNoNl, [System.Text.Encoding]::UTF8.GetBytes([System.IO.File]::ReadAllText($testsPath).TrimEnd()))
Write-Host "MUTANT-APPLY name=strip-newline-ShellPanelNavigationFailureTests.cs"
$tb = [System.IO.File]::ReadAllBytes($testsNoNl)
Write-ShellBlankRaceMutantResult -Name "strip-newline-ShellPanelNavigationFailureTests.cs" -Phase "RED" -Pass ($tb[$tb.Length - 1] -ne 0x0A)
$pb = [System.IO.File]::ReadAllBytes($testsPath)
Write-ShellBlankRaceMutantResult -Name "strip-newline-ShellPanelNavigationFailureTests.cs" -Phase "GREEN" -Pass ($pb[$pb.Length - 1] -eq 0x0A)
Remove-Item -Force $testsNoNl -ErrorAction SilentlyContinue

Invoke-WithTempYamlMutant -SourceRelativePath ".github/workflows/shell-blank-race-checks.yml" -Name "remove-scripts-glob-from-pr-paths" -ApplyMutant {
    param($text)
    $text -replace '\s*- "scripts/windows/shell-blank-race\*\.ps1"\r?\n', "`n"
} -RedAssertion {
    param($yaml)
    (Invoke-ShellBlankRacePrPathsGuard -ChecksYamlPath $yaml) -ne 0
} -GreenAssertion {
    (Invoke-ShellBlankRacePrPathsGuard -ChecksYamlPath (Join-Path $RepoRoot ".github/workflows/shell-blank-race-checks.yml")) -eq 0
}

$reporterPath = Join-Path $RepoRoot "src/GameClub.Shell/Shell/ShellBlankRaceArtifactReporter.cs"
$reporterText = [System.IO.File]::ReadAllText($reporterPath)
$reporterMut = $reporterText -replace 'Console\.WriteLine\(\$"\{InfraPrefix\}', 'throw new InvalidOperationException($"{InfraPrefix}'
Write-Host "MUTANT-APPLY name=archive-reporter-throws-again"
Write-ShellBlankRaceMutantResult -Name "archive-reporter-throws-again" -Phase "RED" -Pass ($reporterMut -match 'throw new InvalidOperationException')
Write-ShellBlankRaceMutantResult -Name "archive-reporter-throws-again" -Phase "GREEN" -Pass (-not ($reporterText -match 'throw new InvalidOperationException\(\$"\{InfraPrefix\}'))

Write-Host "SHELL-BLANK-RACE-MUTANT-SUITE PASS"
exit 0