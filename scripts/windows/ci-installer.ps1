# windows-2022 installer job driver — build installers and run acceptance legs B-1..B-8, B-6+B-12, B-13 and the R8f legs (R8f-1 postinstall-fail fresh/upgrade, R8f-b existing-pgdata refuse).
param(
    [ValidateSet("All", "Build", "Acceptance")]
    [string] $Phase = "All"
)
$ErrorActionPreference = "Stop"
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
Set-Location $root

Import-Module (Join-Path $root "installer/tools/CheckpointInstall.Common.psm1") -Force
. (Join-Path $root "installer/tools/Get-CheckpointInnoMinimumFileBytes.ps1")

$manifestPath = Join-Path $root "artifacts/installer/ci-acceptance-manifest.json"
if ($Phase -eq "Acceptance") {
    if (-not (Test-Path -LiteralPath $manifestPath)) {
        Write-Error "ci-installer: manifest missing at $manifestPath; run Build phase first"
        exit 1
    }
    $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    $root = $manifest.Root
    Set-Location $root
    $appVersion = $manifest.AppVersion
    $lowVersion = $manifest.LowVersion
    $high2Version = $manifest.High2Version
    $serverLow = $manifest.ServerLow
    $serverHigh = $manifest.ServerHigh
    $serverHigh2 = $manifest.ServerHigh2
    $serverHighHooks = $manifest.ServerHighHooks
    $serverLegacy = $manifest.ServerLegacy
    $kioskLow = $manifest.KioskLow
    $kioskHigh = $manifest.KioskHigh
    $kioskHighHooks = $manifest.KioskHighHooks
    $accounts = $manifest.AccountsFile
    $acceptance = $manifest.AcceptanceDir
    $logRoot = $manifest.LogsDir
    . (Join-Path $root "scripts/windows/ci-installer-acceptance.ps1")
    exit 0
}

function Invoke-DotnetPublish {
    param([string[]] $DotnetArgs, [string] $Label)
    Write-Host "ci-installer: $Label"
    & dotnet @DotnetArgs
    if ($LASTEXITCODE -ne 0) {
        Write-Error "ci-installer: $Label failed exit $LASTEXITCODE"
        exit $LASTEXITCODE
    }
}

$appVersion = Get-CheckpointAppVersion -RepoRoot $root
Write-Host "ci-installer: AppVersion=$appVersion"
$lowVersion = "0.0.9"
$high2Version = if ($appVersion -match "^(\d+)\.(\d+)\.(\d+)$") {
    "$($Matches[1]).$($Matches[2]).$([int]$Matches[3] + 1)"
} else { "$appVersion.1" }

