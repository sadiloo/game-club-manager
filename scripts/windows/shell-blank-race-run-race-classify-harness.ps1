param(
    [Parameter(Mandatory = $true)]
    [string] $ScriptsDir,
    [Parameter(Mandatory = $true)]
    [string] $TrxPath,
    [Parameter(Mandatory = $true)]
    [int] $TestExit,
    [string] $ConsoleText = ""
)

$ErrorActionPreference = "Stop"
$racePath = Join-Path $ScriptsDir "shell-blank-race.ps1"
if (-not (Test-Path $racePath)) {
    throw "missing race script at $racePath"
}

$raceText = [System.IO.File]::ReadAllText($racePath)
if ($raceText -notmatch '-ExpectedExecuted\s+(\S+)') {
    throw "race script missing -ExpectedExecuted argument in classify invocation"
}

$expectedExecutedPerRun = 1
$token = $Matches[1]
$expectedExecuted = switch ($token) {
    '$expectedExecutedPerRun' { $expectedExecutedPerRun }
    '$testExit' { $TestExit }
    default {
        if ($token -match '^\d+$') { [int]$token } else { throw "unsupported ExpectedExecuted token: $token" }
    }
}

$classifyScript = Join-Path $ScriptsDir "shell-blank-race-classify-test-run.ps1"
& $classifyScript -TrxPath $TrxPath -TestExit $TestExit -ExpectedExecuted $expectedExecuted -ConsoleText $ConsoleText
exit $LASTEXITCODE

