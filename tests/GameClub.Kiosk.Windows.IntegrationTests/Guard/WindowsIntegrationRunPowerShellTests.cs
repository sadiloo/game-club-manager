#if NET48
#nullable disable
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Xunit;

namespace GameClub.Kiosk.Windows.IntegrationTests.Guard;

[Collection(PcInternetFirewallWindowsIntegrationCollection.Name)]
[Trait("Category", "PcInternetFirewall")]
public sealed class WindowsIntegrationRunPowerShellTests
{
    [Fact(Timeout = 60_000)]
    public void run_non_zero_exit_includes_stdout_stderr_markers_and_exit_1()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            Assert.Fail("Windows-only harness integration.");
        }

        var stdoutMarker = "GCM006_STDOUT_" + Guid.NewGuid().ToString("N");
        var stderrMarker = "GCM006_STDERR_" + Guid.NewGuid().ToString("N");
        var script =
            $"Write-Output '{stdoutMarker}'; [Console]::Error.WriteLine('{stderrMarker}'); exit 1";

        var ex = Assert.Throws<InvalidOperationException>(() =>
            WindowsIntegrationRunPowerShell.Run(script));

        Assert.Contains("PowerShell exit 1", ex.Message);
        Assert.Contains(stdoutMarker, ex.Message);
        Assert.Contains(stderrMarker, ex.Message);
    }

    [Fact(Timeout = 60_000)]
    public void run_non_zero_exit_includes_final_stderr_marker_after_many_lines()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            Assert.Fail("Windows-only harness integration.");
        }

        var stdoutMarker = "GCM006_STDOUT_MANY_" + Guid.NewGuid().ToString("N");
        var firstStderrMarker = "GCM006_STDERR_FIRST_" + Guid.NewGuid().ToString("N");
        var finalStderrMarker = "GCM006_STDERR_FINAL_" + Guid.NewGuid().ToString("N");
        var script =
            $"Write-Output '{stdoutMarker}'; "
            + $"[Console]::Error.WriteLine('{firstStderrMarker}'); "
            + "for ($i = 0; $i -lt 500; $i++) { [Console]::Error.WriteLine('line_' + $i); } "
            + $"[Console]::Error.WriteLine('{finalStderrMarker}'); exit 1";

        var ex = Assert.Throws<InvalidOperationException>(() =>
            WindowsIntegrationRunPowerShell.Run(script));

        Assert.Contains(stdoutMarker, ex.Message);
        Assert.Contains(firstStderrMarker, ex.Message);
        Assert.Contains(finalStderrMarker, ex.Message);
    }

    [Fact(Timeout = 60_000)]
    public void run_timeout_kills_process_tree_and_both_pids_exit()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            Assert.Fail("Windows-only harness integration.");
        }

        var parentPidFile = Path.Combine(Path.GetTempPath(), "gcm006-parent-" + Guid.NewGuid().ToString("N") + ".txt");
        var childPidFile = Path.Combine(Path.GetTempPath(), "gcm006-child-" + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            var parentPath = parentPidFile.Replace("'", "''");
            var childPath = childPidFile.Replace("'", "''");
            var script =
                $"Set-Content -LiteralPath '{parentPath}' -Value $PID; "
                + "$c = Start-Process powershell.exe -ArgumentList @('-NoProfile','-Command','Start-Sleep 600') -PassThru; "
                + $"Set-Content -LiteralPath '{childPath}' -Value $c.Id; "
                + "Start-Sleep 600";

            try
            {
                WindowsIntegrationRunPowerShell.Run(script, timeoutMs: 4_000);
                Assert.Fail("Expected harness to abort before the long sleep completed.");
            }
            catch (InvalidOperationException ex)
            {
                Assert.Contains("timed out", ex.Message, StringComparison.OrdinalIgnoreCase);
            }

            var parentPid = int.Parse(File.ReadAllText(parentPidFile).Trim());
            var childPid = int.Parse(File.ReadAllText(childPidFile).Trim());
            Assert.False(IsProcessRunning(parentPid), $"Parent process {parentPid} still running.");
            Assert.False(IsProcessRunning(childPid), $"Child process {childPid} still running.");
        }
        finally
        {
            TryDeleteFile(parentPidFile);
            TryDeleteFile(childPidFile);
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