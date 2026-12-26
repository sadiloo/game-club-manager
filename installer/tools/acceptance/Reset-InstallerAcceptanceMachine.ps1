# CI only: remove partial Checkpoint installs so B-1/B-2 start from a consistent state.
$ErrorActionPreference = "Stop"

Get-Process -Name "GameClub.Shell" -ErrorAction SilentlyContinue | ForEach-Object {
    Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue
}

$desktopLnk = "C:\Users\Public\Desktop\چک‌پوینت — پیشخوان.lnk"
if (Test-Path -LiteralPath $desktopLnk) {
    Remove-Item -LiteralPath $desktopLnk -Force
}

function Get-ResetInstallLocation {
    foreach ($keyPath in @(
            "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{8E5E6B2E-6B6D-4F5B-9D9A-4F4E7F8F6B6D}_is1",
            "HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\{8E5E6B2E-6B6D-4F5B-9D9A-4F4E7F8F6B6D}_is1"
        )) {
        if (Test-Path -LiteralPath $keyPath) {
            $loc = [string](Get-ItemProperty -LiteralPath $keyPath -ErrorAction SilentlyContinue).InstallLocation
            if ($loc) { return $loc.TrimEnd('\') }
        }
    }
    return $null
}

$installRoot = Get-ResetInstallLocation
$uninstaller = $null
if ($installRoot) {
    $found = Get-ChildItem -Path (Join-Path $installRoot "unins*.exe") -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($found) { $uninstaller = $found.FullName }
}
if (-not $uninstaller) {
    foreach ($candidate in @(
            "C:\Checkpoint\unins000.exe",
            "C:\Program Files\Checkpoint\Server\unins000.exe",
            "C:\Checkpoint Custom Path & Test (x86)\unins000.exe",
            "C:\CheckpointAclParent\Checkpoint\unins000.exe"
        )) {
        if (Test-Path -LiteralPath $candidate) { $uninstaller = $candidate; break }
    }
}
if ($uninstaller) {
    $proc = Start-Process -FilePath $uninstaller -ArgumentList @("/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART") -Wait -PassThru
    if ($proc.ExitCode -ne 0) {
        throw "Reset-InstallerAcceptanceMachine: uninstall exit $($proc.ExitCode)"
    }
}

foreach ($keyPath in @(
        "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{8E5E6B2E-6B6D-4F5B-9D9A-4F4E7F8F6B6D}_is1",
        "HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\{8E5E6B2E-6B6D-4F5B-9D9A-4F4E7F8F6B6D}_is1"
    )) {
    if (Test-Path -LiteralPath $keyPath) {
        Remove-Item -LiteralPath $keyPath -Recurse -Force
    }
}

if (Test-Path -LiteralPath "C:\CheckpointJunction") {
    cmd.exe /c "rmdir `"C:\CheckpointJunction`"" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Reset-InstallerAcceptanceMachine: rmdir junction exit $LASTEXITCODE" }
}

foreach ($dir in @(
        "C:\Program Files\Checkpoint\Server",
        "C:\Program Files\Checkpoint\PostgreSQL",
        "C:\Checkpoint",
        "C:\Checkpoint Custom Path & Test (x86)",
        "C:\Checkpoint Bracket [x86]",
        "C:\CheckpointAclParent",
        "C:\CheckpointForeignNonEmpty",
        "C:\CheckpointJunctionTarget",
        "C:\CheckpointSecondaryKeep"
    )) {
    if (Test-Path -LiteralPath $dir) {
        Remove-Item -LiteralPath $dir -Recurse -Force
    }
}

foreach ($svc in @("CheckpointServer", "CheckpointPostgres")) {
    $s = Get-Service $svc -ErrorAction SilentlyContinue
    if ($s) {
        if ($s.Status -eq "Running") {
            Stop-Service $svc -Force -ErrorAction SilentlyContinue
        }
        & sc.exe delete $svc 2>&1 | Out-Null # native-exit: ignored best effort, consumed below
    }
}

& schtasks.exe /Delete /TN CheckpointDailyBackup /F 2>$null | Out-Null # native-exit: ignored the task may not exist, consumed below
$global:LASTEXITCODE = 0

foreach ($root in @("C:\ProgramData\Checkpoint", "C:\Checkpoint")) {
    foreach ($dir in @("pgdata", "backups", "config", "logs")) {
        $p = Join-Path $root $dir
        if (Test-Path -LiteralPath $p) {
            Remove-Item -LiteralPath $p -Recurse -Force
        }
    }
}

if (Test-Path -LiteralPath "C:\Checkpoint\pgdata") {
    throw "Reset-InstallerAcceptanceMachine: pgdata still present after cleanup"
}
if (Test-Path -LiteralPath "C:\ProgramData\Checkpoint\pgdata") {
    throw "Reset-InstallerAcceptanceMachine: pgdata still present after cleanup"
}

Write-Host "Reset-InstallerAcceptanceMachine: ok"
