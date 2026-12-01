using GameClub.Server.Kiosk;

namespace GameClub.Server.Tests;

public sealed class KioskLastSeenConnectivityTests
{
    [Fact]
    public void last_seen_before_server_start_is_not_connected()
    {
        var now = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        var started = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
        var lastSeen = now.AddSeconds(-5);
        Assert.False(KioskLastSeenConnectivity.IsConnected(lastSeen, now, started));
    }

    [Fact]
    public void last_seen_after_server_start_within_window_is_connected()
    {
        var now = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        var started = new DateTimeOffset(2026, 6, 1, 11, 59, 0, TimeSpan.Zero);
        var lastSeen = now.AddSeconds(-5);
        Assert.True(KioskLastSeenConnectivity.IsConnected(lastSeen, now, started));
    }
}