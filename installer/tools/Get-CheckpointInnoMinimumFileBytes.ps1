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
$script:CheckpointMinimumSpaceDisplayMinBytes = [int64]2136746230
$script:CheckpointMinimumSpaceDisplayMaxBytes = [int64]2147483648
$script:CheckpointDefaultUninstReserveBytes = [int64]5242880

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

function Get-CheckpointInnoUninstReserveBytes {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [string] $RepoRoot,
        [string] $InnoSetupE32Path = ""
    )
    if ($InnoSetupE32Path -and (Test-Path -LiteralPath $InnoSetupE32Path)) {
        $e32Len = [int64](Get-Item -LiteralPath $InnoSetupE32Path).Length
        $icoPath = Join-Path $RepoRoot "installer/assets/checkpoint-app.ico"
        $icoLen = [int64](Get-Item -LiteralPath $icoPath).Length
        return $e32Len + $icoLen + [int64]524288
    }
    return $script:CheckpointDefaultUninstReserveBytes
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
    foreach ($f in @(Get-ChildItem -LiteralPath $StagingServerDir -Recurse -File -Force -ErrorAction Stop)) {
        $u += [int64]$f.Length
    }

    if (-not (Test-Path -LiteralPath $StagingShellDir)) {
        throw "Get-CheckpointInnoMinimumFileBytes: StagingShellDir missing: $StagingShellDir"
    }
    foreach ($f in @(Get-ChildItem -LiteralPath $StagingShellDir -Recurse -File -Force -ErrorAction Stop)) {
        $u += [int64]$f.Length
    }

    $u = Add-FileLengthBytes -Sum $u -Path $StagingWebView2

    $toolsDir = Join-Path $StagingServerDir "tools"
    foreach ($f in @(Get-ChildItem -LiteralPath $toolsDir -Filter "*.ps1" -File -Force -ErrorAction Stop)) {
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
        [string] $InnoSetupE32Path = "",
        [string] $LogLabel = ""
    )
    $u = Get-CheckpointInnoMinimumFileBytes -RepoRoot $RepoRoot -StagingServerDir $StagingServerDir `
        -StagingShellDir $StagingShellDir -StagingWebView2 $StagingWebView2
    $uninstReserve = Get-CheckpointInnoUninstReserveBytes -RepoRoot $RepoRoot -InnoSetupE32Path $InnoSetupE32Path
    $extra = $script:CheckpointMinimumSpaceBytes - $u - $uninstReserve
    if ($extra -lt 0) {
        throw "Get-CheckpointExtraDiskSpaceBytes: U=$u UninstReserve=$uninstReserve bytes >= budget; cannot set ExtraDiskSpaceRequired (CQ-2/product escalation)"
    }
    $estimatedMinimumSpace = $u + $extra + $uninstReserve
    if ($LogLabel) {
        Write-Host "Get-CheckpointExtraDiskSpaceBytes: label=$LogLabel U=$u Extra=$extra UninstReserve=$uninstReserve EstimatedMinimumSpace=$estimatedMinimumSpace"
    }
    return [pscustomobject]@{
        U                     = $u
        Extra                 = $extra
        UninstReserve         = $uninstReserve
        EstimatedMinimumSpace = $estimatedMinimumSpace
    }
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
    $result = Get-CheckpointExtraDiskSpaceBytes -RepoRoot $RepoRoot -StagingServerDir $StagingServerDir `
        -StagingShellDir $StagingShellDir -StagingWebView2 $StagingWebView2
    Write-Host "Get-CheckpointInnoMinimumFileBytes: U=$($result.U) Extra=$($result.Extra) UninstReserve=$($result.UninstReserve)"
    if ($OutFile) {
        $dir = Split-Path $OutFile -Parent
        if ($dir) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }
        @"
U=$($result.U)
Extra=$($result.Extra)
UninstReserve=$($result.UninstReserve)
"@ | Set-Content -LiteralPath $OutFile -Encoding ASCII
    }
}
