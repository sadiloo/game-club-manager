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
            var expectedCommandLine = InternetPowerShellDriftFileInvocation.BuildDriftOffPassProcessCommandLine(psDir, extras);
            Assert.True(expectedCommandLine.Length < 8_000, $"commandLineLength={expectedCommandLine.Length}");
            string writtenPath = null;
            var result = InternetPowerShellRunner.RunWithTelemetry(
                script,
                90_000,
                stepName: "drift_off_pass_file",
                options: new InternetPowerShellRunOptions
                {
                    ScriptPathWritten = path => writtenPath = path,
                });
            Assert.NotNull(writtenPath);
            var actualCommandLine = InternetPowerShellDriftFileInvocation.PowerShellExeFileName + " "
                + InternetPowerShellDriftFileInvocation.BuildFileArguments(writtenPath);
            Assert.Equal(
                InternetPowerShellDriftFileInvocation.BuildFileArguments(writtenPath),
                InternetPowerShellDriftFileInvocation.BuildFileArguments(Path.Combine(psDir, Path.GetFileName(writtenPath))));
            Assert.DoesNotContain("-EncodedCommand", actualCommandLine, StringComparison.Ordinal);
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
            var psDir = Path.Combine(InternetGuardPaths.ProgramDataGuard, "ps");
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

            var output = InternetPowerShellRunner.Run("Write-Output ok", stepName: "acl_user_owned_ps");
            Assert.DoesNotContain("apply_failed:script_dir_acl", output, StringComparison.Ordinal);
            Assert.False(string.IsNullOrWhiteSpace(output));
            AssertEmptyPsArtifacts(psDir);
        });
    }

    [Fact(Timeout = 120_000)]
    public async Task internet_powershell_runner_hardens_weak_guard_parent_acl()
    {
        RequireWindowsAdmin();
        await Task.Run(() =>
        {
            var guardDir = InternetGuardPaths.ProgramDataGuard;
            var psDir = Path.Combine(guardDir, "ps");
            TryDeleteDir(psDir);
            Directory.CreateDirectory(guardDir);
            var users = new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null);
            var security = new DirectorySecurity();
            security.AddAccessRule(new FileSystemAccessRule(
                users,
                FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                PropagationFlags.None,
                AccessControlType.Allow));
            new DirectoryInfo(guardDir).SetAccessControl(security);

            var output = InternetPowerShellRunner.Run("Write-Output ok");
            Assert.DoesNotContain("apply_failed:script_dir_acl", output, StringComparison.Ordinal);
            AssertEmptyPsArtifacts(psDir);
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
            var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Checkpoint");
            var victim = Path.Combine(Path.GetTempPath(), $"gcm-junction-victim-{Guid.NewGuid():N}");
            Directory.CreateDirectory(victim);
            try
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, recursive: true);
                }

                Directory.CreateDirectory(Path.GetDirectoryName(root)!);
                CreateJunction(root, victim);
                var result = InternetPowerShellRunner.RunWithTelemetry("Write-Output ok");
                Assert.Equal("apply_failed:script_dir_acl", result.Output);
            }
            finally
            {
                TryDeleteJunction(root);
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

    private sealed class RestrictedExecutionPolicyReader : IInternetPowerShellExecutionPolicyReader
    {
        public string ReadMachinePolicy() => "Restricted";

        public string ReadUserPolicy() => null;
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
}
#endif