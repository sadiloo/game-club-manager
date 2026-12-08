function Write-ShellBlankRaceMutantResult {
    param([string] $Name, [string] $Phase, [bool] $Pass)
    $status = if ($Pass) { "GREEN" } else { "RED" }
    Write-Host "MUTANT-$status name=$Name phase=$Phase"
    if (-not $Pass) {
        throw "mutant contract failed: $Name ($Phase)"
    }
}

function Copy-ShellBlankRaceScriptTree {
    param([string] $DestDir)

    New-Item -ItemType Directory -Force -Path $DestDir | Out-Null
    Copy-Item -Path (Join-Path $script:RepoRoot "scripts/windows/shell-blank-race*.ps1") -Destination $DestDir -Force
    return $DestDir
}

function Set-ShellBlankRaceScriptText {
    param([string] $Dir, [string] $Leaf, [string] $Text)
    Set-Content -Path (Join-Path $Dir $Leaf) -Value $Text -Encoding UTF8 -NoNewline
    Add-Content -Path (Join-Path $Dir $Leaf) -Value "" -Encoding UTF8
}

function Get-ShellBlankRaceScriptText {
    param([string] $Dir, [string] $Leaf)
    return [System.IO.File]::ReadAllText((Join-Path $Dir $Leaf))
}

function Invoke-ShellBlankRaceAggregateFromDir {
    param(
        [string] $ScriptsDir,
        [string] $WorkspaceRoot,
        [int] $ShardCount = 29
    )

    $env:GCM_SHELL_RACE_SHARD_COUNT = "$ShardCount"
    $env:GITHUB_WORKSPACE = $WorkspaceRoot
    & pwsh -NoProfile -File (Join-Path $ScriptsDir "shell-blank-race-aggregate.ps1") | Out-Null
    return $LASTEXITCODE
}

function Invoke-ShellBlankRaceWorkflowGuard {
    param(
        [string] $WorkflowYamlPath
    )

    $prior = $env:GCM_SHELL_RACE_WORKFLOW_YAML
    $env:GCM_SHELL_RACE_WORKFLOW_YAML = $WorkflowYamlPath
    try {
        & pwsh -NoProfile -File (Join-Path $script:RepoRoot "scripts/windows/shell-blank-race-workflow-guard.ps1") | Out-Null
        return $LASTEXITCODE
    }
    finally {
        $env:GCM_SHELL_RACE_WORKFLOW_YAML = $prior
    }
}

function Invoke-ShellBlankRaceCiFilterGuard {
    & pwsh -NoProfile -File (Join-Path $script:RepoRoot "scripts/windows/shell-blank-race-ci-filter-guard.ps1") | Out-Null
    return $LASTEXITCODE
}

function Invoke-ShellBlankRaceCiShellDotnetExitContract {
    function Invoke-SimulateCiShellRunFixed {
        "Failed!" | Out-Host
        return [int]1
    }

    function Invoke-SimulateCiShellRunBroken {
        "Failed!"
        return [int]1
    }

    $fixed = @(Invoke-SimulateCiShellRunFixed)
    if ($fixed.Count -ne 1 -or $fixed[0] -ne 1) {
        return [ordered]@{ ok = $false; reason = "fixed simulation count=$($fixed.Count) value=$($fixed -join ',')"; exit = $fixed }
    }

    $brokenCapture = @(Invoke-SimulateCiShellRunBroken)
    if ($brokenCapture.Count -lt 2) {
        return [ordered]@{ ok = $false; reason = "expected pipeline capture demo count>=2 got $($brokenCapture.Count)"; exit = $brokenCapture }
    }

    $filterPath = Join-Path $script:RepoRoot "scripts/windows/ci-shell-integration-filter.ps1"
    $filterText = [System.IO.File]::ReadAllText($filterPath)
    if ($filterText -notmatch '(?ms)& dotnet @args \| Out-Host\s*\r?\n\s*return \[int\]\$LASTEXITCODE') {
        return [ordered]@{ ok = $false; reason = "ci-shell integration run must pipe dotnet output to Out-Host before returning exit code"; exit = -1 }
    }

    $ciShellPath = Join-Path $script:RepoRoot "scripts/windows/ci-shell.ps1"
    $ciShellText = [System.IO.File]::ReadAllText($ciShellPath)
    if ($ciShellText -notmatch '\$runExit -is \[System\.Array\]') {
        return [ordered]@{ ok = $false; reason = "ci-shell.ps1 must reject array run exit values"; exit = -1 }
    }

    return [ordered]@{ ok = $true; reason = "fixedCount=1 brokenCount=$($brokenCapture.Count)"; exit = 0 }
}

