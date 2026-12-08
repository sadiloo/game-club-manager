# Parse .github/workflows/ci.yml steps (PyYAML); no grep on step bodies.
$ErrorActionPreference = "Stop"

function Assert-CiHarnessWorkflowYamlPrereq {
    if (-not (Get-Command -Name python3 -ErrorAction SilentlyContinue)) {
        throw "CI_WORKFLOW_YAML python3 missing (install in ci.yml)"
    }
    $probe = & python3 -c "import yaml" 2>&1
    if ($LASTEXITCODE -ne 0) {
        throw "CI_WORKFLOW_YAML PyYAML missing (ci.yml must pin python3-yaml): $probe"
    }
}

function Invoke-CiWorkflowYamlToJobStepsJson {
    param(
        [string]$WorkflowPath,
        [string]$JobId
    )
    if (-not (Test-Path -LiteralPath $WorkflowPath)) {
        throw "CI_WORKFLOW_YAML missing path=$WorkflowPath"
    }
    Assert-CiHarnessWorkflowYamlPrereq
    $py = @'
import json, sys, yaml
path, job = sys.argv[1], sys.argv[2]
with open(path, encoding="utf-8") as f:
    doc = yaml.safe_load(f)
jobs = doc.get("jobs") or {}
if job not in jobs:
    raise SystemExit(f"job_missing:{job}")
steps = jobs[job].get("steps") or []
print(json.dumps(steps))
'@
    $jsonText = & python3 -c $py $WorkflowPath $JobId 2>&1
    if ($LASTEXITCODE -ne 0) {
        throw "CI_WORKFLOW_YAML parse failed job=$JobId output=$jsonText"
    }
    return @($jsonText | ConvertFrom-Json)
}

function Get-CiWorkflowStepByName {
    param(
        [string]$WorkflowPath,
        [string]$JobId,
        [string]$StepName
    )
    $steps = Invoke-CiWorkflowYamlToJobStepsJson -WorkflowPath $WorkflowPath -JobId $JobId
    foreach ($step in $steps) {
        if ([string]$step.name -eq $StepName) {
            return $step
        }
    }
    return $null
}

function Test-CiWorkflowStepRunBlockStrict {
    param([string]$RunText)
    if ([string]::IsNullOrWhiteSpace($RunText)) { return $true }
    foreach ($line in ($RunText -split "`n")) {
        $trim = $line.Trim()
        if ($trim -match '^\s*exit\s+0\s*(#.*)?$') { return $false }
        if ($trim -match '\|\|\s*exit\s+0\b') { return $false }
        if ($trim -match '\|\|\s*true\b') { return $false }
        if ($trim -match ';\s*exit\s+0\b') { return $false }
    }
    return $true
}

function Test-CiWorkflowStepContinueOnErrorStrict {
    param($ContinueOnErrorValue)
    if ($null -eq $ContinueOnErrorValue) { return $true }
    if ($ContinueOnErrorValue -eq $true) { return $false }
    $text = [string]$ContinueOnErrorValue
    if ($text -match '(?i)\$\{\{\s*true\s*\}\}') { return $false }
    if ($text -eq 'true') { return $false }
    return $true
}

function Test-CiWorkflowStepIfStrict {
    param($IfValue)
    if ($null -eq $IfValue) { return $true }
    $text = [string]$IfValue
    if ($text.Trim() -eq 'false') { return $false }
    if ($text -match '(?i)\$\{\{\s*false\s*\}\}') { return $false }
    return $true
}

function Test-CiWorkflowStepRunsStrict {
    param(
        [object]$Step
    )
    if ($null -eq $Step) { return $false }
    if (-not (Test-CiWorkflowStepContinueOnErrorStrict -ContinueOnErrorValue $Step.'continue-on-error')) {
        return $false
    }
    if (-not (Test-CiWorkflowStepIfStrict -IfValue $Step.if)) {
        return $false
    }
    if (-not (Test-CiWorkflowStepRunBlockStrict -RunText ([string]$Step.run))) {
        return $false
    }
    return $true
}

function Get-CiHarnessPesterExpectedTotalFromWorkflow {
    param([string]$WorkflowPath)
    $step = Get-CiWorkflowStepByName -WorkflowPath $WorkflowPath -JobId 'linux' -StepName 'win harness pester self-tests'
    if ($null -eq $step) { return $null }
    $run = [string]$step.run
    if ($run -match '-ExpectedTotal\s+(\d+)') {
        return [int]$Matches[1]
    }
    return $null
}

function Test-CiHarnessLinuxPyYamlPinStepPresent {
    param([string]$WorkflowPath)
    $step = Get-CiWorkflowStepByName -WorkflowPath $WorkflowPath -JobId 'linux' -StepName 'pin python3 PyYAML for harness workflow parse'
    if ($null -eq $step) { return $false }
    $run = [string]$step.run
    if ($run -notmatch 'python3-yaml') { return $false }
    if ($run -notmatch "import yaml") { return $false }
    return $true
}

function Get-CiHarnessPesterDefaultExpectedTotalFromScript {
    param([string]$ScriptPath)
    $text = Get-Content -LiteralPath $ScriptPath -Raw
    if ($text -match '(?m)^\s*\[int\]\$ExpectedTotal\s*=\s*(\d+)') {
        return [int]$Matches[1]
    }
    return $null
}
