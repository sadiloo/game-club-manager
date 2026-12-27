# 059b Lane N: brand assets, Inno directives, ISCC compile from a non-repo CWD,
# Setup exe icon extract, embedded wizard PNG identity, uninstall icon paths.
$ErrorActionPreference = "Stop"
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
. (Join-Path $root "installer/tools/Get-CheckpointInnoMinimumFileBytes.ps1")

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

function Assert-IssNoBomOnDisk([string] $Path) {
    $bytes = [IO.File]::ReadAllBytes($Path)
    if ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF) {
        throw "BrandLogoWindows: $Path must be UTF-8 without BOM"
    }
}

function Get-GitBlobBytes([string] $RepoRelativePath) {
    $gitDir = Join-Path $root ".git"
    if (-not (Test-Path -LiteralPath $gitDir) -and -not (Test-Path -LiteralPath (Join-Path $root ".git"))) {
        return $null
    }
    $git = Get-Command git -ErrorAction SilentlyContinue
    if (-not $git) { return $null }

    foreach ($spec in @("HEAD:$RepoRelativePath", ":$RepoRelativePath")) {
        $psi = New-Object System.Diagnostics.ProcessStartInfo
        $psi.FileName = $git.Source
        $psi.Arguments = "-C `"$root`" cat-file blob $spec"
        $psi.RedirectStandardOutput = $true
        $psi.RedirectStandardError = $true
        $psi.UseShellExecute = $false
        $psi.CreateNoWindow = $true
        $proc = [Diagnostics.Process]::Start($psi)
        $ms = New-Object IO.MemoryStream
        $proc.StandardOutput.BaseStream.CopyTo($ms)
        $proc.WaitForExit()
        if ($proc.ExitCode -eq 0 -and $ms.Length -gt 0) {
            return $ms.ToArray()
        }
    }
    return $null
}

function Assert-IssLfOnlyCommitted([string] $DiskPath, [string] $RepoRelativePath) {
    Assert-IssNoBomOnDisk $DiskPath
    $blob = Get-GitBlobBytes $RepoRelativePath
    if ($null -eq $blob) {
        Write-Host "BrandLogoWindows: git blob unavailable for $RepoRelativePath; skipped LF check"
        return
    }
    if ($blob -contains 13) {
        throw "BrandLogoWindows: committed $RepoRelativePath must be LF-only"
    }
}

$serverIss = Join-Path $root "installer/server/CheckpointServer.iss"
$kioskIss = Join-Path $root "installer/kiosk/CheckpointKiosk.iss"
Assert-IssLfOnlyCommitted $serverIss "installer/server/CheckpointServer.iss"
Assert-IssLfOnlyCommitted $kioskIss "installer/kiosk/CheckpointKiosk.iss"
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
Assert-Contains $serverText "#ifdef CheckpointTestUncompressedHeader" "server"
if ($serverText -match '(?m)^UninstallDisplayIcon=\{app\}\\checkpoint-app\.ico\s*$') {
    throw "BrandLogoWindows: server UninstallDisplayIcon must not leave ico at unified {app} root"
}

Assert-Contains $kioskText "DisableWelcomePage=yes" "kiosk"
Assert-Contains $kioskText "SetupIconFile=..\assets\checkpoint-app.ico" "kiosk"
Assert-Contains $kioskText "WizardSmallImageFile=..\assets\wizard-small-icon.png" "kiosk"
Assert-Contains $kioskText "UninstallDisplayIcon={app}\checkpoint-app.ico" "kiosk"
Assert-Contains $kioskText 'Source: "..\assets\checkpoint-app.ico"; DestDir: "{app}"' "kiosk files"
Assert-Contains $kioskText "#ifdef CheckpointTestUncompressedHeader" "kiosk"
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

if (-not ("BrandLogoPngScan" -as [type])) {
    Add-Type -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
public static class BrandLogoPngScan {
    static readonly byte[] HeaderSig = Encoding.ASCII.GetBytes("Inno Setup Setup Data (");

    public static List<byte[]> FindPngBlobs(byte[] haystack) {
        var hits = new List<byte[]>();
        if (haystack == null || haystack.Length < 16) return hits;
        byte[] sig = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        for (int i = 0; i <= haystack.Length - 8; i++) {
            bool match = true;
            for (int j = 0; j < 8; j++) {
                if (haystack[i + j] != sig[j]) { match = false; break; }
            }
            if (!match) continue;
            int end = -1;
            for (int k = i + 8; k <= haystack.Length - 8; k++) {
                if (haystack[k] == (byte)'I' && haystack[k + 1] == (byte)'E' && haystack[k + 2] == (byte)'N' && haystack[k + 3] == (byte)'D') {
                    end = k + 7;
                    break;
                }
            }
            if (end > i) {
                int len = end - i + 1;
                byte[] blob = new byte[len];
                Buffer.BlockCopy(haystack, i, blob, 0, len);
                hits.Add(blob);
                i = end;
            }
        }
        return hits;
    }

    public static string Sha256Hex(byte[] blob) {
        using (var sha = SHA256.Create()) {
            return BitConverter.ToString(sha.ComputeHash(blob)).Replace("-", "").ToLowerInvariant();
        }
    }

    public static byte[] DeframeSetupHeader(byte[] exe) {
        if (exe == null) throw new InvalidOperationException("BrandLogoWindows: setup bytes missing");
        int offset = IndexOf(exe, HeaderSig, 0);
        Exception last = null;
        while (offset >= 0) {
            try {
                return DeframeAt(exe, offset);
            } catch (Exception ex) {
                last = ex;
            }
            offset = IndexOf(exe, HeaderSig, offset + 1);
        }
        if (last != null) throw last;
        throw new InvalidOperationException("BrandLogoWindows: Inno Setup Setup Data header not found");
    }

    public static List<byte[]> ExtractHeaderAndFindPngs(byte[] exe) {
        return FindPngBlobs(DeframeSetupHeader(exe));
    }

    public static byte[] FrameSetupHeader(byte[] payload) {
        if (payload == null) payload = new byte[0];
        var framed = new MemoryStream();
        int remaining = payload.Length;
        int src = 0;
        while (remaining > 0) {
            framed.Write(new byte[4], 0, 4);
            int chunk = Math.Min(4096, remaining);
            framed.Write(payload, src, chunk);
            src += chunk;
            remaining -= chunk;
        }
        byte[] framedBytes = framed.ToArray();
        var output = new MemoryStream();
        byte[] id = new byte[64];
        byte[] idText = Encoding.ASCII.GetBytes("Inno Setup Setup Data (6.7.0)");
        Buffer.BlockCopy(idText, 0, id, 0, idText.Length);
        output.Write(id, 0, 64);
        output.Write(new byte[4], 0, 4);
        output.Write(new byte[49], 0, 49);
        output.Write(new byte[4], 0, 4);
        output.Write(BitConverter.GetBytes((long)framedBytes.Length), 0, 8);
        output.WriteByte(0);
        output.Write(framedBytes, 0, framedBytes.Length);
        return output.ToArray();
    }

    static byte[] DeframeAt(byte[] exe, int offset) {
        if (offset + 130 > exe.Length) {
            throw new InvalidOperationException("BrandLogoWindows: Inno Setup header truncated");
        }
        long storedSize = BitConverter.ToInt64(exe, offset + 121);
        byte compressed = exe[offset + 129];
        if (storedSize <= 0) {
            throw new InvalidOperationException("BrandLogoWindows: Inno Setup StoredSize must be > 0");
        }
        if (compressed != 0) {
            throw new InvalidOperationException("BrandLogoWindows: Inno Setup header Compressed=" + compressed + " want 0");
        }
        long end = (long)offset + 130 + storedSize;
        if (end > exe.Length) {
            throw new InvalidOperationException("BrandLogoWindows: Inno Setup StoredSize exceeds setup length");
        }
        var payload = new MemoryStream();
        int pos = offset + 130;
        long rem = storedSize;
        while (rem > 4) {
            pos += 4;
            rem -= 4;
            int chunk = (int)Math.Min(4096, rem);
            payload.Write(exe, pos, chunk);
            pos += chunk;
            rem -= chunk;
        }
        if (rem != 0) {
            throw new InvalidOperationException("BrandLogoWindows: Inno Setup framed stream leftover=" + rem);
        }
        return payload.ToArray();
    }

    static int IndexOf(byte[] haystack, byte[] needle, int start) {
        for (int i = start; i <= haystack.Length - needle.Length; i++) {
            bool match = true;
            for (int j = 0; j < needle.Length; j++) {
                if (haystack[i + j] != needle[j]) { match = false; break; }
            }
            if (match) return i;
        }
        return -1;
    }
}
"@
}

function Assert-SetupEmbedsPng([string] $SetupExe, [string] $PngPath, [string] $Label) {
    $want = Get-Sha256 $PngPath
    $bytes = [IO.File]::ReadAllBytes($SetupExe)
    foreach ($blob in [BrandLogoPngScan]::ExtractHeaderAndFindPngs($bytes)) {
        if ([BrandLogoPngScan]::Sha256Hex($blob) -eq $want) { return }
    }
    throw "BrandLogoWindows: $Label compiled setup does not embed $PngPath (sha256 $want)"
}

function Assert-SetupDoesNotEmbedPng([string] $SetupExe, [string] $PngPath, [string] $Label) {
    $want = Get-Sha256 $PngPath
    $bytes = [IO.File]::ReadAllBytes($SetupExe)
    foreach ($blob in [BrandLogoPngScan]::ExtractHeaderAndFindPngs($bytes)) {
        if ([BrandLogoPngScan]::Sha256Hex($blob) -eq $want) {
            throw "BrandLogoWindows: $Label setup must not embed $PngPath"
        }
    }
}

$bannerPath = Join-Path $root "installer/assets/wizard-banner-server.png"
$bannerBytes = [IO.File]::ReadAllBytes($bannerPath)
if ($bannerBytes.Length -le 4096) {
    throw "BrandLogoWindows: wizard-banner-server.png must be larger than 4096 bytes for the framing self-test"
}
$framed = [BrandLogoPngScan]::FrameSetupHeader($bannerBytes)
$found = $false
foreach ($blob in [BrandLogoPngScan]::ExtractHeaderAndFindPngs($framed)) {
    if ([BrandLogoPngScan]::Sha256Hex($blob) -eq (Get-Sha256 $bannerPath)) { $found = $true; break }
}
if (-not $found) {
    throw "BrandLogoWindows: deframing self-test failed to reconstruct wizard-banner-server.png"
}
Write-Host "BrandLogoWindows: deframe self-test ok"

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

function New-DummyStaging([string] $Work) {
    $stageServer = Join-Path $Work "stage-server"
    $stageShell = Join-Path $Work "stage-shell"
    $stagePg = Join-Path $Work "stage-pg"
    $stageWvDir = Join-Path $Work "stage-webview2"
    $stageKiosk = Join-Path $Work "stage-kiosk"
    $stageGuard = Join-Path $Work "stage-guard"
    foreach ($d in @(
            $stageServer,
            (Join-Path $stageServer "tools"),
            $stageShell,
            $stagePg,
            $stageWvDir,
            $stageKiosk,
            $stageGuard,
            (Join-Path $stageGuard "tools")
        )) {
        New-Item -ItemType Directory -Force -Path $d | Out-Null
    }
    Set-Content -LiteralPath (Join-Path $stageServer "dummy.txt") -Value "server" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $stageShell "dummy.txt") -Value "shell" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $stageServer "tools\dummy.ps1") -Value "Write-Host dummy" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $stageServer "tools\CheckpointInstall.Common.psm1") -Value "# dummy" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $stageServer "tools\checkpoint-setup-exit-codes.ps1") -Value "# dummy" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $stagePg "dummy") -Value "pg" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $stageWvDir "dummy.exe") -Value "webview2" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $stageKiosk "dummy") -Value "kiosk" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $stageGuard "dummy") -Value "guard" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $stageGuard "tools\kiosk-postinstall.ps1") -Value "# dummy" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $stageGuard "tools\CheckpointInstall.Common.psm1") -Value "# dummy" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $stageGuard "tools\checkpoint-setup-exit-codes.ps1") -Value "# dummy" -Encoding ASCII
    return @{
        Server = $stageServer
        Shell = $stageShell
        Pg = $stagePg
        WebView2 = (Join-Path $stageWvDir "dummy.exe")
        Kiosk = $stageKiosk
        Guard = $stageGuard
    }
}

$iscc = Find-Iscc

if ($env:OS -eq "Windows_NT") {
    if (-not $iscc) { throw "BrandLogoWindows: ISCC 6.7.1 missing on Windows" }

    $work = Join-Path $env:TEMP ("gcm-brand-iscc-" + [guid]::NewGuid().ToString("N"))
    New-Item -ItemType Directory -Force -Path $work | Out-Null
    $outDir = Join-Path $work "out"
    New-Item -ItemType Directory -Force -Path $outDir | Out-Null
    try {
        $stage = New-DummyStaging $work
        $serverExtra = Get-CheckpointExtraDiskSpaceBytes -RepoRoot $root -StagingServerDir $stage.Server `
            -StagingShellDir $stage.Shell -StagingWebView2 $stage.WebView2 -LogLabel "brand-server"
        Push-Location $work
        $defines = @(
            "/DAppVersion=0.0.0-brand",
            "/DCheckpointTestUncompressedHeader=1",
            "/DStagingServerDir=$($stage.Server)",
            "/DStagingShellDir=$($stage.Shell)",
            "/DStagingPgDir=$($stage.Pg)",
            "/DStagingWebView2=$($stage.WebView2)",
            "/DStagingKioskDir=$($stage.Kiosk)",
            "/DStagingGuardDir=$($stage.Guard)",
            "/DCheckpointExtraDiskSpaceBytes=$serverExtra"
        )
        $serverOut = & $iscc @defines "/O$outDir" "/FCheckpointServerSetup-brand" $serverIss 2>&1 | Out-String
        if ($LASTEXITCODE -ne 0) { throw "BrandLogoWindows: server ISCC from TEMP CWD failed: $serverOut" }
        $kioskOut = & $iscc @defines "/O$outDir" "/FCheckpointKioskSetup-brand" $kioskIss 2>&1 | Out-String
        if ($LASTEXITCODE -ne 0) { throw "BrandLogoWindows: kiosk ISCC from TEMP CWD failed: $kioskOut" }
        $hooksExtra = Get-CheckpointExtraDiskSpaceBytes -RepoRoot $root -StagingServerDir $stage.Server `
            -StagingShellDir $stage.Shell -StagingWebView2 $stage.WebView2 -LogLabel "brand-hooks"
        $hooksOut = & $iscc @defines "/DCheckpointInternalTestHooks=1" "/DCheckpointExtraDiskSpaceBytes=$hooksExtra" "/O$outDir" "/FCheckpointServerSetupHooks-brand" $serverIss 2>&1 | Out-String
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
        Assert-SetupEmbedsPng $hooksSetup (Join-Path $root "installer/assets/wizard-banner-server.png") "hooks banner"
        Assert-SetupEmbedsPng $hooksSetup (Join-Path $root "installer/assets/wizard-small-icon.png") "hooks small"
        Assert-SetupEmbedsPng $kioskSetup (Join-Path $root "installer/assets/wizard-small-icon.png") "kiosk small"
        Assert-SetupDoesNotEmbedPng $kioskSetup (Join-Path $root "installer/assets/wizard-banner-server.png") "kiosk"
        Write-Host "BrandLogoWindows: ISCC TEMP CWD compile + icon/png extract ok"
    } finally {
        Pop-Location
        Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
    }
} else {
    Write-Host "BrandLogoWindows: non-Windows host; hash/directive guards ran; ISCC extract is Windows CI"
}

Write-Host "BrandLogoWindows: ok"
