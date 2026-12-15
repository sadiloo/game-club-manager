# Behavioral contract tests + mutant suite (temp copies only).
$ErrorActionPreference = "Stop"
$script:RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
$env:GCM_SHELL_RACE_REPO_ROOT = $script:RepoRoot
Set-Location $script:RepoRoot
. (Join-Path $PSScriptRoot "shell-blank-race-contract-lib.ps1")
. (Join-Path $PSScriptRoot "shell-blank-race-outcome.ps1")
. (Join-Path $PSScriptRoot "shell-blank-race-trx.ps1")

& dotnet restore (Join-Path $script:RepoRoot "tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj") --nologo 2>&1 | Out-Null
if ($LASTEXITCODE -ne 0) {
    throw "dotnet restore Shell.Tests failed before contract harness"
}

& dotnet build (Join-Path $script:RepoRoot "tests/GameClub.Shell.Windows.IntegrationTests/GameClub.Shell.Windows.IntegrationTests.csproj") `
    -c Release -f net48 -p:EnableWindowsTargeting=true --nologo 2>&1 | Out-Null
if ($LASTEXITCODE -ne 0) {
    throw "dotnet build integration tests failed before filter probe"
}

function Write-MutantResult {
    param([string] $Name, [string] $Phase, [bool] $Pass)
    Write-ShellBlankRaceMutantResult -Name $Name -Phase $Phase -Pass $Pass
}

$passTrx = Join-Path $script:RepoRoot "tests/fixtures/shell-blank-race/vstest-single-pass.trx"
$failTrx = Join-Path $script:RepoRoot "tests/fixtures/shell-blank-race/vstest-single-fail.trx"
if (-not (Test-Path $passTrx) -or -not (Test-Path $failTrx)) {
    throw "missing real trx fixtures vstest-single-pass.trx / vstest-single-fail.trx"
}

$infraConsole = "SHELL-BLANK-RACE-ARTIFACT-INFRA: missing logs dir" + [Environment]::NewLine
$resInfraOnly = Resolve-ShellBlankRaceFinalOutcome -BaseOutcome "PASS" -Executed 1 -ExpectedExecuted 1 -FailedInTrx 0 -TestExit 0 -ConsoleText $infraConsole
Write-MutantResult "artifact-infra-alone" "GREEN" ($resInfraOnly.outcome -eq "INFRA_FAIL")

$resTestFail = Resolve-ShellBlankRaceFinalOutcome -BaseOutcome "TEST_FAIL" -Executed 1 -ExpectedExecuted 1 -FailedInTrx 1 -TestExit 1 -ConsoleText ("SHELL-BLANK-RACE-PRIMARY-ASSERT" + [Environment]::NewLine + "SHELL-BLANK-RACE-ARTIFACT-NOTE: missing logs dir")
Write-MutantResult "artifact-with-test-fail" "GREEN" ($resTestFail.outcome -eq "TEST_FAIL" -and $resTestFail.artifactSecondary -match "missing logs")

$classifyInfra = & (Join-Path $PSScriptRoot "shell-blank-race-classify-test-run.ps1") -TrxPath $passTrx -TestExit 0 -ExpectedExecuted 1 -ConsoleText $infraConsole | ConvertFrom-Json
Write-MutantResult "classify-pass-trx-archive-infra" "GREEN" ($classifyInfra.outcome -eq "INFRA_FAIL")

$classifyFail = & (Join-Path $PSScriptRoot "shell-blank-race-classify-test-run.ps1") -TrxPath $failTrx -TestExit 1 -ExpectedExecuted 1 -ConsoleText "SHELL-BLANK-RACE-ARTIFACT-NOTE: missing logs dir" | ConvertFrom-Json
Write-MutantResult "classify-fail-trx-archive-note" "GREEN" ($classifyFail.outcome -eq "TEST_FAIL")

Write-MutantResult "executed-not-expected" "GREEN" ((Get-ShellBlankRaceRunOutcome -Executed 0 -ExpectedExecuted 1 -FailedInTrx 0 -TestExit 0) -eq "INFRA_FAIL")
Write-MutantResult "failed-in-trx" "GREEN" ((Get-ShellBlankRaceRunOutcome -Executed 1 -ExpectedExecuted 1 -FailedInTrx 1 -TestExit 0) -eq "TEST_FAIL")

. (Join-Path $PSScriptRoot "ci-shell-integration-filter.ps1")
$listProofHit = [ordered]@{
    ok     = $true
    names  = @(
        "GameClub.Shell.Windows.IntegrationTests.Wpf.ShellBlankRaceCiProofTests.shell_blank_race_ci_proof_primary_assert_with_archive_note",
        "GameClub.Shell.Windows.IntegrationTests.Wpf.ShellPanelNavigationFailureTests.shell_blank_race_ci_archive_only_emits_infra_marker_without_failing_vstest"
    )
    filter = "Category=WindowsShell&Category!=ShellBlankRaceCiProof"
}
$listValidation = Test-CiShellIntegrationFilterListResult -ListResult $listProofHit
if ($listValidation.pass) {
    throw "Test-CiShellIntegrationFilterListResult must reject proof test names in synthetic list"
}

$exitContract = Invoke-ShellBlankRaceCiShellDotnetExitContract
if (-not $exitContract.ok) {
    throw "ci-shell dotnet exit contract failed: $($exitContract.reason)"
}

if ((Invoke-ShellBlankRaceCiShellInCiWithParams -RepoRootParam $script:RepoRoot) -ne 20) {
    throw "ci-shell.ps1 must reject -RepoRootParam when GITHUB_ACTIONS=true (rc=20)"
}

if ((Invoke-ShellBlankRaceCiShellInCiWithParams -BaseRefParam "HEAD~1") -ne 21) {
    throw "ci-shell.ps1 must reject -BaseRefParam when GITHUB_ACTIONS=true (rc=21)"
}

$priorGa = $env:GITHUB_ACTIONS
$env:GITHUB_ACTIONS = "true"
try {
    & pwsh -NoProfile -File (Join-Path $script:RepoRoot "scripts/windows/shell-blank-race-final-newline-check.ps1") `
        -RepoRootParam $script:RepoRoot | Out-Null
    if ($LASTEXITCODE -ne 1) {
        throw "final-newline-check must reject -RepoRootParam when GITHUB_ACTIONS=true (rc=1, got $LASTEXITCODE)"
    }

    & pwsh -NoProfile -File (Join-Path $script:RepoRoot "scripts/windows/shell-blank-race-final-newline-check.ps1") `
        -BaseRefParam "HEAD~1" | Out-Null
    if ($LASTEXITCODE -ne 1) {
        throw "final-newline-check must reject -BaseRefParam when GITHUB_ACTIONS=true (rc=1, got $LASTEXITCODE)"
    }
}
finally {
    $env:GITHUB_ACTIONS = $priorGa
}

& (Join-Path $PSScriptRoot "shell-blank-race-mutant-suite.ps1") -RepoRoot $script:RepoRoot

& pwsh -NoProfile -File (Join-Path $script:RepoRoot "scripts/windows/shell-blank-race-workflow-guard.ps1") | Out-Null
if ($LASTEXITCODE -ne 0) { throw "workflow guard failed on clean tree" }

& pwsh -NoProfile -File (Join-Path $script:RepoRoot "scripts/windows/shell-blank-race-pr-paths-guard.ps1") | Out-Null
if ($LASTEXITCODE -ne 0) { throw "pr paths guard failed on clean tree" }

& pwsh -NoProfile -File (Join-Path $script:RepoRoot "scripts/windows/shell-blank-race-ci-filter-guard.ps1") | Out-Null
if ($LASTEXITCODE -ne 0) { throw "ci filter guard failed on clean tree" }

& pwsh -NoProfile -File (Join-Path $script:RepoRoot "scripts/windows/shell-blank-race-ci-archive-proof-guard.ps1") | Out-Null
if ($LASTEXITCODE -ne 0) { throw "archive proof guard failed on clean tree" }

# R-B1 / T021: isolated PyYAML install required in checks + race validate workflows.
& pwsh -NoProfile -File (Join-Path $script:RepoRoot "scripts/windows/shell-blank-race-pyyaml-install-guard.ps1") | Out-Null
if ($LASTEXITCODE -ne 0) { throw "pyyaml install guard failed on clean tree (rc=$LASTEXITCODE)" }

# R-A7 / T007: resolve real python3 via PATH BEFORE prepending the shim directory.
# Inspect ONLY the shim-generation array piped to Set-Content -Path $pyShim (PowerShell AST).
# Never scan this check's own text or throw messages.
$parseTokens = $null
$parseErrors = $null
$contractAst = [System.Management.Automation.Language.Parser]::ParseFile(
    $PSCommandPath,
    [ref]$parseTokens,
    [ref]$parseErrors)
$setContentCmds = $contractAst.FindAll({
        param($node)
        $node -is [System.Management.Automation.Language.CommandAst] -and
        $node.GetCommandName() -eq "Set-Content"
    }, $true)
$shimSetContent = $null
foreach ($cmd in $setContentCmds) {
    if ($cmd.Extent.Text -like '*$pyShim*') {
        $shimSetContent = $cmd
        break
    }
}
if ($null -eq $shimSetContent) {
    throw "T007 shim must not hard-code /usr/bin/python3; resolve via PATH before shim dir is prepended"
}
$shimPipeline = $shimSetContent
while ($null -ne $shimPipeline -and -not ($shimPipeline -is [System.Management.Automation.Language.PipelineAst])) {
    $shimPipeline = $shimPipeline.Parent
}
if ($null -eq $shimPipeline -or $shimPipeline.PipelineElements.Count -lt 2) {
    throw "T007 shim must not hard-code /usr/bin/python3; resolve via PATH before shim dir is prepended"
}
$shimArrayExpr = $shimPipeline.PipelineElements[0].Expression
if (-not ($shimArrayExpr -is [System.Management.Automation.Language.ArrayExpressionAst])) {
    throw "T007 shim must not hard-code /usr/bin/python3; resolve via PATH before shim dir is prepended"
}
$shimLiteral = $shimArrayExpr.SubExpression.Statements[0].PipelineElements[0].Expression
if (-not ($shimLiteral -is [System.Management.Automation.Language.ArrayLiteralAst])) {
    throw "T007 shim must not hard-code /usr/bin/python3; resolve via PATH before shim dir is prepended"
}
$shimUsesRealPython3 = $false
foreach ($shimEl in $shimLiteral.Elements) {
    if ($shimEl -is [System.Management.Automation.Language.StringConstantExpressionAst]) {
        if ($shimEl.Value -match '^exec\s+\S*python3') {
            throw "T007 shim must not hard-code /usr/bin/python3; resolve via PATH before shim dir is prepended"
        }
        continue
    }
    if ($shimEl -is [System.Management.Automation.Language.ExpandableStringExpressionAst]) {
        $extentText = $shimEl.Extent.Text
        $hasRealPython3 = $false
        foreach ($nested in $shimEl.NestedExpressions) {
            if ($nested -is [System.Management.Automation.Language.VariableExpressionAst] -and
                $nested.VariablePath.UserPath -eq "realPython3") {
                $hasRealPython3 = $true
                $shimUsesRealPython3 = $true
            }
        }
        if ($extentText -like '*exec*' -and -not $hasRealPython3) {
            throw "T007 shim must not hard-code /usr/bin/python3; resolve via PATH before shim dir is prepended"
        }
    }
}
if (-not $shimUsesRealPython3) {
    throw "T007 shim must not hard-code /usr/bin/python3; resolve via PATH before shim dir is prepended"
}

$realPython3 = (Get-Command python3 -ErrorAction Stop).Source
if ([string]::IsNullOrWhiteSpace($realPython3)) {
    throw "T007 could not resolve real python3 on PATH before shim install"
}

$pyShimDir = Join-Path ([IO.Path]::GetTempPath()) ("gcm-pyyaml-missing-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $pyShimDir | Out-Null
$pyShim = Join-Path $pyShimDir "python3"
@(
    "#!/bin/sh",
    "exec `"$realPython3`" -I -S `"$@`""
) | Set-Content -Path $pyShim -Encoding ascii
if ($IsWindows -ne $true) {
    & chmod +x $pyShim
}
$priorPathForPy = $env:PATH
try {
    $env:PATH = "$pyShimDir$([IO.Path]::PathSeparator)$priorPathForPy"
    $pyMissingOut = & pwsh -NoProfile -File (Join-Path $script:RepoRoot "scripts/windows/shell-blank-race-ci-probe-policy-guard.ps1") 2>&1 | Out-String
    $pyMissingRc = $LASTEXITCODE
    if ($pyMissingRc -eq 0 -or ($pyMissingOut -notmatch "PyYAML")) {
        throw "ci probe policy guard must fail closed when PyYAML is missing (rc=$pyMissingRc; out=$pyMissingOut)"
    }
}
finally {
    $env:PATH = $priorPathForPy
    Remove-Item -Recurse -Force $pyShimDir -ErrorAction SilentlyContinue
}

