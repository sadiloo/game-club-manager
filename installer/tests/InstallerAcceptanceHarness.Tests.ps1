Describe "installer acceptance harness" {
    BeforeAll {
        $script:CommonPath = (Resolve-Path (Join-Path $PSScriptRoot "..\tools\acceptance\Invoke-AcceptanceCommon.ps1")).Path
        $script:Common = Get-Content -LiteralPath $script:CommonPath -Raw
    }

    It "Start-CheckpointServerSetup traces blocking harness calls" {
        $script:Common | Should -Match "function Start-CheckpointServerSetup"
        $script:Common | Should -Match "function Write-AcceptanceHarnessTrace"
        $start = $script:Common.IndexOf("function Start-CheckpointServerSetup")
        $end = $script:Common.IndexOf("function Assert-InnoSetupLogNoFailedRuns")
        $body = $script:Common.Substring($start, $end - $start)
        $body | Should -Match "Write-AcceptanceHarnessTrace"
        # Stale since 4a6ae3b (file was never run in CI): the process scan moved into a helper; pin both.
        $body | Should -Match "Get-CheckpointServerSetupProcesses"
        $script:Common | Should -Match ([regex]::Escape('$_.ProcessName -like "CheckpointServerSetup*"'))
        $body | Should -Match "WaitForExit leader"
        $body | Should -Match "Assert-NoCheckpointSetupProcesses"
        $body | Should -Match "Get-SetupLegDescendantPids"
        $script:Common | Should -Match "function Install-ServerSetup"
    }

    It "Install-ServerSetup does not pass scriptblock empty $args to Inno" {
        $script:Common | Should -Match '\$setupArgs'
        $script:Common | Should -Not -Match 'ArgumentList \$args'
    }

    It "ExpectExitCode 0 legs (seed installs) must fail on a non-zero setup exit (R10e)" {
        $start = $script:Common.IndexOf("function Start-CheckpointServerSetup")
        $end = $script:Common.IndexOf("function Assert-InnoSetupLogNoFailedRuns")
        $body = $script:Common.Substring($start, $end - $start)
        $body | Should -Match ([regex]::Escape('if (-not $CallerChecksExit) {'))
        $body | Should -Match ([regex]::Escape('throw "setup leg pin: exit $exitCode expected 0 (leg=$LegLabel) $abort"'))
        ([regex]::Matches($script:Common, '-CallerChecksExit\b')).Count | Should -Be 1
    }

    It "Invoke-AcceptanceDotnetTest rejects a filter that matched no tests and a failed run (R10e leg audit)" {
        $tokens = $null; $parseErrors = $null
        $ast = [System.Management.Automation.Language.Parser]::ParseFile($script:CommonPath, [ref]$tokens, [ref]$parseErrors)
        $fn = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -eq "Invoke-AcceptanceDotnetTest" }, $true))
        $fn.Count | Should -Be 1
        . ([scriptblock]::Create($fn[0].Extent.Text))
        function dotnet {
            foreach ($l in $script:FakeDotnetLines) { $l }
            $global:LASTEXITCODE = $script:FakeDotnetExit
        }
        $script:FakeDotnetExit = 0
        $script:FakeDotnetLines = @("No test matches the given testcase filter ``FullyQualifiedName~Nope``")
        { Invoke-AcceptanceDotnetTest -Label "t-empty" -DotnetArgs @("test") 6>$null } | Should -Throw "*filter matched no tests*"
        $script:FakeDotnetLines = @("Passed!  - Failed:     0, Passed:     0, Skipped:     0, Total:     0")
        { Invoke-AcceptanceDotnetTest -Label "t-zero" -DotnetArgs @("test") 6>$null } | Should -Throw "*filter matched no tests*"
        $script:FakeDotnetExit = 1
        $script:FakeDotnetLines = @("Failed!  - Failed:     1, Passed:     2, Skipped:     0, Total:     3")
        { Invoke-AcceptanceDotnetTest -Label "t-fail" -DotnetArgs @("test") 6>$null } | Should -Throw "*dotnet test failed exit 1*"
        $script:FakeDotnetExit = 0
        $script:FakeDotnetLines = @("Passed!  - Failed:     0, Passed:     3, Skipped:     0, Total:     3, Duration: 1 s")
        { Invoke-AcceptanceDotnetTest -Label "t-ok" -DotnetArgs @("test") 6>$null } | Should -Not -Throw
        $b6 = Get-Content -LiteralPath (Join-Path (Split-Path $script:CommonPath) "Invoke-B6-B12-KioskFirstRun.ps1") -Raw
        ([regex]::Matches($b6, 'Invoke-AcceptanceDotnetTest\s+-Label')).Count | Should -Be 3
        $b6 | Should -Not -Match '(?m)^\s*dotnet\s+test\b'
    }

    It "DEF-21: a non-zero Setup exit is reported with its real code and Inno phase, never as 'Log closed' missing" {
        $start = $script:Common.IndexOf("function Start-CheckpointServerSetup")
        $end = $script:Common.IndexOf("function Assert-InnoSetupLogNoFailedRuns")
        $body = $script:Common.Substring($start, $end - $start)
        $nonZero = $body.IndexOf('            if ($exitCode -ne 0) {')
        $logClosed = $body.IndexOf('Assert-InnoLogClosedForLeg -LogPath')
        $nonZero | Should -BeGreaterThan 0
        $logClosed | Should -BeGreaterThan $nonZero
        $branch = $body.Substring($nonZero, $logClosed - $nonZero)
        $branch | Should -Match ([regex]::Escape('return [PSCustomObject]@{ Process = $proc; ExitCode = $exitCode; LegLabel = $LegLabel; Abort = $abort }'))
        $script:Common | Should -Match ([regex]::Escape('throw "setup exit $($result.ExitCode) leg=$LegLabel exe=$Exe $(Get-InnoLogPostinstallAbort -LogPath $logPath)"'))

        $tokens = $null; $parseErrors = $null
        $ast = [System.Management.Automation.Language.Parser]::ParseFile($script:CommonPath, [ref]$tokens, [ref]$parseErrors)
        $fn = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -eq "Get-InnoLogPostinstallAbort" }, $true))
        $fn.Count | Should -Be 1
        . ([scriptblock]::Create($fn[0].Extent.Text))
        $log = Join-Path ([IO.Path]::GetTempPath()) ("cp-def21-" + [guid]::NewGuid().ToString("N") + ".log")
        try {
            # Shape of the CI log on d71a6a0 (run 45834358940): ParserError, then ABORT; no "Log closed.".
            @(
                "2026-11-26 14:05:42.041   CHECKPOINT_POSTINSTALL_EXEC phase=database",
                "2026-11-26 14:05:42.229   The string is missing the terminator: `".",
                "2026-11-26 14:05:42.291   CHECKPOINT_POSTINSTALL_ABORT phase=database exit=135",
                "2026-11-26 14:05:42.291   CHECKPOINT_POSTINSTALL_FAILED CurRunRecId=0 phase=database exit=135"
            ) | Set-Content -LiteralPath $log -Encoding UTF8
            Get-InnoLogPostinstallAbort -LogPath $log | Should -Be "CHECKPOINT_POSTINSTALL_ABORT phase=database exit=135"
            "x" | Set-Content -LiteralPath $log -Encoding UTF8
            Get-InnoLogPostinstallAbort -LogPath $log | Should -Be ""
        } finally { Remove-Item -LiteralPath $log -Force -ErrorAction SilentlyContinue }
    }

    It "DEF-28: the open-session probe runs a -File script whose path contains a space (R10m)" {
        $tokens = $null; $parseErrors = $null
        $ast = [System.Management.Automation.Language.Parser]::ParseFile($script:CommonPath, [ref]$tokens, [ref]$parseErrors)
        $fn = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -eq "Invoke-InstallerOpenSessionProbe" }, $true))
        $fn.Count | Should -Be 1
        . ([scriptblock]::Create($fn[0].Extent.Text))
        # Windows: the same powershell.exe the leg uses. Elsewhere (box): this host's own executable, or
        # CHECKPOINT_TEST_POWERSHELL_EXE when the host runs as a dotnet tool (ProcessPath is then the dotnet muxer).
        $exe = if ($PSVersionTable.PSEdition -eq "Desktop" -or $IsWindows) { "powershell.exe" }
            elseif ($env:CHECKPOINT_TEST_POWERSHELL_EXE) { $env:CHECKPOINT_TEST_POWERSHELL_EXE }
            else { [Environment]::ProcessPath }
        if ((Split-Path -Leaf $exe) -match '^dotnet') { throw "DEF-28 test: set CHECKPOINT_TEST_POWERSHELL_EXE (host is $exe)" }
        $dir = Join-Path ([IO.Path]::GetTempPath()) ("cp def28 probe " + [guid]::NewGuid().ToString("N"))
        New-Item -ItemType Directory -Force -Path $dir | Out-Null
        try {
            $probe = Join-Path $dir "Get-InstallerOpenSessionCount.ps1"
            @('Write-Output ("COUNT=" + 2)', 'exit 0') | Set-Content -LiteralPath $probe -Encoding UTF8
            $out = Join-Path $dir "probe out.txt"
            $rc = Invoke-InstallerOpenSessionProbe -ScriptPath $probe -OutFile $out -PowerShellExe $exe
            $rc | Should -Be 0
            ((Get-Content -LiteralPath $out | Select-Object -First 1).Trim()) | Should -Be "COUNT=2"
        } finally { Remove-Item -LiteralPath $dir -Recurse -Force -ErrorAction SilentlyContinue }

        $q5 = Get-Content -LiteralPath (Join-Path (Split-Path $script:CommonPath) "Invoke-Q5-InteractiveOpenSessionsProbe.ps1") -Raw
        $q5 | Should -Match ([regex]::Escape('$probeExit = Invoke-InstallerOpenSessionProbe -ScriptPath $scriptPath -OutFile $outFile'))
        $q5 | Should -Not -Match 'Start-Process'
    }

    It "Start-CheckpointServerSetup must not rewrite setup exit codes (DEF-8)" {
        $script:Common | Should -Not -Match "treating as exit"
    }

    It "DEV-22: reused PID with PPID match but earlier CreationDate is not a descendant" {
        $tokens = $null; $parseErrors = $null
        $ast = [System.Management.Automation.Language.Parser]::ParseFile($script:CommonPath, [ref]$tokens, [ref]$parseErrors)
        foreach ($name in @(
                "Convert-SetupLegProcessCreationTime",
                "Test-SetupLegSessionSystemProcessName",
                "Select-SetupLegDescendantPids"
            )) {
            $fn = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -eq $name }, $true))
            $fn.Count | Should -Be 1
            . ([scriptblock]::Create($fn[0].Extent.Text))
        }
        $parentAt = [datetime]::SpecifyKind([datetime]"2026-12-13T18:00:00", "Utc")
        $beforeParent = $parentAt.AddHours(-2)
        $afterParent = $parentAt.AddSeconds(5)
        $procs = @(
            [pscustomobject]@{ ProcessId = 50; ParentProcessId = 4; CreationDate = $parentAt; Name = "CheckpointServerSetup.exe" }
            [pscustomobject]@{ ProcessId = 4; ParentProcessId = 50; CreationDate = $beforeParent; Name = "notepad.exe" }
            [pscustomobject]@{ ProcessId = 51; ParentProcessId = 50; CreationDate = $afterParent; Name = "msiexec.exe" }
        )
        $got = @(Select-SetupLegDescendantPids -RootPid 50 -Processes $procs | Sort-Object)
        $got | Should -Be @(50, 51)
    }

    It "DEV-22: session/system processes are not treated as setup descendants" {
        $tokens = $null; $parseErrors = $null
        $ast = [System.Management.Automation.Language.Parser]::ParseFile($script:CommonPath, [ref]$tokens, [ref]$parseErrors)
        foreach ($name in @(
                "Convert-SetupLegProcessCreationTime",
                "Test-SetupLegSessionSystemProcessName",
                "Select-SetupLegDescendantPids"
            )) {
            $fn = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -eq $name }, $true))
            $fn.Count | Should -Be 1
            . ([scriptblock]::Create($fn[0].Extent.Text))
        }
        $parentAt = [datetime]::SpecifyKind([datetime]"2026-12-13T18:00:00", "Utc")
        $afterParent = $parentAt.AddSeconds(5)
        $procs = @(
            [pscustomobject]@{ ProcessId = 50; ParentProcessId = 4; CreationDate = $parentAt; Name = "CheckpointServerSetup.exe" }
            [pscustomobject]@{ ProcessId = 60; ParentProcessId = 50; CreationDate = $afterParent; Name = "csrss.exe" }
            [pscustomobject]@{ ProcessId = 61; ParentProcessId = 50; CreationDate = $afterParent; Name = "winlogon.exe" }
            [pscustomobject]@{ ProcessId = 62; ParentProcessId = 50; CreationDate = $afterParent; Name = "dwm.exe" }
            [pscustomobject]@{ ProcessId = 63; ParentProcessId = 50; CreationDate = $afterParent; Name = "fontdrvhost.exe" }
            [pscustomobject]@{ ProcessId = 64; ParentProcessId = 50; CreationDate = $afterParent; Name = "smss.exe" }
            [pscustomobject]@{ ProcessId = 65; ParentProcessId = 50; CreationDate = $afterParent; Name = "services.exe" }
            [pscustomobject]@{ ProcessId = 66; ParentProcessId = 50; CreationDate = $afterParent; Name = "wininit.exe" }
            [pscustomobject]@{ ProcessId = 67; ParentProcessId = 50; CreationDate = $afterParent; Name = "lsass.exe" }
            [pscustomobject]@{ ProcessId = 70; ParentProcessId = 50; CreationDate = $afterParent; Name = "msiexec.exe" }
        )
        $got = @(Select-SetupLegDescendantPids -RootPid 50 -Processes $procs | Sort-Object)
        $got | Should -Be @(50, 70)
    }

    It "DEV-22: CreationDate filter is applied against the immediate parent while walking" {
        $tokens = $null; $parseErrors = $null
        $ast = [System.Management.Automation.Language.Parser]::ParseFile($script:CommonPath, [ref]$tokens, [ref]$parseErrors)
        foreach ($name in @(
                "Convert-SetupLegProcessCreationTime",
                "Test-SetupLegSessionSystemProcessName",
                "Select-SetupLegDescendantPids"
            )) {
            $fn = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -eq $name }, $true))
            $fn.Count | Should -Be 1
            . ([scriptblock]::Create($fn[0].Extent.Text))
        }
        $rootAt = [datetime]::SpecifyKind([datetime]"2026-12-13T18:00:00", "Utc")
        $childAt = $rootAt.AddSeconds(10)
        $staleGrand = $rootAt.AddSeconds(5)
        $realGrand = $childAt.AddSeconds(1)
        $procs = @(
            [pscustomobject]@{ ProcessId = 50; ParentProcessId = 1; CreationDate = $rootAt; Name = "CheckpointServerSetup.exe" }
            [pscustomobject]@{ ProcessId = 51; ParentProcessId = 50; CreationDate = $childAt; Name = "msiexec.exe" }
            [pscustomobject]@{ ProcessId = 7; ParentProcessId = 51; CreationDate = $staleGrand; Name = "notepad.exe" }
            [pscustomobject]@{ ProcessId = 52; ParentProcessId = 51; CreationDate = $realGrand; Name = "setup.tmp" }
        )
        $got = @(Select-SetupLegDescendantPids -RootPid 50 -Processes $procs | Sort-Object)
        $got | Should -Be @(50, 51, 52)
    }

    It "DEV-22: alive-after-leader-exit continue still emits the 120s progress log" {
        $start = $script:Common.IndexOf("function Start-CheckpointServerSetup")
        $end = $script:Common.IndexOf("function Assert-InnoSetupLogNoFailedRuns")
        $body = $script:Common.Substring($start, $end - $start)
        $idx = $body.IndexOf('if ($leaderDone -and $aliveLeg.Count -gt 0)')
        $idx | Should -BeGreaterThan 0
        $cont = $body.IndexOf('continue', $idx)
        $cont | Should -BeGreaterThan $idx
        $slice = $body.Substring($idx, $cont - $idx)
        $slice | Should -Match "Write-SetupLegProgressIfDue"
        $slice | Should -Match "Start-Sleep 4 \(descendants alive after leader exit\)"
    }

    It "DEV-22: each setup wait is clamped to the remaining acceptance step budget" {
        $tokens = $null; $parseErrors = $null
        $ast = [System.Management.Automation.Language.Parser]::ParseFile($script:CommonPath, [ref]$tokens, [ref]$parseErrors)
        $fn = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -eq "Get-InstallerAcceptanceEffectiveTimeoutSeconds" }, $true))
        $fn.Count | Should -Be 1
        . ([scriptblock]::Create($fn[0].Extent.Text))
        $now = [datetime]::SpecifyKind([datetime]"2026-12-13T18:00:00", "Utc")
        Get-InstallerAcceptanceEffectiveTimeoutSeconds -RequestedSeconds 2700 -NowUtc $now -DeadlineUtc $null | Should -Be 2700
        Get-InstallerAcceptanceEffectiveTimeoutSeconds -RequestedSeconds 2700 -NowUtc $now -DeadlineUtc $now.AddSeconds(90) | Should -Be 90
        Get-InstallerAcceptanceEffectiveTimeoutSeconds -RequestedSeconds 2700 -NowUtc $now -DeadlineUtc $now.AddSeconds(-1) | Should -Be 0
        $start = $script:Common.IndexOf("function Start-CheckpointServerSetup")
        $end = $script:Common.IndexOf("function Assert-InnoSetupLogNoFailedRuns")
        $body = $script:Common.Substring($start, $end - $start)
        $body | Should -Match ([regex]::Escape('Get-InstallerAcceptanceEffectiveTimeoutSeconds -RequestedSeconds $TimeoutSeconds'))
        $acc = Get-Content -LiteralPath (Join-Path $PSScriptRoot "..\..\scripts\windows\ci-installer-acceptance.ps1") -Raw
        $acc | Should -Match '\$global:InstallerAcceptanceDeadlineUtc'
    }
}
