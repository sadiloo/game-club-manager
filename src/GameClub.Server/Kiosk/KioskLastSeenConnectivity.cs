namespace GameClub.Server.Kiosk;

public static class KioskLastSeenConnectivity
{
    public static bool IsConnected(DateTime? lastSeenUtc, DateTime nowUtc, DateTimeOffset? serverStartedAtUtc)
    {
        if (lastSeenUtc is null)
        {
            return false;
        }

        if (serverStartedAtUtc is DateTimeOffset started
            && lastSeenUtc.Value.ToUniversalTime() < started.UtcDateTime)
        {
            return false;
        }

        return lastSeenUtc >= nowUtc.AddSeconds(-15);
    }
}