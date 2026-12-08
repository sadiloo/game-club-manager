#Requires -Modules Pester
BeforeAll {
    . (Join-Path $PSScriptRoot 'Invoke-WinHarnessPester.ps1')
    . (Join-Path $PSScriptRoot 'WinHarnessPesterCi.ps1')
}

Describe "Child pwsh recursion guard (R4)" {
    It "Get-CiHarnessPesterListAvailable returns empty when search path has no Pester module (G15)" {
        $bogus = Join-Path -Path $TestDrive -ChildPath 'empty-pester-search-root'
        New-Item -ItemType Directory -Force -Path $bogus | Out-Null
        @(Get-CiHarnessPesterListAvailable -SearchPath $bogus) | Should -BeNullOrEmpty
    }
    It "sets ChildPwshRecursion exclude tag when __CI_HARNESS_IN_CHILD is set (G12)" {
        $prior = $env:__CI_HARNESS_IN_CHILD
        try {
            $env:__CI_HARNESS_IN_CHILD = '1'
            @(Get-CiHarnessPesterExcludeTags) | Should -Contain 'ChildPwshRecursion'
            Remove-Item Env:__CI_HARNESS_IN_CHILD -ErrorAction SilentlyContinue
            @(Get-CiHarnessPesterExcludeTags).Count | Should -Be 0
        }
        finally {
            if ($null -eq $prior) { Remove-Item Env:__CI_HARNESS_IN_CHILD -ErrorAction SilentlyContinue }
            else { $env:__CI_HARNESS_IN_CHILD = $prior }
        }
    }
    It "harness Pester child probes use Start-CiHarnessTestPwshProcess helper not raw Start-Process" {
        $allScripts = @(Get-ChildItem -Path $PSScriptRoot -Filter '*.ps1' -File | ForEach-Object { $_.FullName })
        $allowlist = @(
            'WinHarnessPesterCi.ps1::Start-CiHarnessTestPwshProcess',
            'WinHarnessPesterCi.ps1::Start-CiHarnessTestPwshProcessDetached',
            'WinHarnessPesterCi.ps1::Start-CiHarnessAssertInvokeProcess',
            'WinHarnessDeadman.ps1::Start-CiHarnessDeadmanSupervisor',
            'ps-entry-smoke.ps1::Invoke-CiEntrySmoke'
        )
        $violations = @(Find-CiHarnessChildPwshLaunchViolations -ScriptPaths $allScripts -AllowedFileFunctions $allowlist)
        $violations | Should -BeNullOrEmpty
    }
    It "AST child-pwsh scan flags raw Start-Process pwsh in a fixture script (R9-5)" {
        $fixture = Join-Path $TestDrive 'bad-start-process.ps1'
        Set-Content -LiteralPath $fixture -Value 'Start-Process -FilePath (Get-Command pwsh).Source -ArgumentList @("-NoProfile")' -Encoding utf8
        $violations = @(Find-CiHarnessChildPwshLaunchViolations -ScriptPaths @($fixture) -AllowedFileFunctions @())
        $violations.Count | Should -BeGreaterThan 0
    }
    It "AST child-pwsh scan flags call-operator invocation of pwsh variable in a fixture script (R9-5)" {
        $fixture = Join-Path $TestDrive 'bad-call-pwsh.ps1'
        Set-Content -LiteralPath $fixture -Value '$pwsh = "pwsh"; & $pwsh -NoProfile -Command "1"' -Encoding utf8
        $violations = @(Find-CiHarnessChildPwshLaunchViolations -ScriptPaths @($fixture) -AllowedFileFunctions @())
        $violations.Count | Should -BeGreaterThan 0
    }
}
