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
        Console.WriteLine("GCM006_T012_BODY");
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            Assert.Fail("Windows-only harness integration.");
        }

        const int harnessTimeoutMs = 10_000;
        var parentPidFile = Path.Combine(Path.GetTempPath(), "gcm006-parent-" + Guid.NewGuid().ToString("N") + ".txt");
        var childPidFile = Path.Combine(Path.GetTempPath(), "gcm006-child-" + Guid.NewGuid().ToString("N") + ".txt");
        var parentStartFile = Path.Combine(Path.GetTempPath(), "gcm006-parent-start-" + Guid.NewGuid().ToString("N") + ".txt");
        var childStartFile = Path.Combine(Path.GetTempPath(), "gcm006-child-start-" + Guid.NewGuid().ToString("N") + ".txt");
        var stdoutGuid = Guid.NewGuid().ToString("N");
        var stderrGuid = Guid.NewGuid().ToString("N");
        var stdoutMarker = "GCM006_TO_STDOUT_" + stdoutGuid;
        var stderrMarker = "GCM006_TO_STDERR_" + stderrGuid;
        try
        {
            var parentPath = parentPidFile.Replace("'", "''");
            var childPath = childPidFile.Replace("'", "''");
            var parentStartPath = parentStartFile.Replace("'", "''");
            var childStartPath = childStartFile.Replace("'", "''");
            var script =
                $"Set-Content -LiteralPath '{parentPath}' -Value $PID; "
                + $"Set-Content -LiteralPath '{parentStartPath}' -Value ([DateTime]::UtcNow.ToString('o')); "
                + "$c = Start-Process powershell.exe -ArgumentList @('-NoProfile','-Command','Start-Sleep 600') -PassThru; "
                + $"Set-Content -LiteralPath '{childPath}' -Value $c.Id; "
                + $"Set-Content -LiteralPath '{childStartPath}' -Value $c.StartTime.ToUniversalTime().ToString('o'); "
                + $"Write-Output ('GCM006_TO_STDOUT_' + '{stdoutGuid}'); "
                + $"[Console]::Error.WriteLine('GCM006_TO_STDERR_' + '{stderrGuid}'); "
                + "Start-Sleep 600";

            try
            {
                await Task.Run(() => WindowsIntegrationRunPowerShell.Run(script, timeoutMs: harnessTimeoutMs));
                Assert.Fail("Expected harness to abort before the long sleep completed.");
            }
            catch (InvalidOperationException ex)
            {
                Assert.Contains("timed out", ex.Message, StringComparison.OrdinalIgnoreCase);
                Assert.Contains(stdoutMarker, ex.Message);
                Assert.Contains(stderrMarker, ex.Message);
                Assert.Contains("taskkill exit 0", ex.Message);
            }

            if (!File.Exists(parentPidFile) || !File.Exists(childPidFile))
            {
                Assert.Fail("PID marker files were not written before harness returned.");
            }

            var parentPid = int.Parse(File.ReadAllText(parentPidFile).Trim());
            var childPid = int.Parse(File.ReadAllText(childPidFile).Trim());
            var parentStart = TryReadStartTimeUtc(parentStartFile);
            var childStart = TryReadStartTimeUtc(childStartFile);
            AssertEventuallyNotRunning(parentPid, parentStart, maxWait: TimeSpan.FromSeconds(5));
            AssertEventuallyNotRunning(childPid, childStart, maxWait: TimeSpan.FromSeconds(5));
        }
        finally
        {
            KillSleepersFromPidFiles(parentPidFile, childPidFile, parentStartFile, childStartFile);
            AssertNoSleepersFromPidFiles(parentPidFile, childPidFile, parentStartFile, childStartFile);
            TryDeleteFile(parentPidFile);
            TryDeleteFile(childPidFile);
            TryDeleteFile(parentStartFile);
            TryDeleteFile(childStartFile);
        }
    }

    [Fact(Timeout = 60_000)]
    public async Task run_exit_drains_stderr_from_inheriting_grandchild_after_handshake()
    {
        Console.WriteLine("GCM006_T013_BODY");
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            Assert.Fail("Windows-only harness integration.");
        }

        var lateGuid = Guid.NewGuid().ToString("N");
        var lateMarker = "GCM006_LATE_" + lateGuid;
        var handshakeFile = Path.Combine(Path.GetTempPath(), "gcm006-hs-" + Guid.NewGuid().ToString("N") + ".txt");
        var parentPidFile = Path.Combine(Path.GetTempPath(), "gcm006-t013-parent-" + Guid.NewGuid().ToString("N") + ".txt");
        var childPidFile = Path.Combine(Path.GetTempPath(), "gcm006-t013-child-" + Guid.NewGuid().ToString("N") + ".txt");
        var grandchildPs1 = Path.Combine(Path.GetTempPath(), "gcm006-t013-gc-" + Guid.NewGuid().ToString("N") + ".ps1");
        try
        {
            var hsPath = handshakeFile.Replace("'", "''");
            File.WriteAllText(
                grandchildPs1,
                "$deadline = (Get-Date).AddSeconds(40)" + Environment.NewLine
                + $"while (-not (Test-Path -LiteralPath '{hsPath}')) {{" + Environment.NewLine
                + "  if ((Get-Date) -gt $deadline) { exit 2 }" + Environment.NewLine
                + "  Start-Sleep -Milliseconds 50" + Environment.NewLine
                + "}" + Environment.NewLine
                + $"[Console]::Error.WriteLine('GCM006_LATE_' + '{lateGuid}')" + Environment.NewLine
                + "exit 0" + Environment.NewLine);

            var parentPath = parentPidFile.Replace("'", "''");
            var childPath = childPidFile.Replace("'", "''");
            var gcPath = grandchildPs1.Replace("'", "''");
            // UseShellExecute=false without redirection → inherits redirected stderr handle (B1).
            var script =
                $"Set-Content -LiteralPath '{parentPath}' -Value $PID; "
                + "$psi = New-Object System.Diagnostics.ProcessStartInfo; "
                + "$psi.FileName = 'powershell.exe'; "
                + $"$psi.Arguments = '-NoProfile -NonInteractive -File ''{gcPath}'''; "
                + "$psi.UseShellExecute = $false; "
                + "$child = [System.Diagnostics.Process]::Start($psi); "
                + $"Set-Content -LiteralPath '{childPath}' -Value $child.Id; "
                + "exit 1";

            var runTask = Task.Run(() => WindowsIntegrationRunPowerShell.Run(script));

            var parentReadyDeadline = DateTime.UtcNow.AddSeconds(20);
            while (DateTime.UtcNow < parentReadyDeadline && !File.Exists(parentPidFile))
            {
                await Task.Delay(20);
            }

            Assert.True(File.Exists(parentPidFile), "GCM006_T013: parent PID file was not written.");
            var parentPid = int.Parse(File.ReadAllText(parentPidFile).Trim());
            var parentGoneDeadline = DateTime.UtcNow.AddSeconds(20);
            while (DateTime.UtcNow < parentGoneDeadline && IsProcessRunning(parentPid))
            {
                await Task.Delay(20);
            }

            // C-B1: release grandchild only after parent exit so GREEN drain can observe the late write;
            // M2/M2b return before this handshake → Contains(lateMarker) fails by its own assertion.
            File.WriteAllText(handshakeFile, "go");

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(async () => await runTask);
            Assert.Contains(lateMarker, ex.Message);
        }
        finally
        {
            try
            {
                File.WriteAllText(handshakeFile, "go");
            }
            catch
            {
            }

            KillSleepersFromPidFiles(parentPidFile, childPidFile);
            AssertNoSleepersFromPidFiles(parentPidFile, childPidFile);
            TryDeleteFile(parentPidFile);
            TryDeleteFile(childPidFile);
            TryDeleteFile(handshakeFile);
            TryDeleteFile(grandchildPs1);
        }
    }

    [Fact(Timeout = 90_000)]
    public async Task run_eof_drain_respects_remaining_timeout_when_grandchild_holds_stderr()
    {
        Console.WriteLine("GCM006_T014_N1_BODY");
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            Assert.Fail("Windows-only harness integration.");
        }

        const int harnessTimeoutMs = 8_000;
        var handshakeFile = Path.Combine(Path.GetTempPath(), "gcm006-n1-hs-" + Guid.NewGuid().ToString("N") + ".txt");
        var parentPidFile = Path.Combine(Path.GetTempPath(), "gcm006-n1-parent-" + Guid.NewGuid().ToString("N") + ".txt");
        var childPidFile = Path.Combine(Path.GetTempPath(), "gcm006-n1-child-" + Guid.NewGuid().ToString("N") + ".txt");
        var grandchildPs1 = Path.Combine(Path.GetTempPath(), "gcm006-n1-gc-" + Guid.NewGuid().ToString("N") + ".ps1");
        try
        {
            var hsPath = handshakeFile.Replace("'", "''");
            // Holds stderr until handshake; self-exits after 45s so RED base cannot hang forever.
            File.WriteAllText(
                grandchildPs1,
                "$deadline = (Get-Date).AddSeconds(45)" + Environment.NewLine
                + $"while (-not (Test-Path -LiteralPath '{hsPath}')) {{" + Environment.NewLine
                + "  if ((Get-Date) -gt $deadline) { exit 2 }" + Environment.NewLine
                + "  Start-Sleep -Milliseconds 100" + Environment.NewLine
                + "}" + Environment.NewLine
                + "exit 0" + Environment.NewLine);

            var parentPath = parentPidFile.Replace("'", "''");
            var childPath = childPidFile.Replace("'", "''");
            var gcPath = grandchildPs1.Replace("'", "''");
            var script =
                $"Set-Content -LiteralPath '{parentPath}' -Value $PID; "
                + "$psi = New-Object System.Diagnostics.ProcessStartInfo; "
                + "$psi.FileName = 'powershell.exe'; "
                + $"$psi.Arguments = '-NoProfile -NonInteractive -File ''{gcPath}'''; "
                + "$psi.UseShellExecute = $false; "
                + "$child = [System.Diagnostics.Process]::Start($psi); "
                + $"Set-Content -LiteralPath '{childPath}' -Value $child.Id; "
                + "exit 0";

            var sw = Stopwatch.StartNew();
            InvalidOperationException timedOutEx = null;
            try
            {
                await Task.Run(() => WindowsIntegrationRunPowerShell.Run(script, timeoutMs: harnessTimeoutMs));
            }
            catch (InvalidOperationException ex)
            {
                timedOutEx = ex;
            }

            sw.Stop();
            // Base (unbounded WaitForExit) blocks until grandchild self-exit (~45s) → fails this bound.
            // GREEN EOF-deadline throws "timed out" near harnessTimeoutMs.
            Assert.True(
                sw.ElapsedMilliseconds < harnessTimeoutMs + 5_000,
                $"GCM006_N1_DRAIN_UNBOUNDED: Run elapsed {sw.ElapsedMilliseconds} ms; must return within timeoutMs+5s (got hang past deadline).");
            Assert.NotNull(timedOutEx);
            Assert.Contains("timed out", timedOutEx.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            try
            {
                File.WriteAllText(handshakeFile, "go");
            }
            catch
            {
            }

            KillSleepersFromPidFiles(parentPidFile, childPidFile);
            AssertNoSleepersFromPidFiles(parentPidFile, childPidFile);
            TryDeleteFile(parentPidFile);
            TryDeleteFile(childPidFile);
            TryDeleteFile(handshakeFile);
            TryDeleteFile(grandchildPs1);
        }
    }

    [Fact(Timeout = 60_000)]
    public async Task try_taskkill_tree_returns_within_bound_when_taskkill_hangs()
    {
        Console.WriteLine("GCM006_T015_N1_TASKKILL_BODY");
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            Assert.Fail("Windows-only harness integration.");
        }

        var hangCmd = Path.Combine(Path.GetTempPath(), "gcm006-hang-taskkill-" + Guid.NewGuid().ToString("N") + ".cmd");
        File.WriteAllText(hangCmd, "@echo off" + Environment.NewLine + "ping -n 60 127.0.0.1 >nul" + Environment.NewLine);
        try
        {
            var sw = Stopwatch.StartNew();
            var detailTask = Task.Run(() => WindowsIntegrationRunPowerShell.TryTaskKillTree(Process.GetCurrentProcess().Id, hangCmd));
            var completed = await Task.WhenAny(detailTask, Task.Delay(12_000)) == detailTask;
            sw.Stop();
            Assert.True(
                completed,
                $"GCM006_N1_TASKKILL_UNBOUNDED: TryTaskKillTree must return within bound when taskkill hangs (elapsed {sw.ElapsedMilliseconds} ms).");
            var detail = await detailTask;
            Assert.False(string.IsNullOrWhiteSpace(detail), "GCM006_N1_TASKKILL: expected non-empty kill detail.");
        }
        finally
        {
            TryDeleteFile(hangCmd);
        }
    }

    [Fact(Timeout = 30_000)]
    public void try_taskkill_tree_start_failure_returns_detail_instead_of_throwing()
    {
        Console.WriteLine("GCM006_T016_N2_BODY");
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            Assert.Fail("Windows-only harness integration.");
        }

        var missing = Path.Combine(Path.GetTempPath(), "gcm006-missing-taskkill-" + Guid.NewGuid().ToString("N") + ".exe");
        Exception caught = null;
        string detail = null;
        try
        {
            detail = WindowsIntegrationRunPowerShell.TryTaskKillTree(1, missing);
        }
        catch (Exception ex)
        {
            caught = ex;
        }

        Assert.True(
            caught == null,
            "GCM006_N2_TASKKILL_START: TryTaskKillTree must not throw when taskkill cannot start; must return kill detail string.");
        Assert.Contains("taskkill", detail ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    [Fact(Timeout = 60_000)]
    public async Task cleanup_helpers_ignore_live_process_when_pid_file_start_time_mismatches()
    {
        Console.WriteLine("GCM006_T017_N6_BODY");
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            Assert.Fail("Windows-only harness integration.");
        }

        var helper = Process.Start(new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = "-NoProfile -NonInteractive -Command \"Start-Sleep 120\"",
            UseShellExecute = false,
            CreateNoWindow = true,
        });
        Assert.NotNull(helper);
        var pidFile = Path.Combine(Path.GetTempPath(), "gcm006-n6-pid-" + Guid.NewGuid().ToString("N") + ".txt");
        var startFile = Path.Combine(Path.GetTempPath(), "gcm006-n6-start-" + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            File.WriteAllText(pidFile, helper.Id.ToString());
            // Wrong start time recorded beside the PID (identity mismatch).
            File.WriteAllText(startFile, DateTime.UtcNow.AddHours(-5).ToString("o"));

            // After GREEN, KillSleepers*/Assert* consult startFile and must leave helper alive.
            // On RED (pre-identity helpers) KillSleepersFromPidFiles kills by PID alone → assert fails.
            KillSleepersFromPidFiles(pidFile, pidFile, startFile, startFile);
            AssertNoSleepersFromPidFiles(pidFile, pidFile, startFile, startFile);
            AssertEventuallyNotRunning(helper.Id, DateTime.UtcNow.AddHours(-5), maxWait: TimeSpan.FromSeconds(1));
            Assert.True(
                IsProcessRunning(helper.Id),
                "GCM006_N6_IDENTITY: helper with mismatched start time must still be alive after cleanup helpers.");
        }
        finally
        {
            TryDeleteFile(pidFile);
            TryDeleteFile(startFile);
            try
            {
                if (!helper.HasExited)
                {
                    helper.Kill();
                    helper.WaitForExit(5_000);
                }
            }
            catch
            {
            }

            helper.Dispose();
        }

        await Task.CompletedTask;
    }

    [Fact(Timeout = 120_000)]
    public async Task run_large_streams_are_capped_in_exception_message()
    {
        Console.WriteLine("GCM006_T018_F5_BODY");
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            Assert.Fail("Windows-only harness integration.");
        }

        var headGuid = Guid.NewGuid().ToString("N");
        var tailGuid = Guid.NewGuid().ToString("N");
        var headMarker = "GCM006_CAP_HEAD_" + headGuid;
        var tailMarker = "GCM006_CAP_TAIL_" + tailGuid;
        // >100_000 chars per stream; markers built at runtime (non-vacuous).
        var script =
            $"[Console]::Out.WriteLine('GCM006_CAP_HEAD_' + '{headGuid}'); "
            + $"[Console]::Error.WriteLine('GCM006_CAP_HEAD_' + '{headGuid}'); "
            + "$chunk = ('x' * 200); "
            + "for ($i = 0; $i -lt 600; $i++) { [Console]::Out.WriteLine($chunk); [Console]::Error.WriteLine($chunk); } "
            + $"[Console]::Out.WriteLine('GCM006_CAP_TAIL_' + '{tailGuid}'); "
            + $"[Console]::Error.WriteLine('GCM006_CAP_TAIL_' + '{tailGuid}'); "
            + "exit 1";

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Task.Run(() => WindowsIntegrationRunPowerShell.Run(script)));

        Assert.Contains(headMarker, ex.Message);
        Assert.Contains(tailMarker, ex.Message);
        Assert.Contains("chars truncated", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.True(
            ex.Message.Length < 80_000,
            $"GCM006_F5_CAP: exception message length {ex.Message.Length} exceeds bound (expected capped streams).");
    }

    private static void AssertEventuallyNotRunning(int pid, TimeSpan maxWait)
    {
        AssertEventuallyNotRunning(pid, expectedStartUtc: null, maxWait);
    }

    private static void AssertEventuallyNotRunning(int pid, DateTime? expectedStartUtc, TimeSpan maxWait)
    {
        var deadlineUtc = DateTime.UtcNow.Add(maxWait);
        var spin = new SpinWait();
        while (DateTime.UtcNow < deadlineUtc)
        {
            if (!IsTrackedProcessRunning(pid, expectedStartUtc))
            {
                return;
            }

            spin.SpinOnce();
        }

        Assert.False(
            IsTrackedProcessRunning(pid, expectedStartUtc),
            $"Process {pid} still running after {maxWait.TotalSeconds:0} s poll.");
    }

    private static void KillSleepersFromPidFiles(
        string parentPidFile,
        string childPidFile,
        string startFileForFirst = null,
        string startFileForSecond = null)
    {
        TryKillFromPidFile(parentPidFile, startFileForFirst);
        TryKillFromPidFile(childPidFile, startFileForSecond);
    }

    private static void AssertNoSleepersFromPidFiles(
        string parentPidFile,
        string childPidFile,
        string startFileForFirst = null,
        string startFileForSecond = null)
    {
        AssertNoSleeper(parentPidFile, startFileForFirst);
        AssertNoSleeper(childPidFile, startFileForSecond);
    }

    private static void TryKillFromPidFile(string path, string startFile)
    {
        if (!File.Exists(path))
        {
            return;
        }

        try
        {
            var pid = int.Parse(File.ReadAllText(path).Trim());
            var expectedStart = TryReadStartTimeUtc(startFile);
            if (!IsTrackedProcessRunning(pid, expectedStart))
            {
                return;
            }

            TryKillProcessTree(pid);
        }
        catch
        {
        }
    }

    private static void AssertNoSleeper(string path, string startFile)
    {
        if (!File.Exists(path))
        {
            return;
        }

        try
        {
            var pid = int.Parse(File.ReadAllText(path).Trim());
            var expectedStart = TryReadStartTimeUtc(startFile);
            Assert.False(
                IsTrackedProcessRunning(pid, expectedStart),
                $"Sleeper process {pid} still running after finally cleanup (file {path}).");
        }
        catch (FormatException)
        {
        }
    }

    private static DateTime? TryReadStartTimeUtc(string path)
    {
        if (path == null || !File.Exists(path))
        {
            return null;
        }

        try
        {
            var text = File.ReadAllText(path).Trim();
            if (DateTime.TryParse(text, null, System.Globalization.DateTimeStyles.RoundtripKind, out var dt))
            {
                return dt.Kind == DateTimeKind.Unspecified
                    ? DateTime.SpecifyKind(dt, DateTimeKind.Utc)
                    : dt.ToUniversalTime();
            }
        }
        catch
        {
        }

        return null;
    }

    private static bool IsTrackedProcessRunning(int pid, DateTime? expectedStartUtc)
    {
        try
        {
            var p = Process.GetProcessById(pid);
            if (!expectedStartUtc.HasValue)
            {
                return true;
            }

            var actual = p.StartTime.ToUniversalTime();
            return Math.Abs((actual - expectedStartUtc.Value).TotalSeconds) < 3.0;
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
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
