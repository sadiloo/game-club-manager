# Pin-site literals for harness Pester suite (R14).
$ErrorActionPreference = "Stop"

function Get-CiHarnessPesterPinLiteralFromTestFile {
    param([string]$TestFilePath)
    $text = Get-Content -LiteralPath $TestFilePath -Raw
    if ($text -match 'Get-CiHarnessPesterExpectedTotalFromWorkflow[^\n]+\|\s*Should\s+-Be\s+(\d+)') {
        return [int]$Matches[1]
    }
    return $null
}

function Get-CiHarnessAllScriptExpectedTotalDefaults {
    param([string]$ScriptPath)
    $text = Get-Content -LiteralPath $ScriptPath -Raw
    $found = [System.Collections.Generic.List[int]]::new()
    foreach ($m in [regex]::Matches($text, '(?m)^\s*\[int\]\$ExpectedTotal\s*=\s*(\d+)')) {
        $found.Add([int]$m.Groups[1].Value)
    }
    return @($found)
}
