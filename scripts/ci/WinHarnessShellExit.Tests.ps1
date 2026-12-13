#Requires -Modules Pester
BeforeAll {
    . (Join-Path $PSScriptRoot "WinHarnessShellExit.ps1")
}

Describe "Update-CiHarnessFinalExitCodeFromTest (S3)" {
    It "propagates non-zero test exit" {
        Update-CiHarnessFinalExitCodeFromTest -TestExitCode 5 -CurrentFinal 0 | Should -Be 5
    }
    It "keeps zero final when test passed" {
        Update-CiHarnessFinalExitCodeFromTest -TestExitCode 0 -CurrentFinal 0 | Should -Be 0
    }
    It "M3 regression: forcing zero hides failure" {
        $real = Update-CiHarnessFinalExitCodeFromTest -TestExitCode 2 -CurrentFinal 0
        if ($real -eq 0) { throw 'S3: final exit must not ignore test failure' }
        $real | Should -Be 2
    }
}
