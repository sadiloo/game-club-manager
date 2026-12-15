# Mandatory pre-handoff verification (linux box).
param(
    [string] $LogDir = ""
)

$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
Set-Location $repoRoot

if ([string]::IsNullOrWhiteSpace($LogDir)) {
    $LogDir = Join-Path $repoRoot "artifacts/shell-blank-handoff-logs"
}

New-Item -ItemType Directory -Force -Path $LogDir | Out-Null

function Invoke-Logged {
    param([string] $Name, [scriptblock] $Block)

    $path = Join-Path $LogDir "$Name.log"
    $output = & $Block 2>&1
    $output | Tee-Object -FilePath $path
    if ($LASTEXITCODE -ne 0) {
        throw "$Name failed exit=$LASTEXITCODE (log $path)"
    }

    return $path
}

$head = git rev-parse HEAD
$tree = git rev-parse 'HEAD^{tree}'
$mergeTree = git merge-tree --write-tree 0af6267abfe993dccb9369e08ddf2e0fd16df162 HEAD
@{
    HEAD       = $head
    TREE       = $tree
    MERGE_TREE = $mergeTree
} | ConvertTo-Json | Set-Content -Path (Join-Path $LogDir "rev-preview.json")

Invoke-Logged "newline-check" { pwsh -NoProfile ./scripts/windows/shell-blank-race-final-newline-check.ps1 }
Invoke-Logged "trx-selftest" { pwsh -NoProfile ./scripts/windows/shell-blank-race-trx-selftest.ps1 }
Invoke-Logged "contract-tests" { pwsh -NoProfile ./scripts/windows/shell-blank-race-contract-tests.ps1 }
Invoke-Logged "workflow-guard" { pwsh -NoProfile ./scripts/windows/shell-blank-race-workflow-guard.ps1 }
Invoke-Logged "pr-paths-guard" { pwsh -NoProfile ./scripts/windows/shell-blank-race-pr-paths-guard.ps1 }
Invoke-Logged "mutant-suite" { pwsh -NoProfile ./scripts/windows/shell-blank-race-mutant-suite.ps1 -RepoRoot $repoRoot }
Invoke-Logged "gate-mutants" { pwsh -NoProfile ./scripts/windows/shell-blank-race-gate-mutants.ps1 -RepoRoot $repoRoot }

dotnet build src/GameClub.Shell/GameClub.Shell.csproj -c Release -f net48 -p:EnableWindowsTargeting=true -p:TreatWarningsAsErrors=true --nologo 2>&1 | Tee-Object (Join-Path $LogDir "build-shell-net48.log")
if ($LASTEXITCODE -ne 0) { throw "shell net48 build failed" }

dotnet build tests/GameClub.Shell.Windows.IntegrationTests/GameClub.Shell.Windows.IntegrationTests.csproj -c Release -f net48 -p:EnableWindowsTargeting=true -p:TreatWarningsAsErrors=true --nologo 2>&1 | Tee-Object (Join-Path $LogDir "build-integration-net48.log")
if ($LASTEXITCODE -ne 0) { throw "integration net48 build failed" }

& ./scripts/agent/test.sh tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj 2>&1 | Tee-Object (Join-Path $LogDir "test-shell-linux.log")
if ($LASTEXITCODE -ne 0) { throw "full Shell.Tests failed (see log)" }

Write-Host "SHELL-BLANK-RACE-HANDOFF-VERIFICATION PASS logs=$LogDir"
Write-Host "WINDOWS archive-proof: NOT RUN locally (CI only)"
exit 0

