# Issue #151: ExtraDiskSpaceRequired identity, ISCC define sites, frozen disk labels (ADJ-5).
$ErrorActionPreference = "Stop"
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$serverIss = Join-Path $root "installer/server/CheckpointServer.iss"
$installPathInc = Join-Path $root "installer/server/ServerInstallPath.inc.iss"
$wizardInc = Join-Path $root "installer/server/ServerWizard.inc.iss"
$measurerPath = Join-Path $root "installer/tools/Get-CheckpointInnoMinimumFileBytes.ps1"

. $measurerPath

$minimumSpaceBytes = [int64]2147483648

function Add-IndependentRowBytes {
    param([ref][int64] $Sum, [int64] $Value)
    $Sum.Value = $Sum.Value + $Value
}

function Get-IndependentCheckpointInnoUBytes {
    param(
        [string] $RepoRoot,
        [string] $StagingServerDir,
        [string] $StagingShellDir,
        [string] $StagingWebView2
    )
    $sum = [int64]0
    $r = [ref]$sum

    $row85 = [int64](Get-ChildItem -LiteralPath $StagingServerDir -Recurse -File | ForEach-Object { $_.Length } | Measure-Object -Sum).Sum
    if ($null -eq $row85) { $row85 = [int64]0 }
    Add-IndependentRowBytes -Sum $r -Value $row85

    $row86 = [int64](Get-ChildItem -LiteralPath $StagingShellDir -Recurse -File | ForEach-Object { $_.Length } | Measure-Object -Sum).Sum
    if ($null -eq $row86) { $row86 = [int64]0 }
    Add-IndependentRowBytes -Sum $r -Value $row86

    Add-IndependentRowBytes -Sum $r -Value ([int64](Get-Item -LiteralPath $StagingWebView2).Length)

    $tools = Join-Path $StagingServerDir "tools"
    Get-ChildItem -LiteralPath $tools -Filter "*.ps1" -File | ForEach-Object {
        Add-IndependentRowBytes -Sum $r -Value ([int64]$_.Length)
    }
    foreach ($name in @("CheckpointInstall.Common.psm1", "checkpoint-setup-exit-codes.ps1")) {
        Add-IndependentRowBytes -Sum $r -Value ([int64](Get-Item -LiteralPath (Join-Path $tools $name)).Length)
    }

    Add-IndependentRowBytes -Sum $r -Value ([int64](Get-Item -LiteralPath (Join-Path $RepoRoot "docs/install/server-install.fa.md")).Length)
    Add-IndependentRowBytes -Sum $r -Value ([int64](Get-Item -LiteralPath (Join-Path $RepoRoot "installer/assets/checkpoint-app.ico")).Length)

    return $r.Value
}

function New-MinimalDiskStaging {
    param([string] $Work)
    $stageServer = Join-Path $Work "stage-server"
    $stageShell = Join-Path $Work "stage-shell"
    $stageWvDir = Join-Path $Work "stage-webview2"
    New-Item -ItemType Directory -Force -Path (Join-Path $stageServer "tools") | Out-Null
    New-Item -ItemType Directory -Force -Path $stageShell | Out-Null
    New-Item -ItemType Directory -Force -Path $stageWvDir | Out-Null
    Set-Content -LiteralPath (Join-Path $stageServer "root.bin") -Value "x" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $stageServer "tools\a.ps1") -Value "a" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $stageServer "tools\checkpoint-setup-exit-codes.ps1") -Value "ec" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $stageServer "tools\CheckpointInstall.Common.psm1") -Value "pm" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $stageShell "shell.bin") -Value "s" -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $stageWvDir "wv2.exe") -Value "w" -Encoding ASCII
    return @{
        Server   = $stageServer
        Shell    = $stageShell
        WebView2 = (Join-Path $stageWvDir "wv2.exe")
    }
}

$issText = [IO.File]::ReadAllText($serverIss)
if ($issText -notmatch '(?ms)#ifndef\s+CheckpointExtraDiskSpaceBytes\s+#error\s+CheckpointExtraDiskSpaceBytes must be passed via /DCheckpointExtraDiskSpaceBytes\s+#endif') {
    throw "CheckpointServerDiskSpaceStatic: missing CheckpointExtraDiskSpaceBytes #ifndef/#error block"
}
if ($issText -match '#define\s+CheckpointExtraDiskSpaceBytes\s+') {
    throw "CheckpointServerDiskSpaceStatic: must not default-define CheckpointExtraDiskSpaceBytes"
}
if ($issText -notmatch 'ExtraDiskSpaceRequired=\{#CheckpointExtraDiskSpaceBytes\}') {
    throw "CheckpointServerDiskSpaceStatic: ExtraDiskSpaceRequired must use CheckpointExtraDiskSpaceBytes"
}

if ($issText -notmatch '(?m)^DiskSpaceMBLabel=فضای خالی لازم: \[mb\] مگابایت\s*$') {
    throw "CheckpointServerDiskSpaceStatic: DiskSpaceMBLabel frozen line changed"
}
if ($issText -notmatch '(?m)^DiskSpaceGBLabel=فضای خالی لازم: \[gb\] گیگابایت\s*$') {
    throw "CheckpointServerDiskSpaceStatic: DiskSpaceGBLabel frozen line changed"
}

