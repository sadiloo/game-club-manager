# Ensures metadata probe is excluded from linux ci.yml only and still runs on Windows checks.
$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path

$ciYml = [System.IO.File]::ReadAllText((Join-Path $repoRoot ".github/workflows/ci.yml"))
$probeCategory = "ShellBlankRaceCiMetadataProbe"
$linuxFilterNeedle = "Category!=$probeCategory"
if ($ciYml -notmatch [regex]::Escape($linuxFilterNeedle)) {
    Write-Host "::error::ci.yml linux dotnet test filter must exclude Category=$probeCategory"
    exit 1
}

$checksYml = [System.IO.File]::ReadAllText((Join-Path $repoRoot ".github/workflows/shell-blank-race-checks.yml"))
$probeFqnNeedle = "ci_shell_integration_filter_metadata_probe"
if ($checksYml -notmatch [regex]::Escape($probeFqnNeedle)) {
    Write-Host "::error::shell-blank-race-checks.yml must run metadata probe test on Windows job"
    exit 2
}

if ($checksYml -match 'dotnet test[^\r\n]*Category!=ShellBlankRaceCiMetadataProbe') {
    Write-Host "::error::checks workflow must not exclude Category=$probeCategory from dotnet test"
    exit 3
}

Write-Host "SHELL-BLANK-RACE-CI-PROBE-POLICY-GUARD PASS"
exit 0
