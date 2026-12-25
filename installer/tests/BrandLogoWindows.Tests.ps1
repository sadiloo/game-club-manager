# 059b Lane N: brand assets, Inno directives, ISCC compile from a non-repo CWD,
# Setup exe icon extract, embedded wizard PNG identity, uninstall icon paths.
$ErrorActionPreference = "Stop"
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent

$inventory = @{
    "installer/assets/checkpoint-app.ico" = "00bc4f818760aa6f31fb73d70a516fdc45eada6aa724377961a205f77a4c7945"
    "installer/assets/wizard-banner-server.png" = "0e5d416cff29c23ef5f8d3f99f9ba2889506062c375ba5f399599ec37cb64781"
    "installer/assets/wizard-small-icon.png" = "17bc489c046fe2710bff667fcf180f255dbbcc994cbc0165571cf140c41b759f"
    "src/GameClub.Kiosk/Assets/checkpoint-app.ico" = "00bc4f818760aa6f31fb73d70a516fdc45eada6aa724377961a205f77a4c7945"
    "src/GameClub.Kiosk/Assets/checkpoint-mark-dark-128.png" = "b4e48ca49dee00394b362fb68880b3e1c853c4c21a958d831c504892d350b2a7"
    "src/GameClub.Kiosk/Assets/checkpoint-mark-light-128.png" = "9b09185c985b2736dd87c50e3316f9cc3fa9664f9b92001ebaea632cf0175275"
    "src/GameClub.Shell/Assets/shell-brand.ico" = "00bc4f818760aa6f31fb73d70a516fdc45eada6aa724377961a205f77a4c7945"
}

function Get-Sha256([string] $Path) {
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

function Get-PngSize([string] $Path) {
    $bytes = [IO.File]::ReadAllBytes($Path)
    if ($bytes.Length -lt 24) { throw "BrandLogoWindows: PNG too small $Path" }
    $w = [BitConverter]::ToInt32(@($bytes[19], $bytes[18], $bytes[17], $bytes[16]), 0)
    $h = [BitConverter]::ToInt32(@($bytes[23], $bytes[22], $bytes[21], $bytes[20]), 0)
    return @{ Width = $w; Height = $h }
}

foreach ($rel in $inventory.Keys) {
    $path = Join-Path $root $rel
    if (-not (Test-Path -LiteralPath $path)) { throw "BrandLogoWindows: missing asset $rel" }
    $got = Get-Sha256 $path
    if ($got -ne $inventory[$rel]) { throw "BrandLogoWindows: sha256 mismatch $rel got=$got want=$($inventory[$rel])" }
}

$bannerSize = Get-PngSize (Join-Path $root "installer/assets/wizard-banner-server.png")
if ($bannerSize.Width -ne 404 -or $bannerSize.Height -ne 772) {
    throw "BrandLogoWindows: wizard-banner-server.png size $($bannerSize.Width)x$($bannerSize.Height) want 404x772"
}
$smallSize = Get-PngSize (Join-Path $root "installer/assets/wizard-small-icon.png")
if ($smallSize.Width -ne 256 -or $smallSize.Height -ne 256) {
    throw "BrandLogoWindows: wizard-small-icon.png size $($smallSize.Width)x$($smallSize.Height) want 256x256"
}

$tray = @{
    "tray-stopped.ico" = "445ac9cce21f6ce7a318f137059c216ff7dfb98773f41fe52aca6874e6e2b9a2"
    "tray-green.ico" = "65ec231085fad1a3c8c75473421ad5631f4ae629f877906a2c673b5cb106f000"
    "tray-yellow.ico" = "3078dcd2d6fc2a8296db1e54fa287caae0525eb334e5ea90da56de33cdd12cef"
    "tray-red.ico" = "ece24835c1978c22aceac256afad9069b6a092e07df815bdd3543a30be9a57e3"
}
foreach ($name in $tray.Keys) {
    $path = Join-Path $root "src/GameClub.Shell/Assets/$name"
    $got = Get-Sha256 $path
    if ($got -ne $tray[$name]) { throw "BrandLogoWindows: tray hash changed $name" }
}

function Assert-IssEncoding([string] $Path) {
    $bytes = [IO.File]::ReadAllBytes($Path)
    if ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF) {
        throw "BrandLogoWindows: $Path must be UTF-8 without BOM"
    }
    if ($bytes -contains 13) { throw "BrandLogoWindows: $Path must be LF-only" }
}

$serverIss = Join-Path $root "installer/server/CheckpointServer.iss"
$kioskIss = Join-Path $root "installer/kiosk/CheckpointKiosk.iss"
Assert-IssEncoding $serverIss
Assert-IssEncoding $kioskIss
$serverText = [IO.File]::ReadAllText($serverIss)
$kioskText = [IO.File]::ReadAllText($kioskIss)

function Assert-Contains([string] $Text, [string] $Needle, [string] $Label) {
    if ($Text.IndexOf($Needle, [StringComparison]::Ordinal) -lt 0) {
        throw "BrandLogoWindows: $Label missing '$Needle'"
    }
}

