#Requires -Modules Pester
BeforeAll {
    $repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
    . (Join-Path $PSScriptRoot "WinHarnessPhaseInventoryGate.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessProcessExit.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessDotNetPhase.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessProcessTree.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessShellList.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessDeadman.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessSchedule.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessPesterCi.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessCiYaml.ps1")
    $script:IntegrationPath = Join-Path $repoRoot "scripts/windows/ci-integration.ps1"
    $script:ShellPath = Join-Path $repoRoot "scripts/windows/ci-shell.ps1"
    $script:AssertPesterPath = Join-Path $PSScriptRoot "Assert-WinHarnessPesterSuite.ps1"
    $script:WorkflowPath = Join-Path $repoRoot ".github/workflows/ci.yml"
}

Describe "ci-integration driver behaviour" {
    It "inventory gate fails when dotnet-test discovered=0 (not skip)" {
        {
            Invoke-CiHarnessPhaseInventoryIfScheduled -PhaseName 'dotnet-test-net10-server' -Discovered 0 `
                -Executed 0 -Passed 0 -Failed 0 -Skipped 0
        } | Should -Throw '*discovered=0*'
    }
    It "skips inventory gate for non-test phases with discovered=0" {
        {
            Invoke-CiHarnessPhaseInventoryIfScheduled -PhaseName 'dotnet-build-net10-server' -Discovered 0 `
                -Executed 0 -Passed 0 -Failed 0 -Skipped 0
        } | Should -Not -Throw
    }
    It "Write-CiHarnessIntegrationScriptExitAudit preserves failing exit code" {
        $logged = [System.Collections.Generic.List[string]]::new()
        Write-CiHarnessIntegrationScriptExitAudit -FinalExitCode 124 -LogPhase { param($l) [void]$logged.Add($l) } |
            Should -Be 124
        ($logged -join "`n") | Should -Match 'FinalExitCode=124'
    }
    It "integration exit statement uses harness exit audit helper" {
        Test-CiHarnessDriverScriptExitUsesFinalResolver -ScriptPath $script:IntegrationPath `
            -AllowedCommandNames @('Write-CiHarnessIntegrationScriptExitAudit') |
            Should -Be $true
    }
    It "integration watchdog schedules inventory through Invoke-CiHarnessPhaseInventoryIfScheduled" {
        $tokens = $null
        $parseErrors = $null
        $ast = [System.Management.Automation.Language.Parser]::ParseFile($script:IntegrationPath, [ref]$tokens, [ref]$parseErrors)
        $calls = $ast.FindAll({
            $args[0] -is [System.Management.Automation.Language.CommandAst] -and
            $args[0].GetCommandName() -eq 'Invoke-CiHarnessPhaseInventoryIfScheduled'
        }, $true)
        $calls.Count | Should -BeGreaterThan 0
    }
}

Describe "ci-shell driver behaviour" {
    It "ci-shell script calls Invoke-CiHarnessShellDeadmanArm" {
        $tokens = $null
        $parseErrors = $null
        $ast = [System.Management.Automation.Language.Parser]::ParseFile($script:ShellPath, [ref]$tokens, [ref]$parseErrors)
        $calls = $ast.FindAll({
            $args[0] -is [System.Management.Automation.Language.CommandAst] -and
            $args[0].GetCommandName() -eq 'Invoke-CiHarnessShellDeadmanArm'
        }, $true)
        $calls.Count | Should -BeGreaterThan 0
    }
    It "shell deadman arm executes Start-CiHarnessDeadmanSupervisor path" {
        Mock Start-Process { return [pscustomobject]@{ Id = 4242; Handle = 1 } }
        $logged = [System.Collections.Generic.List[string]]::new()
        {
            Invoke-CiHarnessShellDeadmanArm -PwshExe 'pwsh' -ArgumentList @('-File', 'x') -WorkingDirectory (Get-Location).Path `
                -LogPhase { param($l) [void]$logged.Add($l) } -StepLabel 'shell-integration'
        } | Should -Not -Throw
        ($logged -join "`n") | Should -Match 'CI_DEADMAN armed step=shell-integration'
    }
    It "Complete-CiHarnessShellJob propagates failing dotnet phase exit" {
        Complete-CiHarnessShellJob -TestExitCode 17 -CurrentFinalExitCode 0 | Should -Be 17
    }
    It "discarded Invoke-CiHarnessDotNetPhase result still fails shell job" {
        $phaseExit = 5
        $final = Complete-CiHarnessShellJob -TestExitCode $phaseExit -CurrentFinalExitCode 0
        $final | Should -Be $phaseExit
        $final | Should -Not -Be 0
    }
    It "Invoke-CiHarnessShellDotNetTestPhase uses phase cap table not inline ms literal" {
        $caps = Initialize-CiHarnessPhaseCapTable -StepKey 'shell'
        $deadline = (Get-Date).AddHours(2)
        Mock Invoke-CiHarnessDotNetPhase { return 0 }
        $null = Invoke-CiHarnessShellDotNetTestPhase -PhaseName 'dotnet-test-windows-shell' -ArgumentList @('test') `
            -PhaseCapTable $caps -GlobalDeadline $deadline -WorkingDirectory $repoRoot `
            -LogHost { param($l) } -LogPhase { param($l) }
        Should -Invoke Invoke-CiHarnessDotNetPhase -ParameterFilter {
            $PhaseCapMs -eq 3184000
        }
    }
    It "shell inventory helper logs phase discovered count" {
        $hostLog = [System.Collections.Generic.List[string]]::new()
        $phaseLog = [System.Collections.Generic.List[string]]::new()
        $out = @('SHELL_LIST_TEST alpha', 'SHELL_LIST_COUNT=2')
        Write-CiShellInventoryDiscoveryLogs -InventoryOutput $out `
            -LogHost { param($l) [void]$hostLog.Add($l) } -LogPhase { param($l) [void]$phaseLog.Add($l) } | Should -Be 2
        $phaseLog | Should -Contain 'SHELL_LIST discovered=2'
        $hostLog | Should -Contain 'SHELL_LIST_COUNT=2'
    }
    It "shell exit uses Complete-CiHarnessShellJob via driver script resolver" {
        Test-CiHarnessDriverScriptExitUsesFinalResolver -ScriptPath $script:ShellPath `
            -AllowedCommandNames @('Complete-CiHarnessShellJob') | Should -Be $true
    }
}

