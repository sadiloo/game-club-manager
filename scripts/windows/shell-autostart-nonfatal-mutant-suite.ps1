# Behavioural mutants M1–M18 for specs/063-shell-autostart-nonfatal.
# Windows: runs integration killers. Linux: runs unit-test killers only (-LinuxUnitOnly).
param(
    [string] $RepoRoot = "",
    [switch] $LinuxUnitOnly
)

$ErrorActionPreference = "Stop"
if ([string]::IsNullOrWhiteSpace($RepoRoot)) {
    $RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
}
Set-Location $RepoRoot

$paths = @{
    MainWindow = Join-Path $RepoRoot "src/GameClub.Shell/MainWindow.xaml.cs"
    Autostart  = Join-Path $RepoRoot "src/GameClub.Shell/Shell/AutostartRegistry.cs"
    Tray       = Join-Path $RepoRoot "src/GameClub.Shell/Shell/ShellTrayHost.cs"
    Placement  = Join-Path $RepoRoot "src/GameClub.Shell/Shell/WindowPlacementStore.cs"
    Seams      = Join-Path $RepoRoot "src/GameClub.Shell/Shell/ShellSeams.cs"
    Copy       = Join-Path $RepoRoot "src/GameClub.Shell/Shell/ShellAutostartCopy.cs"
}
$unitProj = Join-Path $RepoRoot "tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj"
$intProj  = Join-Path $RepoRoot "tests/GameClub.Shell.Windows.IntegrationTests/GameClub.Shell.Windows.IntegrationTests.csproj"

$orig = @{}
foreach ($k in $paths.Keys) { $orig[$k] = [IO.File]::ReadAllText($paths[$k]) }

function Restore-Sources {
    foreach ($k in $paths.Keys) {
        [IO.File]::WriteAllText($paths[$k], $orig[$k])
    }
}

function Invoke-DotnetTest {
    param([string] $Project, [string] $Filter)
    $args = @("test", $Project, "-c", "Release", "--no-restore", "--filter", $Filter, "--logger", "console;verbosity=quiet")
    if ($LinuxUnitOnly) { $args += @("-f", "net10.0") }
    & dotnet @args
    return $LASTEXITCODE
}

function Test-Mutant {
    param(
        [string] $Id,
        [string] $KillerTest,
        [string] $Filter,
        [scriptblock] $Apply,
        [string] $Project
    )
    Restore-Sources
    & $Apply
    $rc = Invoke-DotnetTest -Project $Project -Filter $Filter
    $result = if ($rc -ne 0) { "KILLED" } else { "SURVIVED" }
    Write-Host ("MUTANT_ROW id={0} result={1} killer={2} exit={3}" -f $Id, $result, $KillerTest, $rc)
    Restore-Sources
    if ($result -eq "SURVIVED") {
        Write-Host "::error::MUTANT_SURVIVED id=$Id killer=$KillerTest"
        $script:Failed = $true
    }
}

$script:Failed = $false

