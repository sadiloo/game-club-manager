#if NET48
#nullable disable
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace GameClub.Kiosk.Windows.IntegrationTests.Guard;

[Collection(PcInternetFirewallWindowsIntegrationCollection.Name)]
[Trait("Category", "PcInternetFirewall")]
public sealed class WindowsIntegrationRunPowerShellTests
{
    [Fact(Timeout = 60_000)]
    public async Task run_non_zero_exit_includes_stdout_stderr_markers_and_exit_1()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            Assert.Fail("Windows-only harness integration.");
        }

        var stdoutGuid = Guid.NewGuid().ToString("N");
        var stderrGuid = Guid.NewGuid().ToString("N");
        var stdoutMarker = "GCM006_STDOUT_" + stdoutGuid;
        var stderrMarker = "GCM006_STDERR_" + stderrGuid;
        // Build markers at runtime so the contiguous full marker never appears in script text
        // (message always ends with "script: {script}" — vacuous if marker is inlined).
        var script =
            $"Write-Output ('GCM006_STDOUT_' + '{stdoutGuid}'); "
            + $"[Console]::Error.WriteLine('GCM006_STDERR_' + '{stderrGuid}'); exit 1";

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Task.Run(() => WindowsIntegrationRunPowerShell.Run(script)));

        Assert.Contains("PowerShell exit 1", ex.Message);
        Assert.Contains(stdoutMarker, ex.Message);
        Assert.Contains(stderrMarker, ex.Message);
    }

    [Fact(Timeout = 60_000)]
    public async Task run_non_zero_exit_includes_final_stderr_marker_after_many_lines()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            Assert.Fail("Windows-only harness integration.");
        }

        var stdoutGuid = Guid.NewGuid().ToString("N");
        var firstGuid = Guid.NewGuid().ToString("N");
        var finalGuid = Guid.NewGuid().ToString("N");
        var stdoutMarker = "GCM006_STDOUT_MANY_" + stdoutGuid;
        var firstStderrMarker = "GCM006_STDERR_FIRST_" + firstGuid;
        var finalStderrMarker = "GCM006_STDERR_FINAL_" + finalGuid;
        // Runtime-concatenated markers — contiguous full strings must come from streams, not script:.
        var script =
            $"Write-Output ('GCM006_STDOUT_MANY_' + '{stdoutGuid}'); "
            + $"[Console]::Error.WriteLine('GCM006_STDERR_FIRST_' + '{firstGuid}'); "
            + "for ($i = 0; $i -lt 500; $i++) { [Console]::Error.WriteLine('line_' + $i); } "
            + $"[Console]::Error.WriteLine('GCM006_STDERR_FINAL_' + '{finalGuid}'); exit 1";

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Task.Run(() => WindowsIntegrationRunPowerShell.Run(script)));

        Assert.Contains(stdoutMarker, ex.Message);
        Assert.Contains(firstStderrMarker, ex.Message);
        Assert.Contains(finalStderrMarker, ex.Message);
    }

    [Fact(Timeout = 120_000)]
    public async Task run_timeout_kills_process_tree_and_both_pids_exit()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            Assert.Fail("Windows-only harness integration.");
        }

        const int harnessTimeoutMs = 10_000;
        var parentPidFile = Path.Combine(Path.GetTempPath(), "gcm006-parent-" + Guid.NewGuid().ToString("N") + ".txt");
        var childPidFile = Path.Combine(Path.GetTempPath(), "gcm006-child-" + Guid.NewGuid().ToString("N") + ".txt");
        var readyFile = Path.Combine(Path.GetTempPath(), "gcm006-ready-" + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            var parentPath = parentPidFile.Replace("'", "''");
            var childPath = childPidFile.Replace("'", "''");
            var readyPath = readyFile.Replace("'", "''");
            var script =
                $"Set-Content -LiteralPath '{parentPath}' -Value $PID; "
                + "$c = Start-Process powershell.exe -ArgumentList @('-NoProfile','-Command','Start-Sleep 600') -PassThru; "
                + $"Set-Content -LiteralPath '{childPath}' -Value $c.Id; "
                + $"Set-Content -LiteralPath '{readyPath}' -Value 'GCM006_READY'; "
                + "Start-Sleep 600";

            try
            {
                await Task.Run(() => WindowsIntegrationRunPowerShell.Run(script, timeoutMs: harnessTimeoutMs));
                Assert.Fail("Expected harness to abort before the long sleep completed.");
            }
            catch (InvalidOperationException ex)
            {
                Assert.Contains("timed out", ex.Message, StringComparison.OrdinalIgnoreCase);
            }

            if (!File.Exists(parentPidFile) || !File.Exists(childPidFile))
            {
                Assert.Fail("PID marker files were not written before harness returned.");
            }

            var parentPid = int.Parse(File.ReadAllText(parentPidFile).Trim());
            var childPid = int.Parse(File.ReadAllText(childPidFile).Trim());
            AssertEventuallyNotRunning(parentPid, maxWait: TimeSpan.FromSeconds(5));
            AssertEventuallyNotRunning(childPid, maxWait: TimeSpan.FromSeconds(5));
        }
        finally
        {
            KillSleepersFromPidFiles(parentPidFile, childPidFile);
            AssertNoSleepersFromPidFiles(parentPidFile, childPidFile);
            TryDeleteFile(parentPidFile);
            TryDeleteFile(childPidFile);
            TryDeleteFile(readyFile);
        }
    }

    private static void AssertEventuallyNotRunning(int pid, TimeSpan maxWait)
    {
        var deadlineUtc = DateTime.UtcNow.Add(maxWait);
        var spin = new SpinWait();
        while (DateTime.UtcNow < deadlineUtc)
        {
            if (!IsProcessRunning(pid))
            {
                return;
            }

            spin.SpinOnce();
        }

        Assert.False(IsProcessRunning(pid), $"Process {pid} still running after {maxWait.TotalSeconds:0} s poll.");
    }

    private static void KillSleepersFromPidFiles(string parentPidFile, string childPidFile)
    {
        foreach (var path in new[] { parentPidFile, childPidFile })
        {
            if (!File.Exists(path))
            {
                continue;
            }

            try
            {
                var pid = int.Parse(File.ReadAllText(path).Trim());
                TryKillProcessTree(pid);
            }
            catch
            {
            }
        }
    }

    private static void AssertNoSleepersFromPidFiles(string parentPidFile, string childPidFile)
    {
        foreach (var path in new[] { parentPidFile, childPidFile })
        {
            if (!File.Exists(path))
            {
                continue;
            }

            try
            {
                var pid = int.Parse(File.ReadAllText(path).Trim());
                Assert.False(IsProcessRunning(pid), $"Sleeper process {pid} still running after finally cleanup (file {path}).");
            }
            catch (FormatException)
            {
            }
        }
    }

    private static bool IsProcessRunning(int pid)
    {
        try
        {
            _ = Process.GetProcessById(pid);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static void TryKillProcessTree(int pid)
    {
        if (!IsProcessRunning(pid))
        {
            return;
        }

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "taskkill.exe",
                Arguments = $"/T /F /PID {pid}",
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            using var kill = Process.Start(psi);
            kill?.WaitForExit(5_000);
        }
        catch
        {
        }
    }

    private static void TryDeleteFile(string path)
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
        }
    }
}
#endif