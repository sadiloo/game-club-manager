using System;

namespace GameClub.Kiosk.Core.Guard;

internal static class InternetFirewallPowerShellLiteral
{
    /// <summary>PowerShell single-quoted string literal with '' escaping.</summary>
    internal static string SingleQuoted(string? value)
    {
        var s = value ?? "";
        return "'" + s.Replace("'", "''") + "'";
    }
}