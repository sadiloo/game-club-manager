#Requires -Modules Pester
BeforeAll {
    . (Join-Path $PSScriptRoot "WinHarnessFirewallConsole.ps1")
}

Describe "Firewall console failures" {
    It "prints failing test lines to stdout" {
        $tmp = [System.IO.Path]::GetTempFileName()
        Mock Write-Host {}
        try {
            Set-Content -LiteralPath $tmp -Value "  Failed MyTest.Method" -Encoding UTF8
            Write-VstestFailureLinesToHost -ConsoleLogPath $tmp
            Should -Invoke Write-Host -ParameterFilter { $Object -match 'CI_FW_CONSOLE_FAIL' } -Times 1
        } finally {
            Remove-Item -LiteralPath $tmp -Force -ErrorAction SilentlyContinue
        }
    }
    It "throws after echoing on non-zero exit" {
        $tmp = [System.IO.Path]::GetTempFileName()
        Mock Write-Host {}
        try {
            Set-Content -LiteralPath $tmp -Value "  Failed Z" -Encoding UTF8
            { Assert-TestPhaseExitWithConsole -PhaseName "dotnet-test-pc-internet-firewall" -Exit 1 -ConsoleLogPath $tmp } |
                Should -Throw '*failed with exit code 1*'
        } finally {
            Remove-Item -LiteralPath $tmp -Force -ErrorAction SilentlyContinue
        }
    }
}
