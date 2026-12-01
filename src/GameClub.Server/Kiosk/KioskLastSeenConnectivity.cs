namespace GameClub.Server.Kiosk;

public static class KioskLastSeenConnectivity
{
    private const long TicksPerMicrosecond = 10;

    /// <summary>Aligns with PostgreSQL <c>timestamp with time zone</c> microsecond storage.</summary>
    public static DateTime TruncateToDbUtcPrecision(DateTime utc)
    {
        var u = utc.ToUniversalTime();
        var truncatedTicks = u.Ticks - (u.Ticks % TicksPerMicrosecond);
        return new DateTime(truncatedTicks, DateTimeKind.Utc);
    }

    public static bool IsConnected(DateTime? lastSeenUtc, DateTime nowUtc, DateTimeOffset? serverStartedAtUtc)
    {
        if (lastSeenUtc is null)
        {
            return false;
        }

        var lastSeen = TruncateToDbUtcPrecision(lastSeenUtc.Value);
        var now = TruncateToDbUtcPrecision(nowUtc);

        if (serverStartedAtUtc is DateTimeOffset started)
        {
            var processStart = TruncateToDbUtcPrecision(started.UtcDateTime);
            if (lastSeen < processStart)
            {
                return false;
            }
        }

        return lastSeen >= now.AddSeconds(-15);
    }
}