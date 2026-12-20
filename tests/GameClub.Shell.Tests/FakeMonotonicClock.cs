using System;
using GameClub.Shell.Shell;

namespace GameClub.Shell.Tests;

/// <summary>Test-only monotonic clock: timestamps are milliseconds; no wall clock.</summary>
internal sealed class FakeMonotonicClock : IMonotonicClock
{
    public long NowMs { get; set; }

    public long GetTimestamp() => NowMs;

    public TimeSpan GetElapsed(long startedTimestamp, long nowTimestamp) =>
        TimeSpan.FromMilliseconds(nowTimestamp - startedTimestamp);
}
