#if NET48
#nullable disable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace GameClub.Kiosk.Windows.IntegrationTests.Guard;

internal static class GuardWatchdogTimelineReader
{
    private static readonly Regex PipeRequestHandledTicketMinusOne = new(
        @"^.*GUARD_TIMELINE event=pipe_request_handled thread=\d+ ticket=-1(\s|$)",
        RegexOptions.Compiled);

    private static readonly Regex PipeRequestHandledTicketZero = new(
        @"^.*GUARD_TIMELINE event=pipe_request_handled thread=\d+ ticket=0(\s|$)",
        RegexOptions.Compiled);

    internal static bool MatchesPipeRequestHandledTicket(string line, int ticket)
    {
        if (string.IsNullOrEmpty(line))
        {
            return false;
        }

        return ticket switch
        {
            -1 => PipeRequestHandledTicketMinusOne.IsMatch(line),
            0 => PipeRequestHandledTicketZero.IsMatch(line),
            _ => false,
        };
    }

    private static string WatchdogLogPath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "Checkpoint",
            "guard",
            "watchdog.log");

    internal static long CurrentLogLength()
    {
        try
        {
            return new FileInfo(WatchdogLogPath).Length;
        }
        catch
        {
            return 0;
        }
    }

    internal static string ReadAllTextWithShare(int maxAttempts = 5)
    {
        for (var attempt = 0; attempt < maxAttempts; attempt++)
        {
            try
            {
                using var stream = new FileStream(
                    WatchdogLogPath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete);
                using var reader = new StreamReader(stream);
                return reader.ReadToEnd();
            }
            catch (IOException) when (attempt + 1 < maxAttempts)
            {
                Thread.Sleep(50 << attempt);
            }
        }

        using var lastTry = new FileStream(
            WatchdogLogPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete);
        using var lastReader = new StreamReader(lastTry);
        return lastReader.ReadToEnd();
    }

    internal static IReadOnlyList<string> ReadLinesSince(long byteOffset)
    {
        try
        {
            if (!File.Exists(WatchdogLogPath))
            {
                return Array.Empty<string>();
            }

            using var stream = new FileStream(WatchdogLogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            if (byteOffset > stream.Length)
            {
                byteOffset = 0;
            }

            stream.Seek(byteOffset, SeekOrigin.Begin);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd()
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .ToList();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    internal static void AssertExactlyOneGuardRestart(long logStartOffset)
    {
        var launched = ReadLinesSince(logStartOffset)
            .Count(l => l.Contains("guard.restart", StringComparison.Ordinal)
                && l.Contains("launched_pid_", StringComparison.Ordinal));
        Assert.Equal(1, launched);
    }

    internal static async Task WaitForTimelineMarkerAsync(
        long logStartOffset,
        string marker,
        TimeSpan budget,
        int pollMs = 100)
    {
        await WaitForTimelineMarkerOrFailAsync(logStartOffset, marker, budget, phase: null, output: null, pollMs);
    }

    internal const string DriftWatchdogStartedMarker = "GUARD_TIMELINE event=drift_watchdog_started";

    internal const string EarlyReassertOffSuccessMarker = "GUARD_TIMELINE event=early_reassert_off";

    internal const string EarlyReassertOffFailedMarker = "GUARD_TIMELINE event=early_reassert_off_failed";

    internal static bool MatchesExactDriftWatchdogStarted(string line)
    {
        if (string.IsNullOrEmpty(line))
        {
            return false;
        }

        var idx = line.IndexOf(DriftWatchdogStartedMarker, StringComparison.Ordinal);
        if (idx < 0)
        {
            return false;
        }

        var after = idx + DriftWatchdogStartedMarker.Length;
        return after >= line.Length || line[after] is ' ' or '\t';
    }

    internal static async Task WaitForDriftWatchdogStartedOrFailAsync(
        long logStartOffset,
        TimeSpan budget,
        string phase,
        Xunit.Abstractions.ITestOutputHelper output,
        int pollMs = 100,
        Func<string> firewallGroupSnapshot = null)
    {
        var waitStartUtc = DateTime.UtcNow;
        var deadline = waitStartUtc.Add(budget);
        while (DateTime.UtcNow < deadline)
        {
            foreach (var line in ReadLinesSince(logStartOffset))
            {
                if (MatchesExactDriftWatchdogStarted(line))
                {
                    return;
                }
            }

            await Task.Delay(pollMs);
        }

        FailMarkerWait(
            phase,
            $"Timed out waiting for exact success marker: {DriftWatchdogStartedMarker}",
            logStartOffset,
            waitStartUtc,
            deadline,
            output,
            firewallGroupSnapshot);
    }

    internal static bool MatchesExactEarlyReassertOffSuccess(string line)
    {
        if (string.IsNullOrEmpty(line))
        {
            return false;
        }

        var idx = line.IndexOf(EarlyReassertOffSuccessMarker, StringComparison.Ordinal);
        if (idx < 0)
        {
            return false;
        }

        var after = idx + EarlyReassertOffSuccessMarker.Length;
        return after >= line.Length || line[after] is ' ' or '\t';
    }

    internal static async Task WaitForEarlyReassertOffSuccessOrFailAsync(
        long logStartOffset,
        TimeSpan budget,
        string phase,
        Xunit.Abstractions.ITestOutputHelper output,
        int pollMs = 100,
        Func<string> firewallGroupSnapshot = null)
    {
        var waitStartUtc = DateTime.UtcNow;
        var deadline = waitStartUtc.Add(budget);
        while (DateTime.UtcNow < deadline)
        {
            var lines = ReadLinesSince(logStartOffset);
            foreach (var line in lines)
            {
                if (line.Contains(EarlyReassertOffFailedMarker, StringComparison.Ordinal))
                {
                    FailMarkerWait(
                        phase,
                        $"Saw failure marker {EarlyReassertOffFailedMarker} while waiting for success.",
                        logStartOffset,
                        waitStartUtc,
                        deadline,
                        output,
                        firewallGroupSnapshot);
                }

                if (MatchesExactEarlyReassertOffSuccess(line))
                {
                    return;
                }
            }

            await Task.Delay(pollMs);
        }

        FailMarkerWait(
            phase,
            $"Timed out waiting for exact success marker: {EarlyReassertOffSuccessMarker}",
            logStartOffset,
            waitStartUtc,
            deadline,
            output,
            firewallGroupSnapshot);
    }

    private static void FailMarkerWait(
        string phase,
        string summary,
        long logStartOffset,
        DateTime waitStartUtc,
        DateTime deadline,
        Xunit.Abstractions.ITestOutputHelper output,
        Func<string> firewallGroupSnapshot)
    {
        var lines = ReadLinesSince(logStartOffset).ToList();
        var timeline = lines
            .Where(l => l.Contains("GUARD_TIMELINE", StringComparison.Ordinal)
                || l.Contains("PIPE_TIMELINE", StringComparison.Ordinal))
            .ToList();
        var report = new System.Text.StringBuilder();
        report.AppendLine(summary);
        report.AppendLine($"deadline_utc={deadline:O}");
        report.AppendLine($"now_utc={DateTime.UtcNow:O}");
        report.AppendLine($"wait_start_utc={waitStartUtc:O}");
        report.AppendLine($"log_offset={logStartOffset}");
        report.AppendLine("watchdog_timeline:");
        foreach (var line in timeline)
        {
            report.AppendLine("  " + line);
        }

        if (firewallGroupSnapshot is not null)
        {
            report.AppendLine("firewall_group_snapshot:");
            report.AppendLine(firewallGroupSnapshot() ?? "(unavailable)");
        }

        FirewallTestConsoleDiagnostics.FailAssertion(phase ?? "WaitForEarlyReassertOff", report.ToString(), output);
    }

    internal static async Task WaitForTimelineMarkerOrFailAsync(
        long logStartOffset,
        string marker,
        TimeSpan budget,
        string phase,
        Xunit.Abstractions.ITestOutputHelper output,
        int pollMs = 100,
        Func<string> firewallGroupSnapshot = null)
    {
        var waitStartUtc = DateTime.UtcNow;
        var deadline = waitStartUtc.Add(budget);
        while (DateTime.UtcNow < deadline)
        {
            if (ReadLinesSince(logStartOffset).Any(l => l.Contains(marker, StringComparison.Ordinal)))
            {
                return;
            }

            await Task.Delay(pollMs);
        }

        var lines = ReadLinesSince(logStartOffset).ToList();
        var timeline = lines
            .Where(l => l.Contains("GUARD_TIMELINE", StringComparison.Ordinal)
                || l.Contains("PIPE_TIMELINE", StringComparison.Ordinal))
            .ToList();
        var report = new System.Text.StringBuilder();
        report.AppendLine($"marker={marker}");
        report.AppendLine($"budget_seconds={(int)budget.TotalSeconds}");
        report.AppendLine($"deadline_utc={deadline:O}");
        report.AppendLine($"now_utc={DateTime.UtcNow:O}");
        report.AppendLine($"wait_start_utc={waitStartUtc:O}");
        report.AppendLine($"log_offset={logStartOffset}");
        report.AppendLine($"watchdog_line_count={lines.Count}");
        report.AppendLine("watchdog_timeline:");
        foreach (var line in timeline)
        {
            report.AppendLine("  " + line);
        }

        if (lines.Count > 0 && timeline.Count == 0)
        {
            report.AppendLine("watchdog_tail:");
            foreach (var line in lines.Skip(Math.Max(0, lines.Count - 40)))
            {
                report.AppendLine("  " + line);
            }
        }

        if (firewallGroupSnapshot is not null)
        {
            report.AppendLine("firewall_group_snapshot:");
            report.AppendLine(firewallGroupSnapshot() ?? "(unavailable)");
        }

        var message = $"Timed out waiting for watchdog marker containing: {marker}. {report}";
        FirewallTestConsoleDiagnostics.FailAssertion(
            phase ?? "WaitForTimelineMarker",
            message,
            output);
    }

    internal static void AssertPipeRestartHandlingOrder(long logStartOffset, Action<string> trace)
    {
        var lines = ReadLinesSince(logStartOffset).ToArray();
        var timeline = lines
            .Where(l => l.Contains("GUARD_TIMELINE", StringComparison.Ordinal)
                || l.Contains("PIPE_TIMELINE", StringComparison.Ordinal))
            .ToList();
        foreach (var line in timeline)
        {
            trace(line);
        }

        int IndexOf(string fragment) =>
            Array.FindIndex(lines, l => l.Contains(fragment, StringComparison.Ordinal));
        int IndexOfTicket(int ticket) =>
            Array.FindIndex(lines, l => MatchesPipeRequestHandledTicket(l, ticket));

        var timelineJoined = string.Join(" | ", timeline);

        var listeningIdx = IndexOf("GUARD_TIMELINE event=pipe_listening");
        var lockExitIdx = IndexOf("early_reassert_off_lock_exit");
        var statusHandledIdx = IndexOfTicket(-1);
        var holdReleaseIdx = IndexOf("pipe_request_hold_release ticket=0");
        var mutatingHandledIdx = IndexOfTicket(0);
        var pipeReadyIdx = IndexOf("GUARD_TIMELINE event=pipe_ready");

        Assert.True(listeningIdx >= 0, "watchdog must log GUARD_TIMELINE event=pipe_listening; full_timeline=" + timelineJoined);
        Assert.True(lockExitIdx >= 0, "watchdog must log PIPE_TIMELINE early_reassert_off_lock_exit; full_timeline=" + timelineJoined);
        Assert.True(statusHandledIdx >= 0, "watchdog must log GUARD_TIMELINE event=pipe_request_handled thread=N ticket=-1 for status request; full_timeline=" + timelineJoined);
        Assert.True(holdReleaseIdx >= 0, "watchdog must log pipe_request_hold_release ticket=0 for held OFF apply; full_timeline=" + timelineJoined);
        Assert.True(mutatingHandledIdx >= 0, "watchdog must log GUARD_TIMELINE event=pipe_request_handled thread=N ticket=0 for held OFF apply; full_timeline=" + timelineJoined);
        Assert.True(pipeReadyIdx >= 0, "watchdog must log GUARD_TIMELINE event=pipe_ready for guard2 run; full_timeline=" + timelineJoined);
        Assert.True(listeningIdx < lockExitIdx, "pipe_listening must precede early_reassert_off_lock_exit; full_timeline=" + timelineJoined);
        Assert.True(statusHandledIdx < lockExitIdx, "status pipe_request_handled ticket=-1 must precede early_reassert_off_lock_exit; full_timeline=" + timelineJoined);
        Assert.True(lockExitIdx < holdReleaseIdx, "early_reassert_off_lock_exit must precede pipe_request_hold_release ticket=0; full_timeline=" + timelineJoined);
        Assert.True(holdReleaseIdx < mutatingHandledIdx, "pipe_request_hold_release ticket=0 must precede pipe_request_handled ticket=0; full_timeline=" + timelineJoined);
        Assert.True(mutatingHandledIdx < pipeReadyIdx, "pipe_request_handled ticket=0 must precede pipe_ready; full_timeline=" + timelineJoined);
    }

    internal static void AssertEarlyOffReassertBeforePipeReady(long logStartOffset, Action<string> trace)
    {
        var lines = ReadLinesSince(logStartOffset);
        var timeline = lines
            .Where(l => l.Contains("GUARD_TIMELINE", StringComparison.Ordinal) || l.Contains("PIPE_TIMELINE", StringComparison.Ordinal))
            .ToList();
        foreach (var line in timeline)
        {
            trace(line);
        }

        var earlyIdx = Array.FindIndex(lines.ToArray(), l =>
            l.Contains("GUARD_TIMELINE event=early_reassert_off", StringComparison.Ordinal));
        var pipeIdx = Array.FindIndex(lines.ToArray(), l =>
            l.Contains("GUARD_TIMELINE event=pipe_ready", StringComparison.Ordinal));

        Assert.True(earlyIdx >= 0, "watchdog must log GUARD_TIMELINE event=early_reassert_off for guard2 run");
        Assert.True(pipeIdx >= 0, "watchdog must log GUARD_TIMELINE event=pipe_ready for guard2 run");
        Assert.True(
            earlyIdx < pipeIdx,
            $"early_reassert_off (line {earlyIdx}) must precede pipe_ready (line {pipeIdx}); full_timeline={string.Join(" | ", timeline)}");
    }
}
#endif