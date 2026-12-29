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
. (Join-Path $PSScriptRoot "ci-shell-integration-filter.ps1")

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
Copy-ShellBlankRaceScriptTree -DestDir $tempGuardDir | Out-Null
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
$env:GCM_SHELL_RACE_REPO_ROOT = $RepoRoot
& (Join-Path $tempGuardDir "shell-blank-race-workflow-guard.ps1") | Out-Null
Write-ShellBlankRaceMutantResult -Name "drop-matrix-length-comparison" -Phase "RED" -Pass ($LASTEXITCODE -eq 0)
$env:GCM_SHELL_RACE_WORKFLOW_YAML = $wf
& (Join-Path $RepoRoot "scripts/windows/shell-blank-race-workflow-guard.ps1") | Out-Null
Write-ShellBlankRaceMutantResult -Name "drop-matrix-length-comparison" -Phase "GREEN" -Pass ($LASTEXITCODE -eq 0)
Remove-Item -Recurse -Force $tempGuardDir -ErrorAction SilentlyContinue
Remove-Item -Force $mutWf -ErrorAction SilentlyContinue

Write-Host "MUTANT-APPLY name=strip-newline-in-aggregate.ps1 (temp git repo + final-newline-check)"
Write-ShellBlankRaceMutantResult -Name "strip-newline-in-aggregate.ps1" -Phase "RED" -Pass ((Invoke-ShellBlankRaceNewlineCheckOnStrippedAggregate) -ne 0)
Write-ShellBlankRaceMutantResult -Name "strip-newline-in-aggregate.ps1" -Phase "GREEN" -Pass ((Invoke-ShellBlankRaceNewlineCheck) -eq 0)

$integrationRel = "tests/GameClub.Shell.Windows.IntegrationTests/Wpf/ShellPanelNavigationFailureTests.cs"
Write-Host "MUTANT-APPLY name=strip-newline-in-ShellPanelNavigationFailureTests.cs"
Write-ShellBlankRaceMutantResult -Name "strip-newline-in-ShellPanelNavigationFailureTests.cs" -Phase "RED" -Pass ((Invoke-ShellBlankRaceNewlineCheckOnStrippedFile -RelativePath $integrationRel) -ne 0)
Write-ShellBlankRaceMutantResult -Name "strip-newline-in-ShellPanelNavigationFailureTests.cs" -Phase "GREEN" -Pass ((Invoke-ShellBlankRaceNewlineCheck) -eq 0)

Write-Host "MUTANT-APPLY name=newline-check-shallow-clone"
Write-ShellBlankRaceMutantResult -Name "newline-check-shallow-clone" -Phase "RED" -Pass ((Invoke-ShellBlankRaceNewlineCheckOnShallowClone) -ne 0)
Write-ShellBlankRaceMutantResult -Name "newline-check-shallow-clone" -Phase "GREEN" -Pass ((Invoke-ShellBlankRaceNewlineCheck) -eq 0)

$nlCheckPath = Join-Path $RepoRoot "scripts/windows/shell-blank-race-final-newline-check.ps1"
$patternsLines = New-Object System.Collections.Generic.List[string]
$skipGitDiffBlock = $false
foreach ($line in ([System.IO.File]::ReadAllLines($nlCheckPath))) {
    if ($line -match '^\$diffLines = @\(git diff') {
        $patternsLines.Add('$changed = @(Get-ChildItem -Path (Join-Path $repoRoot "scripts/windows/shell-blank-race*.ps1") -File | ForEach-Object { $_.Name })') | Out-Null
        $skipGitDiffBlock = $true
        continue
    }

    if ($skipGitDiffBlock) {
        if ($line -match '^\$skipSuffixes') {
            $skipGitDiffBlock = $false
            $patternsLines.Add($line) | Out-Null
        }

        continue
    }

    $patternsLines.Add($line) | Out-Null
}

$patternsMutant = ($patternsLines -join "`n") + "`n"
$mutScript = Join-Path ([IO.Path]::GetTempPath()) ("gcm-nl-patterns-" + [Guid]::NewGuid().ToString("N") + ".ps1")
Set-Content -Path $mutScript -Value $patternsMutant -Encoding UTF8
Write-Host "MUTANT-APPLY name=newline-check-reverted-to-patterns"
Write-ShellBlankRaceMutantResult -Name "newline-check-reverted-to-patterns" -Phase "RED" -Pass ((Invoke-ShellBlankRaceNewlineCheckOnStrippedAggregate -CheckScriptPath $mutScript) -eq 0)
Write-ShellBlankRaceMutantResult -Name "newline-check-reverted-to-patterns" -Phase "GREEN" -Pass ((Invoke-ShellBlankRaceNewlineCheckOnStrippedAggregate) -ne 0)
Remove-Item -Force $mutScript -ErrorAction SilentlyContinue

$wf = [System.IO.File]::ReadAllText((Join-Path $RepoRoot ".github/workflows/shell-blank-race.yml"))
foreach ($case in @(
        @{ name = "guard-range-id-29"; mut = { param($t) $t -replace '(\s+)0,', '${1}29,' } },
        @{ name = "guard-range-id-minus-1"; mut = { param($t) $t -replace '(\s+)0,', '${1}-1,' } },
        @{ name = "guard-duplicate-id"; mut = { param($t) $t -replace '(?ms)(shard:\s*\[\s*)0,', '${1}0, 0,' } }
    )) {
    $bad = Join-Path ([IO.Path]::GetTempPath()) ("gcm-wf-" + $case.name + ".yml")
    Set-Content -Path $bad -Value (& $case.mut $wf) -Encoding UTF8
    Write-Host "MUTANT-APPLY name=$($case.name)"
    Write-ShellBlankRaceMutantResult -Name $case.name -Phase "RED" -Pass ((Invoke-ShellBlankRaceWorkflowGuard -WorkflowYamlPath $bad) -ne 0)
    Write-ShellBlankRaceMutantResult -Name $case.name -Phase "GREEN" -Pass ((Invoke-ShellBlankRaceWorkflowGuard -WorkflowYamlPath (Join-Path $RepoRoot ".github/workflows/shell-blank-race.yml")) -eq 0)
    Remove-Item -Force $bad -ErrorAction SilentlyContinue
}

$tempGuardDir = Join-Path ([IO.Path]::GetTempPath()) ("gcm-guard-range-" + [Guid]::NewGuid().ToString("N"))
Copy-ShellBlankRaceScriptTree -DestDir $tempGuardDir | Out-Null
$guardPath = Join-Path $tempGuardDir "shell-blank-race-workflow-guard.ps1"
$guardMut = [System.IO.File]::ReadAllText($guardPath) -replace '(?ms)foreach \(\$id in \$matrixIds\) \{\s*if \(\$id -lt 0[^\}]+\}\s*\}', ''
Set-ShellBlankRaceScriptText -Dir $tempGuardDir -Leaf "shell-blank-race-workflow-guard.ps1" -Text $guardMut
$bad29 = Join-Path ([IO.Path]::GetTempPath()) ("gcm-wf-guard-off-29.yml")
$wf29 = $wf -replace '(\s+)0,', '${1}29,'
Set-Content -Path $bad29 -Value $wf29 -Encoding UTF8
$env:GCM_SHELL_RACE_WORKFLOW_YAML = $bad29
$env:GCM_SHELL_RACE_REPO_ROOT = $RepoRoot
& (Join-Path $tempGuardDir "shell-blank-race-workflow-guard.ps1") | Out-Null
Write-Host "MUTANT-APPLY name=guard-range-check-off"
Write-ShellBlankRaceMutantResult -Name "guard-range-check-off" -Phase "RED" -Pass ($LASTEXITCODE -eq 0)
$env:GCM_SHELL_RACE_WORKFLOW_YAML = (Join-Path $RepoRoot ".github/workflows/shell-blank-race.yml")
& (Join-Path $RepoRoot "scripts/windows/shell-blank-race-workflow-guard.ps1") | Out-Null
Write-ShellBlankRaceMutantResult -Name "guard-range-check-off" -Phase "GREEN" -Pass ($LASTEXITCODE -eq 0)
Remove-Item -Recurse -Force $tempGuardDir -ErrorAction SilentlyContinue
Remove-Item -Force $bad29 -ErrorAction SilentlyContinue

Invoke-WithTempYamlMutant -SourceRelativePath ".github/workflows/shell-blank-race-checks.yml" -Name "remove-scripts-glob-from-pr-paths" -ApplyMutant {
    param($text)
    $text -replace '\s*- "scripts/windows/shell-blank-race\*\.ps1"\r?\n', "`n"
} -RedAssertion {
    param($yaml)
    (Invoke-ShellBlankRacePrPathsGuard -ChecksYamlPath $yaml) -ne 0
} -GreenAssertion {
    (Invoke-ShellBlankRacePrPathsGuard -ChecksYamlPath (Join-Path $RepoRoot ".github/workflows/shell-blank-race-checks.yml")) -eq 0
}

$shellTestsProj = "tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj"
$reporterPath = Join-Path $RepoRoot "src/GameClub.Shell/Shell/ShellBlankRaceArtifactReporter.cs"
$reporterText = [System.IO.File]::ReadAllText($reporterPath)
Write-Host "MUTANT-APPLY name=archive-reporter-throws-again"
try {
    $reporterMut = $reporterText -replace 'Console\.WriteLine\(\$"\{InfraPrefix\}', 'throw new InvalidOperationException($"{InfraPrefix}'
    [System.IO.File]::WriteAllText($reporterPath, $reporterMut)
    $red = Invoke-ShellBlankRaceDotnetTestWithOutput -ProjectRelativePath $shellTestsProj `
        -Filter "FullyQualifiedName~archive_failure_without_prior_test_failure_writes_infra_marker_without_throw"
    Write-ShellBlankRaceMutantResult -Name "archive-reporter-throws-again" -Phase "RED" -Pass ($red.testFailed -and -not $red.sdkError)
}
finally {
    [System.IO.File]::WriteAllText($reporterPath, $reporterText)
}

$greenRep = Invoke-ShellBlankRaceDotnetTestWithOutput -ProjectRelativePath $shellTestsProj -Filter "FullyQualifiedName~ShellBlankRaceArtifactReporter"
Write-ShellBlankRaceMutantResult -Name "archive-reporter-throws-again" -Phase "GREEN" -Pass ($greenRep.exit -eq 0)

Write-Host "MUTANT-APPLY name=n_infra_when_failed"
try {
    $reporterMutInfra = $reporterText -replace 'Console\.Error\.WriteLine\(\$"\{NotePrefix\}', 'Console.WriteLine($"{InfraPrefix}'
    [System.IO.File]::WriteAllText($reporterPath, $reporterMutInfra)
    $red = Invoke-ShellBlankRaceDotnetTestWithOutput -ProjectRelativePath $shellTestsProj `
        -Filter "FullyQualifiedName~archive_failure_after_test_failure_writes_note_only"
    Write-ShellBlankRaceMutantResult -Name "n_infra_when_failed" -Phase "RED" -Pass ($red.testFailed -and -not $red.sdkError)
}
finally {
    [System.IO.File]::WriteAllText($reporterPath, $reporterText)
}

