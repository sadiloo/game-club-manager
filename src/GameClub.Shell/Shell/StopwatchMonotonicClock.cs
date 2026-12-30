using System;
using System.Diagnostics;

namespace GameClub.Shell.Shell;

/// <summary>Production monotonic clock based on <see cref="Stopwatch.GetTimestamp"/>.</summary>
internal sealed class StopwatchMonotonicClock : IMonotonicClock
{
    public long GetTimestamp() => Stopwatch.GetTimestamp();

    public TimeSpan GetElapsed(long startedTimestamp, long nowTimestamp)
    {
        var delta = nowTimestamp - startedTimestamp;
        return TimeSpan.FromSeconds((double)delta / Stopwatch.Frequency);
    }
}
