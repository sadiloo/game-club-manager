#Requires -Modules Pester
BeforeAll {
    . (Join-Path $PSScriptRoot 'WinHarnessRunnerSafety.ps1')
    $script:AssertScript = Join-Path $PSScriptRoot 'Assert-WinHarnessPesterSuite.ps1'
    $script:InvokeScript = Join-Path $PSScriptRoot 'Invoke-WinHarnessPester.ps1'
}

Describe "Pester runner must not mask failures (R11, G10)" {
    It "Assert-WinHarnessPesterSuite has no catch that exits 0" {
        Write-Host 'CI_MARKER_ASSERT_PRODUCT_AUDIT'
        # Exact line shape kept for GM09/GM09b kill; unique marker is the Write-Host above.
        Test-CiHarnessScriptHasNoSwallowingCatch -ScriptPath $script:AssertScript | Should -Be $true
    }
    It "Invoke-WinHarnessPester has no catch that exits 0" {
        Write-Host 'CI_MARKER_INVOKE_PRODUCT_AUDIT'
        # Exact line shape kept for GM10 kill; unique marker is the Write-Host above.
        Test-CiHarnessScriptHasNoSwallowingCatch -ScriptPath $script:InvokeScript | Should -Be $true
    }
    It "Assert-WinHarnessPesterSuite has no try/catch around Invoke (N3e)" {
        $tokens = $null
        $parseErrors = $null
        $ast = [System.Management.Automation.Language.Parser]::ParseFile($script:AssertScript, [ref]$tokens, [ref]$parseErrors)
        $catches = $ast.FindAll({ $args[0] -is [System.Management.Automation.Language.CatchClauseAst] }, $true)
        $catches.Count | Should -Be 0
    }
    It "Assert-WinHarnessPesterSuite has no trap or catch and passes the swallowing-catch audit (G10, Option A)" {
        # Option A: audit is enforced by this Pester suite (not a pre-Invoke self-audit in Assert).
        # Product checks: Assert has no traps/catches and passes the swallowing-catch audit.
        # Callsite ledger: Assert/Invoke audit calls live in the dedicated sibling Its above (not in this
        # It body) so GM09b cannot be satisfied by a self-regex in the same test (r10 ruling).
        $tokens = $null
        $parseErrors = $null
        $ast = [System.Management.Automation.Language.Parser]::ParseFile($script:AssertScript, [ref]$tokens, [ref]$parseErrors)
        $parseErrors.Count | Should -Be 0
        $traps = @($ast.FindAll({ $args[0] -is [System.Management.Automation.Language.TrapStatementAst] }, $true))
        $traps.Count | Should -Be 0
        $catches = @($ast.FindAll({ $args[0] -is [System.Management.Automation.Language.CatchClauseAst] }, $true))
        $catches.Count | Should -Be 0
        Write-Host 'CI_MARKER_G10_PRODUCT_AUDIT'
        # Product audit (different line shape than GM09b's exact sibling callsite string).
        $assertAuditOk = Test-CiHarnessScriptHasNoSwallowingCatch -ScriptPath $script:AssertScript
        $assertAuditOk | Should -Be $true -Because 'CI_G10_OPTION_A_PRODUCT_ASSERT_AUDIT_EXPECTED_TRUE'
        Write-Host 'CI_MARKER_G10_ASSERT_CALLSITE'
        $thisFile = $PSCommandPath
        $raw = Get-Content -LiteralPath $thisFile -Raw
        # Sibling dedicated-It callsite only (exact GM09/GM09b string); not emitted by this It body.
        ($raw -match '(?m)^        Test-CiHarnessScriptHasNoSwallowingCatch -ScriptPath \$script:AssertScript \| Should -Be \$true\r?$') |
            Should -Be $true -Because 'CI_G10_ASSERT_CALLSITE_LEDGER_EXPECTED_TRUE'
        Write-Host 'CI_MARKER_G10_INVOKE_CALLSITE'
        ($raw -match '(?m)^        Test-CiHarnessScriptHasNoSwallowingCatch -ScriptPath \$script:InvokeScript \| Should -Be \$true\r?$') |
            Should -Be $true -Because 'CI_G10_INVOKE_CALLSITE_LEDGER_EXPECTED_TRUE'
    }
    It "audit returns false for an empty file (R9-2, G18)" {
        $f = Join-Path $TestDrive 'empty.ps1'
        Set-Content -LiteralPath $f -Value '' -NoNewline -Encoding utf8
        Test-CiHarnessScriptHasNoSwallowingCatch -ScriptPath $f | Should -Be $false
    }
    It "audit returns false for a missing file (R9-2, G18)" {
        $f = Join-Path $TestDrive 'does-not-exist.ps1'
        Test-CiHarnessScriptHasNoSwallowingCatch -ScriptPath $f | Should -Be $false
    }
    It "audit returns false for a file with parse errors (R9-2, G18)" {
        $f = Join-Path $TestDrive 'parse-error.ps1'
        Set-Content -LiteralPath $f -Value 'if ($true { Write-Host "broken"' -Encoding utf8
        Test-CiHarnessScriptHasNoSwallowingCatch -ScriptPath $f | Should -Be $false
    }
    It "audit returns false for catch exit 0 (R9-2, G18)" {
        $f = Join-Path $TestDrive 'catch-exit0.ps1'
        Set-Content -LiteralPath $f -Value 'try { Write-Host "a" } catch { exit 0 }' -Encoding utf8
        Test-CiHarnessScriptHasNoSwallowingCatch -ScriptPath $f | Should -Be $false
    }
    It "audit returns false for empty swallowing catch (R9-2, G18)" {
        $f = Join-Path $TestDrive 'catch-empty.ps1'
        Set-Content -LiteralPath $f -Value 'try { Write-Host "a" } catch { }' -Encoding utf8
        Test-CiHarnessScriptHasNoSwallowingCatch -ScriptPath $f | Should -Be $false
    }
    It "audit returns false for trap exit 0 (R9-2, G18, G21)" {
        $f = Join-Path $TestDrive 'trap-exit0.ps1'
        Set-Content -LiteralPath $f -Value 'trap { exit 0 }; Write-Host "a"' -Encoding utf8
        Test-CiHarnessScriptHasNoSwallowingCatch -ScriptPath $f | Should -Be $false
    }
    It "audit returns false for parenthesized exit (0) (R9-2, G18)" {
        $f = Join-Path $TestDrive 'exit-paren0.ps1'
        Set-Content -LiteralPath $f -Value 'Write-Host "a"; exit (0)' -Encoding utf8
        Test-CiHarnessScriptHasNoSwallowingCatch -ScriptPath $f | Should -Be $false
    }
    It "audit returns false for exit LASTEXITCODE (R9-2, G18, N3e)" {
        $f = Join-Path $TestDrive 'exit-lastexitcode.ps1'
        Set-Content -LiteralPath $f -Value 'Write-Host "a"; exit $LASTEXITCODE' -Encoding utf8
        Test-CiHarnessScriptHasNoSwallowingCatch -ScriptPath $f | Should -Be $false
    }
    It "audit returns false for ErrorAction SilentlyContinue on Invoke call (R9-2, G18)" {
        $f = Join-Path $TestDrive 'invoke-ea.ps1'
        Set-Content -LiteralPath $f -Value '& (Join-Path $PSScriptRoot "Invoke-WinHarnessPester.ps1") -ErrorAction SilentlyContinue; exit 0' -Encoding utf8
        Test-CiHarnessScriptHasNoSwallowingCatch -ScriptPath $f | Should -Be $false
    }
    It "audit returns true for a clean runner fixture ending in exit 0 (R9-2)" {
        $f = Join-Path $TestDrive 'clean-runner.ps1'
        $content = '$ErrorActionPreference = "Stop"' + "`n" + '& (Join-Path $PSScriptRoot "Invoke-WinHarnessPester.ps1")' + "`n" + 'exit 0' + "`n"
        Set-Content -LiteralPath $f -Value $content -NoNewline -Encoding utf8
        Test-CiHarnessScriptHasNoSwallowingCatch -ScriptPath $f | Should -Be $true
    }
    It "audit returns true for catch with Environment::Exit(1) (R9-2, Option A, G21)" {
        $f = Join-Path $TestDrive 'catch-env-exit1.ps1'
        Set-Content -LiteralPath $f -Value 'try { throw "x" } catch { [Environment]::Exit(1) }' -Encoding utf8
        Test-CiHarnessScriptHasNoSwallowingCatch -ScriptPath $f | Should -Be $true
    }
    It "audit returns false for catch Environment::Exit(0) (R10-1, B1, GM14)" {
        $f = Join-Path $TestDrive 'catch-env-exit0.ps1'
        Set-Content -LiteralPath $f -Value 'try { throw "x" } catch { [Environment]::Exit(0) }' -Encoding utf8
        Test-CiHarnessScriptHasNoSwallowingCatch -ScriptPath $f | Should -Be $false
    }
    It "audit returns false for catch System.Environment::Exit(0) (R10-1, B1, GM14)" {
        $f = Join-Path $TestDrive 'catch-sys-env-exit0.ps1'
        Set-Content -LiteralPath $f -Value 'try { throw "x" } catch { [System.Environment]::Exit(0) }' -Encoding utf8
        Test-CiHarnessScriptHasNoSwallowingCatch -ScriptPath $f | Should -Be $false
    }
    It "Invoke-WinHarnessPester script entry uses Environment::Exit on failure (R9-2, Option A, G21)" {
        $tokens = $null
        $parseErrors = $null
        $ast = [System.Management.Automation.Language.Parser]::ParseFile($script:InvokeScript, [ref]$tokens, [ref]$parseErrors)
        $parseErrors.Count | Should -Be 0
        $invokes = @($ast.FindAll({
            $args[0] -is [System.Management.Automation.Language.InvokeMemberExpressionAst] -and
            $args[0].Member -is [System.Management.Automation.Language.StringConstantExpressionAst] -and
            $args[0].Member.Value -eq 'Exit' -and
            $args[0].Expression.Extent.Text -match 'Environment'
        }, $true))
        $invokes.Count | Should -BeGreaterOrEqual 1
        $hasNonZero = $false
        foreach ($im in $invokes) {
            if ($null -ne $im.Arguments -and $im.Arguments.Count -ge 1) {
                $a = $im.Arguments[0]
                if ($a -is [System.Management.Automation.Language.ConstantExpressionAst] -and ($a.Value -is [int]) -and $a.Value -ne 0) {
                    $hasNonZero = $true
                }
            }
        }
        $hasNonZero | Should -Be $true
    }
    It "Invoke-WinHarnessPester child with caller trap exit 0 still exits non-zero (R10-2, B2, GM16)" -Tag 'ChildPwshRecursion' {
        . (Join-Path $PSScriptRoot 'WinHarnessPesterCi.ps1')
        $wrapper = Join-Path $TestDrive 'trap-mask-invoke.ps1'
        $emptySearch = Join-Path $TestDrive 'no-pester-modules'
        New-Item -ItemType Directory -Path $emptySearch -Force | Out-Null
        $invokePath = $script:InvokeScript
        $wrapperBody = @"
trap { exit 0 }
& '$invokePath' -ExpectedTotal 1 -PesterModuleSearchPath '$emptySearch'
"@
        Set-Content -LiteralPath $wrapper -Value $wrapperBody -Encoding utf8
        $run = Start-CiHarnessTestPwshProcess -ArgumentList @('-NoProfile', '-File', $wrapper) -DeadlineMs 60000
        $run.ExitCode | Should -Not -Be 0 -Because "caller trap must not mask Invoke failure (timedOut=$($run.TimedOut) exit=$($run.ExitCode))"
    }
    It "Assert process exits non-zero when Invoke catch uses exit 0 (R10-4, A1, GM11)" -Tag 'ChildPwshRecursion' {
        . (Join-Path $PSScriptRoot 'WinHarnessPesterCi.ps1')
        $ciCopy = Join-Path $TestDrive 'ci-copy-gm11'
        Copy-Item -Path $PSScriptRoot -Destination $ciCopy -Recurse -Force
        $invokeCopy = Join-Path $ciCopy 'Invoke-WinHarnessPester.ps1'
        $raw = Get-Content -LiteralPath $invokeCopy -Raw
        $raw2 = $raw.Replace('[Environment]::Exit(1)', 'exit 0')
        ($raw2 -ne $raw) | Should -Be $true
        Set-Content -LiteralPath $invokeCopy -Value $raw2 -NoNewline -Encoding utf8NoBOM
        $assertCopy = Join-Path $ciCopy 'Assert-WinHarnessPesterSuite.ps1'
        # Real Pester search path so Assert's module pre-check passes and Invoke actually runs
        # (empty search short-circuited before artifact/exit checks — Z1/Z4 survivors).
        $pesterMod = @(Get-Module -ListAvailable -Name Pester | Sort-Object Version -Descending | Select-Object -First 1)
        $pesterMod.Count | Should -BeGreaterThan 0
        $pesterSearch = Split-Path -Parent $pesterMod[0].ModuleBase
        # Wrong ExpectedTotal: Invoke runs the suite, writes artifact, then fails; mutated exit 0.
        # Assert must still exit non-zero via artifact total/failed and/or child ExitCode (Z6).
        $run = Start-CiHarnessTestPwshProcess -ArgumentList @(
            '-NoProfile', '-File', $assertCopy, '-ExpectedTotal', '99999', '-PesterModuleSearchPath', $pesterSearch
        ) -DeadlineMs 300000
        $run.ExitCode | Should -Not -Be 0 -Because "Assert must not pass when Invoke exits 0 on failure (timedOut=$($run.TimedOut) exit=$($run.ExitCode))"
    }
    It "Assert Invoke child inherits nested __CI_HARNESS_IN_CHILD to prevent re-entry hang (R10-4)" {
        $raw = Get-Content -LiteralPath $script:AssertScript -Raw
        $raw | Should -Match "invokeChildFlag = if \(\`$env:__CI_HARNESS_IN_CHILD -eq '1'\) \{ '1' \} else \{ '0' \}"
        $raw | Should -Match "'__CI_HARNESS_IN_CHILD' = \`$invokeChildFlag"
    }
    It "Option A removed self-audit anchors are absent from product scripts (R10-5, A2)" {
        $repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
        $productScripts = @(
            Get-ChildItem -Path (Join-Path $repoRoot 'scripts/ci') -Filter '*.ps1' -File |
                Where-Object { $_.Name -notlike '*.Tests.ps1' }
        )
        $winDir = Join-Path $repoRoot 'scripts/windows'
        if (Test-Path -LiteralPath $winDir) {
            $productScripts += @(
                Get-ChildItem -Path $winDir -Filter '*.ps1' -File |
                    Where-Object { $_.Name -notlike '*.Tests.ps1' }
            )
        }
        foreach ($f in $productScripts) {
            $raw = Get-Content -LiteralPath $f.FullName -Raw
            $raw | Should -Not -Match 'CI_ASSERT_RUNNER_SWALLOWS_FAILURES' -Because $f.Name
            $raw | Should -Not -Match 'Test-CiHarnessScriptHasNoSwallowingCatch\s+-ScriptPath\s+\$PSCommandPath' -Because $f.Name
        }
        $assertRaw = Get-Content -LiteralPath $script:AssertScript -Raw
        $assertRaw | Should -Not -Match 'WinHarnessRunnerSafety\.ps1'
    }
    It "Assert process exits non-zero when Invoke catch uses Environment::Exit(0) (R10-4, A1, GM12)" -Tag 'ChildPwshRecursion' {
        . (Join-Path $PSScriptRoot 'WinHarnessPesterCi.ps1')
        $ciCopy = Join-Path $TestDrive 'ci-copy-gm12'
        Copy-Item -Path $PSScriptRoot -Destination $ciCopy -Recurse -Force
        $invokeCopy = Join-Path $ciCopy 'Invoke-WinHarnessPester.ps1'
        $raw = Get-Content -LiteralPath $invokeCopy -Raw
        $raw2 = $raw.Replace('[Environment]::Exit(1)', '[Environment]::Exit(0)')
        ($raw2 -ne $raw) | Should -Be $true
        Set-Content -LiteralPath $invokeCopy -Value $raw2 -NoNewline -Encoding utf8NoBOM
        $assertCopy = Join-Path $ciCopy 'Assert-WinHarnessPesterSuite.ps1'
        # Real Pester search path so Assert's module pre-check passes and Invoke actually runs
        # (empty search short-circuited before artifact/exit checks — Z1/Z4 survivors).
        $pesterMod = @(Get-Module -ListAvailable -Name Pester | Sort-Object Version -Descending | Select-Object -First 1)
        $pesterMod.Count | Should -BeGreaterThan 0
        $pesterSearch = Split-Path -Parent $pesterMod[0].ModuleBase
        # Wrong ExpectedTotal: Invoke runs the suite, writes artifact, then fails; mutated Exit(0).
        # Assert must still exit non-zero via artifact total/failed and/or child ExitCode (Z6).
        $run = Start-CiHarnessTestPwshProcess -ArgumentList @(
            '-NoProfile', '-File', $assertCopy, '-ExpectedTotal', '99999', '-PesterModuleSearchPath', $pesterSearch
        ) -DeadlineMs 300000
        $run.ExitCode | Should -Not -Be 0 -Because "Assert must not pass when Invoke Environment::Exit(0) on failure (timedOut=$($run.TimedOut) exit=$($run.ExitCode))"
    }
}
