using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Xunit;

namespace GameClub.Kiosk.Core.Tests;

[Trait("Category", "PcInternetFirewall")]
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
        var hang = WriteHangExecutable();
        try
        {
            var before = CountChildSleepProcesses();
            var ok = DriftCapturePesterHost.ProbeExecutable(hang);
            Assert.False(ok);
            var after = CountChildSleepProcesses();
            Assert.Equal(before, after);
        }
        finally
        {
            try
            {
                File.Delete(hang);
            }
            catch
            {
                // best effort
            }
        }
    }

    [Fact]
    public void drift_probe_missing_executable_returns_false()
    {
        Assert.False(DriftCapturePesterHost.ProbeExecutable("/definitely/missing/pwsh"));
    }

    [Fact]
    public void drift_probe_product_fail_closed_contract_in_source()
    {
        var hostPath = Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..",
            "tests", "GameClub.Kiosk.Core.Tests", "DriftCapturePesterHost.cs");
        hostPath = Path.GetFullPath(hostPath);
        if (!File.Exists(hostPath))
        {
            hostPath = FindDriftCapturePesterHostFromRepoRoot();
        }

        var text = File.ReadAllText(hostPath);
        Assert.Contains("if (!p.WaitForExit(15_000))", text, StringComparison.Ordinal);
        Assert.Contains("Kill(entireProcessTree: true)", text, StringComparison.Ordinal);
        Assert.Contains("_resolvedPowerShell is not null", text, StringComparison.Ordinal);
    }

    private static string FindDriftCapturePesterHostFromRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "tests", "GameClub.Kiosk.Core.Tests", "DriftCapturePesterHost.cs");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new FileNotFoundException("DriftCapturePesterHost.cs");
    }

    [Fact]
    public void drift_probe_hung_executable_returns_within_timeout_window()
    {
        var hang = WriteHangExecutable();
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
            try
            {
                File.Delete(hang);
            }
            catch
            {
                // best effort
            }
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

    private static string WriteHangExecutable()
    {
        var path = Path.Combine(Path.GetTempPath(), $"gcm-probe-hang-{Guid.NewGuid():N}.sh");
        File.WriteAllText(path, "#!/bin/sh\nsleep 120\n");
        var chmod = Process.Start(new ProcessStartInfo("chmod", $"+x \"{path}\"")
        {
            RedirectStandardOutput = true,
            UseShellExecute = false,
        });
        chmod?.WaitForExit(10_000);
        return path;
    }

    private static int CountChildSleepProcesses()
    {
        var myPid = Process.GetCurrentProcess().Id;
        return Process.GetProcesses()
            .Count(p =>
            {
                try
                {
                    return p.Id != myPid
                           && !p.HasExited
                           && (p.ProcessName.Contains("sleep", StringComparison.OrdinalIgnoreCase)
                               || p.ProcessName.Contains("hang", StringComparison.OrdinalIgnoreCase));
                }
                catch
                {
                    return false;
                }
                finally
                {
                    p.Dispose();
                }
            });
    }
}
