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

function Test-CiWorkflowStepRunsStrict {
    param(
        [object]$Step
    )
    if ($null -eq $Step) { return $false }
    $coe = $Step.'continue-on-error'
    if ($coe -eq $true) { return $false }
    $ifExpr = $Step.if
    if ($null -ne $ifExpr) {
        $ifText = [string]$ifExpr
        if ($ifText.Trim() -eq 'false') { return $false }
    }
    $runText = [string]$Step.run
    if ($runText -match ';\s*exit\s+0\s*$' -or $runText -match ';\s*exit\s+0\s*[\r\n]') {
        return $false
    }
    return $true
}