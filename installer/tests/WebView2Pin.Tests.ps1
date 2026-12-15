# DEV-22: WebView2 Standalone x64 must be a versioned Microsoft CDN pin, never the evergreen fwlink.
$ErrorActionPreference = "Stop"
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$manifestPath = Join-Path $root "installer/third-party/versions.json"
$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
$wv = $manifest.webview2
if ($null -eq $wv) { throw "versions.json missing webview2" }

$url = [string]$wv.url
$sha = [string]$wv.sha256
$size = [long]$wv.documentedSizeBytes

if ($url -match '(?i)go\.microsoft\.com|/fwlink') {
    throw "webview2 url must not use the evergreen fwlink (in-place updates break CI): $url"
}

$cdn = '^https://msedge\.sf\.dl\.delivery\.mp\.microsoft\.com/filestreamingservice/files/[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}/MicrosoftEdgeWebView2RuntimeInstallerX64\.exe$'
if ($url -notmatch $cdn) {
    throw "webview2 url must be a versioned official Microsoft CDN Standalone x64 installer: $url"
}

if ($sha -cnotmatch '^[0-9a-f]{64}$') {
    throw "webview2 sha256 must be 64 lowercase hex chars (strict pin): '$sha'"
}
if ($size -le 0) {
    throw "webview2 documentedSizeBytes must be a positive integer"
}

$fetchPath = Join-Path $root "installer/tools/Fetch-InstallerThirdParty.ps1"
$fetch = Get-Content -LiteralPath $fetchPath -Raw
if ($fetch -notmatch 'Get-FileIfNeeded -Url \$manifest\.webview2\.url -Dest \$wv2Exe -Sha256 \$manifest\.webview2\.sha256') {
    throw "Fetch-InstallerThirdParty.ps1 must pass pinned webview2 sha256 into Get-FileIfNeeded"
}
if ($fetch -notmatch 'Assert-FileSha256 -Path \$Dest -ExpectedSha256 \$Sha256') {
    throw "Fetch-InstallerThirdParty.ps1 must keep Assert-FileSha256"
}
if ($fetch -match '(?i)continue-on-error|SkipSha|SkipHash|Skip-FileSha256|Bypass.*Sha') {
    throw "Fetch-InstallerThirdParty.ps1 must not skip or bypass sha256 verification"
}

$commonPath = Join-Path $root "installer/tools/CheckpointInstall.Common.psm1"
$common = Get-Content -LiteralPath $commonPath -Raw
if ($common -notmatch 'function Assert-FileSha256') {
    throw "CheckpointInstall.Common.psm1 must keep Assert-FileSha256"
}
if ($common -notmatch 'sha256 mismatch expected=') {
    throw "Assert-FileSha256 must keep strict mismatch refusal"
}

Write-Host "WebView2Pin: ok url=$url sha256=$sha bytes=$size"
