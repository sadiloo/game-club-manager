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
    /// <summary>PowerShell expression: OS start of current process as FILETIME UTC long.</summary>
    private static string PsParentStartExpr() => "(Get-Process -Id $PID).StartTime.ToFileTimeUtc()";

    /// <summary>PowerShell expression: OS start of $child as FILETIME UTC long.</summary>
    private static string PsChildStartExpr() => "$child.StartTime.ToFileTimeUtc()";

    /// <summary>PowerShell expression: OS start of $c (Start-Process -PassThru) as FILETIME UTC long.</summary>
    private static string PsPassThruStartExpr() => "$c.StartTime.ToFileTimeUtc()";

    /// <summary>
    /// PowerShell: block until the test writes the SOURCE ACK file (or 60s fail-closed).
    /// READY/ACK is the deterministic C-IDENT signal: parent/child must not exit before
    /// <see cref="AssertSourceThenAck"/> finishes — OpenProcess/GetProcessById after exit is a race.
    /// </summary>
    private static string PsWaitForSourceAck(string ackPathEscaped) =>
        "$__gcm006AckDeadline = (Get-Date).AddSeconds(60); "
        + $"while (-not (Test-Path -LiteralPath '{ackPathEscaped}')) {{ "
        + "if ((Get-Date) -gt $__gcm006AckDeadline) { throw 'GCM006_N6_SOURCE: ACK wait timed out' }; "
        + "Start-Sleep -Milliseconds 50 "
        + "}";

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
                + $"Set-Content -LiteralPath '{parentStartPath}' -Value ({PsParentStartExpr()}); "
                + "$c = Start-Process powershell.exe -ArgumentList @('-NoProfile','-Command','Start-Sleep 600') -PassThru; "
                + $"Set-Content -LiteralPath '{childPath}' -Value $c.Id; "
                + $"Set-Content -LiteralPath '{childStartPath}' -Value ({PsPassThruStartExpr()}); "
                + $"Write-Output ('GCM006_TO_STDOUT_' + '{stdoutGuid}'); "
                + $"[Console]::Error.WriteLine('GCM006_TO_STDERR_' + '{stderrGuid}'); "
                + "Start-Sleep 600";

            // SOURCE assert while sleepers are still alive (before harness taskkill).
            var sourceCheck = AssertSourceWhenAliveAsync(
                parentPidFile, parentStartFile, "T012 parent",
                childPidFile, childStartFile, "T012 child",
                TimeSpan.FromSeconds(8));

            try
            {
                await Task.Run(() => WindowsIntegrationRunPowerShell.Run(script, timeoutMs: harnessTimeoutMs));
                Assert.Fail("Expected harness to abort before the long sleep completed.");
            }
            catch (InvalidOperationException ex)
            {
                Assert.Contains("timed out", ex.Message, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("CI_INTEGRATION_PWSH_", ex.Message, StringComparison.Ordinal);
                Assert.Contains(stdoutMarker, ex.Message);
                Assert.Contains(stderrMarker, ex.Message);
                Assert.Contains("taskkill exit 0", ex.Message);
            }

            await sourceCheck;

            if (!File.Exists(parentPidFile) || !File.Exists(childPidFile))
            {
                Assert.Fail("PID marker files were not written before harness returned.");
            }

            var parentPid = int.Parse(File.ReadAllText(parentPidFile).Trim());
            var childPid = int.Parse(File.ReadAllText(childPidFile).Trim());
            var parentStart = WindowsProcessIdentity.ReadRecordedStart(parentStartFile);
            var childStart = WindowsProcessIdentity.ReadRecordedStart(childStartFile);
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
        var parentAckFile = Path.Combine(Path.GetTempPath(), "gcm006-t013-parent-ack-" + Guid.NewGuid().ToString("N") + ".txt");
        var parentPidFile = Path.Combine(Path.GetTempPath(), "gcm006-t013-parent-" + Guid.NewGuid().ToString("N") + ".txt");
        var childPidFile = Path.Combine(Path.GetTempPath(), "gcm006-t013-child-" + Guid.NewGuid().ToString("N") + ".txt");
        var parentStartFile = Path.Combine(Path.GetTempPath(), "gcm006-t013-parent-start-" + Guid.NewGuid().ToString("N") + ".txt");
        var childStartFile = Path.Combine(Path.GetTempPath(), "gcm006-t013-child-start-" + Guid.NewGuid().ToString("N") + ".txt");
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
            var parentStartPath = parentStartFile.Replace("'", "''");
            var childStartPath = childStartFile.Replace("'", "''");
            var parentAckPath = parentAckFile.Replace("'", "''");
            var gcPath = grandchildPs1.Replace("'", "''");
            // UseShellExecute=false without redirection → inherits redirected stderr handle (B1).
            // Parent holds until SOURCE ACK — exit-before-GetProcessById was the NO-GO race.
            var script =
                $"Set-Content -LiteralPath '{parentPath}' -Value $PID; "
                + $"Set-Content -LiteralPath '{parentStartPath}' -Value ({PsParentStartExpr()}); "
                + "$psi = New-Object System.Diagnostics.ProcessStartInfo; "
                + "$psi.FileName = 'powershell.exe'; "
                // CreateProcess argv: use Windows double-quotes around -File path (not PS ''…'').
                + $"$psi.Arguments = \"-NoProfile -NonInteractive -File \"\"{gcPath}\"\"\"; "
                + "$psi.UseShellExecute = $false; "
                + "$child = [System.Diagnostics.Process]::Start($psi); "
                + $"Set-Content -LiteralPath '{childPath}' -Value $child.Id; "
                + $"Set-Content -LiteralPath '{childStartPath}' -Value ({PsChildStartExpr()}); "
                + PsWaitForSourceAck(parentAckPath) + "; "
                + "exit 1";

            var runTask = Task.Run(() => WindowsIntegrationRunPowerShell.Run(script));

            await WaitUntilPidAndStartFilesAsync(parentPidFile, parentStartFile, "GCM006_T013: parent");
            var parentPid = int.Parse(File.ReadAllText(parentPidFile).Trim());
            var parentRecorded = WindowsProcessIdentity.ReadRecordedStart(parentStartFile);
            AssertSourceThenAck(parentPid, parentStartFile, "T013 parent", parentAckFile);

            await WaitUntilPidAndStartFilesAsync(childPidFile, childStartFile, "GCM006_T013: child");
            var childPid = int.Parse(File.ReadAllText(childPidFile).Trim());
            AssertSourceMatchesOs(childPid, childStartFile, "T013 child");

            var parentGoneDeadline = DateTime.UtcNow.AddSeconds(20);
            while (DateTime.UtcNow < parentGoneDeadline && WindowsProcessIdentity.IsSameProcess(parentPid, parentRecorded))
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
                File.WriteAllText(parentAckFile, "ack");
            }
            catch
            {
            }

            try
            {
                File.WriteAllText(handshakeFile, "go");
            }
            catch
            {
            }

            KillSleepersFromPidFiles(parentPidFile, childPidFile, parentStartFile, childStartFile);
            AssertNoSleepersFromPidFiles(parentPidFile, childPidFile, parentStartFile, childStartFile);
            TryDeleteFile(parentPidFile);
            TryDeleteFile(childPidFile);
            TryDeleteFile(parentStartFile);
            TryDeleteFile(childStartFile);
            TryDeleteFile(parentAckFile);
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
        var parentAckFile = Path.Combine(Path.GetTempPath(), "gcm006-n1-parent-ack-" + Guid.NewGuid().ToString("N") + ".txt");
        var parentPidFile = Path.Combine(Path.GetTempPath(), "gcm006-n1-parent-" + Guid.NewGuid().ToString("N") + ".txt");
        var childPidFile = Path.Combine(Path.GetTempPath(), "gcm006-n1-child-" + Guid.NewGuid().ToString("N") + ".txt");
        var parentStartFile = Path.Combine(Path.GetTempPath(), "gcm006-n1-parent-start-" + Guid.NewGuid().ToString("N") + ".txt");
        var childStartFile = Path.Combine(Path.GetTempPath(), "gcm006-n1-child-start-" + Guid.NewGuid().ToString("N") + ".txt");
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
            var parentStartPath = parentStartFile.Replace("'", "''");
            var childStartPath = childStartFile.Replace("'", "''");
            var parentAckPath = parentAckFile.Replace("'", "''");
            var gcPath = grandchildPs1.Replace("'", "''");
            // READY/ACK replaces the 300ms sleep that raced GetProcessById after parent exit.
            var script =
                $"Set-Content -LiteralPath '{parentPath}' -Value $PID; "
                + $"Set-Content -LiteralPath '{parentStartPath}' -Value ({PsParentStartExpr()}); "
                + "$psi = New-Object System.Diagnostics.ProcessStartInfo; "
                + "$psi.FileName = 'powershell.exe'; "
                // CreateProcess argv: use Windows double-quotes around -File path (not PS ''…'').
                + $"$psi.Arguments = \"-NoProfile -NonInteractive -File \"\"{gcPath}\"\"\"; "
                + "$psi.UseShellExecute = $false; "
                + "$child = [System.Diagnostics.Process]::Start($psi); "
                + $"Set-Content -LiteralPath '{childPath}' -Value $child.Id; "
                + $"Set-Content -LiteralPath '{childStartPath}' -Value ({PsChildStartExpr()}); "
                + PsWaitForSourceAck(parentAckPath) + "; "
                + "exit 0";

            var sw = Stopwatch.StartNew();
            var runTask = Task.Run(() => WindowsIntegrationRunPowerShell.Run(script, timeoutMs: harnessTimeoutMs));

            await WaitUntilPidAndStartFilesAsync(parentPidFile, parentStartFile, "GCM006_T014: parent");
            await WaitUntilPidAndStartFilesAsync(childPidFile, childStartFile, "GCM006_T014: child");
            var parentPid = int.Parse(File.ReadAllText(parentPidFile).Trim());
            var childPid = int.Parse(File.ReadAllText(childPidFile).Trim());
            AssertSourceMatchesOs(childPid, childStartFile, "T014 child");
            // Parent ACK last: child SOURCE first while parent still held; then release parent for EOF drain.
            AssertSourceThenAck(parentPid, parentStartFile, "T014 parent", parentAckFile);

            InvalidOperationException timedOutEx = null;
            try
            {
                await runTask;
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
                File.WriteAllText(parentAckFile, "ack");
            }
            catch
            {
            }

            try
            {
                File.WriteAllText(handshakeFile, "go");
            }
            catch
            {
            }

            KillSleepersFromPidFiles(parentPidFile, childPidFile, parentStartFile, childStartFile);
            AssertNoSleepersFromPidFiles(parentPidFile, childPidFile, parentStartFile, childStartFile);
            TryDeleteFile(parentPidFile);
            TryDeleteFile(childPidFile);
            TryDeleteFile(parentStartFile);
            TryDeleteFile(childStartFile);
            TryDeleteFile(parentAckFile);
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
    public async Task try_taskkill_tree_start_failure_returns_detail_instead_of_throwing()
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
        await Task.CompletedTask;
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
            var osStart = WindowsProcessIdentity.TryGetOsStart(helper.Id);
            Assert.True(osStart.HasValue, "GCM006_T017: helper OS start must be readable.");
            // Wrong record = real OS start minus 5 hours in FILETIME (outside stub 3 s window → passes on stub).
            const long fiveHoursFiletime = 5L * 3600L * 10_000_000L;
            File.WriteAllText(startFile, (osStart.Value - fiveHoursFiletime).ToString());

            KillSleepersFromPidFiles(pidFile, pidFile, startFile, startFile);
            AssertNoSleepersFromPidFiles(pidFile, pidFile, startFile, startFile);
            AssertEventuallyNotRunning(helper.Id, osStart.Value - fiveHoursFiletime, maxWait: TimeSpan.FromSeconds(1));
            Assert.True(
                WindowsProcessIdentity.TryGetOsStart(helper.Id).HasValue,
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

    [Fact(Timeout = 60_000)]
    public async Task cleanup_rejects_live_helper_when_recorded_start_is_one_second_off()
    {
        Console.WriteLine("GCM006_T019_BODY");
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            Assert.Fail("Windows-only harness integration.");
        }

        // Negative: record = real start + 1 s (within stub 3 s → stub kills; GREEN exact → leave alive).
        var helper = StartSleepHelper();
        var pidFile = Path.Combine(Path.GetTempPath(), "gcm006-t019-pid-" + Guid.NewGuid().ToString("N") + ".txt");
        var startFile = Path.Combine(Path.GetTempPath(), "gcm006-t019-start-" + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            var osStart = WindowsProcessIdentity.TryGetOsStart(helper.Id);
            Assert.True(osStart.HasValue, "GCM006_T019: helper OS start must be readable.");
            const long oneSecondFiletime = 10_000_000L;
            var offsetRecord = osStart.Value + oneSecondFiletime;
            File.WriteAllText(pidFile, helper.Id.ToString());
            File.WriteAllText(startFile, offsetRecord.ToString());

            Assert.False(
                WindowsProcessIdentity.IsSameProcess(helper.Id, offsetRecord),
                "GCM006_N6_TOLERANCE: IsSameProcess must be false when recorded start is real OS start + 1 s.");

            KillSleepersFromPidFiles(pidFile, pidFile, startFile, startFile);
            Assert.True(
                WindowsProcessIdentity.TryGetOsStart(helper.Id).HasValue,
                "GCM006_N6_TOLERANCE: helper must still be alive after cleanup with +1 s recorded start.");
        }
        finally
        {
            TryDeleteFile(pidFile);
            TryDeleteFile(startFile);
            ForceDisposeHelper(helper);
        }

        // Positive control: exact record → cleanup MUST kill (guards against "never kills").
        var helperExact = StartSleepHelper();
        var pidExact = Path.Combine(Path.GetTempPath(), "gcm006-t019-exact-pid-" + Guid.NewGuid().ToString("N") + ".txt");
        var startExact = Path.Combine(Path.GetTempPath(), "gcm006-t019-exact-start-" + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            var osExact = WindowsProcessIdentity.TryGetOsStart(helperExact.Id);
            Assert.True(osExact.HasValue, "GCM006_T019: exact-control OS start must be readable.");
            File.WriteAllText(pidExact, helperExact.Id.ToString());
            File.WriteAllText(startExact, osExact.Value.ToString());
            Assert.True(
                WindowsProcessIdentity.IsSameProcess(helperExact.Id, osExact),
                "GCM006_T019_POSITIVE: exact record must identify the live helper.");
            KillSleepersFromPidFiles(pidExact, pidExact, startExact, startExact);
            AssertEventuallyNotRunning(helperExact.Id, osExact, maxWait: TimeSpan.FromSeconds(5));
        }
        finally
        {
            TryDeleteFile(pidExact);
            TryDeleteFile(startExact);
            ForceDisposeHelper(helperExact);
        }

        await Task.CompletedTask;
    }

    [Fact(Timeout = 60_000)]
    public async Task cleanup_leaves_helper_alive_when_start_record_is_missing_empty_or_garbage()
    {
        Console.WriteLine("GCM006_T020_BODY");
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            Assert.Fail("Windows-only harness integration.");
        }

        await AssertUnknownRecordLeavesHelperAlive(recordMode: "missing");
        await AssertUnknownRecordLeavesHelperAlive(recordMode: "empty");
        await AssertUnknownRecordLeavesHelperAlive(recordMode: "garbage");
    }

    [Fact(Timeout = 60_000)]
    public async Task identity_roundtrip_exact_os_start_is_same_process()
    {
        Console.WriteLine("GCM006_T021_BODY");
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            Assert.Fail("Windows-only harness integration.");
        }

        var helper = StartSleepHelper();
        var startFile = Path.Combine(Path.GetTempPath(), "gcm006-t021-start-" + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            var osStart = WindowsProcessIdentity.TryGetOsStart(helper.Id);
            Assert.True(osStart.HasValue, "GCM006_T021: helper OS start must be readable.");
            File.WriteAllText(startFile, osStart.Value.ToString());
            var recorded = WindowsProcessIdentity.ReadRecordedStart(startFile);
            Assert.True(recorded.HasValue && recorded.Value == osStart.Value, "GCM006_T021: ReadRecordedStart must round-trip FILETIME.");
            Assert.True(
                WindowsProcessIdentity.IsSameProcess(helper.Id, recorded),
                "GCM006_T021: exact OS start record must be same process.");
        }
        finally
        {
            TryDeleteFile(startFile);
            ForceDisposeHelper(helper);
        }

        await Task.CompletedTask;
    }

    private static async Task AssertUnknownRecordLeavesHelperAlive(string recordMode)
    {
        var helper = StartSleepHelper();
        var pidFile = Path.Combine(Path.GetTempPath(), "gcm006-t020-pid-" + Guid.NewGuid().ToString("N") + ".txt");
        var startFile = Path.Combine(Path.GetTempPath(), "gcm006-t020-start-" + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            File.WriteAllText(pidFile, helper.Id.ToString());
            if (recordMode == "missing")
            {
                // no start file
            }
            else if (recordMode == "empty")
            {
                File.WriteAllText(startFile, string.Empty);
            }
            else
            {
                File.WriteAllText(startFile, "not-a-filetime");
            }

            var recorded = recordMode == "missing"
                ? null
                : WindowsProcessIdentity.ReadRecordedStart(startFile);
            Assert.False(
                WindowsProcessIdentity.IsSameProcess(helper.Id, recorded),
                $"GCM006_N6_UNKNOWN: IsSameProcess must be false for {recordMode} start record.");

            var startPathForCleanup = recordMode == "missing" ? startFile : startFile;
            // Required path parameter: missing file still passed (ReadRecordedStart → null).
            KillSleepersFromPidFiles(pidFile, pidFile, startPathForCleanup, startPathForCleanup);
            Assert.True(
                WindowsProcessIdentity.TryGetOsStart(helper.Id).HasValue,
                $"GCM006_N6_UNKNOWN: helper must still be alive after cleanup with {recordMode} start record.");
        }
        finally
        {
            TryDeleteFile(pidFile);
            TryDeleteFile(startFile);
            ForceDisposeHelper(helper);
        }

        await Task.CompletedTask;
    }

    private static Process StartSleepHelper()
    {
        var helper = Process.Start(new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = "-NoProfile -NonInteractive -Command \"Start-Sleep 120\"",
            UseShellExecute = false,
            CreateNoWindow = true,
        });
        Assert.NotNull(helper);
        return helper;
    }

    private static void ForceDisposeHelper(Process helper)
    {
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

    private static void AssertSourceMatchesOs(int pid, string startFile, string label)
    {
        var recorded = WindowsProcessIdentity.ReadRecordedStart(startFile);
        var os = WindowsProcessIdentity.TryGetOsStart(pid);
        Assert.True(
            recorded.HasValue && os.HasValue && recorded.Value == os.Value,
            $"GCM006_N6_SOURCE: {label} recorded start {recorded} must equal OS start {os} for pid {pid}.");
    }

    /// <summary>
    /// C-IDENT against a process that is still waiting for <paramref name="ackFile"/>.
    /// ACK is written only after equality succeeds — early ACK is the mutant that must RED.
    /// </summary>
    private static void AssertSourceThenAck(int pid, string startFile, string label, string ackFile)
    {
        AssertSourceMatchesOs(pid, startFile, label);
        File.WriteAllText(ackFile, "ack");
    }

    private static async Task WaitUntilPidAndStartFilesAsync(string pidFile, string startFile, string label)
    {
        var deadline = DateTime.UtcNow.AddSeconds(20);
        while (DateTime.UtcNow < deadline)
        {
            var pidReady = false;
            var startReady = false;
            try
            {
                pidReady = File.Exists(pidFile) && File.ReadAllText(pidFile).Trim().Length > 0;
                startReady = File.Exists(startFile) && File.ReadAllText(startFile).Trim().Length > 0;
            }
            catch (IOException)
            {
            }

            if (pidReady && startReady)
            {
                return;
            }

            await Task.Delay(20);
        }

        Assert.True(File.Exists(pidFile), $"{label} PID file was not written.");
        Assert.True(File.Exists(startFile), $"{label} start file was not written.");
    }

    private static async Task AssertSourceWhenAliveAsync(
        string parentPidFile,
        string parentStartFile,
        string parentLabel,
        string childPidFile,
        string childStartFile,
        string childLabel,
        TimeSpan maxWait)
    {
        var deadline = DateTime.UtcNow.Add(maxWait);
        var parentChecked = false;
        var childChecked = false;
        while (DateTime.UtcNow < deadline)
        {
            if (File.Exists(parentPidFile) && File.Exists(parentStartFile) && !parentChecked)
            {
                var parentPid = int.Parse(File.ReadAllText(parentPidFile).Trim());
                if (WindowsProcessIdentity.TryGetOsStart(parentPid).HasValue)
                {
                    AssertSourceMatchesOs(parentPid, parentStartFile, parentLabel);
                    parentChecked = true;
                }
            }

            if (File.Exists(childPidFile) && File.Exists(childStartFile) && !childChecked)
            {
                var childPid = int.Parse(File.ReadAllText(childPidFile).Trim());
                if (WindowsProcessIdentity.TryGetOsStart(childPid).HasValue)
                {
                    AssertSourceMatchesOs(childPid, childStartFile, childLabel);
                    childChecked = true;
                }
            }

            if (parentChecked && childChecked)
            {
                return;
            }

            await Task.Delay(20);
        }

        Assert.True(
            parentChecked && childChecked,
            $"GCM006_N6_SOURCE: timed out waiting for live OS start equality ({parentLabel} checked={parentChecked}, {childLabel} checked={childChecked}).");
    }

    private static void AssertEventuallyNotRunning(int pid, long? expectedStart, TimeSpan maxWait)
    {
        var deadlineUtc = DateTime.UtcNow.Add(maxWait);
        var spin = new SpinWait();
        while (DateTime.UtcNow < deadlineUtc)
        {
            if (!WindowsProcessIdentity.IsSameProcess(pid, expectedStart))
            {
                return;
            }

            spin.SpinOnce();
        }

        Assert.False(
            WindowsProcessIdentity.IsSameProcess(pid, expectedStart),
            $"Process {pid} still running after {maxWait.TotalSeconds:0} s poll.");
    }

    private static void KillSleepersFromPidFiles(
        string parentPidFile,
        string childPidFile,
        string startFileForFirst,
        string startFileForSecond)
    {
        if (startFileForFirst is null)
        {
            throw new ArgumentNullException(nameof(startFileForFirst));
        }

        if (startFileForSecond is null)
        {
            throw new ArgumentNullException(nameof(startFileForSecond));
        }

        TryKillFromPidFile(parentPidFile, startFileForFirst);
        TryKillFromPidFile(childPidFile, startFileForSecond);
    }

    private static void AssertNoSleepersFromPidFiles(
        string parentPidFile,
        string childPidFile,
        string startFileForFirst,
        string startFileForSecond)
    {
        if (startFileForFirst is null)
        {
            throw new ArgumentNullException(nameof(startFileForFirst));
        }

        if (startFileForSecond is null)
        {
            throw new ArgumentNullException(nameof(startFileForSecond));
        }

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
            var expectedStart = WindowsProcessIdentity.ReadRecordedStart(startFile);
            if (!WindowsProcessIdentity.IsSameProcess(pid, expectedStart))
            {
                return;
            }

            TryKillProcessTree(pid, expectedStart);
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
            var expectedStart = WindowsProcessIdentity.ReadRecordedStart(startFile);
            Assert.False(
                WindowsProcessIdentity.IsSameProcess(pid, expectedStart),
                $"Sleeper process {pid} still running after finally cleanup (file {path}).");
        }
        catch (FormatException)
        {
        }
    }

    private static void TryKillProcessTree(int pid, long? recordedStart)
    {
        if (!WindowsProcessIdentity.IsSameProcess(pid, recordedStart))
        {
            return;
        }

        // Whole tree (descendants + root) via harness killer — not a bare pid-file taskkill.
        try
        {
            WindowsIntegrationRunPowerShell.KillProcessTreeFromRoot(pid);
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
