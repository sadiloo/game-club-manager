# Shell CI final exit code mapping (S3 behavioural).
$ErrorActionPreference = "Stop"

function Update-CiHarnessFinalExitCodeFromTest {
    param(
        [int]$TestExitCode,
        [int]$CurrentFinal = 0
    )
    if ($TestExitCode -ne 0) { return $TestExitCode }
    return $CurrentFinal
}