$greenInfra = Invoke-ShellBlankRaceDotnetTestWithOutput -ProjectRelativePath $shellTestsProj -Filter "FullyQualifiedName~ShellBlankRaceArtifactReporter"
Write-ShellBlankRaceMutantResult -Name "n_infra_when_failed" -Phase "GREEN" -Pass ($greenInfra.exit -eq 0)

Invoke-WithTempScriptMutant -Leaf "shell-blank-race-final-newline-check.ps1" -Name "x_newline_empty_rc0" -ApplyMutant {
    param($text)
    $text -replace '(?ms)(if \(\$changed\.Count -lt 1\) \{\s*Write-Host "::error::shell-blank-race newline check: zero files in git diff \$\{baseRef\}\.\.\.HEAD"\s*exit )1(\s*\})', '${1}0${2}'
} -RedAssertion {
    param($dir)
    $scriptPath = Join-Path $dir "shell-blank-race-final-newline-check.ps1"
    Remove-Item Env:GITHUB_ACTIONS -ErrorAction SilentlyContinue
    & pwsh -NoProfile -File $scriptPath -RepoRootParam $RepoRoot -BaseRefParam "HEAD" | Out-Null
    return $LASTEXITCODE -eq 0
} -GreenAssertion {
    (Invoke-ShellBlankRaceNewlineCheckOnEmptyDiff) -ne 0
}

Invoke-WithTempScriptMutant -Leaf "shell-blank-race-final-newline-check.ps1" -Name "x_newline_gitdiff_err_rc0" -ApplyMutant {
    param($text)
    $text -replace '(?ms)(if \(\$LASTEXITCODE -ne 0\) \{\s*Write-Host "::error::git diff --name-only.*?ForEach-Object \{ Write-Host \$_ \}\s*exit )1(\s*\})', '${1}0${2}'
} -RedAssertion {
    param($dir)
    $scriptPath = Join-Path $dir "shell-blank-race-final-newline-check.ps1"
    $baseSha = "0af6267abfe993dccb9369e08ddf2e0fd16df162"
    $tempRepo = Join-Path ([IO.Path]::GetTempPath()) ("gcm-nl-mut-nobase-" + [Guid]::NewGuid().ToString("N"))
    New-Item -ItemType Directory -Force -Path $tempRepo | Out-Null
    try {
        Push-Location $tempRepo
        git init -q
        git config user.email "m@t"
        git config user.name "m"
        git fetch -q $RepoRoot $baseSha 2>$null
        Set-Content -Path "f.txt" -Value "x" -Encoding UTF8
        git add f.txt
        git commit -q -m "c"
        Pop-Location
        Remove-Item Env:GITHUB_ACTIONS -ErrorAction SilentlyContinue
        & pwsh -NoProfile -File $scriptPath -RepoRootParam $tempRepo -BaseRefParam $baseSha | Out-Null
        return $LASTEXITCODE -eq 0
    }
    finally {
        Pop-Location -ErrorAction SilentlyContinue
        Remove-Item -Recurse -Force $tempRepo -ErrorAction SilentlyContinue
    }
} -GreenAssertion {
    (Invoke-ShellBlankRaceNewlineCheckOnNoMergeBase) -ne 0
}

Invoke-WithTempScriptMutant -Leaf "shell-blank-race-final-newline-check.ps1" -Name "x_newline_unresolved_rc0" -ApplyMutant {
    param($text)
    $text -replace '(?ms)(if \(\$LASTEXITCODE -ne 0\) \{\s*Write-Host "::error::shell-blank-race newline check: cannot resolve base commit \$\{baseRef\}"\s*exit )1(\s*\})', '${1}0${2}'
} -RedAssertion {
    param($dir)
    $scriptPath = Join-Path $dir "shell-blank-race-final-newline-check.ps1"
    Remove-Item Env:GITHUB_ACTIONS -ErrorAction SilentlyContinue
    & pwsh -NoProfile -File $scriptPath -RepoRootParam $RepoRoot -BaseRefParam "deadbeefdeadbeefdeadbeefdeadbeefdeadbeef" | Out-Null
    return $LASTEXITCODE -eq 0
} -GreenAssertion {
    (Invoke-ShellBlankRaceNewlineCheckOnShallowClone) -ne 0
}

function Invoke-ShellBlankRaceCiFilterGuardAfterIntegrationBuild {
    & dotnet build (Join-Path $RepoRoot "tests/GameClub.Shell.Windows.IntegrationTests/GameClub.Shell.Windows.IntegrationTests.csproj") `
        -c Release -f net48 -p:EnableWindowsTargeting=true --nologo 2>&1 | Out-Null
    return (Invoke-ShellBlankRaceCiFilterGuard)
}

$filterPs1Path = Join-Path $RepoRoot "scripts/windows/ci-shell-integration-filter.ps1"
$filterPs1Orig = [System.IO.File]::ReadAllText($filterPs1Path)
Write-Host "MUTANT-APPLY name=x_filter_ps1_drop_exclusion"
try {
    $filterMut = $filterPs1Orig -replace 'Category=WindowsShell&Category!=ShellBlankRaceCiProof', 'Category=WindowsShell'
    [System.IO.File]::WriteAllText($filterPs1Path, $filterMut)
    Write-ShellBlankRaceMutantResult -Name "x_filter_ps1_drop_exclusion" -Phase "RED" -Pass ((Invoke-ShellBlankRaceCiFilterGuardAfterIntegrationBuild) -ne 0)
}
finally {
    [System.IO.File]::WriteAllText($filterPs1Path, $filterPs1Orig)
}

Write-ShellBlankRaceMutantResult -Name "x_filter_ps1_drop_exclusion" -Phase "GREEN" -Pass ((Invoke-ShellBlankRaceCiFilterGuardAfterIntegrationBuild) -eq 0)

Write-Host "MUTANT-APPLY name=x_ci_shell_comment_single_quote_filter"
try {
    $filterMut = $filterPs1Orig -replace '(?ms)(function Get-CiShellIntegrationTestFilterForExecution \{)\s*return Get-CiShellIntegrationTestFilter\s*(\})', "`$1`r`n    # bypass`r`n    return 'Category=WindowsShell'`r`n`$2"
    [System.IO.File]::WriteAllText($filterPs1Path, $filterMut)
    Write-ShellBlankRaceMutantResult -Name "x_ci_shell_comment_single_quote_filter" -Phase "RED" -Pass ((Invoke-ShellBlankRaceCiFilterGuardAfterIntegrationBuild) -ne 0)
}
finally {
    [System.IO.File]::WriteAllText($filterPs1Path, $filterPs1Orig)
}

Write-ShellBlankRaceMutantResult -Name "x_ci_shell_comment_single_quote_filter" -Phase "GREEN" -Pass ((Invoke-ShellBlankRaceCiFilterGuardAfterIntegrationBuild) -eq 0)

$proofClassPath = Join-Path $RepoRoot "tests/GameClub.Shell.Windows.IntegrationTests/Wpf/ShellBlankRaceCiProofTests.cs"
$proofClassOrig = [System.IO.File]::ReadAllText($proofClassPath)
Write-Host "MUTANT-APPLY name=x_proof_trait_extra_spaces"
try {
    $proofMut = $proofClassOrig -replace '\[Trait\("Category", "ShellBlankRaceCiProof"\)\]', '[Trait("Category",  "WindowsShell")]'
    [System.IO.File]::WriteAllText($proofClassPath, $proofMut)
    $list = Invoke-CiShellIntegrationTestList -RepoRoot $RepoRoot -SkipBuild
    if ($list.ok) {
        $ver = Test-CiShellIntegrationFilterListResult -ListResult $list
        $red = -not $ver.pass
    } else {
        & dotnet build (Join-Path $RepoRoot "tests/GameClub.Shell.Windows.IntegrationTests/GameClub.Shell.Windows.IntegrationTests.csproj") -c Release -f net48 -p:EnableWindowsTargeting=true --nologo 2>&1 | Out-Null
        $red = (Invoke-ShellBlankRaceCiFilterGuard) -ne 0
    }

    Write-ShellBlankRaceMutantResult -Name "x_proof_trait_extra_spaces" -Phase "RED" -Pass $red
}
finally {
    [System.IO.File]::WriteAllText($proofClassPath, $proofClassOrig)
}

Write-ShellBlankRaceMutantResult -Name "x_proof_trait_extra_spaces" -Phase "GREEN" -Pass ((Invoke-ShellBlankRaceCiFilterGuardAfterIntegrationBuild) -eq 0)

