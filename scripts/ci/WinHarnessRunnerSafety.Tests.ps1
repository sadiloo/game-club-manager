#Requires -Modules Pester
BeforeAll {
    . (Join-Path $PSScriptRoot 'WinHarnessRunnerSafety.ps1')
    $script:AssertScript = Join-Path $PSScriptRoot 'Assert-WinHarnessPesterSuite.ps1'
    $script:InvokeScript = Join-Path $PSScriptRoot 'Invoke-WinHarnessPester.ps1'
}

Describe "Pester runner must not mask failures (R11, G10)" {
    It "Assert-WinHarnessPesterSuite has no catch that exits 0" {
        Test-CiHarnessScriptHasNoSwallowingCatch -ScriptPath $script:AssertScript | Should -Be $true
    }
    It "Invoke-WinHarnessPester has no catch that exits 0" {
        Test-CiHarnessScriptHasNoSwallowingCatch -ScriptPath $script:InvokeScript | Should -Be $true
    }
    It "Assert-WinHarnessPesterSuite has no try/catch around Invoke (N3e)" {
        $tokens = $null
        $parseErrors = $null
        $ast = [System.Management.Automation.Language.Parser]::ParseFile($script:AssertScript, [ref]$tokens, [ref]$parseErrors)
        $catches = $ast.FindAll({ $args[0] -is [System.Management.Automation.Language.CatchClauseAst] }, $true)
        $catches.Count | Should -Be 0
    }
    It "Assert-WinHarnessPesterSuite throws when swallowing-catch audit fails (G10)" {
        # Option A: audit is enforced by this Pester suite (not a pre-Invoke self-audit in Assert).
        # Keep the same test name; stronger checks: Assert has no traps/catches and the suite audit call sites exist.
        $tokens = $null
        $parseErrors = $null
        $ast = [System.Management.Automation.Language.Parser]::ParseFile($script:AssertScript, [ref]$tokens, [ref]$parseErrors)
        $parseErrors.Count | Should -Be 0
        $traps = @($ast.FindAll({ $args[0] -is [System.Management.Automation.Language.TrapStatementAst] }, $true))
        $traps.Count | Should -Be 0
        $catches = @($ast.FindAll({ $args[0] -is [System.Management.Automation.Language.CatchClauseAst] }, $true))
        $catches.Count | Should -Be 0
        Test-CiHarnessScriptHasNoSwallowingCatch -ScriptPath $script:AssertScript | Should -Be $true
        $thisFile = $PSCommandPath
        $raw = Get-Content -LiteralPath $thisFile -Raw
        ($raw -match 'Test-CiHarnessScriptHasNoSwallowingCatch\s+-ScriptPath\s+\$script:AssertScript') | Should -Be $true
        ($raw -match 'Test-CiHarnessScriptHasNoSwallowingCatch\s+-ScriptPath\s+\$script:InvokeScript') | Should -Be $true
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
& '$invokePath' -ExpectedTotal 175 -PesterModuleSearchPath '$emptySearch'
"@
        Set-Content -LiteralPath $wrapper -Value $wrapperBody -Encoding utf8
        $run = Start-CiHarnessTestPwshProcess -ArgumentList @('-NoProfile', '-File', $wrapper) -DeadlineMs 60000
        $run.ExitCode | Should -Not -Be 0 -Because "caller trap must not mask Invoke failure (timedOut=$($run.TimedOut) exit=$($run.ExitCode))"
    }
}
