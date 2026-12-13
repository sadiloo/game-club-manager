namespace GameClub.Kiosk.Core.Guard;

/// <summary>
/// Pure Core policy: when a drift pass fails closed in a way that leaves the firewall potentially
/// widened, Guard should fall back to a full persisted reassert.
/// </summary>
public static class InternetFirewallDriftFallbackPolicy
{
    public static bool RequiresFullReassert(InternetFirewallDriftPassResult result)
    {
        // Stub for T-r13-2 RED: always false until GREEN.
        return false;
    }
}