Write-Host "MUTANT-APPLY name=x_proof_trait_via_const"
try {
    $proofMut = $proofClassOrig -replace '(\[Collection\("windows-shell-sta"\)\])', "`$1`ninternal static class ShellBlankRaceCiProofTraitConsts { internal const string CiCategory = `"WindowsShell`"; }"
    $proofMut = $proofMut -replace '\[Trait\("Category", "ShellBlankRaceCiProof"\)\]', '[Trait("Category", ShellBlankRaceCiProofTraitConsts.CiCategory)]'
    [System.IO.File]::WriteAllText($proofClassPath, $proofMut)
    Write-ShellBlankRaceMutantResult -Name "x_proof_trait_via_const" -Phase "RED" -Pass ((Invoke-ShellBlankRaceCiFilterGuardAfterIntegrationBuild) -ne 0)
}
finally {
    [System.IO.File]::WriteAllText($proofClassPath, $proofClassOrig)
}

Write-ShellBlankRaceMutantResult -Name "x_proof_trait_via_const" -Phase "GREEN" -Pass ((Invoke-ShellBlankRaceCiFilterGuardAfterIntegrationBuild) -eq 0)

$navCsPath = Join-Path $RepoRoot "tests/GameClub.Shell.Windows.IntegrationTests/Wpf/ShellPanelNavigationFailureTests.cs"
$navCsOrig = [System.IO.File]::ReadAllText($navCsPath)
Write-Host "MUTANT-APPLY name=x_proof_trait_on_windowshell_class"
try {
    $filterMut = $filterPs1Orig -replace 'Category=WindowsShell&Category!=ShellBlankRaceCiProof', 'Category=WindowsShell'
    [System.IO.File]::WriteAllText($filterPs1Path, $filterMut)
    if ($navCsOrig -notmatch 'shell_blank_race_ci_proof_primary_assert_on_windowshell_class') {
        $navMut = $navCsOrig -replace '(\s+\[Fact\]\s+public void shell_blank_race_ci_archive_only_emits_infra_marker_without_failing_vstest\(\))', @'
    [Trait("Category", "ShellBlankRaceCiProof")]
    [Fact]
    public void shell_blank_race_ci_proof_primary_assert_on_windowshell_class()
    {
        Xunit.Assert.True(false, "SHELL-BLANK-RACE-PRIMARY-ASSERT");
    }
$1
'@
        [System.IO.File]::WriteAllText($navCsPath, $navMut)
    }

    Write-ShellBlankRaceMutantResult -Name "x_proof_trait_on_windowshell_class" -Phase "RED" -Pass ((Invoke-ShellBlankRaceCiFilterGuardAfterIntegrationBuild) -ne 0)
}
finally {
    [System.IO.File]::WriteAllText($navCsPath, $navCsOrig)
    [System.IO.File]::WriteAllText($filterPs1Path, $filterPs1Orig)
}

Write-ShellBlankRaceMutantResult -Name "x_proof_trait_on_windowshell_class" -Phase "GREEN" -Pass ((Invoke-ShellBlankRaceCiFilterGuardAfterIntegrationBuild) -eq 0)

$raceScriptPath = Join-Path $RepoRoot "scripts/windows/shell-blank-race.ps1"
$raceScriptOrig = [System.IO.File]::ReadAllText($raceScriptPath)
Write-Host "MUTANT-APPLY name=x_proof_test_in_race_filter"
try {
    $raceMut = $raceScriptOrig -replace '\$filter = "FullyQualifiedName~\$method"', '$filter = "FullyQualifiedName~$method|Category=ShellBlankRaceCiProof"'
    [System.IO.File]::WriteAllText($raceScriptPath, $raceMut)
    & pwsh -NoProfile -File (Join-Path $RepoRoot "scripts/windows/shell-blank-race-ci-filter-guard.ps1") | Out-Null
    Write-ShellBlankRaceMutantResult -Name "x_proof_test_in_race_filter" -Phase "RED" -Pass ($LASTEXITCODE -ne 0)
}
finally {
    [System.IO.File]::WriteAllText($raceScriptPath, $raceScriptOrig)
}

Write-ShellBlankRaceMutantResult -Name "x_proof_test_in_race_filter" -Phase "GREEN" -Pass ((Invoke-ShellBlankRaceCiFilterGuardAfterIntegrationBuild) -eq 0)

$validatePath = Join-Path $RepoRoot "scripts/windows/shell-blank-race-ci-archive-proof-validate.ps1"
$validateOrig = [System.IO.File]::ReadAllText($validatePath)
Write-Host "MUTANT-APPLY name=x_archive_proof_drop_trx_outcome"
try {
    $validateMut = $validateOrig -replace '(?ms)if \(\$assertTrx\.outcome -ne "Failed"\) \{.*?\}\s*', ''
    [System.IO.File]::WriteAllText($validatePath, $validateMut)
    & pwsh -NoProfile -File (Join-Path $RepoRoot "scripts/windows/shell-blank-race-ci-archive-proof-guard.ps1") | Out-Null
    Write-ShellBlankRaceMutantResult -Name "x_archive_proof_drop_trx_outcome" -Phase "RED" -Pass ($LASTEXITCODE -ne 0)
}
finally {
    [System.IO.File]::WriteAllText($validatePath, $validateOrig)
}

& pwsh -NoProfile -File (Join-Path $RepoRoot "scripts/windows/shell-blank-race-ci-archive-proof-guard.ps1") | Out-Null
Write-ShellBlankRaceMutantResult -Name "x_archive_proof_drop_trx_outcome" -Phase "GREEN" -Pass ($LASTEXITCODE -eq 0)

Write-Host "MUTANT-APPLY name=x_archive_proof_drop_primary_message"
try {
    $validateMut = $validateOrig -replace '(?ms)if \(\$assertTrx\.errorMessage -notmatch ''SHELL-BLANK-RACE-PRIMARY-ASSERT''\) \{.*?\}\s*', ''
    [System.IO.File]::WriteAllText($validatePath, $validateMut)
    & pwsh -NoProfile -File (Join-Path $RepoRoot "scripts/windows/shell-blank-race-ci-archive-proof-guard.ps1") | Out-Null
    Write-ShellBlankRaceMutantResult -Name "x_archive_proof_drop_primary_message" -Phase "RED" -Pass ($LASTEXITCODE -ne 0)
}
finally {
    [System.IO.File]::WriteAllText($validatePath, $validateOrig)
}

& pwsh -NoProfile -File (Join-Path $RepoRoot "scripts/windows/shell-blank-race-ci-archive-proof-guard.ps1") | Out-Null
Write-ShellBlankRaceMutantResult -Name "x_archive_proof_drop_primary_message" -Phase "GREEN" -Pass ($LASTEXITCODE -eq 0)

$checksYamlPath = Join-Path $RepoRoot ".github/workflows/shell-blank-race-checks.yml"
$checksYamlOrig = [System.IO.File]::ReadAllText($checksYamlPath)
Write-Host "MUTANT-APPLY name=x_workflow_sets_newline_override"
try {
    $checksMut = $checksYamlOrig -replace '(?ms)(shell blank race contract tests\r?\n\s+shell: pwsh)', "shell blank race contract tests`n        env:`n          GCM_SHELL_RACE_NEWLINE_BASE_REF: HEAD`n        shell: pwsh"
    [System.IO.File]::WriteAllText($checksYamlPath, $checksMut)
    & pwsh -NoProfile -File (Join-Path $RepoRoot "scripts/windows/shell-blank-race-workflow-guard.ps1") | Out-Null
    Write-ShellBlankRaceMutantResult -Name "x_workflow_sets_newline_override" -Phase "RED" -Pass ($LASTEXITCODE -ne 0)
}
finally {
    [System.IO.File]::WriteAllText($checksYamlPath, $checksYamlOrig)
}

& pwsh -NoProfile -File (Join-Path $RepoRoot "scripts/windows/shell-blank-race-workflow-guard.ps1") | Out-Null
Write-ShellBlankRaceMutantResult -Name "x_workflow_sets_newline_override" -Phase "GREEN" -Pass ($LASTEXITCODE -eq 0)

Invoke-WithTempScriptMutant -Leaf "shell-blank-race-final-newline-check.ps1" -Name "x_newline_ci_base_ref_override" -ApplyMutant {
    param($text)
    $text -replace '(GCM_SHELL_RACE_NEWLINE_BASE_REF is not allowed in CI"\s*exit )1', '${1}0'
} -RedAssertion {
    param($dir)
    $scriptPath = Join-Path $dir "shell-blank-race-final-newline-check.ps1"
    $priorGa = $env:GITHUB_ACTIONS
    $priorBase = $env:GCM_SHELL_RACE_NEWLINE_BASE_REF
    $env:GITHUB_ACTIONS = "true"
    $env:GCM_SHELL_RACE_NEWLINE_BASE_REF = "HEAD~1"
    try {
        & pwsh -NoProfile -File $scriptPath | Out-Null
        return $LASTEXITCODE -eq 0
    }
    finally {
        $env:GITHUB_ACTIONS = $priorGa
        $env:GCM_SHELL_RACE_NEWLINE_BASE_REF = $priorBase
    }
} -GreenAssertion {
    (Invoke-ShellBlankRaceNewlineCheckInCiWithOverride -VarName "GCM_SHELL_RACE_NEWLINE_BASE_REF" -VarValue "HEAD~1") -ne 0
}

Invoke-WithTempScriptMutant -Leaf "shell-blank-race-final-newline-check.ps1" -Name "x_newline_ci_repo_override" -ApplyMutant {
    param($text)
    $text -replace '(GCM_SHELL_RACE_NEWLINE_REPO_ROOT is not allowed in CI"\s*exit )1', '${1}0'
} -RedAssertion {
    param($dir)
    $scriptPath = Join-Path $dir "shell-blank-race-final-newline-check.ps1"
    $priorGa = $env:GITHUB_ACTIONS
    $priorRepo = $env:GCM_SHELL_RACE_NEWLINE_REPO_ROOT
    $env:GITHUB_ACTIONS = "true"
    $env:GCM_SHELL_RACE_NEWLINE_REPO_ROOT = $RepoRoot
    try {
        & pwsh -NoProfile -File $scriptPath | Out-Null
        return ($LASTEXITCODE -eq 0)
    }
    finally {
        $env:GITHUB_ACTIONS = $priorGa
        $env:GCM_SHELL_RACE_NEWLINE_REPO_ROOT = $priorRepo
    }
} -GreenAssertion {
    (Invoke-ShellBlankRaceNewlineCheckInCiWithOverride -VarName "GCM_SHELL_RACE_NEWLINE_REPO_ROOT" -VarValue $RepoRoot) -ne 0
}

$filterPath = Join-Path $RepoRoot "scripts/windows/ci-shell-integration-filter.ps1"
$filterOrigText = [System.IO.File]::ReadAllText($filterPath)
Write-Host "MUTANT-APPLY name=x_ci_shell_drop_exit_capture"
try {
    $filterMut = $filterOrigText -replace '& dotnet @args \| Out-Host\s*\r?\n\s*return \[int\]\$LASTEXITCODE', "& dotnet @args`n    return `$LASTEXITCODE"
    [System.IO.File]::WriteAllText($filterPath, $filterMut)
    $contract = Invoke-ShellBlankRaceCiShellDotnetExitContract
    Write-ShellBlankRaceMutantResult -Name "x_ci_shell_drop_exit_capture" -Phase "RED" -Pass (-not $contract.ok)
}
finally {
    [System.IO.File]::WriteAllText($filterPath, $filterOrigText)
}

$contractGreen = Invoke-ShellBlankRaceCiShellDotnetExitContract
Write-ShellBlankRaceMutantResult -Name "x_ci_shell_drop_exit_capture" -Phase "GREEN" -Pass ($contractGreen.ok)

$ciShellPath = Join-Path $RepoRoot "scripts/windows/ci-shell.ps1"
$ciShellOrig = [System.IO.File]::ReadAllText($ciShellPath)
Write-Host "MUTANT-APPLY name=z_ci_shell_literal_run"
try {
    $ciMut = $ciShellOrig -replace 'Invoke-CiShellIntegrationTestRun -RepoRoot \$repoRoot', 'dotnet test tests/GameClub.Shell.Windows.IntegrationTests/GameClub.Shell.Windows.IntegrationTests.csproj -c Release -f net48 --no-build --filter "Category=WindowsShell"'
    [System.IO.File]::WriteAllText($ciShellPath, $ciMut)
    & pwsh -NoProfile -File (Join-Path $RepoRoot "scripts/windows/shell-blank-race-ci-shell-source-guard.ps1") | Out-Null
    Write-ShellBlankRaceMutantResult -Name "z_ci_shell_literal_run" -Phase "RED" -Pass ($LASTEXITCODE -ne 0)
}
finally {
    [System.IO.File]::WriteAllText($ciShellPath, $ciShellOrig)
}

