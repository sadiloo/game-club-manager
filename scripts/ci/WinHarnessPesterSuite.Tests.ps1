#Requires -Modules Pester
BeforeAll {
    $script:InvokePath = Join-Path $PSScriptRoot "Invoke-WinHarnessPester.ps1"
    $script:AssertPath = Join-Path $PSScriptRoot "Assert-WinHarnessPesterSuite.ps1"
}

Describe "Assert-WinHarnessPesterSuite (N3)" {
    It "Invoke-WinHarnessPester throws when Pester module is missing" {
        Mock Get-Module { return @() }
        {
            . $script:InvokePath
            Invoke-WinHarnessPester -ExpectedTotal 1
        } | Should -Throw '*Pester module missing*'
    }
    It "ci suite entry delegates to Invoke with ExpectedTotal" {
        $src = Get-Content -Raw -LiteralPath $script:AssertPath
        $src | Should -Match 'Invoke-WinHarnessPester\.ps1'
        $src | Should -Match 'ExpectedTotal'
        $src | Should -Not -Match 'Install-Module'
    }
}