$stageServer = Join-Path $root "artifacts/installer/stage-server"
$stageShell = Join-Path $root "artifacts/installer/stage-shell"
$stageKiosk = Join-Path $root "artifacts/installer/stage-kiosk"
$stageGuard = Join-Path $root "artifacts/installer/stage-guard"
foreach ($d in @($stageServer, $stageShell, $stageKiosk, $stageGuard)) {
    if (Test-Path -LiteralPath $d) { Remove-Item -LiteralPath $d -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $d | Out-Null
}

Invoke-DotnetPublish @(
    "publish", "src/GameClub.Server/GameClub.Server.csproj",
    "-c", "Release", "-r", "win-x64", "--self-contained", "true",
    "-o", $stageServer, "--nologo"
) -Label "publish server win-x64"

$devAppSettings = Join-Path $stageServer "appsettings.Development.json"
if (Test-Path -LiteralPath $devAppSettings) {
    Remove-Item -LiteralPath $devAppSettings -Force
    Write-Host "ci-installer: removed appsettings.Development.json from server payload"
}

$shellProj = Join-Path $root "src/GameClub.Shell/GameClub.Shell.csproj"
if (Test-Path -LiteralPath $shellProj) {
    Invoke-DotnetPublish @(
        "publish", $shellProj,
        "-c", "Release", "-f", "net48",
        "-o", $stageShell, "--nologo"
    ) -Label "publish shell net48"
} else {
    Write-Host "ci-installer: GameClub.Shell not present (out of scope); server-only payload"
}

Invoke-DotnetPublish @(
    "publish", "src/GameClub.Kiosk/GameClub.Kiosk.csproj",
    "-c", "Release", "-f", "net48",
    "-o", $stageKiosk, "--nologo"
) -Label "publish kiosk net48"

Invoke-DotnetPublish @(
    "publish", "src/GameClub.Kiosk.Guard/GameClub.Kiosk.Guard.csproj",
    "-c", "Release", "-f", "net48",
    "-o", $stageGuard, "--nologo"
) -Label "publish guard net48"

& (Join-Path $root "installer/tools/Fetch-InstallerThirdParty.ps1") -SkipIfPresent

function Sync-InstallerStagedTools {
    param(
        [ValidateSet("Release", "Hooks")]
        [string] $Mode = "Release"
    )
    $srcTools = Join-Path $root "installer/tools"
    $serverTools = Join-Path $stageServer "tools"
    $guardTools = Join-Path $stageGuard "tools"
    New-Item -ItemType Directory -Force -Path $serverTools, $guardTools | Out-Null
    Get-ChildItem -LiteralPath $srcTools -File | Where-Object { $_.Extension -in '.ps1', '.psm1' } | Copy-Item -Destination $serverTools -Force
    Copy-Item -LiteralPath (Join-Path $root "installer/ci/checkpoint-setup-exit-codes.ps1") -Destination $serverTools -Force
    if ($Mode -eq "Release") {
        & (Join-Path $root "installer/ci/Strip-ReleaseInstallerPayload.ps1") -ToolsDir $serverTools
    }
    foreach ($name in @("kiosk-postinstall.ps1", "CheckpointInstall.Common.psm1", "checkpoint-setup-exit-codes.ps1")) {
        Copy-Item -LiteralPath (Join-Path $serverTools $name) -Destination $guardTools -Force
    }
    Write-Host "ci-installer: staged tools mode=$Mode serverTools=$serverTools guardTools=$guardTools"
}

function Invoke-StagedPayloadPs51Check([string] $Label) {
    # DEF-19: the staged scripts must load under Windows PowerShell 5.1 itself (powershell.exe, not pwsh): the
    # checker parses each file through the real 5.1 loader and the ANSI decode 5.1 uses for BOM-less files.
    $checker = Join-Path $root "installer/ci/Test-StagedPayloadEncoding.ps1"
    foreach ($dir in @((Join-Path $stageServer "tools"), (Join-Path $stageGuard "tools"))) {
        & powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File $checker -Dirs $dir | ForEach-Object { Write-Host "ci-installer: ps51 $_" }
        if ($LASTEXITCODE -ne 0) { throw "ci-installer: staged $Label payload fails Windows PowerShell 5.1 (exit $LASTEXITCODE) in $dir" }
    }
    Write-Host "ci-installer: staged $Label payload ok under Windows PowerShell 5.1"
}

Sync-InstallerStagedTools -Mode Release
Invoke-StagedPayloadPs51Check -Label "release"

Write-Host "ci-installer: static installer rules"
# R10e item 2: Describe/It files run through Invoke-CheckpointPesterFile.ps1, which throws on any failed, skipped or
# missing test; plain throw-style files run with & under ErrorActionPreference=Stop. The self-check first proves (in a
# child process) that a deliberately failing fixture really fails the runner.
& (Join-Path $root "scripts/windows/Test-CheckpointPesterRunner.ps1")
# Leg ledger self-check: the Acceptance phase fails on a vacuous/skipped/missing leg (fake legs, no installs).
& (Join-Path $root "scripts/windows/Test-CiInstallerAcceptanceLedger.ps1")
$staticTests = @(
    "NoPwshInstaller.Tests.ps1",
    "NoBackupDelete.Tests.ps1",
    "BackupRestoreConfig.Tests.ps1",
    "PersianIslKeys.Tests.ps1",
    "IsccVersionGate.Tests.ps1",
    "WebView2Pin.Tests.ps1",
    "IssAppVersionStatic.Tests.ps1",
    "KioskInstallStatic.Tests.ps1",
    "BackupDailyTehran.Tests.ps1",
    "BackupDailySettings.Tests.ps1",
    "PowerShell51InstallerStatic.Tests.ps1",
    "PostinstallPhaseExitCodes.Tests.ps1",
    "UpgradeRestoreNoDumpStatic.Tests.ps1",
    "RecoveryAndSkipSessionStatic.Tests.ps1",
    "ServerWizardStatic.Tests.ps1",
    "InstallerAcceptanceHarness.Tests.ps1",
    "ServerPayloadStatic.Tests.ps1",
    "ShellIsolationStatic.Tests.ps1",
    "StagedPayloadEncoding.Tests.ps1",
    "ServerFinishLanStatic.Tests.ps1",
    "KioskTrustFileAcl.Tests.ps1",
    "KioskTrustPaths.Tests.ps1",
    "CheckpointRandomPassword.Tests.ps1",
    "WindowsLocalUserPassword.Tests.ps1",
    "CheckpointInstallLayout.Tests.ps1",
    "SetupFailureRecordPath.Tests.ps1",
    "UnifiedDataDirsUninstall.Tests.ps1",
    "UninstallPurgeData.Tests.ps1",
    "InnoScriptRealWindowsGuards.Tests.ps1",
    "CheckpointServerDiskSpaceStatic.Tests.ps1",
    "BrandLogoWindows.Tests.ps1",
    "CheckpointCounterAppNameStatic.Tests.ps1",
    "Ps51ShortTempPath.Tests.ps1",
    "UpgradeDailyBackupTaskNonfatal.Tests.ps1"
)
$onDisk = @(Get-ChildItem -LiteralPath (Join-Path $root "installer/tests") -Filter "*.Tests.ps1" -File | ForEach-Object { $_.Name })
$notListed = @($onDisk | Where-Object { $staticTests -notcontains $_ })
if ($notListed.Count -gt 0) {
    throw "ci-installer: installer/tests files not run by ci-installer: $($notListed -join ', ')"
}
# R10j item 2 (rr8 D6/D8): lines a static test must print on Windows CI (its own proof, e.g. the cmd stub self-check).
$staticTestRequiredLines = @{
    "BackupRestoreConfig.Tests.ps1" = @(
        '^BackupRestoreConfig: stub self-check ok \(cmd stubs, got/want\): pg_restore --list safety=6/6 ',
        '^BackupRestoreConfig: stub self-check negative control ok \(cmd stubs\): a safety --list stub forced to 0 is reported \([2-9]\d* problems\)$'
    )
    "Ps51ShortTempPath.Tests.ps1" = @(
        '^Ps51ShortTempPath: ok$'
    )
    "UpgradeDailyBackupTaskNonfatal.Tests.ps1" = @(
        '^UpgradeDailyBackupTaskNonfatal: ok$'
    )
    "ShellIsolationStatic.Tests.ps1" = @(
        '^ShellIsolationStatic: ok$'
    )
    "CheckpointCounterAppNameStatic.Tests.ps1" = @(
        '^CheckpointCounterAppNameStatic: ok$'
    )
}
foreach ($name in $staticTests) {
    $testPath = Join-Path $root "installer/tests/$name"
    if (-not (Test-Path -LiteralPath $testPath)) { throw "ci-installer: static test missing: $testPath" }
    $isPester = (Get-Content -LiteralPath $testPath -Raw) -match '(?m)^\uFEFF?\s*Describe\s'
    Write-Host "ci-installer: static test $name (pester=$isPester)"
    if ($isPester) {
        & (Join-Path $root "scripts/windows/Invoke-CheckpointPesterFile.ps1") -Path $testPath
    } elseif ($staticTestRequiredLines.ContainsKey($name)) {
        $testOutput = @(& $testPath 6>&1 | ForEach-Object { $text = "$_"; Write-Host $text; $text })
        foreach ($pattern in $staticTestRequiredLines[$name]) {
            if (-not @($testOutput | Where-Object { $_ -match $pattern }).Count) {
                throw "ci-installer: static test $name did not print a line matching /$pattern/"
            }
        }
        Write-Host "ci-installer: static test $name required lines ok ($($staticTestRequiredLines[$name].Count))"
    } else {
        & $testPath
    }
    Write-Host "ci-installer: static test $name ok"
}

Write-Host "ci-installer: server finish LAN IPv4 probe (Get-ServerLanIPv4Addresses.ps1)"
$lanProbe = Join-Path $root "installer/tools/Get-ServerLanIPv4Addresses.ps1"
& $lanProbe -Format verbose | ForEach-Object { Write-Host "ci-installer: lan $_" }

$expectedInno = [Version]"6.7.1"
. (Join-Path $PSScriptRoot "Resolve-InnoSetupVersion.ps1")

function NormalizeDir([string]$path) {
    if ([string]::IsNullOrWhiteSpace($path)) { return $null }
    return [System.IO.Path]::GetFullPath($path).TrimEnd('\')
}

function Get-InnoRegistryEntry {
    foreach ($keyPath in @(
            "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup 6_is1",
            "HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup 6_is1"
        )) {
        if (-not (Test-Path -LiteralPath $keyPath)) { continue }
        $props = Get-ItemProperty -LiteralPath $keyPath -ErrorAction SilentlyContinue
        if ($null -eq $props) { continue }
        if ([string]::IsNullOrWhiteSpace($props.InstallLocation)) { continue }
        return @{
            RegistryKey     = $keyPath
            InstallLocation = NormalizeDir $props.InstallLocation
            DisplayVersion  = [string]$props.DisplayVersion
        }
    }
    return $null
}

function Get-IsccPeVersions([string]$isccPath) {
    if (-not (Test-Path -LiteralPath $isccPath)) { return $null }
    $vi = (Get-Item -LiteralPath $isccPath).VersionInfo
    return @{
        FileVersion    = [string]$vi.FileVersion
        ProductVersion = [string]$vi.ProductVersion
    }
}

function Get-IsccBannerText([string]$isccPath) {
    if (-not (Test-Path -LiteralPath $isccPath)) { return $null }

    $probeIss = Join-Path $env:TEMP ("gcm-inno-banner-" + [Guid]::NewGuid().ToString("N") + ".iss")
    try {
        $probeBody = @"
[Setup]
AppId={{00000000-0000-0000-0000-00000000BANN}}
AppName=BannerProbe
AppVersion=0.0.0
DefaultDirName={tmp}
OutputDir=.
OutputBaseFilename=banner-probe
DisableProgramGroupPage=yes
DisableDirPage=yes
DisableReadyPage=yes
DisableFinishedPage=yes
Compression=none
"@
        Set-Content -LiteralPath $probeIss -Value $probeBody -Encoding ASCII

        foreach ($args in @(
                @("/?"),
                @("/Q", $probeIss),
                @($probeIss)
            )) {
            $merged = (& $isccPath @args 2>&1 | Out-String)
            if ($merged -match '(?m)Compiler engine version:\s*Inno Setup') {
                return $merged
            }
        }

        throw "iscc banner probe produced no Compiler engine version line (iscc=$isccPath)"
    }
    finally {
        if (Test-Path -LiteralPath $probeIss) {
            Remove-Item -LiteralPath $probeIss -Force -ErrorAction SilentlyContinue
        }
    }
}

$pathIsccShim = Get-Command iscc.exe -ErrorAction SilentlyContinue
$pathIsccResolved = if ($null -ne $pathIsccShim) { $pathIsccShim.Source } else { "(not on PATH)" }

$regEntry = Get-InnoRegistryEntry
if ($null -eq $regEntry) {
    Write-Error "ci-installer: Inno Setup registry entry missing (PATH iscc=$pathIsccResolved)"
    exit 1
}

$realIscc = Join-Path $regEntry.InstallLocation "ISCC.exe"
if (-not (Test-Path -LiteralPath $realIscc)) {
    Write-Error "ci-installer: ISCC missing at $realIscc"
    exit 1
}

$peVersions = Get-IsccPeVersions $realIscc
$fileVersion = if ($null -ne $peVersions) { $peVersions.FileVersion } else { "(missing ISCC)" }
$productVersion = if ($null -ne $peVersions) { $peVersions.ProductVersion } else { "(missing ISCC)" }
$bannerText = Get-IsccBannerText $realIscc

$decision = Resolve-InnoVersionDecision `
    -DisplayVersion $regEntry.DisplayVersion `
    -FileVersion $fileVersion `
    -ProductVersion $productVersion `
    -BannerText $bannerText `
    -Expected $expectedInno

Write-Host "ci-installer: resolved ISCC path=$realIscc"
Write-Host "ci-installer: DisplayVersion=$($regEntry.DisplayVersion) BannerVersion=$($decision.BannerVersion)"

if (-not $decision.Ok) {
    Write-Error "ci-installer: Inno Setup $expectedInno required; reason=$($decision.Reason)"
    exit 1
}

$script:CheckpointInnoDiskSpaceCompileLog = New-Object System.Collections.Generic.List[object]

function Invoke-IsccCompile {
    param(
        [string] $IssPath,
        [string] $Version,
        [switch] $InternalTestHooks
    )
    $defines = @(
        "/DAppVersion=$Version",
        "/DStagingServerDir=$stageServer",
        "/DStagingShellDir=$stageShell",
        "/DStagingPgDir=$(Join-Path $root 'artifacts/installer/stage-pg-trimmed')",
        "/DStagingWebView2=$(Join-Path $root 'artifacts/installer/stage-webview2/MicrosoftEdgeWebView2RuntimeInstallerX64.exe')",
        "/DStagingKioskDir=$stageKiosk",
        "/DStagingGuardDir=$stageGuard"
    )
    if ($InternalTestHooks) {
        $defines += "/DCheckpointInternalTestHooks=1"
    }
    $serverIssResolved = (Resolve-Path -LiteralPath (Join-Path $root "installer/server/CheckpointServer.iss")).Path
    $issResolved = (Resolve-Path -LiteralPath $IssPath).Path
    if ($issResolved -eq $serverIssResolved) {
        $wv2 = Join-Path $root "artifacts/installer/stage-webview2/MicrosoftEdgeWebView2RuntimeInstallerX64.exe"
        $modeLabel = if ($InternalTestHooks) { "hooks" } else { "release" }
        $innoE32 = Join-Path $regEntry.InstallLocation "Setup.e32"
        $diskSpace = Get-CheckpointExtraDiskSpaceBytes -RepoRoot $root -StagingServerDir $stageServer `
            -StagingShellDir $stageShell -StagingWebView2 $wv2 -InnoSetupE32Path $innoE32 -LogLabel "server-$modeLabel-$Version"
        $defines += "/DCheckpointExtraDiskSpaceBytes=$($diskSpace.Extra)"
        Write-Host "ci-installer: CheckpointInnoMinimumFileBytes mode=$modeLabel U=$($diskSpace.U) Extra=$($diskSpace.Extra) UninstReserve=$($diskSpace.UninstReserve)"
        [void]$script:CheckpointInnoDiskSpaceCompileLog.Add([ordered]@{
                Mode                  = $modeLabel
                Version               = $Version
                U                     = "$($diskSpace.U)"
                Extra                 = "$($diskSpace.Extra)"
                UninstReserve         = "$($diskSpace.UninstReserve)"
                EstimatedMinimumSpace = "$($diskSpace.EstimatedMinimumSpace)"
            })
    }
    Write-Host "ci-installer: iscc $IssPath AppVersion=$Version"
    $compileLog = & $realIscc $defines $IssPath 2>&1 | Out-String
    Write-Host $compileLog
    if ($LASTEXITCODE -ne 0) { throw "iscc failed $IssPath" }
    if ($compileLog -match 'Resulting Setup program filename is:\s*(.+\.exe)') { return $Matches[1].Trim() }
    throw "iscc output parse failed"
}