Assert-Contains $serverText "SetupIconFile=..\assets\checkpoint-app.ico" "server"
Assert-Contains $serverText "WizardImageFile=..\assets\wizard-banner-server.png" "server"
Assert-Contains $serverText "WizardSmallImageFile=..\assets\wizard-small-icon.png" "server"
Assert-Contains $serverText "UninstallDisplayIcon={app}\tools\checkpoint-app.ico" "server"
Assert-Contains $serverText 'Source: "..\assets\checkpoint-app.ico"; DestDir: "{app}\tools"' "server files"
if ($serverText -match '(?m)^UninstallDisplayIcon=\{app\}\\checkpoint-app\.ico\s*$') {
    throw "BrandLogoWindows: server UninstallDisplayIcon must not leave ico at unified {app} root"
}

Assert-Contains $kioskText "DisableWelcomePage=yes" "kiosk"
Assert-Contains $kioskText "SetupIconFile=..\assets\checkpoint-app.ico" "kiosk"
Assert-Contains $kioskText "WizardSmallImageFile=..\assets\wizard-small-icon.png" "kiosk"
Assert-Contains $kioskText "UninstallDisplayIcon={app}\checkpoint-app.ico" "kiosk"
Assert-Contains $kioskText 'Source: "..\assets\checkpoint-app.ico"; DestDir: "{app}"' "kiosk files"
if ($kioskText -match '(?m)^WizardImageFile=') {
    throw "BrandLogoWindows: kiosk must not set WizardImageFile"
}
if ($kioskText -notmatch '(?m)^DisableWelcomePage=yes\s*$') {
    throw "BrandLogoWindows: kiosk DisableWelcomePage=yes required"
}

if ($serverText -match 'installer\\assets' -or $kioskText -match 'installer\\assets') {
    throw "BrandLogoWindows: .iss asset paths must be script-relative, not CWD-relative"
}

function Find-Iscc {
    $candidates = @()
    if (${env:ProgramFiles(x86)}) {
        $candidates += (Join-Path ${env:ProgramFiles(x86)} "Inno Setup 6\ISCC.exe")
    }
    if ($env:ProgramFiles) {
        $candidates += (Join-Path $env:ProgramFiles "Inno Setup 6\ISCC.exe")
    }
    foreach ($c in $candidates) {
        if ($c -and (Test-Path -LiteralPath $c)) { return $c }
    }
    $cmd = Get-Command iscc.exe -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    return $null
}

function Find-PngBlobs([byte[]] $Haystack) {
    $hits = New-Object System.Collections.Generic.List[byte[]]
    $sig = [byte[]](0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A)
    for ($i = 0; $i -le $Haystack.Length - 8; $i++) {
        $ok = $true
        for ($j = 0; $j -lt 8; $j++) {
            if ($Haystack[$i + $j] -ne $sig[$j]) { $ok = $false; break }
        }
        if (-not $ok) { continue }
        $iend = [Text.Encoding]::ASCII.GetBytes("IEND")
        $end = -1
        for ($k = $i + 8; $k -le $Haystack.Length - 8; $k++) {
            if ($Haystack[$k] -eq $iend[0] -and $Haystack[$k + 1] -eq $iend[1] -and $Haystack[$k + 2] -eq $iend[2] -and $Haystack[$k + 3] -eq $iend[3]) {
                $end = $k + 7
                break
            }
        }
        if ($end -gt $i) {
            $len = $end - $i + 1
            $blob = New-Object byte[] $len
            [Array]::Copy($Haystack, $i, $blob, 0, $len)
            $hits.Add($blob)
            $i = $end
        }
    }
    return $hits
}

function Get-BlobSha256([byte[]] $Blob) {
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        return ([BitConverter]::ToString($sha.ComputeHash($Blob))).Replace("-", "").ToLowerInvariant()
    } finally {
        $sha.Dispose()
    }
}

function Assert-SetupEmbedsPng([string] $SetupExe, [string] $PngPath, [string] $Label) {
    $want = Get-Sha256 $PngPath
    $bytes = [IO.File]::ReadAllBytes($SetupExe)
    foreach ($blob in (Find-PngBlobs $bytes)) {
        if ((Get-BlobSha256 $blob) -eq $want) { return }
    }
    throw "BrandLogoWindows: $Label compiled setup does not embed $PngPath (sha256 $want)"
}

function Assert-SetupIconMatches([string] $SetupExe, [string] $IcoPath) {
    Add-Type -AssemblyName System.Drawing
    foreach ($size in @(16, 32, 48, 256)) {
        $expected = New-Object System.Drawing.Icon($IcoPath, $size, $size)
        $actual = [System.Drawing.Icon]::ExtractAssociatedIcon($SetupExe)
        try {
            $eb = $expected.ToBitmap()
            $ab = $actual.ToBitmap()
            if ($size -eq 32 -or ($ab.Width -eq $eb.Width -and $ab.Height -eq $eb.Height)) {
                $mismatch = 0
                $w = [Math]::Min($eb.Width, $ab.Width)
                $h = [Math]::Min($eb.Height, $ab.Height)
                for ($y = 0; $y -lt $h; $y++) {
                    for ($x = 0; $x -lt $w; $x++) {
                        if ($eb.GetPixel($x, $y).ToArgb() -ne $ab.GetPixel($x, $y).ToArgb()) { $mismatch++ }
                    }
                }
                if ($size -eq 32 -and $mismatch -ne 0) {
                    throw "BrandLogoWindows: Setup icon pixels differ for $SetupExe mismatches=$mismatch"
                }
            }
        } finally {
            $expected.Dispose()
            $actual.Dispose()
        }
    }
}