function Invoke-ShellBlankRaceCiShellInCiWithParams {
    param(
        [string] $RepoRootParam = "",
        [string] $BaseRefParam = ""
    )

    $args = @("-NoProfile", "-File", (Join-Path $script:RepoRoot "scripts/windows/ci-shell.ps1"), "-ListTestsOnly")
    if (-not [string]::IsNullOrWhiteSpace($RepoRootParam)) {
        $args += @("-RepoRootParam", $RepoRootParam)
    }

    if (-not [string]::IsNullOrWhiteSpace($BaseRefParam)) {
        $args += @("-BaseRefParam", $BaseRefParam)
    }

    $priorGa = $env:GITHUB_ACTIONS
    $env:GITHUB_ACTIONS = "true"
    try {
        & pwsh @args | Out-Null
        return $LASTEXITCODE
    }
    finally {
        $env:GITHUB_ACTIONS = $priorGa
    }
}

function Invoke-ShellBlankRacePrPathsGuard {
    param([string] $ChecksYamlPath)

    $prior = $env:GCM_SHELL_RACE_CHECKS_YAML
    $env:GCM_SHELL_RACE_CHECKS_YAML = $ChecksYamlPath
    try {
        & pwsh -NoProfile -File (Join-Path $script:RepoRoot "scripts/windows/shell-blank-race-pr-paths-guard.ps1") | Out-Null
        return $LASTEXITCODE
    }
    finally {
        $env:GCM_SHELL_RACE_CHECKS_YAML = $prior
    }
}

function Invoke-ShellBlankRaceNewlineCheck {
    param(
        [string] $BaseRef = "0af6267abfe993dccb9369e08ddf2e0fd16df162",
        [string] $CheckScriptPath = "",
        [string] $RepoRootOverride = "",
        [switch] $PreserveCiEnv
    )

    $scriptPath = if ([string]::IsNullOrWhiteSpace($CheckScriptPath)) {
        Join-Path $script:RepoRoot "scripts/windows/shell-blank-race-final-newline-check.ps1"
    } else {
        $CheckScriptPath
    }

    $defaultBase = "0af6267abfe993dccb9369e08ddf2e0fd16df162"
    $args = @("-NoProfile", "-File", $scriptPath)
    if (-not [string]::IsNullOrWhiteSpace($RepoRootOverride)) {
        $args += @("-RepoRootParam", $RepoRootOverride)
    }

    if (-not [string]::IsNullOrWhiteSpace($BaseRef) -and $BaseRef -ne $defaultBase) {
        $args += @("-BaseRefParam", $BaseRef)
    }

    $priorGa = $env:GITHUB_ACTIONS
  $priorBaseEnv = $env:GCM_SHELL_RACE_NEWLINE_BASE_REF
    $priorRepoEnv = $env:GCM_SHELL_RACE_NEWLINE_REPO_ROOT
    try {
        if (-not $PreserveCiEnv) {
            Remove-Item -Path Env:GITHUB_ACTIONS -ErrorAction SilentlyContinue
        }

        Remove-Item -Path Env:GCM_SHELL_RACE_NEWLINE_BASE_REF -ErrorAction SilentlyContinue
        Remove-Item -Path Env:GCM_SHELL_RACE_NEWLINE_REPO_ROOT -ErrorAction SilentlyContinue
        & pwsh @args | Out-Null
        return $LASTEXITCODE
    }
    finally {
        $env:GITHUB_ACTIONS = $priorGa
        $env:GCM_SHELL_RACE_NEWLINE_BASE_REF = $priorBaseEnv
        $env:GCM_SHELL_RACE_NEWLINE_REPO_ROOT = $priorRepoEnv
    }
}

