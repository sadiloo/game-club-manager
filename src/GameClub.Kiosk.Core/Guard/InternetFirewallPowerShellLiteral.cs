using System;
using System.Linq;

namespace GameClub.Kiosk.Core.Guard;

internal static class InternetFirewallPowerShellLiteral
{
    /// <summary>PowerShell single-quoted string literal with '' escaping.</summary>
    internal static string SingleQuoted(string? value)
    {
        var s = value ?? "";
        return "'" + s.Replace("'", "''") + "'";
    }

    /// <summary>RemoteAddress argument: array when multiple tokens, else single-quoted scalar.</summary>
    internal static string RemoteAddressArgument(string? remoteAddress)
    {
        var normalized = InternetFirewallDriftCompare.NormalizeRemoteAddressTokens(remoteAddress);
        if (string.IsNullOrEmpty(normalized))
        {
            return SingleQuoted("");
        }

        if (string.Equals(normalized, "Any", StringComparison.OrdinalIgnoreCase))
        {
            return SingleQuoted("Any");
        }

        var parts = normalized.Split(',')
            .Select(p => p.Trim())
            .Where(p => p.Length > 0)
            .ToArray();
        if (parts.Length <= 1)
        {
            return SingleQuoted(parts.Length == 1 ? parts[0] : normalized);
        }

        return "@(" + string.Join(",", Array.ConvertAll(parts, SingleQuoted)) + ")";
    }
}