& pwsh -NoProfile -File (Join-Path $script:RepoRoot "scripts/windows/shell-blank-race-ci-probe-policy-guard.ps1") | Out-Null
if ($LASTEXITCODE -ne 0) { throw "ci probe policy guard failed on clean tree" }

& pwsh -NoProfile -File (Join-Path $script:RepoRoot "scripts/windows/shell-blank-race-ci-shell-source-guard.ps1") | Out-Null
if ($LASTEXITCODE -ne 0) { throw "ci-shell source guard failed on clean tree" }

& pwsh -NoProfile -File (Join-Path $script:RepoRoot "scripts/windows/shell-windowshell-inventory-filter-parity.ps1") | Out-Null
if ($LASTEXITCODE -ne 0) { throw "shell windowshell inventory filter parity failed on clean tree" }

& pwsh -NoProfile -File (Join-Path $script:RepoRoot "scripts/windows/shell-blank-race-archive-force-guard.ps1") | Out-Null
if ($LASTEXITCODE -ne 0) { throw "archive force guard failed on clean tree" }

if ((Invoke-ShellBlankRaceNewlineCheckOnEmptyDiff) -ne 1) {
    throw "newline check must fail (rc=1) when git diff HEAD...HEAD is empty (BASE_REF=HEAD)"
}

