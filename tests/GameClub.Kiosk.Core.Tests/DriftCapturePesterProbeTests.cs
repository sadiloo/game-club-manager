using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Xunit;

namespace GameClub.Kiosk.Core.Tests;

[Trait("Category", "PcInternetFirewall")]
[Collection("PcInternetFirewallPwsh")]
public sealed class DriftCapturePesterProbeTests
{
    [Fact]
    public void drift_probe_resolve_caches_first_success_when_override_cleared()
    {
        if (!DriftCapturePesterHost.TryResolvePowerShell(out var expected, out _))
        {
            return;
        }

        DriftCapturePesterHost.ClearResolvedPowerShellCacheForTests();
        var prior = Environment.GetEnvironmentVariable(DriftCapturePesterHost.PwshOverrideEnv);
        try
        {
            Environment.SetEnvironmentVariable(DriftCapturePesterHost.PwshOverrideEnv, null);
            Assert.True(DriftCapturePesterHost.TryResolvePowerShell(out var first, out _), "first resolve from PATH caches pwsh");
            Assert.Equal(expected, first);

            var priorPath = Environment.GetEnvironmentVariable("PATH");
            Environment.SetEnvironmentVariable("PATH", "/nonexistent-ci-guard-path");
            try
            {
                Assert.True(DriftCapturePesterHost.TryResolvePowerShell(out var cached, out _));
                Assert.Equal(expected, cached);
            }
            finally
            {
                Environment.SetEnvironmentVariable("PATH", priorPath);
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable(DriftCapturePesterHost.PwshOverrideEnv, prior);
            DriftCapturePesterHost.ClearResolvedPowerShellCacheForTests();
        }
    }

    [Fact]
    public void drift_probe_hung_executable_returns_false_without_orphan()
    {
        var (hang, pidFile) = WriteHangExecutable();
        try
        {
            var ok = DriftCapturePesterHost.ProbeExecutable(hang);
            Assert.False(ok);

            var pids = ReadRecordedPids(pidFile);
            Assert.Equal(2, pids.Length);
            AssertAllPidsExited(pids, TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(50));
        }
        finally
        {
            KillRecordedPidsBestEffort(pidFile);
            DeleteFileBestEffort(hang);
            DeleteFileBestEffort(pidFile);
            DeleteFileBestEffort(pidFile + ".tmp");
        }
    }

    [Fact]
    public void drift_probe_missing_executable_returns_false()
    {
        Assert.False(DriftCapturePesterHost.ProbeExecutable("/definitely/missing/pwsh"));
    }

    [Fact]
    public void drift_probe_product_fail_closed_contract()
    {
        // 1. Non-zero exit fails closed.
        var failExe = WriteNonZeroExecutable();
        try
        {
            Assert.False(DriftCapturePesterHost.ProbeExecutable(failExe));
        }
        finally
        {
            DeleteFileBestEffort(failExe);
        }

        // 2. Timeout fails closed and terminates the entire child process tree (kills PROBE1 and PROBE2).
        var (hang, pidFile) = WriteHangExecutable();
        try
        {
            var ok = DriftCapturePesterHost.ProbeExecutable(hang);
            Assert.False(ok);

            var pids = ReadRecordedPids(pidFile);
            Assert.Equal(2, pids.Length);
            AssertAllPidsExited(pids, TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(50));
        }
        finally
        {
            KillRecordedPidsBestEffort(pidFile);
            DeleteFileBestEffort(hang);
            DeleteFileBestEffort(pidFile);
            DeleteFileBestEffort(pidFile + ".tmp");
        }

        // 3. Resolved PowerShell path is cached after first PATH lookup (kills PROBE3).
        if (DriftCapturePesterHost.TryResolvePowerShell(out var expected, out _))
        {
            DriftCapturePesterHost.ClearResolvedPowerShellCacheForTests();
            var priorOverride = Environment.GetEnvironmentVariable(DriftCapturePesterHost.PwshOverrideEnv);
            var priorPath = Environment.GetEnvironmentVariable("PATH");
            try
            {
                Environment.SetEnvironmentVariable(DriftCapturePesterHost.PwshOverrideEnv, null);
                Assert.True(DriftCapturePesterHost.TryResolvePowerShell(out var first, out _));
                Assert.Equal(expected, first);

                Environment.SetEnvironmentVariable("PATH", "/nonexistent-ci-guard-path");
                Assert.True(DriftCapturePesterHost.TryResolvePowerShell(out var cached, out _));
                Assert.Equal(expected, cached);
            }
            finally
            {
                Environment.SetEnvironmentVariable("PATH", priorPath);
                Environment.SetEnvironmentVariable(DriftCapturePesterHost.PwshOverrideEnv, priorOverride);
                DriftCapturePesterHost.ClearResolvedPowerShellCacheForTests();
            }
        }
    }

    [Fact]
    public void drift_probe_hung_executable_returns_within_timeout_window()
    {
        var (hang, pidFile) = WriteHangExecutable();
        try
        {
            var sw = Stopwatch.StartNew();
            var ok = DriftCapturePesterHost.ProbeExecutable(hang);
            sw.Stop();
            Assert.False(ok);
            Assert.InRange(sw.Elapsed.TotalSeconds, 10, 20);
        }
        finally
        {
            KillRecordedPidsBestEffort(pidFile);
            DeleteFileBestEffort(hang);
            DeleteFileBestEffort(pidFile);
            DeleteFileBestEffort(pidFile + ".tmp");
        }
    }

    [Fact]
    public void drift_probe_succeeds_for_real_pwsh()
    {
        if (!DriftCapturePesterHost.TryResolvePowerShell(out var pwsh, out _))
        {
            return;
        }

        Assert.True(DriftCapturePesterHost.ProbeExecutable(pwsh));
    }

    private static (string ScriptPath, string PidFile) WriteHangExecutable()
    {
        var id = Guid.NewGuid().ToString("N");
        var pidFile = Path.Combine(Path.GetTempPath(), $"gcm-probe-pids-{id}.txt");
        if (OperatingSystem.IsWindows())
        {
            var path = Path.Combine(Path.GetTempPath(), $"gcm-probe-hang-{id}.cmd");
            var psCmd =
                $"$c = Start-Process -FilePath 'powershell' -ArgumentList '-NoProfile','-Command','Start-Sleep -Seconds 120' -PassThru -WindowStyle Hidden; " +
                $"Set-Content -Path '{pidFile}.tmp' -Value @($PID, $c.Id); Move-Item -Force '{pidFile}.tmp' '{pidFile}'; " +
                $"Wait-Process -Id $c.Id";
            File.WriteAllText(path, $"@echo off\r\npowershell -NoProfile -Command \"{psCmd}\"\r\n");
            return (path, pidFile);
        }
        else
        {
            var path = Path.Combine(Path.GetTempPath(), $"gcm-probe-hang-{id}.sh");
            var script =
                "#!/bin/sh\n" +
                "sleep 120 &\n" +
                "child_pid=$!\n" +
                $"printf '%s\\n%s\\n' \"$$\" \"$child_pid\" > \"{pidFile}.tmp\"\n" +
                $"mv \"{pidFile}.tmp\" \"{pidFile}\"\n" +
                "wait \"$child_pid\"\n";
            File.WriteAllText(path, script);
            var chmod = Process.Start(new ProcessStartInfo("chmod", $"+x \"{path}\"")
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
            });
            chmod?.WaitForExit(10_000);
            return (path, pidFile);
        }
    }

