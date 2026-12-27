# Mirrors Inno Setup 6.7.1 MinimumSpace file sum for installer/server/CheckpointServer.iss [Files] rows
# :85,:86,:88,:89,:90,:91,:92,:93 (skip :87 PostgreSQL Check). Counts duplicate tools rows per Inno (ADJ-1).
param(
    [string] $RepoRoot = (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent),
    [string] $StagingServerDir,
    [string] $StagingShellDir,
    [string] $StagingWebView2,
    [string] $OutFile
)

$ErrorActionPreference = "Stop"

$script:CheckpointMinimumSpaceBytes = [int64]2147483648

function Add-FileLengthBytes {
    param(
        [int64] $Sum,
        [string] $Path
    )
    if (-not (Test-Path -LiteralPath $Path)) {
        throw "Get-CheckpointInnoMinimumFileBytes: missing file $Path"
    }
    return $Sum + [int64](Get-Item -LiteralPath $Path).Length
}

function Get-CheckpointInnoMinimumFileBytes {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [string] $RepoRoot,
        [Parameter(Mandatory)]
        [string] $StagingServerDir,
        [Parameter(Mandatory)]
        [string] $StagingShellDir,
        [Parameter(Mandatory)]
        [string] $StagingWebView2
    )
    $u = [int64]0

    if (-not (Test-Path -LiteralPath $StagingServerDir)) {
        throw "Get-CheckpointInnoMinimumFileBytes: StagingServerDir missing: $StagingServerDir"
    }
    foreach ($f in @(Get-ChildItem -LiteralPath $StagingServerDir -Recurse -File -ErrorAction Stop)) {
        $u += [int64]$f.Length
    }

    if (-not (Test-Path -LiteralPath $StagingShellDir)) {
        throw "Get-CheckpointInnoMinimumFileBytes: StagingShellDir missing: $StagingShellDir"
    }
    foreach ($f in @(Get-ChildItem -LiteralPath $StagingShellDir -Recurse -File -ErrorAction Stop)) {
        $u += [int64]$f.Length
    }

    $u = Add-FileLengthBytes -Sum $u -Path $StagingWebView2

    $toolsDir = Join-Path $StagingServerDir "tools"
    foreach ($f in @(Get-ChildItem -LiteralPath $toolsDir -Filter "*.ps1" -File -ErrorAction Stop)) {
        $u += [int64]$f.Length
    }

    $u = Add-FileLengthBytes -Sum $u -Path (Join-Path $toolsDir "CheckpointInstall.Common.psm1")
    $u = Add-FileLengthBytes -Sum $u -Path (Join-Path $toolsDir "checkpoint-setup-exit-codes.ps1")

    $doc = Join-Path $RepoRoot "docs/install/server-install.fa.md"
    $u = Add-FileLengthBytes -Sum $u -Path $doc

    $ico = Join-Path $RepoRoot "installer/assets/checkpoint-app.ico"
    $u = Add-FileLengthBytes -Sum $u -Path $ico

    return $u
}

function Get-CheckpointExtraDiskSpaceBytes {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [string] $RepoRoot,
        [Parameter(Mandatory)]
        [string] $StagingServerDir,
        [Parameter(Mandatory)]
        [string] $StagingShellDir,
        [Parameter(Mandatory)]
        [string] $StagingWebView2,
        [string] $LogLabel = ""
    )
    $u = Get-CheckpointInnoMinimumFileBytes -RepoRoot $RepoRoot -StagingServerDir $StagingServerDir `
        -StagingShellDir $StagingShellDir -StagingWebView2 $StagingWebView2
    $extra = $script:CheckpointMinimumSpaceBytes - $u
    if ($extra -lt 0) {
        throw "Get-CheckpointExtraDiskSpaceBytes: U=$u bytes >= $($script:CheckpointMinimumSpaceBytes); cannot set ExtraDiskSpaceRequired (CQ-2/product escalation)"
    }
    if ($LogLabel) {
        Write-Host "Get-CheckpointExtraDiskSpaceBytes: label=$LogLabel U=$u Extra=$extra"
    }
    return $extra
}

if ($MyInvocation.InvocationName -ne '.') {
    if (-not $StagingServerDir) {
        $StagingServerDir = Join-Path $RepoRoot "artifacts/installer/stage-server"
    }
    if (-not $StagingShellDir) {
        $StagingShellDir = Join-Path $RepoRoot "artifacts/installer/stage-shell"
    }
    if (-not $StagingWebView2) {
        $StagingWebView2 = Join-Path $RepoRoot "artifacts/installer/stage-webview2/MicrosoftEdgeWebView2RuntimeInstallerX64.exe"
    }
    $u = Get-CheckpointInnoMinimumFileBytes -RepoRoot $RepoRoot -StagingServerDir $StagingServerDir `
        -StagingShellDir $StagingShellDir -StagingWebView2 $StagingWebView2
    $extra = $script:CheckpointMinimumSpaceBytes - $u
    if ($extra -lt 0) {
        throw "Get-CheckpointInnoMinimumFileBytes: U=$u Extra=$extra (negative Extra)"
    }
    Write-Host "Get-CheckpointInnoMinimumFileBytes: U=$u Extra=$extra"
    if ($OutFile) {
        $dir = Split-Path $OutFile -Parent
        if ($dir) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }
        @"
U=$u
Extra=$extra
"@ | Set-Content -LiteralPath $OutFile -Encoding ASCII
    }
}