$serverIss = Join-Path $root "installer/server/CheckpointServer.iss"
$kioskIss = Join-Path $root "installer/kiosk/CheckpointKiosk.iss"

$legacyRoot = Join-Path $root "artifacts/installer/legacy-main"
if (Test-Path -LiteralPath $legacyRoot) { Remove-Item -LiteralPath $legacyRoot -Recurse -Force }
New-Item -ItemType Directory -Force -Path $legacyRoot | Out-Null
& git -C $root archive 7c3d1e3742d0eeda2d8d2a8e7e75e0425e58b142 installer docs/install/server-install.fa.md | tar -x -C $legacyRoot
if ($LASTEXITCODE -ne 0) { throw "ci-installer: git archive of main legacy installer failed" }
foreach ($rel in @("artifacts/installer/stage-server", "artifacts/installer/stage-shell", "artifacts/installer/stage-pg-trimmed", "artifacts/installer/stage-webview2")) {
    $src = Join-Path $root $rel
    $dst = Join-Path $legacyRoot $rel
    New-Item -ItemType Directory -Force -Path (Split-Path $dst -Parent) | Out-Null
    Copy-Item -LiteralPath $src -Destination $dst -Recurse -Force
}
$legacyIss = Join-Path $legacyRoot "installer/server/CheckpointServer.iss"
$serverLegacy = Invoke-IsccCompile -IssPath $legacyIss -Version $lowVersion
$serverLow = Invoke-IsccCompile -IssPath $serverIss -Version $lowVersion
$serverHigh = Invoke-IsccCompile -IssPath $serverIss -Version $appVersion
$serverHigh2 = Invoke-IsccCompile -IssPath $serverIss -Version $high2Version
$kioskLow = Invoke-IsccCompile -IssPath $kioskIss -Version $lowVersion
$kioskHigh = Invoke-IsccCompile -IssPath $kioskIss -Version $appVersion
Sync-InstallerStagedTools -Mode Hooks
Invoke-StagedPayloadPs51Check -Label "hooks"
$serverHighHooks = Invoke-IsccCompile -IssPath $serverIss -Version $appVersion -InternalTestHooks
$kioskHighHooks = Invoke-IsccCompile -IssPath $kioskIss -Version $appVersion -InternalTestHooks
Sync-InstallerStagedTools -Mode Release