    private static string WriteNonZeroExecutable()
    {
        var id = Guid.NewGuid().ToString("N");
        if (OperatingSystem.IsWindows())
        {
            var path = Path.Combine(Path.GetTempPath(), $"gcm-probe-fail-{id}.cmd");
            File.WriteAllText(path, "@echo off\r\nexit /b 1\r\n");
            return path;
        }
        else
        {
            var path = Path.Combine(Path.GetTempPath(), $"gcm-probe-fail-{id}.sh");
            File.WriteAllText(path, "#!/bin/sh\nexit 1\n");
            var chmod = Process.Start(new ProcessStartInfo("chmod", $"+x \"{path}\"")
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
            });
            chmod?.WaitForExit(10_000);
            return path;
        }
    }

    private static int[] ReadRecordedPids(string pidFile)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed < TimeSpan.FromSeconds(2) && !File.Exists(pidFile))
        {
            Thread.Sleep(25);
        }

        if (!File.Exists(pidFile))
        {
            return Array.Empty<int>();
        }

        return File.ReadAllLines(pidFile)
            .Select(line => int.TryParse(line.Trim(), out var pid) ? pid : 0)
            .Where(pid => pid > 0)
            .Distinct()
            .ToArray();
    }

    private static void AssertAllPidsExited(int[] pids, TimeSpan deadline, TimeSpan interval)
    {
        var sw = Stopwatch.StartNew();
        var timeline = new StringBuilder();
        while (true)
        {
            var alive = pids.Where(IsProcessAlive).ToArray();
            timeline.Append($"t={sw.ElapsedMilliseconds}ms alive=[{string.Join(',', alive)}]; ");
            if (alive.Length == 0)
            {
                return;
            }

            if (sw.Elapsed >= deadline)
            {
                Assert.Fail(
                    $"Expected all probe child PIDs [{string.Join(',', pids)}] to exit within {deadline.TotalMilliseconds:0}ms, " +
                    $"but [{string.Join(',', alive)}] remained alive. Timeline: {timeline}");
            }

            Thread.Sleep(interval);
        }
    }

    private static bool IsProcessAlive(int pid)
    {
        if (OperatingSystem.IsLinux())
        {
            var statPath = $"/proc/{pid}/stat";
            try
            {
                var stat = File.ReadAllText(statPath);
                var closeParen = stat.LastIndexOf(')');
                if (closeParen >= 0 && closeParen + 2 < stat.Length)
                {
                    var state = stat[closeParen + 2];
                    return state is not ('Z' or 'X' or 'x');
                }

                return true;
            }
            catch (FileNotFoundException)
            {
                return false;
            }
            catch (DirectoryNotFoundException)
            {
                return false;
            }
            catch
            {
                return false;
            }
        }

        try
        {
            using var p = Process.GetProcessById(pid);
            return !p.HasExited;
        }
        catch
        {
            return false;
        }
    }

    private static void KillRecordedPidsBestEffort(string pidFile)
    {
        if (!File.Exists(pidFile))
        {
            return;
        }

        foreach (var line in File.ReadAllLines(pidFile))
        {
            if (!int.TryParse(line.Trim(), out var pid) || pid <= 0)
            {
                continue;
            }

            try
            {
                if (!IsProcessAlive(pid))
                {
                    continue;
                }

                using var p = Process.GetProcessById(pid);
                p.Kill(entireProcessTree: true);
            }
            catch
            {
                // best effort
            }
        }
    }

    private static void DeleteFileBestEffort(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // best effort
        }
    }
}
