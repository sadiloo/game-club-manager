# Run ci-installer static tests (pester runner, ledger self-check, installer/tests/*.Tests.ps1).
param(
    [switch] $ContinueOnError
)

$ErrorActionPreference = "Stop"
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
Set-Location $root

Write-Host "ci-installer: static installer rules (ContinueOnError=$($ContinueOnError.IsPresent))"
& (Join-Path $root "scripts/windows/Test-CheckpointPesterRunner.ps1")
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
    "InitDbRestrictedDirectory.Tests.ps1",
    "UpgradeDailyBackupTaskNonfatal.Tests.ps1"
)
$onDisk = @(Get-ChildItem -LiteralPath (Join-Path $root "installer/tests") -Filter "*.Tests.ps1" -File | ForEach-Object { $_.Name })
$notListed = @($onDisk | Where-Object { $staticTests -notcontains $_ })
if ($notListed.Count -gt 0) {
    throw "ci-installer: installer/tests files not run by ci-installer: $($notListed -join ', ')"
}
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

$failures = New-Object System.Collections.Generic.List[string]
foreach ($name in $staticTests) {
    $testPath = Join-Path $root "installer/tests/$name"
    if (-not (Test-Path -LiteralPath $testPath)) { throw "ci-installer: static test missing: $testPath" }
    $isPester = (Get-Content -LiteralPath $testPath -Raw) -match '(?m)^\uFEFF?\s*Describe\s'
    Write-Host "ci-installer: static test $name (pester=$isPester)"
    try {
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
    } catch {
        $msg = "$name : $_"
        if ($ContinueOnError) {
            Write-Host "ci-installer: static test $name FAILED (continuing): $_"
            $failures.Add($msg) | Out-Null
        } else {
            throw
        }
    }
}

if ($failures.Count -gt 0) {
    Write-Host "ci-installer: static tests summary: $($failures.Count) failure(s)"
    foreach ($f in $failures) { Write-Host "ci-installer: static FAIL $f" }
    exit 1
}
