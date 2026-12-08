namespace GameClub.Kiosk.Core.Guard;

internal static class InternetFirewallDriftRuleName
{
    internal static bool IsSafeForCmdletName(string name)
        => !string.IsNullOrEmpty(name) && name.IndexOfAny(['*', '?', '[']) < 0;
}
