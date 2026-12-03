# Wall deadman marker (behavioural contract for M-1).
$ErrorActionPreference = "Stop"

function New-CiWallDeadmanMarkerMessage {
    param(
        [string]$LastPhase,
        [datetime]$WhenUtc
    )
    return "CI_WALL_DEADMAN fired $($WhenUtc.ToString('u')) lastPhase=$LastPhase"
}

function Test-CiWallDeadmanMarkerMessage {
    param([string]$Message)
    if ([string]::IsNullOrWhiteSpace($Message)) { return $false }
    if ($Message -notmatch '^CI_WALL_DEADMAN fired ') { return $false }
    if ($Message -notmatch 'lastPhase=') { return $false }
    return $true
}
