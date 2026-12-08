using System.Diagnostics;

namespace GameClub.Kiosk.Core.Tests.Krace;

/// <summary>Env-gated apply trace for K-RACE reproduction (KRACE_DIAG=1).</summary>
internal static class KraceApplyTrace
{
    private static readonly object Gate = new();

    internal static List<KraceApplyRecord> Records { get; } = new();

    internal static bool Enabled =>
        string.Equals(Environment.GetEnvironmentVariable("KRACE_DIAG"), "1", StringComparison.Ordinal);

    internal static void Clear()
    {
        lock (Gate)
        {
            Records.Clear();
        }
    }

    internal static void Record(int workerGeneration, long version)
    {
        if (!Enabled)
        {
            return;
        }

        lock (Gate)
        {
            Records.Add(new KraceApplyRecord(workerGeneration, version, Stopwatch.GetTimestamp(), DateTime.UtcNow));
        }
    }

    internal static string FormatSequence()
    {
        lock (Gate)
        {
            return string.Join(
                ",",
                Records.Select(r => $"gen={r.WorkerGeneration}:v{r.Version}@utc={r.Utc:O}"));
        }
    }
}

internal readonly record struct KraceApplyRecord(int WorkerGeneration, long Version, long StopwatchTicks, DateTime Utc);
