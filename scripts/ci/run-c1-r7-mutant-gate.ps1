# Run C1 r7 mutant gate: RED (suite fails on assertion) then GREEN (revert passes).
param(
    [string]$RepoRoot = (git rev-parse --show-toplevel),
    [string]$LogDir,
    [int]$ExpectedTotal = 123
)
$ErrorActionPreference = "Stop"
if (-not $LogDir) {
    $LogDir = Join-Path $RepoRoot "handoff/c1-r7/mutants"
}
New-Item -ItemType Directory -Force -Path $LogDir | Out-Null
$pwsh = (Get-Command pwsh -ErrorAction Stop).Source
$suite = Join-Path $RepoRoot "scripts/ci/Assert-WinHarnessPesterSuite.ps1"
. (Join-Path $RepoRoot "scripts/ci/WinHarnessFinalNewline.ps1")

function Invoke-HarnessSuite {
    $out = & $pwsh -NoProfile -File $suite -ExpectedTotal $ExpectedTotal 2>&1 | Out-String
    $rc = $LASTEXITCODE
    return @{ Rc = $rc; Text = $out }
}

function Test-RedIsAssertionFailure {
    param([string]$Text)
    if ($Text -match 'ParseException|ParserError') { return $false }
    if ($Text -match 'Passed\s+1\s+test|Passed:\s*1,') { return $false }
    if ($Text -match 'Expected .+ but got|Expected .+ to be different|Should -Throw|CI_FINAL_NEWLINE|expected exactly') { return $true }
    if ($Text -match '\[-\]|Failed:\s*[1-9]') { return $true }
    return $false
}