$iscc = Find-Iscc
$stageServer = Join-Path $root "artifacts/installer/stage-server"
$stageKiosk = Join-Path $root "artifacts/installer/stage-kiosk"
$stageGuard = Join-Path $root "artifacts/installer/stage-guard"
$stagePg = Join-Path $root "artifacts/installer/stage-pg-trimmed"
$stageWv = Join-Path $root "artifacts/installer/stage-webview2/MicrosoftEdgeWebView2RuntimeInstallerX64.exe"
$canCompile = $iscc -and (Test-Path -LiteralPath $stageServer) -and (Test-Path -LiteralPath $stageKiosk) -and (Test-Path -LiteralPath $stageGuard)

if ($env:OS -eq "Windows_NT") {
    if (-not $iscc) { throw "BrandLogoWindows: ISCC 6.7.1 missing on Windows" }
    if (-not $canCompile) { throw "BrandLogoWindows: staged payload missing; ci-installer must stage before this test" }

    $work = Join-Path $env:TEMP ("gcm-brand-iscc-" + [guid]::NewGuid().ToString("N"))
    New-Item -ItemType Directory -Force -Path $work | Out-Null
    $outDir = Join-Path $work "out"
    New-Item -ItemType Directory -Force -Path $outDir | Out-Null
    try {
        Push-Location $work
        $defines = @(
            "/DAppVersion=0.0.0-brand",
            "/DStagingServerDir=$stageServer",
            "/DStagingPgDir=$stagePg",
            "/DStagingWebView2=$stageWv",
            "/DStagingKioskDir=$stageKiosk",
            "/DStagingGuardDir=$stageGuard"
        )
        $serverOut = & $iscc @defines "/O$outDir" "/FCheckpointServerSetup-brand" $serverIss 2>&1 | Out-String
        if ($LASTEXITCODE -ne 0) { throw "BrandLogoWindows: server ISCC from TEMP CWD failed: $serverOut" }
        $kioskOut = & $iscc @defines "/O$outDir" "/FCheckpointKioskSetup-brand" $kioskIss 2>&1 | Out-String
        if ($LASTEXITCODE -ne 0) { throw "BrandLogoWindows: kiosk ISCC from TEMP CWD failed: $kioskOut" }
        $hooksOut = & $iscc @defines "/DCheckpointInternalTestHooks=1" "/O$outDir" "/FCheckpointServerSetupHooks-brand" $serverIss 2>&1 | Out-String
        if ($LASTEXITCODE -ne 0) { throw "BrandLogoWindows: server hooks ISCC from TEMP CWD failed: $hooksOut" }

        $serverSetup = Join-Path $outDir "CheckpointServerSetup-brand.exe"
        $kioskSetup = Join-Path $outDir "CheckpointKioskSetup-brand.exe"
        $hooksSetup = Join-Path $outDir "CheckpointServerSetupHooks-brand.exe"
        foreach ($p in @($serverSetup, $kioskSetup, $hooksSetup)) {
            if (-not (Test-Path -LiteralPath $p)) { throw "BrandLogoWindows: compiled setup missing $p" }
        }

        $ico = Join-Path $root "installer/assets/checkpoint-app.ico"
        Assert-SetupIconMatches $serverSetup $ico
        Assert-SetupIconMatches $kioskSetup $ico
        Assert-SetupIconMatches $hooksSetup $ico
        Assert-SetupEmbedsPng $serverSetup (Join-Path $root "installer/assets/wizard-banner-server.png") "server banner"
        Assert-SetupEmbedsPng $serverSetup (Join-Path $root "installer/assets/wizard-small-icon.png") "server small"
        Assert-SetupEmbedsPng $kioskSetup (Join-Path $root "installer/assets/wizard-small-icon.png") "kiosk small"
        $kioskBytes = [IO.File]::ReadAllBytes($kioskSetup)
        $bannerSha = Get-Sha256 (Join-Path $root "installer/assets/wizard-banner-server.png")
        foreach ($blob in (Find-PngBlobs $kioskBytes)) {
            if ((Get-BlobSha256 $blob) -eq $bannerSha) {
                throw "BrandLogoWindows: kiosk setup must not embed wizard-banner-server.png"
            }
        }
        Write-Host "BrandLogoWindows: ISCC TEMP CWD compile + icon/png extract ok"
    } finally {
        Pop-Location
        Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
    }
} else {
    Write-Host "BrandLogoWindows: non-Windows host; hash/directive guards ran; ISCC extract is Windows CI"
}

Write-Host "BrandLogoWindows: ok"
