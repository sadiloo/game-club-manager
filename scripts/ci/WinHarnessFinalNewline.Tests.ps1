#Requires -Modules Pester
BeforeAll {
    $repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
    . (Join-Path $PSScriptRoot "WinHarnessFinalNewline.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessMergeBase.ps1")
}

Describe "PR diff final newlines (R8)" {
    It "every text file in diff against main ends with newline" {
        { Test-CiHarnessPrDiffPathsEndWithNewline -RepoRoot $repoRoot } | Should -Not -Throw
    }
    It "detects stripped final newline on a temp file" {
        $tmpRoot = if ([string]::IsNullOrWhiteSpace($env:TEMP)) { '/tmp' } else { $env:TEMP }
        $tmp = Join-Path $tmpRoot "win-harness-nl-test.txt"
        Set-Content -LiteralPath $tmp -Value 'x' -NoNewline -Encoding utf8
        Test-CiHarnessTextFileEndsWithNewline -Path $tmp | Should -Be $false
        Remove-Item -LiteralPath $tmp -Force
    }
    It "fails when merge base commit does not resolve" {
        { Test-CiHarnessPrDiffPathsEndWithNewline -RepoRoot $repoRoot -MergeBaseCommit '0000000000000000000000000000000000000000' } |
            Should -Throw '*merge base missing*'
    }
    It "uses the same named merge base in code and tests" {
        Get-CiHarnessPrMergeBaseCommit | Should -Be '0af6267abfe993dccb9369e08ddf2e0fd16df162'
    }
    It "uses full git diff name list without truncation (G11)" {
        $path = Join-Path $PSScriptRoot 'WinHarnessFinalNewline.ps1'
        $text = Get-Content -LiteralPath $path -Raw
        $text | Should -Not -Match 'diff --name-only[^\n]*Select-Object\s+-First'
    }
}