if ((Invoke-ShellBlankRaceNewlineCheckOnShallowClone) -ne 1) {
    throw "newline check must fail (rc=1) on shallow clone (unresolved base)"
}

if ((Invoke-ShellBlankRaceNewlineCheckOnNoMergeBase) -ne 1) {
    throw "newline check must fail (rc=1) when git diff has no merge base"
}

$repoOverrideOut = @()
$repoOverrideRc = Invoke-ShellBlankRaceNewlineCheckInCiWithOverride -VarName "GCM_SHELL_RACE_NEWLINE_REPO_ROOT" -VarValue $script:RepoRoot
if ($repoOverrideRc -ne 1) {
    throw "newline check must reject GCM_SHELL_RACE_NEWLINE_REPO_ROOT when GITHUB_ACTIONS=true (rc=1, got $repoOverrideRc)"
}

$baseOverrideRc = Invoke-ShellBlankRaceNewlineCheckInCiWithOverride -VarName "GCM_SHELL_RACE_NEWLINE_BASE_REF" -VarValue "HEAD~1"
if ($baseOverrideRc -ne 1) {
    throw "newline check must reject GCM_SHELL_RACE_NEWLINE_BASE_REF when GITHUB_ACTIONS=true (rc=1, got $baseOverrideRc)"
}

