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
        $ciDir = $PSScriptRoot
        $violations = [System.Collections.Generic.List[string]]::new()
        foreach ($path in (Get-ChildItem -Path $ciDir -Filter '*.Tests.ps1' -File)) {
            $text = Get-Content -LiteralPath $path.FullName -Raw
            if ($text -notmatch 'Assert-WinHarnessPesterSuite\.ps1|Invoke-WinHarnessPester\.ps1|WinHarnessPesterChildProbe\.ps1') {
                continue
            }
            $tokens = $null
            $parseErrors = $null
            $ast = [System.Management.Automation.Language.Parser]::ParseFile($path.FullName, [ref]$tokens, [ref]$parseErrors)
            $calls = $ast.FindAll({
                $args[0] -is [System.Management.Automation.Language.CommandAst] -and
                $args[0].GetCommandName() -eq 'Start-Process'
            }, $true)
            foreach ($call in $calls) {
                $extent = $call.Extent.Text
                if ($extent -notmatch 'pwsh|Assert-WinHarnessPesterSuite|Invoke-WinHarnessPester|WinHarnessPesterChildProbe') {
                    continue
                }
                $parentFn = $call.Parent
                while ($null -ne $parentFn -and $parentFn -isnot [System.Management.Automation.Language.FunctionDefinitionAst]) {
                    $parentFn = $parentFn.Parent
                }
                if ($null -eq $parentFn -or $parentFn.Name -ne 'Start-CiHarnessTestPwshProcess') {
                    if ($extent -match 'Assert-WinHarnessPesterSuite|Invoke-WinHarnessPester|WinHarnessPesterChildProbe') {
                        $violations.Add("$($path.Name):$($call.Extent.StartLineNumber)")
                    }
                }
            }
        }
        $violations | Should -BeNullOrEmpty
    }
}
