$ErrorActionPreference = "Stop"
$repoRoot = if (-not [string]::IsNullOrWhiteSpace($env:GCM_SHELL_RACE_REPO_ROOT)) {
    (Resolve-Path $env:GCM_SHELL_RACE_REPO_ROOT).Path
} else {
    (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
}
$workflowPath = if ([string]::IsNullOrWhiteSpace($env:GCM_SHELL_RACE_WORKFLOW_YAML)) {
    Join-Path $repoRoot ".github/workflows/shell-blank-race.yml"
} else {
    $env:GCM_SHELL_RACE_WORKFLOW_YAML
}

$workflow = Get-Content -Path $workflowPath -Raw

$aggregateJobAlways = '(?ms)race_aggregate:\r?\n    name: aggregate matrix\r?\n    needs: \[validate, race_shard\]\r?\n    if: always\(\)'
if (-not ($workflow -match $aggregateJobAlways)) {
    Write-Host "::error::shell-blank-race workflow: race_aggregate job must use if: always()"
    exit 1
}

$shardCount = [int]([regex]::Match($workflow, 'GCM_SHELL_RACE_SHARD_COUNT:\s*"(\d+)"').Groups[1].Value)
if ($shardCount -lt 1) {
    Write-Host "::error::invalid GCM_SHELL_RACE_SHARD_COUNT"
    exit 1
}

$matrixBlock = [regex]::Match($workflow, '(?ms)shard:\s*\[\s*(.*?)\s*\]').Groups[1].Value
$matrixIds = @([regex]::Matches($matrixBlock, '\d+') | ForEach-Object { [int]$_.Value })
if ($matrixIds.Count -ne $shardCount) {
    Write-Host "::error::shard matrix lists $($matrixIds.Count) entries, expected $shardCount"
    exit 2
}

$unique = $matrixIds | Select-Object -Unique
if ($unique.Count -ne $matrixIds.Count) {
    Write-Host "::error::shard matrix entries must be unique"
    exit 2
}

$maxShard = $shardCount - 1
foreach ($id in $matrixIds) {
    if ($id -lt 0 -or $id -gt $maxShard) {
        Write-Host "::error::shard matrix id $id out of range 0..$maxShard"
        exit 2
    }
}

if ([string]::IsNullOrWhiteSpace($env:GCM_SHELL_RACE_WORKFLOW_YAML)) {
    $workflowDir = Join-Path $repoRoot ".github/workflows"
    foreach ($wfFile in Get-ChildItem -Path $workflowDir -Filter "*.yml" -File) {
        $wfContent = [System.IO.File]::ReadAllText($wfFile.FullName)
        if ($wfContent -match 'GCM_SHELL_RACE_NEWLINE_REPO_ROOT|GCM_SHELL_RACE_NEWLINE_BASE_REF') {
            Write-Host "::error::$($wfFile.Name) must not set GCM_SHELL_RACE_NEWLINE_* env overrides"
            exit 3
        }
    }
}

$checksYamlPath = if ([string]::IsNullOrWhiteSpace($env:GCM_SHELL_RACE_CHECKS_YAML)) {
    Join-Path $repoRoot ".github/workflows/shell-blank-race-checks.yml"
} else {
    $env:GCM_SHELL_RACE_CHECKS_YAML
}

$checksYaml = [System.IO.File]::ReadAllText($checksYamlPath)
if ($checksYaml -match 'GCM_SHELL_RACE_NEWLINE_REPO_ROOT|GCM_SHELL_RACE_NEWLINE_BASE_REF') {
    Write-Host "::error::shell-blank-race-checks.yml must not set GCM_SHELL_RACE_NEWLINE_* env overrides"
    exit 4
}

Write-Host "SHELL-BLANK-RACE-WORKFLOW-GUARD PASS shard_count=$shardCount matrix_len=$($matrixIds.Count)"
exit 0