$mutants = @(
    @{
        Id = "M1"; Killer = "shell_load_continues_when_autostart_set_value_unauthorized"
        Filter = "FullyQualifiedName~shell_load_continues_when_autostart_set_value_unauthorized"
        Project = $intProj
        Apply = {
            $t = $orig.MainWindow -replace 'AutostartRegistry\.TryEnsureDefaultOn\(\);', 'AutostartRegistry.EnsureDefaultOn();'
            [IO.File]::WriteAllText($paths.MainWindow, $t)
        }
    },
    @{
        Id = "M2"; Killer = "shell_load_continues_when_autostart_set_value_unauthorized / try_ensure Uae"
        Filter = "FullyQualifiedName~try_ensure_default_on_logs_register_failed_when_set_throws"
        Project = $unitProj
        Apply = {
            $t = $orig.Autostart -replace 'UnauthorizedAccessException or SecurityException or IOException', 'IOException'
            [IO.File]::WriteAllText($paths.Autostart, $t)
        }
    },
    @{
        Id = "M3"; Killer = "shell_load_continues_when_autostart_set_value_unauthorized"
        Filter = "FullyQualifiedName~shell_load_continues_when_autostart_set_value_unauthorized"
        Project = $intProj
        Apply = {
            $t = $orig.Autostart -replace 'LogRegisterFailed\(ex\);(\s+)\}', 'LogRegisterFailed(ex);$1    throw;$1}'
            [IO.File]::WriteAllText($paths.Autostart, $t)
        }
    },
    @{
        Id = "M4"; Killer = "shell_load_continues_when_autostart_set_value_unauthorized"
        Filter = "FullyQualifiedName~shell_load_continues_when_autostart_set_value_unauthorized"
        Project = $intProj
        Apply = {
            $t = $orig.MainWindow -replace '(AutostartRegistry\.TryEnsureDefaultOn\(\);)', "`$1`r`n        return;"
            [IO.File]::WriteAllText($paths.MainWindow, $t)
        }
    },
    @{
        Id = "M5"; Killer = "try_ensure_default_on_logs_register_failed_when_set_throws"
        Filter = "FullyQualifiedName~try_ensure_default_on_logs_register_failed_when_set_throws"
        Project = $unitProj
        Apply = {
            $t = $orig.Autostart -replace 'LogRegisterFailed\(ex\);', ''
            [IO.File]::WriteAllText($paths.Autostart, $t)
        }
    },
    @{
        Id = "M6"; Killer = "shell_load_continues_when_autostart_set_value_unauthorized"
        Filter = "FullyQualifiedName~shell_load_continues_when_autostart_set_value_unauthorized"
        Project = $intProj
        Apply = {
            $t = $orig.MainWindow -replace 'TryEnsureDefaultOn', 'EnsureDefaultOn'
            [IO.File]::WriteAllText($paths.MainWindow, $t)
        }
    },
    @{
        Id = "M7"; Killer = "try_set_enabled_logs_register_failed_for_fault_types SecurityException"
        Filter = "FullyQualifiedName~try_set_enabled_logs_register_failed_for_fault_types"
        Project = $unitProj
        Apply = {
            $t = $orig.Autostart -replace 'UnauthorizedAccessException or SecurityException or IOException', 'UnauthorizedAccessException or IOException'
            [IO.File]::WriteAllText($paths.Autostart, $t)
        }
    },
    @{
        Id = "M8"; Killer = "try_set_enabled_logs_register_failed_for_fault_types IOException"
        Filter = "FullyQualifiedName~try_set_enabled_logs_register_failed_for_fault_types"
        Project = $unitProj
        Apply = {
            $t = $orig.Autostart -replace 'UnauthorizedAccessException or SecurityException or IOException', 'UnauthorizedAccessException or SecurityException'
            [IO.File]::WriteAllText($paths.Autostart, $t)
        }
    },
    @{
        Id = "M9"; Killer = "shell_load_continues_when_autostart_get_run_value_unauthorized"
        Filter = "FullyQualifiedName~shell_load_continues_when_autostart_get_run_value_unauthorized"
        Project = $intProj
        Apply = {
            $t = $orig.Tray -replace 'AutostartRegistry\.TryGetEnabledState\(out var autostartOn\) && autostartOn', 'AutostartRegistry.IsEnabled'
            [IO.File]::WriteAllText($paths.Tray, $t)
        }
    },
    @{
        Id = "M10"; Killer = "shell_autostart_real_registry_deny_read_unchecks_and_loads"
        Filter = "FullyQualifiedName~shell_autostart_real_registry_deny_read_unchecks_and_loads"
        Project = $intProj
        Apply = {
            $t = $orig.Autostart -replace 'LogReadFailed\(ex\);\s+return false;', 'LogReadFailed(ex); throw;'
            [IO.File]::WriteAllText($paths.Autostart, $t)
        }
    },
    @{
        Id = "M11"; Killer = "shell_window_placement_save_failed_logs_on_close"
        Filter = "FullyQualifiedName~shell_window_placement_save_failed_logs_on_close"
        Project = $intProj
        Apply = {
            $t = $orig.Placement -replace 'public static void Save\(Window window, bool trayHintShown\) => TrySave\(window, trayHintShown\);', 'public static void Save(Window window, bool trayHintShown) { Directory.CreateDirectory(ShellPaths.ShellRoot); File.WriteAllText(ShellPaths.WindowJsonPath, ""); }'
            [IO.File]::WriteAllText($paths.Placement, $t)
        }
    },
    @{
        Id = "M12"; Killer = "shell_autostart_toggle_enable_failure_case_a"
        Filter = "FullyQualifiedName~shell_autostart_toggle_enable_failure_case_a"
        Project = $intProj
        Apply = {
            $t = $orig.Tray -replace 'ShellSeams\.ShowAutostartRegistryFailureBalloon\(\);', ''
            [IO.File]::WriteAllText($paths.Tray, $t)
        }
    },
    @{
        Id = "M13"; Killer = "shell_autostart_toggle_enable_failure_case_a"
        Filter = "FullyQualifiedName~shell_autostart_toggle_enable_failure_case_a"
        Project = $intProj
        Apply = {
            $t = $orig.Seams -replace 'ToolTipIcon\.Warning', 'ToolTipIcon.Info'
            [IO.File]::WriteAllText($paths.Seams, $t)
        }
    },
    @{
        Id = "M14"; Killer = "shell_autostart_toggle_enable_failure_case_a"
        Filter = "FullyQualifiedName~shell_autostart_toggle_enable_failure_case_a"
        Project = $intProj
        Apply = {
            $t = $orig.Copy -replace 'اجازهٔ', 'اجازهه'
            [IO.File]::WriteAllText($paths.Copy, $t)
        }
    },
    @{
        Id = "M15"; Killer = "shell_autostart_toggle_disable_failure_case_b"
        Filter = "FullyQualifiedName~shell_autostart_toggle_disable_failure_case_b"
        Project = $intProj
        Apply = {
            $t = $orig.Tray -replace '_autostartItem\.Checked = AutostartRegistry\.TryGetEnabledState\(out var actual\) && actual;', '// re-read removed'
            [IO.File]::WriteAllText($paths.Tray, $t)
        }
    },
    @{
        Id = "M16"; Killer = "shell_autostart_toggle_disable_failure_case_b"
        Filter = "FullyQualifiedName~shell_autostart_toggle_disable_failure_case_b"
        Project = $intProj
        Apply = {
            $t = $orig.Tray -replace '_autostartItem\.Checked = AutostartRegistry\.TryGetEnabledState\(out var actual\) && actual;', '_autostartItem.Checked = false;'
            [IO.File]::WriteAllText($paths.Tray, $t)
        }
    },
    @{
        Id = "M17"; Killer = "try_set_enabled_survives_fault_on_delete_when_disabling"
        Filter = "FullyQualifiedName~try_set_enabled_survives_fault_on_delete_when_disabling"
        Project = $unitProj
        Apply = {
            $t = $orig.Autostart -replace '(?s)internal static bool TrySetEnabled\(bool enabled\)\s*\{\s*try\s*\{\s*SetEnabled\(enabled\);\s*return true;\s*\}\s*catch \(Exception ex\) when \(IsRegistryIoFault\(ex\)\)\s*\{\s*LogRegisterFailed\(ex\);\s*return false;\s*\}\s*\}', 'internal static bool TrySetEnabled(bool enabled) { SetEnabled(enabled); return true; }'
            [IO.File]::WriteAllText($paths.Autostart, $t)
        }
    },
    @{
        Id = "M18"; Killer = "shell_autostart_toggle_enable_fail_reread_fail_case_c"
        Filter = "FullyQualifiedName~shell_autostart_toggle_enable_fail_reread_fail_case_c"
        Project = $intProj
        Apply = {
            $t = $orig.Tray -replace '_autostartItem\.Checked = AutostartRegistry\.TryGetEnabledState\(out var actual\) && actual;', '_autostartItem.Checked = desired;'
            [IO.File]::WriteAllText($paths.Tray, $t)
        }
    }
)

$isLinux = ($PSVersionTable.PSPlatform.OS -eq "Linux") -or $LinuxUnitOnly
foreach ($m in $mutants) {
    if ($isLinux -and $m.Project -eq $intProj) {
        Write-Host ("MUTANT_ROW id={0} result=SKIPPED_LINUX killer={1}" -f $m.Id, $m.Killer)
        continue
    }
    Test-Mutant -Id $m.Id -KillerTest $m.Killer -Filter $m.Filter -Project $m.Project -Apply $m.Apply
}

if ($script:Failed) { exit 1 }
Write-Host "MUTANT_SUITE_OK M1-M18"
exit 0