$diskSpaceManifestPath = Join-Path $root "artifacts/installer/checkpoint-inno-disk-space.json"
@{
    MinimumSpaceBytes = "$CheckpointMinimumSpaceBytes"
    Compiles          = $script:CheckpointInnoDiskSpaceCompileLog.ToArray()
} | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $diskSpaceManifestPath -Encoding UTF8
Write-Host "ci-installer: wrote $diskSpaceManifestPath"

foreach ($outPath in @($serverLow, $serverHigh, $serverHigh2, $serverHighHooks, $kioskLow, $kioskHigh, $kioskHighHooks)) {
    $len = (Get-Item -LiteralPath $outPath).Length
    Write-Host ("ci-installer: installer path={0} bytes={1}" -f $outPath, $len)
}

$manifestDir = Join-Path $root "artifacts/installer"
New-Item -ItemType Directory -Force -Path $manifestDir | Out-Null
@{
    Root           = $root
    AppVersion     = $appVersion
    LowVersion     = $lowVersion
    High2Version   = $high2Version
    ServerLow      = $serverLow
    ServerHigh     = $serverHigh
    ServerHigh2    = $serverHigh2
    ServerHighHooks = $serverHighHooks
    ServerLegacy   = $serverLegacy
    KioskLow       = $kioskLow
    KioskHigh      = $kioskHigh
    KioskHighHooks = $kioskHighHooks
    AccountsFile   = (Join-Path $root "installer/ci/accounts-silent.json")
    AcceptanceDir  = (Join-Path $root "installer/tools/acceptance")
    LogsDir        = (Join-Path $root "artifacts/installer/acceptance-logs")
} | ConvertTo-Json | Set-Content -LiteralPath $manifestPath -Encoding UTF8
Write-Host "ci-installer: wrote $manifestPath"

if ($Phase -eq "Build") {
    Write-Host "ci-installer: build phase complete"
    exit 0
}

$accounts = Join-Path $root "installer/ci/accounts-silent.json"
$acceptance = Join-Path $root "installer/tools/acceptance"
$logRoot = Join-Path $root "artifacts/installer/acceptance-logs"
. (Join-Path $root "scripts/windows/ci-installer-acceptance.ps1")