Describe "dotnet phase timeout behaviour" {
    It "returns zero effective ms when global deadline has passed" {
        $deadline = (Get-Date).AddMinutes(-1)
        Get-CiHarnessGlobalEffectiveTimeoutMs -PhaseCapMs 600000 -GlobalDeadline $deadline | Should -Be 0
    }
    It "watchdog kills process tree helper for timeout path" {
        Mock Stop-CiHarnessProcessTree { param($RootProcessId) $script:TreeKillPid = $RootProcessId }
        $proc = [pscustomobject]@{
            Id       = 424242
            Handle   = 1
            ExitCode = 0
        }
        $proc | Add-Member -MemberType ScriptMethod -Name WaitForExit -Value { param([int]$t) return $false }
        Mock Start-Process { return $proc }
        $code = Invoke-CiHarnessDotNetPhase -PhaseName 'dotnet-test-windows-shell' -ArgumentList @('test') `
            -PhaseCapMs 1000 -GlobalDeadline ((Get-Date).AddHours(1)) -PhaseCapTable @{ 'dotnet-test-windows-shell' = 1 } `
            -LogHost { param($l) } -LogPhase { param($l) } -WorkingDirectory (Get-Location).Path
        $code | Should -Be 124
        Should -Invoke Stop-CiHarnessProcessTree -ParameterFilter { $RootProcessId -eq 424242 }
    }
    It "Stop-CiHarnessProcessTree kills descendant processes on Linux (X-tree-root-only)" -Skip:($IsWindows -or $env:OS -match 'Windows') {
        $pidFile = [IO.Path]::GetTempFileName()
        $rootScript = @"
`$pidFile = '$pidFile'
`$p1 = Start-Process -FilePath /bin/sleep -ArgumentList 60 -PassThru -NoNewWindow
`$p2 = Start-Process -FilePath /bin/sleep -ArgumentList 60 -PassThru -NoNewWindow
Set-Content -LiteralPath `$pidFile -Value @(`$p1.Id, `$p2.Id)
Wait-Process -Id @(`$p1.Id, `$p2.Id)
"@
        $root = Start-CiHarnessTestPwshProcessDetached -ArgumentList @('-NoProfile', '-Command', $rootScript) -DeadlineMs 30000
        $recorded = @()
        $alive = @()
        $polls = 0
        $sw = [System.Diagnostics.Stopwatch]::StartNew()
        $deadline = (Get-Date).AddSeconds(15)
        try {
            while ((Get-Date) -lt $deadline) {
                $polls++
                if (Test-Path -LiteralPath $pidFile) {
                    $recorded = @(Get-Content -LiteralPath $pidFile | Where-Object { $_ -match '^\d+$' } | ForEach-Object { [int]$_ })
                    if ($recorded.Count -ge 2) {
                        $alive = @($recorded | Where-Object { $null -ne (Get-Process -Id $_ -ErrorAction SilentlyContinue) })
                        if ($alive.Count -ge 2) { break }
                    }
                }
                Start-Sleep -Milliseconds 50
            }
            $timeline = "polled=$polls elapsedMs=$($sw.ElapsedMilliseconds) recorded=[$($recorded -join ',')] alive=[$($alive -join ',')]"
            $recorded.Count | Should -Be 2 -Because "wait loop deadline reached before 2 child PIDs were recorded ($timeline)"
            $alive.Count | Should -Be 2 -Because "wait loop deadline reached before 2 child PIDs were alive ($timeline)"
            Stop-CiHarnessProcessTree -RootProcessId $root.Id
            Test-CiHarnessProcessTreeHasNoChildren -RootProcessId $root.Id | Should -Be $true
            foreach ($rp in $recorded) {
                Get-Process -Id $rp -ErrorAction SilentlyContinue | Should -BeNullOrEmpty
            }
        }
        finally {
            foreach ($rp in $recorded) {
                Stop-CiHarnessLinuxProcess -ProcessId $rp -Signal '-KILL' -ErrorAction SilentlyContinue 2>$null
            }
            Stop-CiHarnessProcessTree -RootProcessId $root.Id -ErrorAction SilentlyContinue
            Remove-Item -LiteralPath $pidFile -Force -ErrorAction SilentlyContinue
        }
    }
    It "Get-CiHarnessLinuxDescendantPids throws CI_PROCESS_TREE_PGREP_MISSING when pgrep is unavailable (R9-4)" -Skip:($IsWindows -or $env:OS -match 'Windows') {
        $origPath = $env:PATH
        $emptyBin = Join-Path $TestDrive 'no-pgrep-bin'
        New-Item -ItemType Directory -Path $emptyBin -Force | Out-Null
        try {
            $env:PATH = $emptyBin
            { Get-CiHarnessLinuxDescendantPids -ParentProcessId $PID } | Should -Throw '*CI_PROCESS_TREE_PGREP_MISSING*'
        }
        finally {
            $env:PATH = $origPath
        }
    }
    It "Stop-CiHarnessProcessDescendants stops descendants while root stays alive (R9-4, G20)" -Skip:($IsWindows -or $env:OS -match 'Windows') {
        $pidFile = [IO.Path]::GetTempFileName()
        $rootScript = @"
`$pidFile = '$pidFile'
`$p1 = Start-Process -FilePath /bin/sleep -ArgumentList 60 -PassThru -NoNewWindow
`$p2 = Start-Process -FilePath /bin/sleep -ArgumentList 60 -PassThru -NoNewWindow
Set-Content -LiteralPath `$pidFile -Value @(`$p1.Id, `$p2.Id)
Start-Sleep -Seconds 60
"@
        $root = Start-CiHarnessTestPwshProcessDetached -ArgumentList @('-NoProfile', '-Command', $rootScript) -DeadlineMs 30000
        $recorded = @()
        $sw = [System.Diagnostics.Stopwatch]::StartNew()
        $deadline = (Get-Date).AddSeconds(15)
        $polls = 0
        $alive = @()
        try {
            while ((Get-Date) -lt $deadline) {
                $polls++
                if (Test-Path -LiteralPath $pidFile) {
                    $recorded = @(Get-Content -LiteralPath $pidFile | Where-Object { $_ -match '^\d+$' } | ForEach-Object { [int]$_ })
                    if ($recorded.Count -ge 2) {
                        $alive = @($recorded | Where-Object { $null -ne (Get-Process -Id $_ -ErrorAction SilentlyContinue) })
                        if ($alive.Count -ge 2) { break }
                    }
                }
                Start-Sleep -Milliseconds 50
            }
            $alive.Count | Should -Be 2 -Because "polled $polls times over $($sw.ElapsedMilliseconds)ms; recorded=[$($recorded -join ',')] alive=[$($alive -join ',')]"
            Test-CiHarnessProcessTreeHasNoChildren -RootProcessId $root.Id | Should -Be $false
            Stop-CiHarnessProcessDescendants -RootProcessId $root.Id
            Get-Process -Id $root.Id -ErrorAction SilentlyContinue | Should -Not -BeNullOrEmpty
            Test-CiHarnessProcessTreeHasNoChildren -RootProcessId $root.Id | Should -Be $true
            foreach ($rp in $recorded) {
                Get-Process -Id $rp -ErrorAction SilentlyContinue | Should -BeNullOrEmpty
            }
        }
        finally {
            foreach ($rp in $recorded) {
                Stop-CiHarnessLinuxProcess -ProcessId $rp -Signal '-KILL' -ErrorAction SilentlyContinue 2>$null
            }
            Stop-CiHarnessProcessTree -RootProcessId $root.Id -ErrorAction SilentlyContinue
            Remove-Item -LiteralPath $pidFile -Force -ErrorAction SilentlyContinue
        }
    }
    It "Stop-CiHarnessProcessTree escalates to KILL for descendants ignoring TERM (R9-4, G23, G8)" -Skip:($IsWindows -or $env:OS -match 'Windows') {
        $pidFile = [IO.Path]::GetTempFileName()
        $shFile = Join-Path $TestDrive 'ignore-term.sh'
        Set-Content -LiteralPath $shFile -Value "trap '' TERM`nexec /bin/sleep 60`n" -NoNewline -Encoding utf8
        $rootScript = @"
`$pidFile = '$pidFile'
`$p1 = Start-Process -FilePath /bin/sh -ArgumentList @('$shFile') -PassThru -NoNewWindow
`$p2 = Start-Process -FilePath /bin/sh -ArgumentList @('$shFile') -PassThru -NoNewWindow
Set-Content -LiteralPath `$pidFile -Value @(`$p1.Id, `$p2.Id)
Start-Sleep -Seconds 60
"@
        $root = Start-CiHarnessTestPwshProcessDetached -ArgumentList @('-NoProfile', '-Command', $rootScript) -DeadlineMs 30000
        $recorded = @()
        $sw = [System.Diagnostics.Stopwatch]::StartNew()
        $deadline = (Get-Date).AddSeconds(15)
        $polls = 0
        $alive = @()
        try {
            while ((Get-Date) -lt $deadline) {
                $polls++
                if (Test-Path -LiteralPath $pidFile) {
                    $recorded = @(Get-Content -LiteralPath $pidFile | Where-Object { $_ -match '^\d+$' } | ForEach-Object { [int]$_ })
                    if ($recorded.Count -ge 2) {
                        $alive = @($recorded | Where-Object { $null -ne (Get-Process -Id $_ -ErrorAction SilentlyContinue) })
                        if ($alive.Count -ge 2) { break }
                    }
                }
                Start-Sleep -Milliseconds 50
            }
            $alive.Count | Should -Be 2 -Because "polled $polls times over $($sw.ElapsedMilliseconds)ms; recorded=[$($recorded -join ',')] alive=[$($alive -join ',')]"
            Stop-CiHarnessProcessTree -RootProcessId $root.Id
            foreach ($rp in $recorded) {
                Get-Process -Id $rp -ErrorAction SilentlyContinue | Should -BeNullOrEmpty
            }
        }
        finally {
            foreach ($rp in $recorded) {
                Stop-CiHarnessLinuxProcess -ProcessId $rp -Signal '-KILL' -ErrorAction SilentlyContinue 2>$null
            }
            Stop-CiHarnessProcessTree -RootProcessId $root.Id -ErrorAction SilentlyContinue
            Remove-Item -LiteralPath $pidFile -Force -ErrorAction SilentlyContinue
        }
    }
    It "Invoke-CiHarnessDotNetPhase returns 124 on timeout not zero" {
        $proc = [pscustomobject]@{ Id = 515151; Handle = 1; ExitCode = 0 }
        $proc | Add-Member -MemberType ScriptMethod -Name WaitForExit -Value { param([int]$t) return $false }
        Mock Start-Process { return $proc }
        Mock Stop-CiHarnessProcessTree { }
        $code = Invoke-CiHarnessDotNetPhase -PhaseName 'dotnet-test-windows-shell' -ArgumentList @('test') `
            -PhaseCapMs 1000 -GlobalDeadline ((Get-Date).AddHours(1)) -PhaseCapTable @{ 'dotnet-test-windows-shell' = 1 } `
            -LogHost { param($l) } -LogPhase { param($l) } -WorkingDirectory (Get-Location).Path
        $code | Should -Be 124
        $code | Should -Not -Be 0
    }
}

Describe "Pester CI child process behaviour" {
    It "Invoke-WinHarnessPester child fails without Pester module search path" -Tag 'ChildPwshRecursion' {
        $pin = Get-CiHarnessPesterExpectedTotalFromWorkflow -WorkflowPath $script:WorkflowPath
        Invoke-CiHarnessPesterChildProcess -Mode 'Invoke' -ExpectedTotal $pin | Should -Not -Be 0
    }
    It "ci.yml ExpectedTotal matches enforcement helper" {
        Get-CiHarnessPesterExpectedTotalFromWorkflow -WorkflowPath $script:WorkflowPath | Should -Be 178
    }
}