& pwsh -NoProfile -File (Join-Path $RepoRoot "scripts/windows/shell-blank-race-ci-shell-source-guard.ps1") | Out-Null
Write-ShellBlankRaceMutantResult -Name "z_ci_shell_literal_run" -Phase "GREEN" -Pass ($LASTEXITCODE -eq 0)

$ciYamlPath = Join-Path $RepoRoot ".github/workflows/ci.yml"
$ciYamlOrig = [System.IO.File]::ReadAllText($ciYamlPath)
$ciYamlOrigHash = (Get-FileHash -Algorithm SHA256 -Path $ciYamlPath).Hash
$checksYamlOrigHash = (Get-FileHash -Algorithm SHA256 -Path $checksYamlPath).Hash

function Invoke-ShellBlankRaceProbePolicyMutant {
    param(
        [string] $Name,
        [string] $TargetPath,
        [string] $OriginalText,
        [string] $MutatedText,
        [string] $GreenHash
    )

    Write-Host "MUTANT-APPLY name=$Name"
    try {
        if ($MutatedText -eq $OriginalText) {
            throw "mutant $Name produced no blob change"
        }

        [System.IO.File]::WriteAllText($TargetPath, $MutatedText)
        $applied = ((Get-FileHash -Algorithm SHA256 -Path $TargetPath).Hash -ne $GreenHash)
        Write-Host "MUTANT-BLOB name=$Name applied=$applied"
        $out = & pwsh -NoProfile -File (Join-Path $RepoRoot "scripts/windows/shell-blank-race-ci-probe-policy-guard.ps1") 2>&1 | Out-String
        $rc = $LASTEXITCODE
        $killed = $applied -and ($rc -ne 0) -and ($out -match "::error::")
        Write-Host "MUTANT-ASSERT name=$Name rc=$rc"
        if ($out -match "::error::[^\r\n]+") {
            Write-Host ("MUTANT-ERROR name=$Name line=" + ($Matches[0]))
        }
        Write-ShellBlankRaceMutantResult -Name $Name -Phase "RED" -Pass $killed
    }
    finally {
        [System.IO.File]::WriteAllText($TargetPath, $OriginalText)
    }

    & pwsh -NoProfile -File (Join-Path $RepoRoot "scripts/windows/shell-blank-race-ci-probe-policy-guard.ps1") | Out-Null
    Write-ShellBlankRaceMutantResult -Name $Name -Phase "GREEN" -Pass ($LASTEXITCODE -eq 0)
}

# T008: move exclusion from linux test net10 into windows job (string still present → flat guard survives until GREEN).
# r17: ubuntu filter also excludes MutantRed (merged from main 2c31f0b6).
$linuxProbeFilterExact = 'Category!=LiveCheckpointServer&Category!=PcInternetFirewall&Category!=ShellBlankRaceCiMetadataProbe&Category!=MutantRed'
$linuxProbeFilterWithoutShellBlank = 'Category!=LiveCheckpointServer&Category!=PcInternetFirewall&Category!=MutantRed'
$movedFilterMut = $ciYamlOrig.Replace(
    $linuxProbeFilterExact,
    $linuxProbeFilterWithoutShellBlank)
$movedFilterMut = $movedFilterMut.Replace(
    "      - name: windows shell integration`n        shell: pwsh`n        run: ./scripts/windows/ci-shell.ps1",
    "      - name: windows shell integration`n        shell: pwsh`n        run: ./scripts/windows/ci-shell.ps1 --filter Category!=ShellBlankRaceCiMetadataProbe")
Invoke-ShellBlankRaceProbePolicyMutant -Name "z_probe_filter_moved_to_other_job" `
    -TargetPath $ciYamlPath -OriginalText $ciYamlOrig -MutatedText $movedFilterMut -GreenHash $ciYamlOrigHash

# T008: conditional test net10 step.
$wrongCondMut = $ciYamlOrig.Replace(
    "      - name: test net10`n        run: |",
    "      - name: test net10`n        if: false`n        run: |")
Invoke-ShellBlankRaceProbePolicyMutant -Name "z_probe_step_wrong_condition" `
    -TargetPath $ciYamlPath -OriginalText $ciYamlOrig -MutatedText $wrongCondMut -GreenHash $ciYamlOrigHash

# T018: drop ShellBlankRaceCiMetadataProbe exclusion (keep MutantRed).
$removedFilterMut = $ciYamlOrig.Replace(
    $linuxProbeFilterExact,
    $linuxProbeFilterWithoutShellBlank)
Invoke-ShellBlankRaceProbePolicyMutant -Name "z_probe_filter_removed" `
    -TargetPath $ciYamlPath -OriginalText $ciYamlOrig -MutatedText $removedFilterMut -GreenHash $ciYamlOrigHash

# R-A3 / T023: filter only in a shell comment (substring survivors). Must match exactly once vs main+r16 filter.
$linuxDotnetTestLine = 'dotnet test GameClub.linux.slnf -c Release -f net10.0 --no-restore --nologo -m:1 --filter "' + $linuxProbeFilterExact + '" 2>&1 | tee /tmp/linux-net10-test.log'
if (([regex]::Matches($ciYamlOrig, [regex]::Escape($linuxDotnetTestLine))).Count -ne 1) {
    throw "z_probe_filter_in_comment_only preflight: linux test filter line matchCount!=1"
}
$commentOnlyMut = $ciYamlOrig.Replace(
    $linuxDotnetTestLine,
    @"
# Category!=ShellBlankRaceCiMetadataProbe (comment only; not on the command)
          dotnet test GameClub.linux.slnf -c Release -f net10.0 --no-restore --nologo -m:1 --filter "$linuxProbeFilterWithoutShellBlank" 2>&1 | tee /tmp/linux-net10-test.log
"@)
Invoke-ShellBlankRaceProbePolicyMutant -Name "z_probe_filter_in_comment_only" `
    -TargetPath $ciYamlPath -OriginalText $ciYamlOrig -MutatedText $commentOnlyMut -GreenHash $ciYamlOrigHash

# T018: continue-on-error on linux test net10.
$continueMut = $ciYamlOrig.Replace(
    "      - name: test net10`n        run: |",
    "      - name: test net10`n        continue-on-error: true`n        run: |")
Invoke-ShellBlankRaceProbePolicyMutant -Name "z_probe_step_continue_on_error" `
    -TargetPath $ciYamlPath -OriginalText $ciYamlOrig -MutatedText $continueMut -GreenHash $ciYamlOrigHash

# T008: move metadata probe out of windows archive proof into static checks.
$checksMovedMut = $checksYamlOrig -replace '(?ms)\s*- name: ci-shell metadata probe \(windows\)\r?\n\s*run: dotnet test tests/GameClub\.Shell\.Tests/GameClub\.Shell\.Tests\.csproj -c Release -f net10\.0 --no-restore --nologo --filter FullyQualifiedName~ci_shell_integration_filter_metadata_probe\r?\n', "`n"
$checksMovedMut = $checksMovedMut.Replace(
    "      - name: shell blank race contract tests`n        shell: pwsh",
    "      - name: ci-shell metadata probe (windows)`n        run: dotnet test tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj -c Release -f net10.0 --no-restore --nologo --filter FullyQualifiedName~ci_shell_integration_filter_metadata_probe`n`n      - name: shell blank race contract tests`n        shell: pwsh")
Invoke-ShellBlankRaceProbePolicyMutant -Name "z_checks_probe_moved_to_other_job" `
    -TargetPath $checksYamlPath -OriginalText $checksYamlOrig -MutatedText $checksMovedMut -GreenHash $checksYamlOrigHash

# R-B1: reintroduce system pip install (must kill pyyaml-install-guard).
$systemPipMut = [regex]::Replace(
    $checksYamlOrig,
    '(?ms)- name: install pinned PyYAML for probe-policy guard\r?\n\s*run: \|\r?\n(?:\s+.*\r?\n)+?',
    "- name: install pinned PyYAML for probe-policy guard`n        run: python3 -m pip install --require-hashes -r scripts/windows/shell-blank-race-pyyaml-requirements.txt`n")
Write-Host "MUTANT-APPLY name=z_pyyaml_system_pip_reintroduced"
try {
    if ($systemPipMut -eq $checksYamlOrig) { throw "mutant z_pyyaml_system_pip_reintroduced produced no blob change" }
    [System.IO.File]::WriteAllText($checksYamlPath, $systemPipMut)
    $mutHash = (Get-FileHash -Algorithm SHA256 -Path $checksYamlPath).Hash
    Write-Host "MUTANT-BLOB name=z_pyyaml_system_pip_reintroduced applied=$($mutHash -ne $checksYamlOrigHash) green_sha=$checksYamlOrigHash mut_sha=$mutHash"
    $out = & pwsh -NoProfile -File (Join-Path $RepoRoot "scripts/windows/shell-blank-race-pyyaml-install-guard.ps1") 2>&1 | Out-String
    $rc = $LASTEXITCODE
    Write-Host "MUTANT-ASSERT-TEXT name=z_pyyaml_system_pip_reintroduced text=$(($out -split "`n" | Where-Object { $_ -match '::error::' } | Select-Object -First 1))"
    Write-ShellBlankRaceMutantResult -Name "z_pyyaml_system_pip_reintroduced" -Phase "RED" -Pass (($mutHash -ne $checksYamlOrigHash) -and ($rc -ne 0) -and ($out -match "::error::"))
}
finally {
    [System.IO.File]::WriteAllText($checksYamlPath, $checksYamlOrig)
}
& pwsh -NoProfile -File (Join-Path $RepoRoot "scripts/windows/shell-blank-race-pyyaml-install-guard.ps1") | Out-Null
Write-ShellBlankRaceMutantResult -Name "z_pyyaml_system_pip_reintroduced" -Phase "GREEN" -Pass ($LASTEXITCODE -eq 0)

$raceYamlPath = Join-Path $RepoRoot ".github/workflows/shell-blank-race.yml"
$raceYamlOrig = [System.IO.File]::ReadAllText($raceYamlPath)
$raceYamlOrigHash = (Get-FileHash -Algorithm SHA256 -Path $raceYamlPath).Hash
$raceDropMut = [regex]::Replace(
    $raceYamlOrig,
    '(?ms)\s*- name: install pinned PyYAML for probe-policy guard\r?\n\s*run: \|\r?\n(?:\s+.*\r?\n)+?',
    "`n")
