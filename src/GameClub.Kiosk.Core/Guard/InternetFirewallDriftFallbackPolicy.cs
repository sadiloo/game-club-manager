namespace GameClub.Kiosk.Core.Guard;

/// <summary>
/// Pure Core policy: when a drift pass fails closed in a way that leaves the firewall potentially
/// widened, Guard should fall back to a full persisted reassert.
/// </summary>
public static class InternetFirewallDriftFallbackPolicy
{
    public const string UnsafeRuleNameOutcome = "apply_failed:drift_repair_unsafe_rule_name";
    public const string PassExceptionOutcome = "apply_failed:drift_pass_exception";

    public static bool RequiresFullReassert(InternetFirewallDriftPassResult result)
    {
        if (result.Kind != InternetFirewallDriftPassResultKind.Failed)
        {
            return false;
        }

        return result.Outcome == UnsafeRuleNameOutcome
            || result.Outcome == PassExceptionOutcome;
    }
}
