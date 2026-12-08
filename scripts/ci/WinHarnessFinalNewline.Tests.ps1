#Requires -Modules Pester
BeforeAll {
    $repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
    . (Join-Path $PSScriptRoot "WinHarnessFinalNewline.ps1")
    $script:MergeBase = '0af6267abfe993dccb9369e08ddf2e0fd16df162'
}

Describe "PR diff final newlines (R8)" {
    It "every text file in diff against main ends with newline" {
        { Test-CiHarnessPrDiffPathsEndWithNewline -RepoRoot $repoRoot -MergeBaseCommit $script:MergeBase } | Should -Not -Throw
    }
    It "detects stripped final newline on a temp file" {
        $tmpRoot = if ([string]::IsNullOrWhiteSpace($env:TEMP)) { '/tmp' } else { $env:TEMP }
        $tmp = Join-Path $tmpRoot "win-harness-nl-test.txt"
        Set-Content -LiteralPath $tmp -Value 'x' -NoNewline -Encoding utf8
        Test-CiHarnessTextFileEndsWithNewline -Path $tmp | Should -Be $false
        Remove-Item -LiteralPath $tmp -Force
    }
}
