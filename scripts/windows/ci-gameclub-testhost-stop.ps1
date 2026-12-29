# Shared cleanup for GameClub.Server.TestHost / dotnet exec orphans between CI steps.
$ErrorActionPreference = "Continue"

function Stop-CiGameClubTestHostProcessTree([int]$processId) {
    & taskkill.exe /T /F /PID $processId 2>$null | Out-Null
    $global:LASTEXITCODE = 0
}

function Stop-CiOrphanedGameClubTestHostProcesses([string]$Reason = "") {
    $reasonTag = if ([string]::IsNullOrWhiteSpace($Reason)) { "" } else { " reason=$Reason" }
    foreach ($p in Get-CimInstance Win32_Process -ErrorAction SilentlyContinue | Where-Object {
            $cmd = $_.CommandLine
            if ([string]::IsNullOrWhiteSpace($cmd)) { return $false }
            return ($cmd -match 'GameClub\.Server\.TestHost') -or ($cmd -match 'GameClub\.Server\.dll')
        }) {
        Write-Host "CI_TESTHOST_ORPHAN_KILL$reasonTag pid=$($p.ProcessId)"
        Stop-CiGameClubTestHostProcessTree -processId $p.ProcessId
    }
    $global:LASTEXITCODE = 0
}