function Invoke-ShellBlankRaceDotnetTestWithOutput {
    param(
        [Parameter(Mandatory = $true)]
        [string] $ProjectRelativePath,
        [Parameter(Mandatory = $true)]
        [string] $Filter,
        [switch] $AllowSdkErrors
    )

    & dotnet restore (Join-Path $script:RepoRoot $ProjectRelativePath) --nologo 2>&1 | Out-Null
    if ($LASTEXITCODE -ne 0) {
        return [ordered]@{
            exit          = $LASTEXITCODE
            text          = "dotnet restore failed"
            sdkError      = $true
            testFailed    = $false
        }
    }

    $output = @(& dotnet test (Join-Path $script:RepoRoot $ProjectRelativePath) `
            -c Release -f net10.0 --no-restore --nologo --filter $Filter 2>&1)
    $exit = $LASTEXITCODE
    $text = $output | Out-String
    $sdkError = ($text -match 'NETSDK\d+') -or ($text -match 'error MSB')
    if ($sdkError -and -not $AllowSdkErrors) {
        return [ordered]@{
            exit       = if ($exit -ne 0) { $exit } else { 1 }
            text       = $text
            sdkError   = $true
            testFailed = $false
        }
    }

    $testFailed = ($exit -ne 0) -or ($text -match '\[FAIL\]|Failed!\s+-\s+Failed:\s+[1-9]')
    return [ordered]@{
        exit       = $exit
        text       = $text
        sdkError   = $sdkError
        testFailed = $testFailed
    }
}

function Invoke-ShellBlankRaceNewlineCheckOnEmptyDiff {
    return Invoke-ShellBlankRaceNewlineCheck -BaseRef "HEAD"
}

function Invoke-ShellBlankRaceNewlineCheckInCiWithOverride {
    param(
        [string] $VarName,
        [string] $VarValue
    )

    $scriptPath = Join-Path $script:RepoRoot "scripts/windows/shell-blank-race-final-newline-check.ps1"
    $priorGa = $env:GITHUB_ACTIONS
    $priorVar = Get-Item -Path "Env:$VarName" -ErrorAction SilentlyContinue
    $priorVal = if ($null -eq $priorVar) { $null } else { $priorVar.Value }
    $env:GITHUB_ACTIONS = "true"
    Set-Item -Path "Env:$VarName" -Value $VarValue
    try {
        & pwsh -NoProfile -File $scriptPath 2>&1 | Out-Null
        return $LASTEXITCODE
    }
    finally {
        $env:GITHUB_ACTIONS = $priorGa
        if ($null -eq $priorVal) {
            Remove-Item -Path "Env:$VarName" -ErrorAction SilentlyContinue
        } else {
            Set-Item -Path "Env:$VarName" -Value $priorVal
        }
    }
}

function Invoke-ShellBlankRaceNewlineCheckOnNoMergeBase {
    $baseSha = "0af6267abfe993dccb9369e08ddf2e0fd16df162"
    $tempRepo = Join-Path ([IO.Path]::GetTempPath()) ("gcm-nl-nobase-" + [Guid]::NewGuid().ToString("N"))
    New-Item -ItemType Directory -Force -Path $tempRepo | Out-Null
    try {
        Push-Location $tempRepo
        git init -q
        git config user.email "agent@test.local"
        git config user.name "agent"
        git fetch -q $script:RepoRoot $baseSha 2>$null
        if ($LASTEXITCODE -ne 0) {
            throw "newline no-merge-base fixture: fetch base failed"
        }

        Set-Content -Path "readme.txt" -Value "unrelated" -Encoding UTF8
        git add readme.txt
        git commit -q -m "only"
        Pop-Location
        return (Invoke-ShellBlankRaceNewlineCheck -RepoRootOverride $tempRepo -BaseRef $baseSha)
    }
    finally {
        Pop-Location -ErrorAction SilentlyContinue
        Remove-Item -Recurse -Force $tempRepo -ErrorAction SilentlyContinue
    }
}

function Invoke-ShellBlankRaceNewlineCheckOnShallowClone {
    $tempRepo = Join-Path ([IO.Path]::GetTempPath()) ("gcm-shallow-nl-" + [Guid]::NewGuid().ToString("N"))
    New-Item -ItemType Directory -Force -Path $tempRepo | Out-Null
    try {
        Push-Location $tempRepo
        git init -q
        git config user.email "agent@test.local"
        git config user.name "agent"
        Set-Content -Path "readme.txt" -Value "shallow" -Encoding UTF8
        git add readme.txt
        git commit -q -m "only"
        Pop-Location
        $code = Invoke-ShellBlankRaceNewlineCheck -RepoRootOverride $tempRepo
        return $code
    }
    finally {
        Pop-Location -ErrorAction SilentlyContinue
        Remove-Item -Recurse -Force $tempRepo -ErrorAction SilentlyContinue
    }
}

function Invoke-ShellBlankRaceNewlineCheckOnStrippedFile {
    param(
        [string] $RelativePath,
        [string] $CheckScriptPath = ""
    )

    $tempRepo = Join-Path ([IO.Path]::GetTempPath()) ("gcm-gitrepo-nl-" + [Guid]::NewGuid().ToString("N"))
    $worktreeAdded = $false
    try {
        & git -C $script:RepoRoot worktree add $tempRepo HEAD -q 2>$null
        if ($LASTEXITCODE -ne 0) {
            throw "git worktree add failed for newline strip test"
        }

        $worktreeAdded = $true
        $targetPath = Join-Path $tempRepo $RelativePath
        $text = [System.IO.File]::ReadAllText($targetPath).TrimEnd()
        [System.IO.File]::WriteAllBytes($targetPath, [System.Text.Encoding]::UTF8.GetBytes($text))
        $code = Invoke-ShellBlankRaceNewlineCheck -CheckScriptPath $CheckScriptPath -RepoRootOverride $tempRepo
        return $code
    }
    finally {
        Pop-Location -ErrorAction SilentlyContinue
        if ($worktreeAdded) {
            & git -C $script:RepoRoot worktree remove $tempRepo --force 2>$null | Out-Null
        }
    }
}

function Invoke-ShellBlankRaceNewlineCheckOnStrippedAggregate {
    param(
        [string] $CheckScriptPath = ""
    )

    return Invoke-ShellBlankRaceNewlineCheckOnStrippedFile -RelativePath "scripts/windows/shell-blank-race-aggregate.ps1" -CheckScriptPath $CheckScriptPath
}

function Invoke-WithTempScriptMutant {
    param(
        [string] $Leaf,
        [scriptblock] $ApplyMutant,
        [string] $Name,
        [scriptblock] $RedAssertion,
        [scriptblock] $GreenAssertion,
        [switch] $ReloadDotSourceAfterMutate
    )

    $tempDir = Join-Path ([IO.Path]::GetTempPath()) ("gcm-race-mut-" + [Guid]::NewGuid().ToString("N"))
    Copy-ShellBlankRaceScriptTree -DestDir $tempDir | Out-Null
    $path = Join-Path $tempDir $Leaf
    $original = [System.IO.File]::ReadAllText($path)
    try {
        $mutated = & $ApplyMutant $original
        Set-ShellBlankRaceScriptText -Dir $tempDir -Leaf $Leaf -Text $mutated
        Write-Host "MUTANT-APPLY name=$Name path=temp/$Leaf"
        if ($ReloadDotSourceAfterMutate) {
            . (Join-Path $tempDir "shell-blank-race-outcome.ps1")
        }

        Write-ShellBlankRaceMutantResult -Name $Name -Phase "RED" -Pass (& $RedAssertion $tempDir)
    }
    finally {
        Remove-Item -Recurse -Force $tempDir -ErrorAction SilentlyContinue
        if ($ReloadDotSourceAfterMutate) {
            . (Join-Path $script:RepoRoot "scripts/windows/shell-blank-race-outcome.ps1")
        }
    }

    Write-ShellBlankRaceMutantResult -Name $Name -Phase "GREEN" -Pass (& $GreenAssertion)
}

function Invoke-WithTempYamlMutant {
    param(
        [string] $SourceRelativePath,
        [scriptblock] $ApplyMutant,
        [string] $Name,
        [scriptblock] $RedAssertion,
        [scriptblock] $GreenAssertion
    )

    $tempYaml = Join-Path ([IO.Path]::GetTempPath()) ("gcm-race-yml-" + [Guid]::NewGuid().ToString("N") + ".yml")
    $source = Join-Path $script:RepoRoot $SourceRelativePath
    $original = [System.IO.File]::ReadAllText($source)
    try {
        $mutated = & $ApplyMutant $original
        Set-Content -Path $tempYaml -Value $mutated -Encoding UTF8
        Write-Host "MUTANT-APPLY name=$Name path=$tempYaml"
        Write-ShellBlankRaceMutantResult -Name $Name -Phase "RED" -Pass (& $RedAssertion $tempYaml)
    }
    finally {
        Remove-Item -Force $tempYaml -ErrorAction SilentlyContinue
    }

    Write-ShellBlankRaceMutantResult -Name $Name -Phase "GREEN" -Pass (& $GreenAssertion (Join-Path $script:RepoRoot $SourceRelativePath))
}

