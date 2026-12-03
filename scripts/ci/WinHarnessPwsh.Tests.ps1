#Requires -Modules Pester
BeforeAll {
    . (Join-Path $PSScriptRoot "WinHarnessCommon.ps1")
}

Describe "Get-CiWindowsPwshExe" {
    It "honors CI_PWSH_PATH when file exists" {
        $tmp = [System.IO.Path]::GetTempFileName() + ".exe"
        try {
            Set-Content -LiteralPath $tmp -Value "stub" -Encoding ascii
            $prev = $env:CI_PWSH_PATH
            $env:CI_PWSH_PATH = $tmp
            try {
                Get-CiWindowsPwshExe | Should -Be $tmp
            } finally {
                if ($null -eq $prev) { Remove-Item Env:CI_PWSH_PATH -ErrorAction SilentlyContinue }
                else { $env:CI_PWSH_PATH = $prev }
            }
        } finally {
            Remove-Item -LiteralPath $tmp -Force -ErrorAction SilentlyContinue
        }
    }
    It "resolves pwsh.exe on PATH with semicolon split on Windows" -Skip:(-not ($IsWindows -or $env:OS -match 'Windows')) {
        $exe = Get-CiWindowsPwshExe
        [System.IO.Path]::GetFileName($exe).ToLowerInvariant() | Should -Be 'pwsh.exe'
    }
    It "fails clear when missing" {
        Mock Get-Command { return $null }
        $prevPath = $env:PATH
        $prevCi = $env:CI_PWSH_PATH
        $env:PATH = "C:\nonexistent_dir_for_ci_harness_9ec0"
        Remove-Item Env:CI_PWSH_PATH -ErrorAction SilentlyContinue
        try {
            { Get-CiWindowsPwshExe } | Should -Throw '*CI_PWSH_MISSING*'
        } finally {
            $env:PATH = $prevPath
            if ($prevCi) { $env:CI_PWSH_PATH = $prevCi }
        }
    }
}
