using System;
using System.Diagnostics;
using GameClub.Shell.Shell;
using Xunit;

namespace GameClub.Shell.Tests;

public sealed class StopwatchMonotonicClockTests
{
    [Fact]
    public void get_elapsed_over_one_frequency_tick_span_is_one_second()
    {
        var clock = new StopwatchMonotonicClock();
        var start = 1_000_000L;
        var elapsed = clock.GetElapsed(start, start + Stopwatch.Frequency);
        Assert.Equal(TimeSpan.FromSeconds(1), elapsed);
    }

    [Fact]
    public void get_timestamp_is_monotonic_non_decreasing_across_calls()
    {
        var clock = new StopwatchMonotonicClock();
        var a = clock.GetTimestamp();
        var b = clock.GetTimestamp();
        Assert.True(b >= a);
    }
}