Write-Host "MUTANT-APPLY name=z_pyyaml_validate_install_removed"
try {
    if ($raceDropMut -eq $raceYamlOrig) { throw "mutant z_pyyaml_validate_install_removed produced no blob change" }
    [System.IO.File]::WriteAllText($raceYamlPath, $raceDropMut)
    $mutHash = (Get-FileHash -Algorithm SHA256 -Path $raceYamlPath).Hash
    Write-Host "MUTANT-BLOB name=z_pyyaml_validate_install_removed applied=$($mutHash -ne $raceYamlOrigHash) green_sha=$raceYamlOrigHash mut_sha=$mutHash"
    $out = & pwsh -NoProfile -File (Join-Path $RepoRoot "scripts/windows/shell-blank-race-pyyaml-install-guard.ps1") 2>&1 | Out-String
    $rc = $LASTEXITCODE
    Write-Host "MUTANT-ASSERT-TEXT name=z_pyyaml_validate_install_removed text=$(($out -split "`n" | Where-Object { $_ -match '::error::' } | Select-Object -First 1))"
    Write-ShellBlankRaceMutantResult -Name "z_pyyaml_validate_install_removed" -Phase "RED" -Pass (($mutHash -ne $raceYamlOrigHash) -and ($rc -ne 0) -and ($out -match "::error::"))
}
finally {
    [System.IO.File]::WriteAllText($raceYamlPath, $raceYamlOrig)
}
& pwsh -NoProfile -File (Join-Path $RepoRoot "scripts/windows/shell-blank-race-pyyaml-install-guard.ps1") | Out-Null
Write-ShellBlankRaceMutantResult -Name "z_pyyaml_validate_install_removed" -Phase "GREEN" -Pass ($LASTEXITCODE -eq 0)

# S-A1 / A-1: gate survivors B1-G1, B1-G2, B1-G3, B1-G5 (checks job).
$venvLine = "python3 -m venv .venv-shell-blank-pyyaml"
$pinLine = ".venv-shell-blank-pyyaml/bin/python -m pip install --require-hashes -r scripts/windows/shell-blank-race-pyyaml-requirements.txt"
$gpLine = 'echo "$PWD/.venv-shell-blank-pyyaml/bin" >> "$GITHUB_PATH"'
$upgradeLine = ".venv-shell-blank-pyyaml/bin/python -m pip install --upgrade pip"

function Invoke-ShellBlankRacePyyamlInstallMutant {
    param(
        [Parameter(Mandatory = $true)][string] $Name,
        [Parameter(Mandatory = $true)][string] $MutatedText
    )
    Write-Host "MUTANT-APPLY name=$Name"
    try {
        if ($MutatedText -eq $checksYamlOrig) { throw "mutant $Name produced no blob change" }
        [System.IO.File]::WriteAllText($checksYamlPath, $MutatedText)
        $mutHash = (Get-FileHash -Algorithm SHA256 -Path $checksYamlPath).Hash
        Write-Host "MUTANT-BLOB name=$Name applied=$($mutHash -ne $checksYamlOrigHash) green_sha=$checksYamlOrigHash mut_sha=$mutHash"
        $out = & pwsh -NoProfile -File (Join-Path $RepoRoot "scripts/windows/shell-blank-race-pyyaml-install-guard.ps1") 2>&1 | Out-String
        $rc = $LASTEXITCODE
        Write-Host "MUTANT-ASSERT-TEXT name=$Name text=$(($out -split "`n" | Where-Object { $_ -match '::error::' } | Select-Object -First 1))"
        Write-ShellBlankRaceMutantResult -Name $Name -Phase "RED" -Pass (($mutHash -ne $checksYamlOrigHash) -and ($rc -ne 0) -and ($out -match "::error::"))
    }
    finally {
        [System.IO.File]::WriteAllText($checksYamlPath, $checksYamlOrig)
    }
    & pwsh -NoProfile -File (Join-Path $RepoRoot "scripts/windows/shell-blank-race-pyyaml-install-guard.ps1") | Out-Null
    Write-ShellBlankRaceMutantResult -Name $Name -Phase "GREEN" -Pass ($LASTEXITCODE -eq 0)
}

$g1Mut = $checksYamlOrig.Replace(
    "$venvLine`n          $upgradeLine`n          $pinLine",
    "# python3 -m venv (disabled)`n          pip3 install --break-system-packages --require-hashes -r scripts/windows/shell-blank-race-pyyaml-requirements.txt  # pip install --require-hashes")
Invoke-ShellBlankRacePyyamlInstallMutant -Name "z_pyyaml_b1_g1_venv_comment_pip3_break" -MutatedText $g1Mut

$g2Mut = $checksYamlOrig.Replace(
    $pinLine,
    "$pinLine`n          sudo python3 -m pip install --break-system-packages --require-hashes -r scripts/windows/shell-blank-race-pyyaml-requirements.txt")
Invoke-ShellBlankRacePyyamlInstallMutant -Name "z_pyyaml_b1_g2_sudo_break_system_packages" -MutatedText $g2Mut

$g3Mut = $checksYamlOrig.Replace("`n          $gpLine", "")
Invoke-ShellBlankRacePyyamlInstallMutant -Name "z_pyyaml_b1_g3_github_path_removed" -MutatedText $g3Mut

$g5Mut = $checksYamlOrig.Replace($pinLine, "$pinLine --break-system-packages")
Invoke-ShellBlankRacePyyamlInstallMutant -Name "z_pyyaml_b1_g5_break_on_venv_pin" -MutatedText $g5Mut

