#if NET48
#nullable disable
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading.Tasks;
using GameClub.Kiosk.Core.Guard;
using GameClub.Kiosk.Guard.Internet;
using Xunit;

namespace GameClub.Kiosk.Windows.IntegrationTests.Guard;

[Collection(PcInternetFirewallWindowsIntegrationCollection.Name)]
[Trait("Category", "PcInternetFirewall")]
public sealed class WindowsPcInternetPowerShellRunnerIntegrationTests
{
    [Fact(Timeout = 60_000)]
    public async Task internet_powershell_runner_times_out_hung_child_and_kills_process_tree()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            FirewallTestConsoleDiagnostics.FailAssertion("Windows-only Guard internet integration.");
        }

        using var pipeDiag = InternetPipeOwnerDiagnostics.BeginTestScope(nameof(internet_powershell_runner_times_out_hung_child_and_kills_process_tree));
        var pidFile = Path.Combine(Path.GetTempPath(), $"gcm-ps-hang-{Guid.NewGuid():N}.txt");
        try
        {
            await Task.Run(() =>
            {
                var script = $@"
Set-Content -Path '{pidFile.Replace("'", "''")}' -Value $PID
Start-Sleep -Seconds 600
";
                var budgetMs = 4_000;
                var sw = Stopwatch.StartNew();
                int childPid = 0;
                var runTask = Task.Run(() => InternetPowerShellRunner.Run(script, budgetMs, stepName: "integration_hang_stub"));
                var pidDeadline = DateTime.UtcNow.AddSeconds(8);
                while (DateTime.UtcNow < pidDeadline && childPid == 0)
                {
                    if (File.Exists(pidFile)
                        && int.TryParse(File.ReadAllText(pidFile).Trim(), out childPid))
                    {
                        break;
                    }

                    System.Threading.Thread.Sleep(50);
                }

                Assert.True(childPid > 0, "hung child should have written pid before timeout");
                ProcessTreeDiagnostics.LogProcessForest($"before_kill_child_root pid={childPid}");
                ProcessTreeDiagnostics.LogPidExitState("before_kill_target", childPid, waitMs: 1);

                var result = runTask.GetAwaiter().GetResult();
                sw.Stop();

                Assert.Equal("apply_failed:powershell_timeout", result);
                Assert.True(sw.ElapsedMilliseconds < budgetMs + 6_000, $"elapsed={sw.ElapsedMilliseconds}");

                ProcessTreeDiagnostics.LogProcessForest($"after_kill_child_root pid={childPid}");
                var killTargets = InternetPowerShellProcessTree.LastKillTreeTargets;
                Assert.NotEmpty(killTargets);
                Assert.Contains(childPid, killTargets);
                foreach (var pid in killTargets)
                {
                    try
                    {
                        using var stillAlive = Process.GetProcessById(pid);
                        FirewallTestConsoleDiagnostics.FailAssertion(
                            $"pid {pid} should be gone when Run returns after timeout kill");
                    }
                    catch (ArgumentException)
                    {
                        /* expected */
                    }
                }
            });
        }
        finally
        {
            try
            {
                if (File.Exists(pidFile))
                {
                    File.Delete(pidFile);
                }
            }
            catch
            {
            }
        }
    }

    private static string[] BuildExtraAllowPrograms(int count)
    {
        var list = new string[count];
        for (var i = 0; i < count; i++)
        {
            list[i] = $@"C:\Program Files\Example Vendor {i}\App{i}.exe";
        }

        return list;
    }

    [Theory(Timeout = 120_000)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(10)]
    public async Task internet_drift_off_pass_runner_uses_file_invocation_for_large_scripts(int extraProgramCount)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            FirewallTestConsoleDiagnostics.FailAssertion("Windows-only Guard internet integration.");
        }

        RequireWindowsAdmin();
        await Task.Run(() =>
        {
            var extras = BuildExtraAllowPrograms(extraProgramCount);
            var desired = GameClub.Kiosk.Core.Guard.InternetFirewallOffDesiredRules.Build(
                GameClub.Kiosk.Core.Guard.InternetFirewallMergedOffScriptBuilder.GroupName,
                new[] { "127.0.0.1" },
                55432,
                extras);
            var script = GameClub.Kiosk.Core.Guard.InternetFirewallMergedOffScriptBuilder.BuildDriftOffPassSyncScript(desired);
            var psDir = Path.Combine(InternetGuardPaths.ProgramDataGuard, "ps");
            var commandLineLength = InternetPowerShellRunner.MeasureDriftOffPassCommandLineLength(extras);
            Assert.True(commandLineLength < 8_000, $"commandLineLength={commandLineLength}");
            string writtenPath = null;
            string capturedArguments = null;
            var result = InternetPowerShellRunner.RunWithTelemetry(
                script,
                90_000,
                stepName: "drift_off_pass_file",
                options: new InternetPowerShellRunOptions
                {
                    ScriptPathWritten = path => writtenPath = path,
                    ProcessArgumentsCaptured = args => capturedArguments = args,
                });
            Assert.NotNull(writtenPath);
            var actualCommandLine = InternetPowerShellDriftFileInvocation.PowerShellExeFileName + " "
                + InternetPowerShellDriftFileInvocation.BuildFileArguments(writtenPath);
            Assert.Equal(
                InternetPowerShellDriftFileInvocation.BuildFileArguments(writtenPath),
                InternetPowerShellDriftFileInvocation.BuildFileArguments(Path.Combine(psDir, Path.GetFileName(writtenPath))));
            Assert.DoesNotContain("-EncodedCommand", actualCommandLine, StringComparison.Ordinal);
            Assert.NotNull(capturedArguments);
            Assert.Equal(
                InternetPowerShellDriftFileInvocation.BuildFileArguments(writtenPath),
                capturedArguments);
            Assert.DoesNotContain("-EncodedCommand", capturedArguments, StringComparison.Ordinal);
            Assert.Contains("drift_repair_ok", result.Output, StringComparison.Ordinal);
            var scriptDir = Path.Combine(InternetGuardPaths.ProgramDataGuard, "ps");
            if (Directory.Exists(scriptDir))
            {
                Assert.Empty(Directory.GetFiles(scriptDir, "*.ps1"));
            }
        });
    }

    [Fact(Timeout = 30_000)]
    public async Task internet_powershell_runner_deletes_script_file_when_start_fails()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            FirewallTestConsoleDiagnostics.FailAssertion("Windows-only Guard internet integration.");
        }

        RequireWindowsAdmin();
        await Task.Run(() =>
        {
            var scriptDir = Path.Combine(InternetGuardPaths.ProgramDataGuard, "ps");
            var output = InternetPowerShellRunner.RunWithTelemetry(
                "Write-Output ok",
                options: new InternetPowerShellRunOptions
                {
                    ThrowAfterScriptWrite = () => throw new InvalidOperationException("ThrowAfterScriptWriteForTests"),
                }).Output;
            Assert.StartsWith("apply_failed:powershell_error:", output, StringComparison.Ordinal);
            if (Directory.Exists(scriptDir))
            {
                Assert.Empty(Directory.GetFiles(scriptDir, "*.ps1"));
                Assert.Empty(Directory.GetFiles(scriptDir, "*.tmp"));
            }
        });
    }

    [Fact(Timeout = 60_000)]
    public async Task internet_powershell_runner_blocks_gpo_execution_policy_restricted()
    {
        RequireWindowsAdmin();
        await Task.Run(() =>
        {
            var result = InternetPowerShellRunner.RunWithTelemetry(
                "Write-Output ok",
                options: new InternetPowerShellRunOptions
                {
                    ExecutionPolicyReader = new RestrictedExecutionPolicyReader(),
                });
            Assert.Equal("apply_failed:execution_policy_blocked:Restricted", result.Output);
        });
    }

    [Fact(Timeout = 120_000)]
    public async Task internet_powershell_runner_hardens_preexisting_user_owned_ps_directory()
    {
        RequireWindowsAdmin();
        await Task.Run(() =>
        {
            var testRoot = CreateIsolatedCheckpointRoot();
            var psDir = Path.Combine(testRoot, "guard", "ps");
            if (Directory.Exists(psDir))
            {
                Directory.Delete(psDir, recursive: true);
            }

            Directory.CreateDirectory(psDir);
            var identity = WindowsIdentity.GetCurrent().User;
            var dInfo = new DirectoryInfo(psDir);
            var security = new DirectorySecurity();
            security.AddAccessRule(new FileSystemAccessRule(
                identity,
                FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                PropagationFlags.None,
                AccessControlType.Allow));
            dInfo.SetAccessControl(security);

            var options = new InternetPowerShellRunOptions { CheckpointRootOverride = testRoot };
            try
            {
                var output = InternetPowerShellRunner.RunWithTelemetry(
                    "Write-Output ok",
                    stepName: "acl_user_owned_ps",
                    options: options).Output;
                Assert.DoesNotContain("apply_failed:script_dir_acl", output, StringComparison.Ordinal);
                Assert.False(string.IsNullOrWhiteSpace(output));
                AssertEmptyPsArtifacts(psDir);
                AssertProtectedPsSddl(psDir);
            }
            finally
            {
                TryDeleteDir(Path.GetDirectoryName(testRoot));
            }
        });
    }

    [Fact(Timeout = 120_000)]
    public async Task internet_powershell_runner_hardens_weak_guard_parent_acl()
    {
        RequireWindowsAdmin();
        await Task.Run(() =>
        {
            var testRoot = CreateIsolatedCheckpointRoot();
            var guardDir = Path.Combine(testRoot, "guard");
            var psDir = Path.Combine(guardDir, "ps");
            Directory.CreateDirectory(guardDir);
            var users = new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null);
            var dInfo = new DirectoryInfo(guardDir);
            var beforeSecurity = dInfo.GetAccessControl();
            try
            {
                var security = new DirectorySecurity();
                security.AddAccessRule(new FileSystemAccessRule(
                    users,
                    FileSystemRights.FullControl,
                    InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                    PropagationFlags.None,
                    AccessControlType.Allow));
                dInfo.SetAccessControl(security);

                var output = InternetPowerShellRunner.RunWithTelemetry(
                    "Write-Output ok",
                    options: new InternetPowerShellRunOptions { CheckpointRootOverride = testRoot }).Output;
                Assert.DoesNotContain("apply_failed:script_dir_acl", output, StringComparison.Ordinal);
                AssertEmptyPsArtifacts(psDir);
            }
            finally
            {
                dInfo.SetAccessControl(beforeSecurity);
                TryDeleteDir(Path.GetDirectoryName(testRoot));
            }
        });
    }

    [Fact(Timeout = 120_000)]
    public async Task internet_powershell_runner_removes_ps_junction_and_hardens()
    {
        RequireWindowsAdmin();
        await Task.Run(() =>
        {
            var psDir = Path.Combine(InternetGuardPaths.ProgramDataGuard, "ps");
            var target = Path.Combine(Path.GetTempPath(), $"gcm-ps-junction-target-{Guid.NewGuid():N}");
            Directory.CreateDirectory(InternetGuardPaths.ProgramDataGuard);
            TryDeleteJunction(psDir);
            Directory.CreateDirectory(target);
            CreateJunction(psDir, target);
            try
            {
                var output = InternetPowerShellRunner.Run("Write-Output ok");
                Assert.DoesNotContain("apply_failed:script_dir_acl", output, StringComparison.Ordinal);
                Assert.True(Directory.Exists(psDir));
                Assert.False(IsReparsePoint(psDir));
            }
            finally
            {
                TryDeleteJunction(psDir);
                TryDeleteDir(target);
            }
        });
    }

    private static bool IsReparsePoint(string path)
        => Directory.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) == FileAttributes.ReparsePoint;

    [Fact(Timeout = 120_000)]
    public async Task internet_powershell_runner_rejects_checkpoint_root_junction()
    {
        RequireWindowsAdmin();
        await Task.Run(() =>
        {
            var parent = Path.Combine(Path.GetTempPath(), $"gcm-runner-parent-{Guid.NewGuid():N}");
            var root = Path.Combine(parent, "Checkpoint");
            var victim = Path.Combine(Path.GetTempPath(), $"gcm-junction-victim-{Guid.NewGuid():N}");
            Directory.CreateDirectory(victim);
            Directory.CreateDirectory(parent);
            try
            {
                CreateJunction(root, victim);
                var result = InternetPowerShellRunner.RunWithTelemetry(
                    "Write-Output ok",
                    options: new InternetPowerShellRunOptions { CheckpointRootOverride = root });
                Assert.Equal("apply_failed:script_dir_acl", result.Output);
            }
            finally
            {
                TryDeleteJunction(root);
                TryDeleteDir(parent);
                TryDeleteDir(victim);
            }
        });
    }

    private static void AssertEmptyPsArtifacts(string psDir)
    {
        if (!Directory.Exists(psDir))
        {
            return;
        }

        Assert.Empty(Directory.GetFiles(psDir, "*.ps1"));
        Assert.Empty(Directory.GetFiles(psDir, "*.tmp"));
    }

    private static void AssertProtectedPsSddl(string psDir)
    {
        var sddl = new DirectoryInfo(psDir).GetAccessControl().GetSecurityDescriptorSddlForm(AccessControlSections.All);
        Assert.Contains("PA", sddl, StringComparison.Ordinal);
        Assert.DoesNotContain("BU", sddl, StringComparison.OrdinalIgnoreCase);
    }

    private static void CreateJunction(string junctionPath, string targetPath)
    {
        var psi = new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{junctionPath}\" \"{targetPath}\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        using var proc = Process.Start(psi) ?? throw new InvalidOperationException("mklink start failed");
        proc.WaitForExit();
        if (proc.ExitCode != 0)
        {
            throw new InvalidOperationException($"mklink failed exit={proc.ExitCode}");
        }
    }

    private static void TryDeleteJunction(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path);
            }
        }
        catch
        {
        }
    }

    private static void TryDeleteDir(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch
        {
        }
    }

    [Fact(Timeout = 30_000)]
    public async Task internet_powershell_runner_blocks_gpo_enable_scripts_disabled()
    {
        RequireWindowsAdmin();
        await Task.Run(() =>
        {
            var testRoot = CreateIsolatedCheckpointRoot();
            try
            {
                var result = InternetPowerShellRunner.RunWithTelemetry(
                    "Write-Output ok",
                    options: new InternetPowerShellRunOptions
                    {
                        CheckpointRootOverride = testRoot,
                        ExecutionPolicyReader = new DisabledScriptsExecutionPolicyReader(),
                    });
                Assert.Equal("apply_failed:execution_policy_blocked:ScriptsDisabled", result.Output);
            }
            finally
            {
                TryDeleteDir(Path.GetDirectoryName(testRoot));
            }
        });
    }

    [Fact(Timeout = 60_000)]
    public async Task internet_powershell_runner_orphan_sweep_runs_once_per_options_instance()
    {
        RequireWindowsAdmin();
        await Task.Run(() =>
        {
            var testRoot = CreateIsolatedCheckpointRoot();
            var psDir = Path.Combine(testRoot, "guard", "ps");
            var utcNow = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
            var options = new InternetPowerShellRunOptions
            {
                CheckpointRootOverride = testRoot,
                UtcNow = () => utcNow,
                OrphanSweepMinAge = TimeSpan.Zero,
            };
            try
            {
                Directory.CreateDirectory(psDir);
                var stale = Path.Combine(psDir, "stale.ps1");
                File.WriteAllText(stale, "old");
                File.SetLastWriteTimeUtc(stale, utcNow.AddHours(-1));
                InternetPowerShellRunner.RunWithTelemetry("Write-Output ok1", options: options);
                Assert.False(File.Exists(stale));

                var stale2 = Path.Combine(psDir, "stale2.ps1");
                File.WriteAllText(stale2, "old");
                File.SetLastWriteTimeUtc(stale2, utcNow.AddHours(-1));
                InternetPowerShellRunner.RunWithTelemetry("Write-Output ok2", options: options);
                Assert.True(File.Exists(stale2));
            }
            finally
            {
                TryDeleteDir(Path.GetDirectoryName(testRoot));
            }
        });
    }

    [Fact(Timeout = 180_000)]
    public async Task internet_powershell_runner_default_programdata_inheritance_accepts_acl_and_drift_off_pass()
    {
        RequireWindowsAdmin();
        await Task.Run(() =>
        {
            var programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            var testRoot = Path.Combine(programData, $"gcm-pd-inherit-{Guid.NewGuid():N}");
            var checkpoint = Path.Combine(testRoot, "Checkpoint");
            try
            {
                var extras = BuildExtraAllowPrograms(0);
                var desired = InternetFirewallOffDesiredRules.Build(
                    InternetFirewallMergedOffScriptBuilder.GroupName,
                    new[] { "127.0.0.1" },
                    55432,
                    extras);
                var script = InternetFirewallMergedOffScriptBuilder.BuildDriftOffPassSyncScript(desired);
                var result = InternetPowerShellRunner.RunWithTelemetry(
                    script,
                    90_000,
                    stepName: "pd_inherit_drift",
                    options: new InternetPowerShellRunOptions { CheckpointRootOverride = checkpoint });
                Assert.DoesNotContain("apply_failed:script_dir_acl", result.Output, StringComparison.Ordinal);
                Assert.Contains("drift_repair_ok", result.Output, StringComparison.Ordinal);
            }
            finally
            {
                TryDeleteDir(testRoot);
            }
        });
    }

    [Fact(Timeout = 60_000)]
    public async Task internet_powershell_runner_descriptor_roundtrip_preserves_deny_and_non_full_allow_masks()
    {
        RequireWindowsAdmin();
        await Task.Run(() =>
        {
            var testRoot = CreateIsolatedCheckpointRoot();
            try
            {
                Directory.CreateDirectory(testRoot);
                var usersSid = new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null);
                var security = new DirectorySecurity();
                security.SetAccessRuleProtection(isProtected: false, preserveInheritance: false);
                security.AddAccessRule(new FileSystemAccessRule(
                    usersSid,
                    FileSystemRights.ReadAndExecute,
                    InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                    PropagationFlags.None,
                    AccessControlType.Allow));
                security.AddAccessRule(new FileSystemAccessRule(
                    usersSid,
                    FileSystemRights.WriteData,
                    InheritanceFlags.None,
                    PropagationFlags.None,
                    AccessControlType.Deny));
                new DirectoryInfo(testRoot).SetAccessControl(security);

                using var handle = InternetPowerShellRunner.OpenDirectorySecurityHandleForTests(testRoot);
                Assert.NotNull(handle);
                Assert.True(
                    InternetPowerShellRunner.TryReadDescriptorBytesFromHandle(handle!, out var beforeBytes, out var beforeRaw),
                    "descriptor read failed");

                Assert.True(
                    InternetPowerShellRunner.TryExportDescriptorForms(
                        InternetPowerShellRunner.BuildPsProtectedDescriptorForTests(),
                        AccessControlSections.All,
                        out var sddl,
                        out var binary),
                    "production SDDL/binary export must be non-empty");
                Assert.False(string.IsNullOrEmpty(sddl));
                Assert.True(binary.Length > 0);

                var denyBefore = InternetPowerShellRunner.FindAccessDeniedAceMask(beforeRaw);
                var allowBefore = InternetPowerShellRunner.FindFirstNonAdminAllowAceMask(beforeRaw);
                Assert.NotEqual(0, denyBefore);
                Assert.NotEqual(0, allowBefore);
                Assert.NotEqual(0x10000000, allowBefore);

                Assert.True(
                    InternetPowerShellRunner.TryStripExplicitNonAdminWritesInDescriptor(
                        beforeBytes,
                        out var strippedBytes,
                        out var modified));
                var applyBytes = modified ? strippedBytes! : beforeBytes;
                Assert.True(
                    InternetPowerShellRunner.TryApplyDescriptorBytesOnHandle(
                        handle!,
                        applyBytes,
                        0x00000004));

                using var handleAfter = InternetPowerShellRunner.OpenDirectorySecurityHandleForTests(testRoot);
                Assert.True(
                    InternetPowerShellRunner.TryReadDescriptorBytesFromHandle(handleAfter!, out _, out var afterRaw));

                Assert.Equal(denyBefore, InternetPowerShellRunner.FindAccessDeniedAceMask(afterRaw));
                var allowAfter = InternetPowerShellRunner.FindFirstNonAdminAllowAceMask(afterRaw);
                Assert.Equal(allowBefore, allowAfter);
                Assert.NotEqual(0x10000000, allowAfter);
            }
            finally
            {
                TryDeleteDir(Path.GetDirectoryName(testRoot));
            }
        });
    }

    [Fact(Timeout = 180_000)]
    public async Task internet_powershell_runner_recovers_user_owned_checkpoint_and_drift_passes()
    {
        RequireWindowsAdmin();
        await Task.Run(() =>
        {
            var testRoot = CreateIsolatedCheckpointRoot();
            var checkpoint = testRoot;
            var usersSid = new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null);
            try
            {
                Directory.CreateDirectory(checkpoint);
                SetDirectoryOwnerWithRestorePrivilege(checkpoint, usersSid);
                var extras = BuildExtraAllowPrograms(0);
                var desired = InternetFirewallOffDesiredRules.Build(
                    InternetFirewallMergedOffScriptBuilder.GroupName,
                    new[] { "127.0.0.1" },
                    55432,
                    extras);
                var script = InternetFirewallMergedOffScriptBuilder.BuildDriftOffPassSyncScript(desired);
                var result = InternetPowerShellRunner.RunWithTelemetry(
                    script,
                    90_000,
                    stepName: "users_owner_drift",
                    options: new InternetPowerShellRunOptions { CheckpointRootOverride = checkpoint });
                Assert.DoesNotContain("apply_failed", result.Output, StringComparison.Ordinal);
                Assert.Contains("drift_repair_ok", result.Output, StringComparison.Ordinal);
            }
            finally
            {
                TryDeleteDir(Path.GetDirectoryName(testRoot));
            }
        });
    }

    [Fact(Timeout = 60_000)]
    public async Task internet_powershell_runner_junction_after_verify_blocks_powershell()
    {
        RequireWindowsAdmin();
        await Task.Run(() =>
        {
            var testRoot = CreateIsolatedCheckpointRoot();
            var psDir = Path.Combine(testRoot, "guard", "ps");
            var junctionTarget = Path.Combine(Path.GetTempPath(), $"gcm-post-verify-junction-{Guid.NewGuid():N}");
            Directory.CreateDirectory(junctionTarget);
            try
            {
                var result = InternetPowerShellRunner.RunWithTelemetry(
                    "Write-Output ok",
                    options: new InternetPowerShellRunOptions
                    {
                        CheckpointRootOverride = testRoot,
                        BeforeDirectoryHandlesOpen = paths =>
                        {
                            var ps = paths.ScriptDirectory;
                            if (Directory.Exists(ps))
                            {
                                if (IsReparsePoint(ps))
                                {
                                    TryDeleteJunction(ps);
                                }
                                else
                                {
                                    Directory.Delete(ps, recursive: true);
                                }
                            }

                            CreateJunction(ps, junctionTarget);
                        },
                    });
                Assert.Equal("apply_failed:script_dir_acl", result.Output);
            }
            finally
            {
                TryDeleteJunction(psDir);
                TryDeleteDir(junctionTarget);
                TryDeleteDir(Path.GetDirectoryName(testRoot));
            }
        });
    }

    [Fact(Timeout = 90_000)]
    public async Task internet_powershell_runner_ps_rename_during_run_fails()
    {
        RequireWindowsAdmin();
        await Task.Run(() =>
        {
            var testRoot = CreateIsolatedCheckpointRoot();
            var psDir = Path.Combine(testRoot, "guard", "ps");
            var renameTarget = psDir + "-moved";
            var renameFailed = false;
            try
            {
                var output = InternetPowerShellRunner.RunWithTelemetry(
                    "Start-Sleep -Seconds 3",
                    30_000,
                    options: new InternetPowerShellRunOptions
                    {
                        CheckpointRootOverride = testRoot,
                        ScriptPathWritten = _ =>
                        {
                            try
                            {
                                if (Directory.Exists(psDir))
                                {
                                    Directory.Move(psDir, renameTarget);
                                }
                            }
                            catch (IOException)
                            {
                                renameFailed = true;
                            }
                            catch (UnauthorizedAccessException)
                            {
                                renameFailed = true;
                            }
                        },
                    }).Output;
                Assert.True(renameFailed, "ps directory rename should fail while runner holds handles");
                Assert.DoesNotContain("apply_failed:script_dir_acl", output, StringComparison.Ordinal);
            }
            finally
            {
                TryDeleteDir(renameTarget);
                TryDeleteDir(Path.GetDirectoryName(testRoot));
            }
        });
    }

    [Fact(Timeout = 60_000)]
    public async Task internet_powershell_runner_write_fault_before_move_leaves_no_tmp_artifacts()
    {
        RequireWindowsAdmin();
        await Task.Run(() =>
        {
            var testRoot = CreateIsolatedCheckpointRoot();
            var psDir = Path.Combine(testRoot, "guard", "ps");
            try
            {
                var output = InternetPowerShellRunner.RunWithTelemetry(
                    "Write-Output ok",
                    options: new InternetPowerShellRunOptions
                    {
                        CheckpointRootOverride = testRoot,
                        ThrowBeforeScriptMove = () => throw new InvalidOperationException("ThrowBeforeScriptMoveForTests"),
                    }).Output;
                Assert.StartsWith("apply_failed:powershell_error:", output, StringComparison.Ordinal);
                if (Directory.Exists(psDir))
                {
                    Assert.Empty(Directory.GetFiles(psDir, "*.ps1"));
                    Assert.Empty(Directory.GetFiles(psDir, "*.tmp"));
                }
            }
            finally
            {
                TryDeleteDir(Path.GetDirectoryName(testRoot));
            }
        });
    }

    private static string CreateIsolatedCheckpointRoot()
    {
        var programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        return Path.Combine(programData, $"gcm-runner-{Guid.NewGuid():N}", "Checkpoint");
    }

    private sealed class RestrictedExecutionPolicyReader : IInternetPowerShellExecutionPolicyReader
    {
        public string ReadMachinePolicy() => "Restricted";

        public string ReadUserPolicy() => null;

        public int? ReadMachineEnableScripts() => null;

        public int? ReadUserEnableScripts() => null;
    }

    private sealed class DisabledScriptsExecutionPolicyReader : IInternetPowerShellExecutionPolicyReader
    {
        public string ReadMachinePolicy() => null;

        public string ReadUserPolicy() => null;

        public int? ReadMachineEnableScripts() => 0;

        public int? ReadUserEnableScripts() => null;
    }

    private static void RequireWindowsAdmin()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            FirewallTestConsoleDiagnostics.FailAssertion("Windows-only Guard internet integration.");
        }

        if (!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
        {
            FirewallTestConsoleDiagnostics.FailAssertion("Administrator elevation required for Guard internet integration.");
        }
    }

    private static void SetDirectoryOwnerWithRestorePrivilege(string directoryPath, SecurityIdentifier owner)
    {
        if (!RunWithEnabledPrivilege("SeRestorePrivilege", () =>
            {
                var info = new DirectoryInfo(directoryPath);
                var security = info.GetAccessControl(AccessControlSections.Owner);
                security.SetOwner(owner);
                info.SetAccessControl(security);
                return true;
            }))
        {
            throw new InvalidOperationException("failed to set test directory owner");
        }
    }

    private static bool RunWithEnabledPrivilege(string privilegeName, Func<bool> work)
    {
        const uint tokenAdjustPrivileges = 0x0020;
        const uint tokenQuery = 0x0008;
        const uint sePrivilegeEnabled = 0x00000002;
        if (!OpenProcessToken(Process.GetCurrentProcess().Handle, tokenAdjustPrivileges | tokenQuery, out var token))
        {
            return false;
        }

        try
        {
            if (!LookupPrivilegeValue(null!, privilegeName, out var luid))
            {
                return false;
            }

            var request = new TokenPrivilegesOne
            {
                PrivilegeCount = 1,
                Privilege = new LuidAndAttributes { Luid = luid, Attributes = sePrivilegeEnabled },
            };
            if (!AdjustTokenPrivileges(
                    token,
                    false,
                    ref request,
                    (uint)Marshal.SizeOf(typeof(TokenPrivilegesOne)),
                    out _,
                    out _))
            {
                return false;
            }

            if (Marshal.GetLastWin32Error() == 1300)
            {
                return false;
            }

            return work();
        }
        finally
        {
            CloseHandle(token);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Luid
    {
        public uint LowPart;
        public int HighPart;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LuidAndAttributes
    {
        public Luid Luid;
        public uint Attributes;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TokenPrivilegesOne
    {
        public uint PrivilegeCount;
        public LuidAndAttributes Privilege;
    }

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool OpenProcessToken(IntPtr processHandle, uint desiredAccess, out IntPtr tokenHandle);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool LookupPrivilegeValue(string lpSystemName, string lpName, out Luid lpLuid);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool AdjustTokenPrivileges(
        IntPtr tokenHandle,
        bool disableAllPrivileges,
        ref TokenPrivilegesOne newState,
        uint bufferLength,
        out TokenPrivilegesOne previousState,
        out uint returnLength);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);
}
#endif