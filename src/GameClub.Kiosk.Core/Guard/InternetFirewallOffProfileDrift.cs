using System;
using System.Collections.Generic;
using System.Text.Json;

namespace GameClub.Kiosk.Core.Guard;

public sealed record InternetFirewallOffProfileSnapshot(
    string Name,
    bool Enabled,
    string DefaultOutboundAction,
    string AllowLocalFirewallRules);

public static class InternetFirewallOffProfileDrift
{
    private static readonly string[] ProfileNames = ["Domain", "Private", "Public"];

    public static bool TryParseProfilesJson(string json, out IReadOnlyList<InternetFirewallOffProfileSnapshot> profiles)
    {
        profiles = [];
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("profiles", out var arr) || arr.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            var list = new List<InternetFirewallOffProfileSnapshot>();
            foreach (var el in arr.EnumerateArray())
            {
                if (!TryParseProfile(el, out var p))
                {
                    return false;
                }

                list.Add(p);
            }

            profiles = list;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool ProfilesMatchOffDesired(IReadOnlyList<InternetFirewallOffProfileSnapshot> profiles)
    {
        foreach (var name in ProfileNames)
        {
            InternetFirewallOffProfileSnapshot? match = null;
            foreach (var p in profiles)
            {
                if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    match = p;
                    break;
                }
            }

            if (match is null)
            {
                return false;
            }

            if (!match.Enabled)
            {
                return false;
            }

            if (!string.Equals(match.DefaultOutboundAction, "Block", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (!string.Equals(match.AllowLocalFirewallRules, "False", StringComparison.OrdinalIgnoreCase)
                && match.AllowLocalFirewallRules != "0")
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryParseProfile(JsonElement el, out InternetFirewallOffProfileSnapshot profile)
    {
        profile = default!;
        static string ReadString(JsonElement e, string name)
            => e.TryGetProperty(name, out var p) ? p.GetString() ?? "" : "";

        var enabled = true;
        if (el.TryGetProperty("Enabled", out var en))
        {
            enabled = en.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                JsonValueKind.String => string.Equals(en.GetString(), "True", StringComparison.OrdinalIgnoreCase),
                _ => true,
            };
        }

        var name = ReadString(el, "Name");
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        profile = new InternetFirewallOffProfileSnapshot(
            name,
            enabled,
            ReadString(el, "DefaultOutboundAction"),
            ReadString(el, "AllowLocalFirewallRules"));
        return true;
    }
}