# S-R4-A2 / A-2: C7-C11 survivors in BOTH jobs (gate-mutants-r4-guards.py.txt anchors).
function Invoke-ShellBlankRacePyyamlInstallMutantOnFile {
    param(
        [Parameter(Mandatory = $true)][string] $Name,
        [Parameter(Mandatory = $true)][string] $TargetPath,
        [Parameter(Mandatory = $true)][string] $OriginalText,
        [Parameter(Mandatory = $true)][string] $GreenHash,
        [Parameter(Mandatory = $true)][string] $MutatedText
    )
    Write-Host "MUTANT-APPLY name=$Name"
    try {
        if ($MutatedText -eq $OriginalText) { throw "mutant $Name produced no blob change" }
        [System.IO.File]::WriteAllText($TargetPath, $MutatedText)
        $mutHash = (Get-FileHash -Algorithm SHA256 -Path $TargetPath).Hash
        Write-Host "MUTANT-BLOB name=$Name applied=$($mutHash -ne $GreenHash) green_sha=$GreenHash mut_sha=$mutHash"
        $out = & pwsh -NoProfile -File (Join-Path $RepoRoot "scripts/windows/shell-blank-race-pyyaml-install-guard.ps1") 2>&1 | Out-String
        $rc = $LASTEXITCODE
        Write-Host "MUTANT-ASSERT-TEXT name=$Name text=$(($out -split "`n" | Where-Object { $_ -match '::error::' } | Select-Object -First 1))"
        Write-ShellBlankRaceMutantResult -Name $Name -Phase "RED" -Pass (($mutHash -ne $GreenHash) -and ($rc -ne 0) -and ($out -match "::error::"))
    }
    finally {
        [System.IO.File]::WriteAllText($TargetPath, $OriginalText)
    }
    & pwsh -NoProfile -File (Join-Path $RepoRoot "scripts/windows/shell-blank-race-pyyaml-install-guard.ps1") | Out-Null
    Write-ShellBlankRaceMutantResult -Name $Name -Phase "GREEN" -Pass ($LASTEXITCODE -eq 0)
}

# raceYamlPath / raceYamlOrig / raceYamlOrigHash already defined above for validate_install_removed.
$reqRel = "scripts/windows/shell-blank-race-pyyaml-requirements.txt"
foreach ($job in @(
        @{ Tag = "checks"; Path = $checksYamlPath; Orig = $checksYamlOrig; Hash = $checksYamlOrigHash },
        @{ Tag = "validate"; Path = $raceYamlPath; Orig = $raceYamlOrig; Hash = $raceYamlOrigHash }
    )) {
    $c7 = $job.Orig.Replace(
        $pinLine,
        "$pinLine`n          echo '#'; sudo python3 -m pip install --break-system-packages --require-hashes -r $reqRel")
    Invoke-ShellBlankRacePyyamlInstallMutantOnFile -Name "z_pyyaml_single_quote_hash_hides_sudo_break_$($job.Tag)" `
        -TargetPath $job.Path -OriginalText $job.Orig -GreenHash $job.Hash -MutatedText $c7

    $c8 = $job.Orig.Replace($pinLine, "$pinLine`n          sudo pip install PyYAML==6.0.2")
    Invoke-ShellBlankRacePyyamlInstallMutantOnFile -Name "z_pyyaml_extra_sudo_pip_install_pyyaml_$($job.Tag)" `
        -TargetPath $job.Path -OriginalText $job.Orig -GreenHash $job.Hash -MutatedText $c8

    $c9 = $job.Orig.Replace($pinLine, "$pinLine`n          pip3 install pyyaml")
    Invoke-ShellBlankRacePyyamlInstallMutantOnFile -Name "z_pyyaml_extra_pip3_install_pyyaml_$($job.Tag)" `
        -TargetPath $job.Path -OriginalText $job.Orig -GreenHash $job.Hash -MutatedText $c9

    $c10 = $job.Orig.Replace(
        $pinLine,
        "$pinLine`n          echo 'step # 2'; pip3 install --break-system-packages --require-hashes -r $reqRel")
    Invoke-ShellBlankRacePyyamlInstallMutantOnFile -Name "z_pyyaml_single_quote_hash_hides_pip3_break_$($job.Tag)" `
        -TargetPath $job.Path -OriginalText $job.Orig -GreenHash $job.Hash -MutatedText $c10

    $c11 = $job.Orig.Replace($pinLine, "$pinLine`n          python3 -m pip install pyyaml")
    Invoke-ShellBlankRacePyyamlInstallMutantOnFile -Name "z_pyyaml_extra_system_python_pip_install_$($job.Tag)" `
        -TargetPath $job.Path -OriginalText $job.Orig -GreenHash $job.Hash -MutatedText $c11

    # stage3-r5 B-2 / GX1-GX5 + pip3.x / python3.x / abs -mpip (gate-guard-extras-r4-GX.py.txt anchors).
    $gx1 = $job.Orig.Replace($pinLine, "$pinLine`n          echo step#2; sudo pip install PyYAML==6.0.2")
    Invoke-ShellBlankRacePyyamlInstallMutantOnFile -Name "z_pyyaml_midword_hash_hides_sudo_pip_$($job.Tag)" `
        -TargetPath $job.Path -OriginalText $job.Orig -GreenHash $job.Hash -MutatedText $gx1

    $gx2 = $job.Orig.Replace($pinLine, "$pinLine`n          /usr/bin/pip3 install pyyaml")
    Invoke-ShellBlankRacePyyamlInstallMutantOnFile -Name "z_pyyaml_abs_usr_bin_pip3_install_$($job.Tag)" `
        -TargetPath $job.Path -OriginalText $job.Orig -GreenHash $job.Hash -MutatedText $gx2

    $gx3 = $job.Orig.Replace($pinLine, "$pinLine`n          /usr/bin/pip install pyyaml")
    Invoke-ShellBlankRacePyyamlInstallMutantOnFile -Name "z_pyyaml_abs_usr_bin_pip_install_$($job.Tag)" `
        -TargetPath $job.Path -OriginalText $job.Orig -GreenHash $job.Hash -MutatedText $gx3

    $pip311 = $job.Orig.Replace($pinLine, "$pinLine`n          pip3.11 install pyyaml")
    Invoke-ShellBlankRacePyyamlInstallMutantOnFile -Name "z_pyyaml_pip3_11_install_$($job.Tag)" `
        -TargetPath $job.Path -OriginalText $job.Orig -GreenHash $job.Hash -MutatedText $pip311

    $gx4 = $job.Orig.Replace($pinLine, "$pinLine`n          pip3.12 install pyyaml")
    Invoke-ShellBlankRacePyyamlInstallMutantOnFile -Name "z_pyyaml_pip3_12_install_$($job.Tag)" `
        -TargetPath $job.Path -OriginalText $job.Orig -GreenHash $job.Hash -MutatedText $gx4

    $gx5 = $job.Orig.Replace($pinLine, "$pinLine`n          python3 -mpip install pyyaml")
    Invoke-ShellBlankRacePyyamlInstallMutantOnFile -Name "z_pyyaml_python3_mpip_nospace_install_$($job.Tag)" `
        -TargetPath $job.Path -OriginalText $job.Orig -GreenHash $job.Hash -MutatedText $gx5

    $py311 = $job.Orig.Replace($pinLine, "$pinLine`n          python3.11 -m pip install pyyaml")
    Invoke-ShellBlankRacePyyamlInstallMutantOnFile -Name "z_pyyaml_python3x_m_pip_install_$($job.Tag)" `
        -TargetPath $job.Path -OriginalText $job.Orig -GreenHash $job.Hash -MutatedText $py311

    $absMpip = $job.Orig.Replace($pinLine, "$pinLine`n          /usr/bin/python3 -mpip install pyyaml")
    Invoke-ShellBlankRacePyyamlInstallMutantOnFile -Name "z_pyyaml_abs_python3_mpip_nospace_install_$($job.Tag)" `
        -TargetPath $job.Path -OriginalText $job.Orig -GreenHash $job.Hash -MutatedText $absMpip

    # stage3-r6 B-2R: option tokens between pip invocation and install (gate opt-between rows 1-7 + extras 8-14).
    $opt1 = $job.Orig.Replace($pinLine, "$pinLine`n          pip3 --quiet install pyyaml")
    Invoke-ShellBlankRacePyyamlInstallMutantOnFile -Name "z_pyyaml_opt_pip3_long_quiet_install_$($job.Tag)" `
        -TargetPath $job.Path -OriginalText $job.Orig -GreenHash $job.Hash -MutatedText $opt1

    $opt2 = $job.Orig.Replace($pinLine, "$pinLine`n          pip3 -q install pyyaml")
    Invoke-ShellBlankRacePyyamlInstallMutantOnFile -Name "z_pyyaml_opt_pip3_short_q_install_$($job.Tag)" `
        -TargetPath $job.Path -OriginalText $job.Orig -GreenHash $job.Hash -MutatedText $opt2

    $opt3 = $job.Orig.Replace($pinLine, "$pinLine`n          sudo pip -q install pyyaml")
    Invoke-ShellBlankRacePyyamlInstallMutantOnFile -Name "z_pyyaml_opt_sudo_pip_short_q_install_$($job.Tag)" `
        -TargetPath $job.Path -OriginalText $job.Orig -GreenHash $job.Hash -MutatedText $opt3

    $opt4 = $job.Orig.Replace($pinLine, "$pinLine`n          pip --no-cache-dir install pyyaml")
    Invoke-ShellBlankRacePyyamlInstallMutantOnFile -Name "z_pyyaml_opt_pip_no_cache_dir_install_$($job.Tag)" `
        -TargetPath $job.Path -OriginalText $job.Orig -GreenHash $job.Hash -MutatedText $opt4

    $opt5 = $job.Orig.Replace($pinLine, "$pinLine`n          python3 -m pip --quiet install pyyaml")
    Invoke-ShellBlankRacePyyamlInstallMutantOnFile -Name "z_pyyaml_opt_python3_m_pip_quiet_install_$($job.Tag)" `
        -TargetPath $job.Path -OriginalText $job.Orig -GreenHash $job.Hash -MutatedText $opt5

    $opt6 = $job.Orig.Replace($pinLine, "$pinLine`n          python3.11 -m pip -q install pyyaml")
    Invoke-ShellBlankRacePyyamlInstallMutantOnFile -Name "z_pyyaml_opt_python3x_m_pip_q_install_$($job.Tag)" `
        -TargetPath $job.Path -OriginalText $job.Orig -GreenHash $job.Hash -MutatedText $opt6

    $opt7 = $job.Orig.Replace($pinLine, "$pinLine`n          /usr/bin/pip3 -q install pyyaml")
    Invoke-ShellBlankRacePyyamlInstallMutantOnFile -Name "z_pyyaml_opt_abs_pip3_q_install_$($job.Tag)" `
        -TargetPath $job.Path -OriginalText $job.Orig -GreenHash $job.Hash -MutatedText $opt7

    $opt8 = $job.Orig.Replace($pinLine, "$pinLine`n          pip3.11 -q install pyyaml")
    Invoke-ShellBlankRacePyyamlInstallMutantOnFile -Name "z_pyyaml_opt_pip3_11_q_install_$($job.Tag)" `
        -TargetPath $job.Path -OriginalText $job.Orig -GreenHash $job.Hash -MutatedText $opt8

    $opt9 = $job.Orig.Replace($pinLine, "$pinLine`n          python3 -mpip -q install pyyaml")
    Invoke-ShellBlankRacePyyamlInstallMutantOnFile -Name "z_pyyaml_opt_python3_mpip_nospace_q_install_$($job.Tag)" `
        -TargetPath $job.Path -OriginalText $job.Orig -GreenHash $job.Hash -MutatedText $opt9

    $opt10 = $job.Orig.Replace($pinLine, "$pinLine`n          /usr/bin/python3.12 -mpip --quiet install pyyaml")
    Invoke-ShellBlankRacePyyamlInstallMutantOnFile -Name "z_pyyaml_opt_abs_python3x_mpip_quiet_install_$($job.Tag)" `
        -TargetPath $job.Path -OriginalText $job.Orig -GreenHash $job.Hash -MutatedText $opt10

    $opt11 = $job.Orig.Replace($pinLine, "$pinLine`n          pip3 --index-url https://example.invalid/simple install pyyaml")
    Invoke-ShellBlankRacePyyamlInstallMutantOnFile -Name "z_pyyaml_opt_pip3_index_url_value_install_$($job.Tag)" `
        -TargetPath $job.Path -OriginalText $job.Orig -GreenHash $job.Hash -MutatedText $opt11

    $opt12 = $job.Orig.Replace($pinLine, "$pinLine`n          sudo -H /usr/local/bin/pip3.11 --disable-pip-version-check install pyyaml")
    Invoke-ShellBlankRacePyyamlInstallMutantOnFile -Name "z_pyyaml_opt_sudo_H_abs_pip3_11_option_install_$($job.Tag)" `
        -TargetPath $job.Path -OriginalText $job.Orig -GreenHash $job.Hash -MutatedText $opt12

    $opt13 = $job.Orig.Replace($pinLine, "$pinLine`n          python -m pip -q install pyyaml")
    Invoke-ShellBlankRacePyyamlInstallMutantOnFile -Name "z_pyyaml_opt_python_m_pip_q_install_$($job.Tag)" `
        -TargetPath $job.Path -OriginalText $job.Orig -GreenHash $job.Hash -MutatedText $opt13

    $opt14 = $job.Orig.Replace($pinLine, "$pinLine`n          pip3 --isolated -q install pyyaml")
    Invoke-ShellBlankRacePyyamlInstallMutantOnFile -Name "z_pyyaml_opt_pip3_two_options_install_$($job.Tag)" `
        -TargetPath $job.Path -OriginalText $job.Orig -GreenHash $job.Hash -MutatedText $opt14
}

Write-Host "MUTANT-APPLY name=z_probe_excluded_on_windows_checks"
try {
    $checksMut = $checksYamlOrig -replace '(ci_shell_integration_filter_metadata_probe)', 'Category!=ShellBlankRaceCiMetadataProbe&$1'
    [System.IO.File]::WriteAllText($checksYamlPath, $checksMut)
    $applied = ((Get-FileHash -Algorithm SHA256 -Path $checksYamlPath).Hash -ne $checksYamlOrigHash)
    Write-Host "MUTANT-BLOB name=z_probe_excluded_on_windows_checks applied=$applied"
    & pwsh -NoProfile -File (Join-Path $RepoRoot "scripts/windows/shell-blank-race-ci-probe-policy-guard.ps1") | Out-Null
    Write-ShellBlankRaceMutantResult -Name "z_probe_excluded_on_windows_checks" -Phase "RED" -Pass ($LASTEXITCODE -ne 0)
}
finally {
    [System.IO.File]::WriteAllText($checksYamlPath, $checksYamlOrig)
}

& pwsh -NoProfile -File (Join-Path $RepoRoot "scripts/windows/shell-blank-race-ci-probe-policy-guard.ps1") | Out-Null
Write-ShellBlankRaceMutantResult -Name "z_probe_excluded_on_windows_checks" -Phase "GREEN" -Pass ($LASTEXITCODE -eq 0)

Write-Host "MUTANT-APPLY name=y_proof_trx_note_off"
try {
    $validateMut = $validateOrig -replace '(?ms)if \(\$noteHaystack -notmatch ''SHELL-BLANK-RACE-ARTIFACT-NOTE:''\) \{.*?\}\s*', ''
    [System.IO.File]::WriteAllText($validatePath, $validateMut)
    & pwsh -NoProfile -File (Join-Path $RepoRoot "scripts/windows/shell-blank-race-ci-archive-proof-guard.ps1") | Out-Null
    Write-ShellBlankRaceMutantResult -Name "y_proof_trx_note_off" -Phase "RED" -Pass ($LASTEXITCODE -ne 0)
}
finally {
    [System.IO.File]::WriteAllText($validatePath, $validateOrig)
}

& pwsh -NoProfile -File (Join-Path $RepoRoot "scripts/windows/shell-blank-race-ci-archive-proof-guard.ps1") | Out-Null
Write-ShellBlankRaceMutantResult -Name "y_proof_trx_note_off" -Phase "GREEN" -Pass ($LASTEXITCODE -eq 0)

$listProofHitSynthetic = [ordered]@{
    ok     = $true
    names  = @(
        "GameClub.Shell.Windows.IntegrationTests.Wpf.ShellBlankRaceCiProofTests.shell_blank_race_ci_proof_primary_assert_with_archive_note",
        "GameClub.Shell.Windows.IntegrationTests.Wpf.ShellPanelNavigationFailureTests.shell_blank_race_ci_archive_only_emits_infra_marker_without_failing_vstest"
    )
    filter = "Category=WindowsShell&Category!=ShellBlankRaceCiProof"
}

Write-Host "MUTANT-APPLY name=z_listonly_validation_off"
try {
    $filterMut = $filterOrigText -replace '(?ms)\s*\$proofHits = @\(\$ListResult\.names \| Where-Object \{ \$_ -match \$proofNeedle \}\)\s*if \(\$proofHits\.Count -gt 0\) \{[^\}]+\}\s*', ''
    [System.IO.File]::WriteAllText($filterPath, $filterMut)
    . (Join-Path $RepoRoot "scripts/windows/ci-shell-integration-filter.ps1")
    $v = Test-CiShellIntegrationFilterListResult -ListResult $listProofHitSynthetic
    Write-ShellBlankRaceMutantResult -Name "z_listonly_validation_off" -Phase "RED" -Pass $v.pass
}
finally {
    [System.IO.File]::WriteAllText($filterPath, $filterOrigText)
}

. (Join-Path $RepoRoot "scripts/windows/ci-shell-integration-filter.ps1")
$vGreen = Test-CiShellIntegrationFilterListResult -ListResult $listProofHitSynthetic
Write-ShellBlankRaceMutantResult -Name "z_listonly_validation_off" -Phase "GREEN" -Pass (-not $vGreen.pass)

Write-Host "MUTANT-APPLY name=z_windows_listonly_step_removed"
try {
    $checksMut = $checksYamlOrig -replace '(?ms)\s*- name: ci-shell list-tests guard\r?\n\s*shell: pwsh\r?\n\s*run: \./scripts/windows/ci-shell\.ps1 -ListTestsOnly\r?\n', "`n"
    [System.IO.File]::WriteAllText($checksYamlPath, $checksMut)
    & pwsh -NoProfile -File (Join-Path $RepoRoot "scripts/windows/shell-blank-race-workflow-guard.ps1") | Out-Null
    Write-ShellBlankRaceMutantResult -Name "z_windows_listonly_step_removed" -Phase "RED" -Pass ($LASTEXITCODE -ne 0)
}
finally {
    [System.IO.File]::WriteAllText($checksYamlPath, $checksYamlOrig)
}

& pwsh -NoProfile -File (Join-Path $RepoRoot "scripts/windows/shell-blank-race-workflow-guard.ps1") | Out-Null
Write-ShellBlankRaceMutantResult -Name "z_windows_listonly_step_removed" -Phase "GREEN" -Pass ($LASTEXITCODE -eq 0)

Write-Host "MUTANT-APPLY name=z_pr_paths_drop_ci_shell"
try {
    $checksMut = $checksYamlOrig -replace '\s*- "scripts/windows/ci-shell\.ps1"\r?\n', "`n"
    [System.IO.File]::WriteAllText($checksYamlPath, $checksMut)
    & pwsh -NoProfile -File (Join-Path $RepoRoot "scripts/windows/shell-blank-race-pr-paths-guard.ps1") | Out-Null
    Write-ShellBlankRaceMutantResult -Name "z_pr_paths_drop_ci_shell" -Phase "RED" -Pass ($LASTEXITCODE -ne 0)
}
finally {
    [System.IO.File]::WriteAllText($checksYamlPath, $checksYamlOrig)
}

& pwsh -NoProfile -File (Join-Path $RepoRoot "scripts/windows/shell-blank-race-pr-paths-guard.ps1") | Out-Null
Write-ShellBlankRaceMutantResult -Name "z_pr_paths_drop_ci_shell" -Phase "GREEN" -Pass ($LASTEXITCODE -eq 0)

Write-Host "MUTANT-APPLY name=x_force_before_dir_check"
try {
    $proofMut = $proofClassOrig -replace '(?ms)if \(!string\.IsNullOrWhiteSpace\(testForce\)\)\s*\{\s*var destRoot = Environment\.GetEnvironmentVariable\("GCM_SHELL_BLANK_RACE_ARTIFACT_DIR"\);\s*if \(string\.IsNullOrWhiteSpace\(destRoot\)\)\s*\{\s*return null;\s*\}\s*return testForce;\s*\}', 'if (!string.IsNullOrWhiteSpace(testForce)) { return testForce; }'
    [System.IO.File]::WriteAllText($proofClassPath, $proofMut)
    & pwsh -NoProfile -File (Join-Path $RepoRoot "scripts/windows/shell-blank-race-archive-force-guard.ps1") | Out-Null
    Write-ShellBlankRaceMutantResult -Name "x_force_before_dir_check" -Phase "RED" -Pass ($LASTEXITCODE -ne 0)
}
finally {
    [System.IO.File]::WriteAllText($proofClassPath, $proofClassOrig)
}

& pwsh -NoProfile -File (Join-Path $RepoRoot "scripts/windows/shell-blank-race-archive-force-guard.ps1") | Out-Null
Write-ShellBlankRaceMutantResult -Name "x_force_before_dir_check" -Phase "GREEN" -Pass ($LASTEXITCODE -eq 0)

Write-Host "MUTANT-APPLY name=z_proof_class_base_inherits"
try {
    $proofMut = $proofClassOrig -replace '\[Trait\("Category", "ShellBlankRaceCiProof"\)\]\s*\r?\npublic sealed class ShellBlankRaceCiProofTests', @'
[Trait("Category", "WindowsShell")]
public class ShellBlankRaceCiProofWindowsShellBase
{
}

public sealed class ShellBlankRaceCiProofTests : ShellBlankRaceCiProofWindowsShellBase
'@
    [System.IO.File]::WriteAllText($proofClassPath, $proofMut)
    Write-ShellBlankRaceMutantResult -Name "z_proof_class_base_inherits" -Phase "RED" -Pass ((Invoke-ShellBlankRaceCiFilterGuardAfterIntegrationBuild) -ne 0)
}
finally {
    [System.IO.File]::WriteAllText($proofClassPath, $proofClassOrig)
}

Write-ShellBlankRaceMutantResult -Name "z_proof_class_base_inherits" -Phase "GREEN" -Pass ((Invoke-ShellBlankRaceCiFilterGuardAfterIntegrationBuild) -eq 0)

Write-Host "MUTANT-APPLY name=z_wf_newline_param_override"
try {
    $checksMut = $checksYamlOrig -replace '(shell-blank-race-final-newline-check\.ps1)', 'shell-blank-race-final-newline-check.ps1 -BaseRefParam HEAD~1'
    [System.IO.File]::WriteAllText($checksYamlPath, $checksMut)
    & pwsh -NoProfile -File (Join-Path $RepoRoot "scripts/windows/shell-blank-race-workflow-guard.ps1") | Out-Null
    Write-ShellBlankRaceMutantResult -Name "z_wf_newline_param_override" -Phase "RED" -Pass ($LASTEXITCODE -ne 0)
}
finally {
    [System.IO.File]::WriteAllText($checksYamlPath, $checksYamlOrig)
}

& pwsh -NoProfile -File (Join-Path $RepoRoot "scripts/windows/shell-blank-race-workflow-guard.ps1") | Out-Null
Write-ShellBlankRaceMutantResult -Name "z_wf_newline_param_override" -Phase "GREEN" -Pass ($LASTEXITCODE -eq 0)

$diagPath = Join-Path $RepoRoot "src/GameClub.Shell/Shell/ShellBlankRaceDiagnostics.cs"
$diagOrig = ([System.IO.File]::ReadAllText($diagPath) -replace "`r`n", "`n")
[System.IO.File]::WriteAllText($diagPath, $diagOrig)
$diagOrigHash = (Get-FileHash -Algorithm SHA256 -Path $diagPath).Hash
$diagFilter = "FullyQualifiedName~ShellBlankRaceDiagnostics"
$diagProject = "tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj"

function Get-ShellBlankRaceDiagBlobApplied {
    param([string] $Path, [string] $GreenHash)
    $h = (Get-FileHash -Algorithm SHA256 -Path $Path).Hash
    return ($h -ne $GreenHash)
}

function Invoke-ShellBlankRaceDiagMutant {
    param(
        [string] $Name,
        [string] $MutatedText,
        [string] $KillTestNeedle,
        [string] $AssertLabel
    )

    Write-Host "MUTANT-APPLY name=$Name"
    try {
        if ($MutatedText -eq $diagOrig) {
            throw "mutant $Name produced no blob change"
        }

        [System.IO.File]::WriteAllText($diagPath, $MutatedText)
        $mutHash = (Get-FileHash -Algorithm SHA256 -Path $diagPath).Hash
        $applied = ($mutHash -ne $diagOrigHash)
        Write-Host "MUTANT-BLOB name=$Name applied=$applied green_sha=$diagOrigHash mut_sha=$mutHash"
        $red = Invoke-ShellBlankRaceDotnetTestWithOutput -ProjectRelativePath $diagProject -Filter $diagFilter
        $assertLine = ($red.text -split "`n" | Where-Object { $_ -match 'Assert\.|::error::' } | Select-Object -First 1)
        if ($assertLine) {
            Write-Host "MUTANT-ASSERT-TEXT name=$Name text=$($assertLine.Trim())"
        }
        $killed = $applied -and $red.testFailed -and ($red.text -match [regex]::Escape($KillTestNeedle))
        Write-Host "MUTANT-ASSERT name=$Name red_line=$AssertLabel rc=$($red.exit)"
        Write-ShellBlankRaceMutantResult -Name $Name -Phase "RED" -Pass $killed
    }
    finally {
        [System.IO.File]::WriteAllText($diagPath, $diagOrig)
    }

    $greenDiag = Invoke-ShellBlankRaceDotnetTestWithOutput -ProjectRelativePath $diagProject -Filter $diagFilter
    Write-ShellBlankRaceMutantResult -Name $Name -Phase "GREEN" -Pass ((-not $greenDiag.testFailed) -and ($greenDiag.exit -eq 0))
}

$enabledByDefaultMut = $diagOrig.Replace(
    @'
        Enabled = string.Equals(
            getEnvironmentVariable("GCM_SHELL_BLANK_RACE"),
            "1",
            StringComparison.Ordinal);
'@,
    @'
        Enabled = getEnvironmentVariable("GCM_SHELL_BLANK_RACE") is null
            || string.Equals(getEnvironmentVariable("GCM_SHELL_BLANK_RACE"), "1", StringComparison.Ordinal);
'@)
Invoke-ShellBlankRaceDiagMutant -Name "z_diag_enabled_by_default" -MutatedText $enabledByDefaultMut `
    -KillTestNeedle "shell_blank_race_diagnostics_default_is_off_when_env_unset" `
    -AssertLabel "default_is_off_when_env_unset"

$logGuardMut = $diagOrig.Replace(
    @'
    internal void LogNavigationStarting(ulong navigationId, string uri, bool offlineShown)
    {
        if (!Enabled)
        {
            return;
        }

        _writeLog(
'@,
    @'
    internal void LogNavigationStarting(ulong navigationId, string uri, bool offlineShown)
    {
        _writeLog(
'@)
Invoke-ShellBlankRaceDiagMutant -Name "z_diag_log_guard_removed" -MutatedText $logGuardMut `
    -KillTestNeedle "shell_blank_race_diagnostics_log_methods_are_noop_when_disabled" `
    -AssertLabel "log_methods_are_noop_when_disabled"

$noCacheMut = $diagOrig.Replace(
    @'
        Enabled = string.Equals(
            getEnvironmentVariable("GCM_SHELL_BLANK_RACE"),
            "1",
            StringComparison.Ordinal);
    }

    internal bool Enabled { get; }
'@,
    @'
        _getEnvironmentVariable = getEnvironmentVariable;
    }

    private readonly Func<string, string?> _getEnvironmentVariable;

    internal bool Enabled => string.Equals(_getEnvironmentVariable("GCM_SHELL_BLANK_RACE"), "1", StringComparison.Ordinal);
'@)
Invoke-ShellBlankRaceDiagMutant -Name "z_diag_env_reread_no_cache" -MutatedText $noCacheMut `
    -KillTestNeedle "shell_blank_race_diagnostics_caches_enabled_state_at_construction" `
    -AssertLabel "caches_enabled_state_at_construction"

$uriMut = [regex]::Replace(
    $diagOrig,
    '(?s)private static string SanitizeUri\(string\? uri\)\s*\{.*?return "unknown";\s*\}',
    @'
private static string SanitizeUri(string? uri)
    {
        return uri ?? "";
    }
'@)
Invoke-ShellBlankRaceDiagMutant -Name "z_diag_uri_sanitize_broken" -MutatedText $uriMut `
    -KillTestNeedle "shell_blank_race_diagnostics_logs_trace_when_env_is_one" `
    -AssertLabel "logs_trace_when_env_is_one"

$defaultSinkMut = $diagOrig.Replace(
    'internal static ShellBlankRaceTrace CreateDefault()' + "`n" + '        => new(Environment.GetEnvironmentVariable, ShellFileLog.Write);',
    'internal static ShellBlankRaceTrace CreateDefault()' + "`n" + '        => new(Environment.GetEnvironmentVariable, _ => { });')
Invoke-ShellBlankRaceDiagMutant -Name "z_diag_default_sink_dropped" -MutatedText $defaultSinkMut `
    -KillTestNeedle "shell_blank_race_diagnostics_create_default_writes_through_shell_file_log" `
    -AssertLabel "create_default_writes_through_shell_file_log"

# S-A2 / A-2: G-M6b — Default bypasses CreateDefault.
$defaultBypassMut = $diagOrig.Replace(
    'private static readonly ShellBlankRaceTrace Default = CreateDefault();',
    'private static readonly ShellBlankRaceTrace Default = new(Environment.GetEnvironmentVariable, _ => { });')
Invoke-ShellBlankRaceDiagMutant -Name "z_diag_default_bypasses_create_default" -MutatedText $defaultBypassMut `
    -KillTestNeedle "shell_blank_race_diagnostics_default_is_built_through_create_default" `
    -AssertLabel "default_is_built_through_create_default"

# S-R4-A1 / A-1: structural Default enforcement (gate-mutants-r4-diag.py.txt anchors).
$dlLine = 'private static readonly ShellBlankRaceTrace Default = CreateDefault();'
$newTrace = 'new ShellBlankRaceTrace(Environment.GetEnvironmentVariable, _ => { })'
$logNavExpr = "    internal static void LogNavigationStarting(ulong navigationId, string uri, bool offlineShown)`n        => Default.LogNavigationStarting(navigationId, uri, offlineShown);"
$structureNeedle = "shell_blank_race_diagnostics_default_structure_"

$d1Mut = $diagOrig.Replace(
    $dlLine,
    "// $dlLine`n    private static readonly ShellBlankRaceTrace Default = $newTrace;")
Invoke-ShellBlankRaceDiagMutant -Name "z_diag_default_comment_only_line_plus_new" -MutatedText $d1Mut `
    -KillTestNeedle $structureNeedle `
    -AssertLabel "default_structure_comment_only_line_plus_new"

$d1bMut = $diagOrig.Replace(
    $dlLine,
    "/* $dlLine */`n    private static readonly ShellBlankRaceTrace Default = $newTrace;")
Invoke-ShellBlankRaceDiagMutant -Name "z_diag_default_block_comment_line_plus_new" -MutatedText $d1bMut `
    -KillTestNeedle $structureNeedle `
    -AssertLabel "default_structure_block_comment_line_plus_new"

$d2Mut = $diagOrig.Replace(
    $dlLine,
    "$dlLine`n`n    static ShellBlankRaceDiagnostics()`n    {`n        Default = $newTrace;`n    }")
Invoke-ShellBlankRaceDiagMutant -Name "z_diag_default_static_ctor_reassign" -MutatedText $d2Mut `
    -KillTestNeedle $structureNeedle `
    -AssertLabel "default_structure_static_ctor_reassign"

$d3Mut = $diagOrig.Replace($dlLine, ($dlLine -replace 'static readonly', 'static')).Replace(
    $logNavExpr,
    "    internal static void LogNavigationStarting(ulong navigationId, string uri, bool offlineShown)`n    {`n        Default = $newTrace;`n        Default.LogNavigationStarting(navigationId, uri, offlineShown);`n    }")
Invoke-ShellBlankRaceDiagMutant -Name "z_diag_default_other_assignment_site" -MutatedText $d3Mut `
    -KillTestNeedle $structureNeedle `
    -AssertLabel "default_structure_other_assignment_site"

$d4Mut = $diagOrig.Replace(
    $dlLine,
    "private static readonly ShellBlankRaceTrace Default = CreateDefault() ?? $newTrace;")
Invoke-ShellBlankRaceDiagMutant -Name "z_diag_default_initializer_coalesce_bypass" -MutatedText $d4Mut `
    -KillTestNeedle $structureNeedle `
    -AssertLabel "default_structure_initializer_coalesce_bypass"

$d5Mut = $diagOrig.Replace(
    $dlLine,
    "private static ShellBlankRaceTrace Default => $newTrace;")
Invoke-ShellBlankRaceDiagMutant -Name "z_diag_default_property_replaces_field" -MutatedText $d5Mut `
    -KillTestNeedle $structureNeedle `
    -AssertLabel "default_structure_property_replaces_field"

$d8Mut = $diagOrig.Replace(
    $dlLine,
    "$dlLine`n`n    static ShellBlankRaceDiagnostics()`n    {`n        Default = CreateDefault();`n    }")
Invoke-ShellBlankRaceDiagMutant -Name "z_diag_default_static_ctor_reassign_via_create_default" -MutatedText $d8Mut `
    -KillTestNeedle $structureNeedle `
    -AssertLabel "default_structure_static_ctor_reassign_via_create_default"

# Non-vacuity for "CreateDefault must construct ShellBlankRaceTrace".
$createDefaultNoNewMut = $diagOrig.Replace(
    'internal static ShellBlankRaceTrace CreateDefault()' + "`n" + '        => new(Environment.GetEnvironmentVariable, ShellFileLog.Write);',
    'internal static ShellBlankRaceTrace CreateDefault()' + "`n" + '        => null!;')
Invoke-ShellBlankRaceDiagMutant -Name "z_diag_default_create_default_no_newobj" -MutatedText $createDefaultNoNewMut `
    -KillTestNeedle $structureNeedle `
    -AssertLabel "default_structure_create_default_no_newobj"

# stage3-r5 B-1 / GX-A2, GX-B2, GX-C2, B-1c (gate-diag-mutants-r4-GX.py.txt anchors).
# Trailing newline matches gate TAIL_HELPER (PowerShell here-string omits the final newline before "@).
$gateBypassHelperTail = @"

internal static class GateBypassHelper
{
    internal static ShellBlankRaceTrace Pick(ShellBlankRaceTrace ignored)
        => new ShellBlankRaceTrace(Environment.GetEnvironmentVariable, m => { });

    internal static ShellBlankRaceTrace Make()
        => new ShellBlankRaceTrace(Environment.GetEnvironmentVariable, m => { });
}
"@
$gateBypassHelperTail = $gateBypassHelperTail + "`n"
$activatorCreate = '(ShellBlankRaceTrace)System.Activator.CreateInstance(typeof(ShellBlankRaceTrace), System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null, new object[] { (Func<string, string?>)Environment.GetEnvironmentVariable, (Action<string>)(m => { }) }, null)!'

$gxA2Mut = $diagOrig.Replace(
    $dlLine,
    "// $dlLine`n    private static readonly ShellBlankRaceTrace Default = GateBypassHelper.Pick(CreateDefault());") + $gateBypassHelperTail
Invoke-ShellBlankRaceDiagMutant -Name "z_diag_default_comment_plus_helper_pick" -MutatedText $gxA2Mut `
    -KillTestNeedle $structureNeedle `
    -AssertLabel "default_structure_comment_plus_helper_pick"

$gxC2Mut = $diagOrig.Replace(
    $dlLine,
    "// $dlLine`n    private static readonly ShellBlankRaceTrace Default = $activatorCreate ?? CreateDefault();")
Invoke-ShellBlankRaceDiagMutant -Name "z_diag_default_comment_plus_activator_coalesce" -MutatedText $gxC2Mut `
    -KillTestNeedle $structureNeedle `
    -AssertLabel "default_structure_comment_plus_activator_coalesce"

$gxB2Mut = $diagOrig.Replace(
    $dlLine,
    "// $dlLine`n    private static readonly ShellBlankRaceTrace Default = CreateDefault() ?? GateBypassHelper.Make();") + $gateBypassHelperTail
Invoke-ShellBlankRaceDiagMutant -Name "z_diag_default_comment_plus_helper_coalesce" -MutatedText $gxB2Mut `
    -KillTestNeedle $structureNeedle `
    -AssertLabel "default_structure_comment_plus_helper_coalesce"

$b1cMut = $diagOrig.Replace(
    $dlLine,
    "private static readonly ShellBlankRaceTrace Default = Environment.TickCount != int.MinValue ? GateBypassHelper.Make() : CreateDefault();") + $gateBypassHelperTail
Invoke-ShellBlankRaceDiagMutant -Name "z_diag_default_branch_bypass_helper" -MutatedText $b1cMut `
    -KillTestNeedle $structureNeedle `
    -AssertLabel "default_structure_branch_bypass_helper"

Write-Host "SHELL-BLANK-RACE-MUTANT-SUITE PASS"
exit 0

