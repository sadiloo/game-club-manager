# Windows CI harness shared helpers (S51-C1).
$ErrorActionPreference = "Stop"
$script:CiPwshResolvedPath = $null

function Get-CiWindowsPwshExe {
    if (-not [string]::IsNullOrWhiteSpace($env:CI_PWSH_PATH) -and (Test-Path -LiteralPath $env:CI_PWSH_PATH)) {
        $script:CiPwshResolvedPath = $env:CI_PWSH_PATH
        return $env:CI_PWSH_PATH
    }
    if ($IsWindows -or $env:OS -match 'Windows') {
        $parts = @()
        if (-not [string]::IsNullOrWhiteSpace($env:PATH)) {
            $parts = $env:PATH -split ';'
        }
        foreach ($dir in $parts) {
            if ([string]::IsNullOrWhiteSpace($dir)) { continue }
            $candidate = Join-Path $dir "pwsh.exe"
            if (Test-Path -LiteralPath $candidate) {
                $script:CiPwshResolvedPath = $candidate
                return $candidate
            }
        }
    }
    $cmd = Get-Command -Name pwsh.exe -ErrorAction SilentlyContinue
    if ($cmd -and $cmd.Source) {
        $script:CiPwshResolvedPath = $cmd.Source
        return $cmd.Source
    }
    $cmd2 = Get-Command -Name pwsh -ErrorAction SilentlyContinue
    if ($cmd2 -and $cmd2.Source) {
        $script:CiPwshResolvedPath = $cmd2.Source
        return $cmd2.Source
    }
    throw 'CI_PWSH_MISSING: PowerShell 7 (pwsh.exe) not found on PATH; set CI_PWSH_PATH'
}

function Write-CiPwshResolvedOnce {
    if ($script:CiPwshResolvedPath) {
        Write-Host "CI_PWSH_RESOLVED path=$($script:CiPwshResolvedPath)"
    }
}
