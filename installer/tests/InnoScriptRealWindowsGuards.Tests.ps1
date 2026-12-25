$ErrorActionPreference = "Stop"
$installerRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$files = @(Get-ChildItem -LiteralPath $installerRoot -Recurse -File | Where-Object {
        $_.Extension -eq ".iss" -or $_.Extension -eq ".isl"
    })
if ($files.Count -eq 0) { throw "InnoScriptRealWindowsGuards: no .iss/.isl files under installer/" }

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

$failures = New-Object System.Collections.Generic.List[string]
foreach ($file in $files) {
    $rel = $file.FullName.Substring($installerRoot.Length).TrimStart("\", "/")
    $text = [IO.File]::ReadAllText($file.FullName)
    if ($text.Contains("PayloadDirExists") -or $text.Contains("PayloadFileExists")) {
        $failures.Add("$rel contains PayloadDirExists or PayloadFileExists")
    }
    if ($text.Contains([string][char]0x2068) -or $text.Contains([string][char]0x2069) -or
        $text.Contains('#$2068') -or $text.Contains('#$2069') -or
        $text.Contains("U+2068") -or $text.Contains("U+2069")) {
        $failures.Add("$rel contains FSI/PDI (U+2068/U+2069)")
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

Write-Host "InnoScriptRealWindowsGuards: ok files=$($files.Count)"
