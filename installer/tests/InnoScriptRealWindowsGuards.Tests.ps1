$ErrorActionPreference = "Stop"
$installerRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$negativeFixtureRoot = Join-Path $PSScriptRoot "fixtures/bidi-guard-negatives"

function Get-InnoScriptGuardFiles {
    param([string] $Root)
    @(Get-ChildItem -LiteralPath $Root -Recurse -File | Where-Object {
            ($_.Extension -eq ".iss" -or $_.Extension -eq ".isl") -and
            ($_.FullName.IndexOf($negativeFixtureRoot, [StringComparison]::OrdinalIgnoreCase) -lt 0)
        })
}

function Get-FormatCallSpans([string] $Text) {
    $spans = New-Object System.Collections.Generic.List[string]
    $idx = 0
    while ($true) {
        $start = $Text.IndexOf("Format(", $idx, [StringComparison]::Ordinal)
        if ($start -lt 0) { break }
        $depth = 0
        $end = -1
        for ($i = $start + 6; $i -lt $Text.Length; $i++) {
            $ch = $Text[$i]
            if ($ch -eq [char]"(") { $depth++ }
            elseif ($ch -eq [char]")") {
                $depth--
                if ($depth -eq 0) { $end = $i; break }
            }
        }
        if ($end -lt 0) { throw "InnoScriptRealWindowsGuards: unterminated Format( call" }
        $spans.Add($Text.Substring($start, $end - $start + 1))
        $idx = $end + 1
    }
    return $spans
}

function Test-InnoScriptBidiViolations {
    param([string] $Text, [string] $RelLabel)
    $violations = New-Object System.Collections.Generic.List[string]

    for ($cp = 0x2066; $cp -le 0x2069; $cp++) {
        if ($Text.Contains([string][char]$cp)) {
            $violations.Add("$RelLabel literal U+$('{0:X4}' -f $cp)")
        }
    }
    for ($cp = 0x202A; $cp -le 0x202E; $cp++) {
        if ($Text.Contains([string][char]$cp)) {
            $violations.Add("$RelLabel literal U+$('{0:X4}' -f $cp)")
        }
    }

    if ($Text -match '(?i)#\$206[6-9](?![0-9a-fA-F])') { $violations.Add("$RelLabel #$2066..#$2069 hex") }
    if ($Text -match '(?i)#\$202[a-e](?![0-9a-fA-F])') { $violations.Add("$RelLabel #$202a..#$202e hex") }
    for ($dec = 8294; $dec -le 8297; $dec++) {
        if ($Text -match "(?i)(?<!\d)#$dec(?!\d)") { $violations.Add("$RelLabel decimal #$dec") }
    }
    for ($dec = 8234; $dec -le 8238; $dec++) {
        if ($Text -match "(?i)(?<!\d)#$dec(?!\d)") { $violations.Add("$RelLabel decimal #$dec") }
    }

    foreach ($hex in @("2066", "2067", "2068", "2069", "202A", "202B", "202C", "202D", "202E")) {
        if ($Text -match "(?i)U\+$hex\b") { $violations.Add("$RelLabel text U+$hex") }
        if ($Text -match "(?i)0x$hex\b") { $violations.Add("$RelLabel text 0x$hex") }
        if ($Text -match "(?i)\\u$hex\b") { $violations.Add("$RelLabel text \u$hex") }
    }

    return $violations
}

function Assert-NoBidiViolations {
    param([string] $Text, [string] $RelLabel)
    $v = Test-InnoScriptBidiViolations -Text $Text -RelLabel $RelLabel
    if ($v.Count -gt 0) {
        throw ($v -join "; ")
    }
}

$files = @(Get-InnoScriptGuardFiles -Root $installerRoot)
if ($files.Count -eq 0) { throw "InnoScriptRealWindowsGuards: no production .iss/.isl files under installer/" }

$failures = New-Object System.Collections.Generic.List[string]
foreach ($file in $files) {
    $rel = $file.FullName.Substring($installerRoot.Length).TrimStart("\", "/")
    $text = [IO.File]::ReadAllText($file.FullName)
    if ($text.Contains("PayloadDirExists") -or $text.Contains("PayloadFileExists")) {
        $failures.Add("$rel contains PayloadDirExists or PayloadFileExists")
    }
    foreach ($v in (Test-InnoScriptBidiViolations -Text $text -RelLabel $rel)) {
        $failures.Add($v)
    }
    foreach ($span in (Get-FormatCallSpans $text)) {
        if ($span -match '%n' -or $span -match '%[1-9]') {
            $failures.Add("$rel Format() uses %n or %1..%9: $span")
        }
    }
}

if ($failures.Count -gt 0) {
    throw ("InnoScriptRealWindowsGuards: " + ($failures -join "; "))
}

$positivePath = Join-Path $negativeFixtureRoot "positive-control.iss"
if (-not (Test-Path -LiteralPath $positivePath)) { throw "InnoScriptRealWindowsGuards: missing positive-control.iss" }
$positiveText = [IO.File]::ReadAllText($positivePath)
if ($positiveText -notmatch '#\$200E') { throw "InnoScriptRealWindowsGuards: positive-control missing #$200E" }
if (-not $positiveText.Contains([string][char]0x200C)) {
    throw "InnoScriptRealWindowsGuards: positive-control missing U+200C"
}
try {
    Assert-NoBidiViolations -Text $positiveText -RelLabel "positive-control.iss"
} catch {
    throw "InnoScriptRealWindowsGuards: positive-control should pass: $_"
}

$negativeFiles = @(Get-ChildItem -LiteralPath $negativeFixtureRoot -Filter "*.iss" -File |
    Where-Object { $_.Name -ne "positive-control.iss" })
if ($negativeFiles.Count -lt 8) {
    throw "InnoScriptRealWindowsGuards: expected >=8 negative fixtures, saw $($negativeFiles.Count)"
}
foreach ($neg in $negativeFiles) {
    $negText = [IO.File]::ReadAllText($neg.FullName)
    $violations = Test-InnoScriptBidiViolations -Text $negText -RelLabel $neg.Name
    if ($violations.Count -eq 0) {
        throw "InnoScriptRealWindowsGuards: negative fixture $($neg.Name) did not trip scanner"
    }
}

Write-Host "InnoScriptRealWindowsGuards: ok files=$($files.Count) negatives=$($negativeFiles.Count)"