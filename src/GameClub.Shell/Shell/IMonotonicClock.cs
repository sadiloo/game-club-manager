using System;

namespace GameClub.Shell.Shell;

/// <summary>Injectable monotonic time source for panel-navigation deadline arithmetic (not wall clock).</summary>
internal interface IMonotonicClock
{
    long GetTimestamp();

    TimeSpan GetElapsed(long startedTimestamp, long nowTimestamp);
}
