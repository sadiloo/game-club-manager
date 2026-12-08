namespace GameClub.Kiosk.Core.Guard;

/// <summary>R3: drift pass body runs only when OFF and server config present (gate acquisition is Guard-only).</summary>
public static class InternetDriftWatchdogDispatch
{
    public sealed record DispatchResult(bool RanPass, bool SkippedBecauseOn, bool SkippedBecauseNoServers);

    public static DispatchResult TryRunOffDriftPass(bool internetOn, bool hasServerIps, Action runPass)
    {
        if (!hasServerIps)
        {
            return new DispatchResult(false, false, true);
        }

        if (!InternetDriftOffPassPolicy.ShouldRunOffDriftRepair(internetOn))
        {
            return new DispatchResult(false, true, false);
        }

        runPass();
        return new DispatchResult(true, false, false);
    }
}
