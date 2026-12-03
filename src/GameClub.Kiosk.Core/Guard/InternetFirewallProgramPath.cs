using System;
using System.IO;

namespace GameClub.Kiosk.Core.Guard;

internal static class InternetFirewallProgramPath
{
    internal static string Normalize(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return "";
        }

        var trimmed = path.Trim();
        if (trimmed.Length == 0)
        {
            return "";
        }

        while (trimmed.Length > 1
               && (trimmed.EndsWith("\\", StringComparison.Ordinal) || trimmed.EndsWith("/", StringComparison.Ordinal)))
        {
            trimmed = trimmed.Substring(0, trimmed.Length - 1);
        }

        try
        {
            return Path.GetFullPath(trimmed);
        }
        catch
        {
            return trimmed;
        }
    }
}