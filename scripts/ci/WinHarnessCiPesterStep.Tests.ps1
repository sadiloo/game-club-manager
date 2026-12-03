#Requires -Modules Pester
BeforeAll {
    $repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
    $script:CiYaml = Get-Content -Raw -LiteralPath (Join-Path $repoRoot ".github/workflows/ci.yml")
    $script:InvokeScript = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot "Invoke-WinHarnessPester.ps1")
}

Describe "CI runs harness Pester self-tests (H-1)" {
    It "linux job invokes Invoke-WinHarnessPester.ps1" {
        if ($script:CiYaml -notmatch 'name: win harness pester self-tests') {
            throw 'ci.yml: missing win harness pester self-tests step'
        }
        if ($script:CiYaml -notmatch 'Invoke-WinHarnessPester\.ps1') {
            throw 'ci.yml: must run Invoke-WinHarnessPester.ps1'
        }
        $true | Should -Be $true
    }
    It "harness pester step does not use continue-on-error" {
        if ($script:CiYaml -match '(?ms)name: win harness pester self-tests[^\n]*\n\s+continue-on-error:\s*true') {
            throw 'ci.yml: win harness pester step must not use continue-on-error'
        }
        $true | Should -Be $true
    }
    It "Invoke-WinHarnessPester fails on wrong test count" {
        $script:InvokeScript | Should -Match 'expected exactly'
        $script:InvokeScript | Should -Match 'throw "Invoke-WinHarnessPester'
    }
}