$pathText = [IO.File]::ReadAllText($installPathInc)
if ($pathText -notmatch 'CHECKPOINT_REQUIRED_FREE_MB\s*=\s*2048') {
    throw "CheckpointServerDiskSpaceStatic: CHECKPOINT_REQUIRED_FREE_MB must stay 2048"
}
if ($pathText -notmatch 'Result\s*:=\s*#\$200E\s*\+\s*P\s*\+\s*#\$200E') {
    throw "CheckpointServerDiskSpaceStatic: WrapPath must keep #$200E"
}

$wizardText = [IO.File]::ReadAllText($wizardInc)
if ($wizardText -match 'DiskSpaceLabel\.Caption') {
    throw "CheckpointServerDiskSpaceStatic: must not override DiskSpaceLabel.Caption"
}

$propsPath = Join-Path $root "Directory.Build.props"
[xml] $propsXml = Get-Content -LiteralPath $propsPath -Raw
$ver = [string]$propsXml.Project.PropertyGroup.Version | Select-Object -First 1
if ($ver -ne "0.1.1") {
    throw "CheckpointServerDiskSpaceStatic: Directory.Build.props Version must be 0.1.1 got=$ver"
}

$ciInstaller = Get-Content -LiteralPath (Join-Path $root "scripts/windows/ci-installer.ps1") -Raw
if ($ciInstaller -notmatch '/DCheckpointExtraDiskSpaceBytes=') {
    throw "CheckpointServerDiskSpaceStatic: ci-installer.ps1 must pass /DCheckpointExtraDiskSpaceBytes"
}

$brandTest = Get-Content -LiteralPath (Join-Path $PSScriptRoot "BrandLogoWindows.Tests.ps1") -Raw
if ($brandTest -notmatch '/DCheckpointExtraDiskSpaceBytes=') {
    throw "CheckpointServerDiskSpaceStatic: BrandLogoWindows.Tests.ps1 must pass /DCheckpointExtraDiskSpaceBytes"
}

$wineSh = Get-Content -LiteralPath (Join-Path $root "scripts/installer-wine/Invoke-WineInstallerLegs.sh") -Raw
if ($wineSh -notmatch 'CheckpointExtraDiskSpaceBytes=') {
    throw "CheckpointServerDiskSpaceStatic: Invoke-WineInstallerLegs.sh must pass CheckpointExtraDiskSpaceBytes"
}

$work = Join-Path ([IO.Path]::GetTempPath()) ("gcm-u-test-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $work | Out-Null
try {
    $stage = New-MinimalDiskStaging $work
    $uTool = Get-CheckpointInnoMinimumFileBytes -RepoRoot $root -StagingServerDir $stage.Server `
        -StagingShellDir $stage.Shell -StagingWebView2 $stage.WebView2
    $uIndep = Get-IndependentCheckpointInnoUBytes -RepoRoot $root -StagingServerDir $stage.Server `
        -StagingShellDir $stage.Shell -StagingWebView2 $stage.WebView2
    if ($uTool -ne $uIndep) {
        throw "CheckpointServerDiskSpaceStatic: measurer U=$uTool independent U=$uIndep"
    }
    $extra = [int64]$minimumSpaceBytes - $uTool
    if ($extra -lt 0) {
        throw "CheckpointServerDiskSpaceStatic: negative Extra on minimal staging"
    }
    if ($uTool + $extra -ne $minimumSpaceBytes) {
        throw "CheckpointServerDiskSpaceStatic: U+Extra identity failed"
    }

    $savedMin = $script:CheckpointMinimumSpaceBytes
    try {
        $script:CheckpointMinimumSpaceBytes = [int64]32
        $bigFile = Join-Path $stage.Server "big.bin"
        [IO.File]::WriteAllBytes($bigFile, (New-Object byte[] 64))
        $threw = $false
        try {
            [void](Get-CheckpointExtraDiskSpaceBytes -RepoRoot $root -StagingServerDir $stage.Server `
                    -StagingShellDir $stage.Shell -StagingWebView2 $stage.WebView2)
        } catch {
            $threw = $true
            if ($_.Exception.Message -notmatch 'U=') { throw }
        }
        if (-not $threw) {
            throw "CheckpointServerDiskSpaceStatic: expected measurer failure when U exceeds budget"
        }
    } finally {
        $script:CheckpointMinimumSpaceBytes = $savedMin
    }
} finally {
    Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
}

$manifestPath = Join-Path $root "artifacts/installer/checkpoint-inno-disk-space.json"
if (Test-Path -LiteralPath $manifestPath) {
    $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    foreach ($entry in @($manifest.Compiles)) {
        $u = [int64]$entry.U
        $extra = [int64]$entry.Extra
        if ($extra -lt 0) {
            throw "CheckpointServerDiskSpaceStatic: manifest Extra negative for $($entry.Mode)"
        }
        if ($u + $extra -ne $minimumSpaceBytes) {
            throw "CheckpointServerDiskSpaceStatic: manifest $($entry.Mode) U+Extra != 2147483648"
        }
    }
}

Write-Host "CheckpointServerDiskSpaceStatic: ok"