$mutants = @(
    @{ Name = 'S5a_55432_req_removed'; File = 'scripts/ci/WinHarnessPostgres.ps1'; Old = 'if ($ConnectionString -notmatch ''(?i)Port\s*=\s*55432(\D|$)'') {'; New = 'if ($false) {' }
    @{ Name = 'S5b_policy_prefix_match'; File = 'scripts/ci/WinHarnessPostgres.ps1'; Old = 'if ($ConnectionString -notmatch ''(?i)Port\s*=\s*55432(\D|$)'') {'; New = 'if ($ConnectionString -notmatch ''(?i)Port\s*=\s*55432$'') {' }
    @{ Name = 'S7f_expected_total_arg_zero_tolerant'; File = 'scripts/ci/Invoke-WinHarnessPester.ps1'; Old = 'if ($r.TotalCount -ne $ExpectedTotal) {'; New = 'if ($r.TotalCount -lt ($ExpectedTotal - 50)) {' }
    @{ Name = 'S7h_pyyaml_step_removed'; File = '.github/workflows/ci.yml'; Old = "      - name: pin python3 PyYAML for harness workflow parse`n"; New = '' }
    @{ Name = 'S4b_ensure_pg_on_5432'; File = 'scripts/windows/ensure-ci-postgres-55432.ps1'; Old = '$port = Assert-CiHarnessPostgresTestPort'; New = '$port = 5432' }
    @{ Name = 'S4c_ensure_assert_removed'; File = 'scripts/windows/ensure-ci-postgres-55432.ps1'; Old = '$port = Assert-CiHarnessPostgresTestPort'; New = '$port = Get-CiHarnessPostgresTestPort' }
    @{ Name = 'S8c_ensure_literal_programdata'; File = 'scripts/windows/ensure-ci-postgres-55432.ps1'; Old = '$data = Get-CiHarnessPostgres55432DataRoot'; New = '$data = Join-Path $env:ProgramData ''Checkpoint\pg55432''' }
    @{ Name = 'S1a_r4_revert'; File = 'scripts/windows/ci-integration.ps1'; Old = "    Invoke-CiHarnessPhaseInventoryIfScheduled -PhaseName `$PhaseName"; New = "    if (`$discovered -gt 0) { Invoke-CiHarnessPhaseInventoryIfScheduled -PhaseName `$PhaseName" }
    @{ Name = 'M8c_exit0_appended'; File = 'scripts/windows/ci-integration.ps1'; Old = 'exit (Write-CiHarnessIntegrationScriptExitAudit'; New = "exit 0`nexit (Write-CiHarnessIntegrationScriptExitAudit" }
    @{ Name = 'S3d_testexit_discarded'; File = 'scripts/windows/ci-shell.ps1'; Old = '$testExitCode = Invoke-CiHarnessShellDotNetTestPhase'; New = '$null = Invoke-CiHarnessShellDotNetTestPhase' }
    @{ Name = 'N1c_shell_bypasses_capped_phase'; File = 'scripts/windows/ci-shell.ps1'; Old = '$testExitCode = Invoke-CiHarnessShellDotNetTestPhase'; New = '$testExitCode = & dotnet @shellTestArgs; $null = Invoke-CiHarnessShellDotNetTestPhase' }
    @{ Name = 'N2c_phase_log_lines_dropped'; File = 'scripts/ci/WinHarnessShellList.ps1'; Old = '& $LogPhase "SHELL_LIST_TEST $name"'; New = '# phase log removed' }
    @{ Name = 'A-Pester-count-changed-77'; File = 'scripts/ci/Invoke-WinHarnessPester.ps1'; Old = '[int]$ExpectedTotal = 123,'; New = '[int]$ExpectedTotal = 77,' }
    @{ Name = 'X-tree-root-only'; File = 'scripts/ci/WinHarnessProcessTree.ps1'; Old = @'
    $descendants = @(Get-CiHarnessLinuxDescendantPids -ParentProcessId $RootProcessId)
    foreach ($childPid in ($descendants | Sort-Object -Descending)) {
        Stop-CiHarnessLinuxProcess -ProcessId $childPid -Signal '-TERM'
    }
    Stop-CiHarnessLinuxProcess -ProcessId $RootProcessId -Signal '-TERM'
    Start-Sleep -Milliseconds 200
    foreach ($childPid in ($descendants | Sort-Object -Descending)) {
        Stop-CiHarnessLinuxProcess -ProcessId $childPid -Signal '-KILL'
    }
    Stop-CiHarnessLinuxProcess -ProcessId $RootProcessId -Signal '-KILL'
'@; New = @'
    & kill -TERM -- "-$RootProcessId" 2>$null
    Start-Sleep -Milliseconds 200
    & kill -KILL -- "-$RootProcessId" 2>$null
'@ }
    @{ Name = 'N3e_assert_exit0'; File = 'scripts/ci/Assert-WinHarnessPesterSuite.ps1'; Old = "catch {`n    exit 1`n}"; New = "catch {`n    exit 0`n}" }
    @{ Name = 'A-M8-if-true-exit0'; File = 'scripts/windows/ci-integration.ps1'; Old = 'exit (Write-CiHarnessIntegrationScriptExitAudit'; New = "if (`$true) { exit 0 }`nexit (Write-CiHarnessIntegrationScriptExitAudit" }
    @{ Name = 'S3b_zero_after_update'; File = 'scripts/windows/ci-shell.ps1'; Old = '$script:FinalExitCode = Complete-CiHarnessShellJob -TestExitCode $testExitCode -CurrentFinalExitCode $script:FinalExitCode'; New = "`$script:FinalExitCode = Complete-CiHarnessShellJob -TestExitCode `$testExitCode -CurrentFinalExitCode `$script:FinalExitCode`n`$script:FinalExitCode = 0" }
)

$results = @()
Push-Location $RepoRoot
try {
    foreach ($m in $mutants) {
        $path = Join-Path $RepoRoot $m.File
        $raw = Get-Content -LiteralPath $path -Raw
        if ($raw -notlike "*$($m.Old)*") {
            $results += [pscustomobject]@{ Name = $m.Name; Red = 'SKIP'; Green = 'SKIP'; Note = 'pattern missing' }
            continue
        }
        $mutated = $raw.Replace($m.Old, $m.New)
        if ($mutated -eq $raw) {
            $results += [pscustomobject]@{ Name = $m.Name; Red = 'SKIP'; Green = 'SKIP'; Note = 'no change' }
            continue
        }
        $originalBytes = [System.IO.File]::ReadAllBytes($path)
        Set-Content -LiteralPath $path -Value $mutated -NoNewline -Encoding utf8
        if (-not (Test-CiHarnessTextFileEndsWithNewline -Path $path)) { Add-Content -LiteralPath $path -Value '' }
        $red = Invoke-HarnessSuite
        $redOk = (Test-RedIsAssertionFailure -Text $red.Text)
        Set-Content -LiteralPath (Join-Path $LogDir "$($m.Name)-RED.log") -Value $red.Text -Encoding utf8
        [System.IO.File]::WriteAllBytes($path, $originalBytes)
        $green = Invoke-HarnessSuite
        $greenOk = ($green.Rc -eq 0)
        Set-Content -LiteralPath (Join-Path $LogDir "$($m.Name)-GREEN.log") -Value $green.Text -Encoding utf8
        $results += [pscustomobject]@{
            Name  = $m.Name
            Red   = if ($redOk) { 'KILL' } else { 'SURVIVE' }
            Green = if ($greenOk) { 'OK' } else { 'FAIL' }
            Note  = "rc_red=$($red.Rc) rc_green=$($green.Rc)"
        }
        Write-Host "$($m.Name) $($results[-1].Red) green=$($results[-1].Green)"
    }
}
finally {
    Pop-Location
}
$results | Format-Table -AutoSize | Out-String | Set-Content -LiteralPath (Join-Path $LogDir 'RESULTS-r7.txt') -Encoding utf8
Write-Host "Logs in $LogDir"
