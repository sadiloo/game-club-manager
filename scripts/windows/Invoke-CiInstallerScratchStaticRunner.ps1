# Scratch validation: PS 5.1 parse + ci-installer publish/staging + all static tests without stopping at the first failure.
$ErrorActionPreference = "Stop"
$parse = Join-Path $PSScriptRoot "Test-InstallerPs51Parse.ps1"
& powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File $parse
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
& (Join-Path $PSScriptRoot "ci-installer.ps1") -Phase PreStatic
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
& (Join-Path $PSScriptRoot "Invoke-CiInstallerStaticTests.ps1") -ContinueOnError
exit $LASTEXITCODE