if ((Invoke-ShellBlankRaceNewlineCheck) -ne 0) {
    throw "default newline check must pass (rc=0) when child clears GITHUB_ACTIONS env"
}

$dupYaml = Join-Path ([IO.Path]::GetTempPath()) ("gcm-wf-dup-" + [Guid]::NewGuid().ToString("N") + ".yml")
$wfText = [System.IO.File]::ReadAllText((Join-Path $script:RepoRoot ".github/workflows/shell-blank-race.yml"))
$wfDup = $wfText -replace '(\s+28,)\s*\r?\n(\s+\])', "`$1`n            28,`n`$2"
Set-Content -Path $dupYaml -Value $wfDup -Encoding UTF8
if ((Invoke-ShellBlankRaceWorkflowGuard -WorkflowYamlPath $dupYaml) -eq 0) {
    throw "workflow guard must fail on duplicate matrix shard"
}
Remove-Item -Force $dupYaml -ErrorAction SilentlyContinue

$porcelain = @(git status --porcelain | Where-Object { $_ -notmatch '^\?\?' })
if ($porcelain.Count -gt 0) {
    Write-Host "::error::git tracked files dirty after contract tests:"
    $porcelain | ForEach-Object { Write-Host $_ }
    exit 1
}

Write-Host "SHELL-BLANK-RACE-CONTRACT-TESTS PASS"
exit 0
