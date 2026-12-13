using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace GameClub.Kiosk.Core.Guard;


/// <summary>One outbound rule in the Checkpoint Internet Off group (drift compare).</summary>
public sealed record InternetFirewallOffRuleSnapshot(
    string Name,
    string DisplayName,
    string Direction,
    string Action,
    bool Enabled,
    string Profile,
    string? Program,
    string Protocol,
    string? LocalPort,
    string? RemotePort,
    string RemoteAddress,
    string Group);

public static class InternetFirewallOffDesiredRules
{
    public static IReadOnlyList<InternetFirewallOffRuleSnapshot> Build(
        string groupName,
        string[] serverIps,
        int serverPort,
        string[] extraAllowPrograms)
    {
        var list = new List<InternetFirewallOffRuleSnapshot>();
        var remoteAddress = string.Join(",", serverIps);
        list.Add(new InternetFirewallOffRuleSnapshot(
            Name: InternetFirewallCheckpointRuleNames.Server,
            DisplayName: $"{groupName} - Server",
            Direction: "Outbound",
            Action: "Allow",
            Enabled: true,
            Profile: "Any",
            Program: null,
            Protocol: "TCP",
            LocalPort: null,
            RemotePort: serverPort.ToString(),
            RemoteAddress: remoteAddress,
            Group: groupName));
        list.Add(new InternetFirewallOffRuleSnapshot(
            Name: InternetFirewallCheckpointRuleNames.Dhcp,
            DisplayName: $"{groupName} - DHCP",
            Direction: "Outbound",
            Action: "Allow",
            Enabled: true,
            Profile: "Any",
            Program: null,
            Protocol: "UDP",
            LocalPort: "68",
            RemotePort: "67",
            RemoteAddress: "Any",
            Group: groupName));
        var seenPrograms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var programRaw in extraAllowPrograms.Where(p => !string.IsNullOrWhiteSpace(p)))
        {
            var program = InternetFirewallProgramPath.Normalize(programRaw);
            if (string.IsNullOrEmpty(program) || !seenPrograms.Add(program))
            {
                continue;
            }

            list.Add(new InternetFirewallOffRuleSnapshot(
                Name: InternetFirewallCheckpointRuleNames.Program(program),
                DisplayName: $"{groupName} - {program}",
                Direction: "Outbound",
                Action: "Allow",
                Enabled: true,
                Profile: "Any",
                Program: program,
                Protocol: "Any",
                LocalPort: null,
                RemotePort: null,
                RemoteAddress: "Any",
                Group: groupName));
        }

        return list;
    }
}

public enum InternetFirewallDriftRepairOpKind
{
    Add,
    Update,
    Remove,
}

public sealed record InternetFirewallDriftRepairOp(
    InternetFirewallDriftRepairOpKind Kind,
    InternetFirewallOffRuleSnapshot Rule,
    string? LegacyRuleNameToRemove = null);

/// <summary>Parses drift-off pass stdout for Success/Outcome (stderr tags unused by callers).</summary>
internal static class InternetFirewallDriftOffPassInterpreter
{
    internal sealed record ParsedPass(bool Success, string Outcome);

    internal static ParsedPass Parse(string stdout, string stderr)
    {
        stdout ??= "";
        _ = stderr;
        var trimmed = stdout.Trim();
        if (!trimmed.Contains("drift_repair_ok", StringComparison.Ordinal))
        {
            var outcome = trimmed.StartsWith("apply_failed", StringComparison.Ordinal)
                ? trimmed
                : "drift_repair_failed";
            return new ParsedPass(false, outcome);
        }

        return new ParsedPass(true, "drift_repair_applied");
    }
}

public static class InternetFirewallDriftCompare
{
    public static bool RulesMatchContent(InternetFirewallOffRuleSnapshot desired, InternetFirewallOffRuleSnapshot actual)
        => InternetFirewallDriftRuleContent.MatchRuleContent(desired, actual);

    public static bool SetsMatch(
        IReadOnlyList<InternetFirewallOffRuleSnapshot> desired,
        IReadOnlyList<InternetFirewallOffRuleSnapshot> actual)
    {
        var checkpointActual = actual
            .Where(a => string.Equals(Norm(a.Group), InternetFirewallMergedOffScriptBuilder.GroupName, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (desired.Count != checkpointActual.Count)
        {
            return false;
        }

        foreach (var d in desired)
        {
            var sameDisplay = checkpointActual
                .Where(a => string.Equals(Norm(d.DisplayName), Norm(a.DisplayName), StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (sameDisplay.Count != 1)
            {
                return false;
            }

            if (!RulesMatchContent(d, sameDisplay[0]))
            {
                return false;
            }
        }

        return true;
    }

    public static IReadOnlyList<InternetFirewallDriftRepairOp> PlanRepair(
        IReadOnlyList<InternetFirewallOffRuleSnapshot> desired,
        IReadOnlyList<InternetFirewallOffRuleSnapshot> actual)
    {
        var ops = new List<InternetFirewallDriftRepairOp>();
        var checkpointActual = actual
            .Where(a => string.Equals(Norm(a.Group), InternetFirewallMergedOffScriptBuilder.GroupName, StringComparison.OrdinalIgnoreCase))
            .ToList();
        var actualByDisplay = checkpointActual
            .GroupBy(a => Norm(a.DisplayName), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
        var desiredDisplays = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var stableNames = new HashSet<string>(
            desired.Select(d => d.Name),
            StringComparer.Ordinal);

        foreach (var d in desired)
        {
            desiredDisplays.Add(Norm(d.DisplayName));
            var byStableName = checkpointActual.FirstOrDefault(a => string.Equals(a.Name, d.Name, StringComparison.Ordinal));
            if (byStableName is not null)
            {
                if (!RulesMatchContent(d, byStableName))
                {
                    ops.Add(new InternetFirewallDriftRepairOp(
                        InternetFirewallDriftRepairOpKind.Update,
                        d,
                        LegacyRuleNameToRemove: byStableName.Name));
                }

                foreach (var extra in checkpointActual)
                {
                    if (string.Equals(extra.Name, d.Name, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (!string.Equals(Norm(extra.DisplayName), Norm(d.DisplayName), StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (stableNames.Contains(extra.Name))
                    {
                        continue;
                    }

                    ops.Add(new InternetFirewallDriftRepairOp(InternetFirewallDriftRepairOpKind.Remove, extra));
                }

                continue;
            }

            if (!actualByDisplay.TryGetValue(Norm(d.DisplayName), out var matches) || matches.Count == 0)
            {
                ops.Add(new InternetFirewallDriftRepairOp(InternetFirewallDriftRepairOpKind.Add, d));
                continue;
            }

            var keeper = matches.FirstOrDefault(m => string.Equals(m.Name, d.Name, StringComparison.Ordinal))
                ?? matches.FirstOrDefault(m => RulesMatchContent(d, m))
                ?? matches[0];
            if (!RulesMatchContent(d, keeper))
            {
                ops.Add(new InternetFirewallDriftRepairOp(
                    InternetFirewallDriftRepairOpKind.Update,
                    d,
                    LegacyRuleNameToRemove: keeper.Name));
            }

            foreach (var extra in matches)
            {
                if (ReferenceEquals(extra, keeper))
                {
                    continue;
                }

                if (stableNames.Contains(extra.Name))
                {
                    continue;
                }

                ops.Add(new InternetFirewallDriftRepairOp(InternetFirewallDriftRepairOpKind.Remove, extra));
            }
        }

        foreach (var a in checkpointActual)
        {
            if (stableNames.Contains(a.Name))
            {
                continue;
            }

            if (!desiredDisplays.Contains(Norm(a.DisplayName)))
            {
                ops.Add(new InternetFirewallDriftRepairOp(InternetFirewallDriftRepairOpKind.Remove, a));
            }
        }

        return ops;
    }

    public static bool TryParseRulesJson(string json, out IReadOnlyList<InternetFirewallOffRuleSnapshot> rules)
    {
        rules = [];
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            var list = new List<InternetFirewallOffRuleSnapshot>();
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var el in doc.RootElement.EnumerateArray())
                {
                    if (!TryParseRule(el, out var rule))
                    {
                        return false;
                    }

                    list.Add(rule);
                }
            }
            else if (doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("rules", out var rulesEl)
                && rulesEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var el in rulesEl.EnumerateArray())
                {
                    if (!TryParseRule(el, out var rule))
                    {
                        return false;
                    }

                    list.Add(rule);
                }
            }
            else
            {
                return false;
            }

            rules = list;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool TryParseCaptureJson(
        string json,
        out IReadOnlyList<InternetFirewallOffRuleSnapshot> rules,
        out IReadOnlyList<InternetFirewallOffProfileSnapshot> profiles)
    {
        rules = [];
        profiles = [];
        if (!TryParseRulesJson(json, out rules))
        {
            return false;
        }

        return InternetFirewallOffProfileDrift.TryParseProfilesJson(json, out profiles);
    }

    private static bool TryParseRule(JsonElement el, out InternetFirewallOffRuleSnapshot rule)
    {
        rule = default!;
        static string ReadString(JsonElement e, string name)
            => e.TryGetProperty(name, out var p) ? p.GetString() ?? "" : "";

        if (!TryReadRequiredBool(el, "Enabled", out var enabled))
        {
            return false;
        }

        var name = ReadString(el, "Name");
        var displayName = ReadString(el, "DisplayName");
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(displayName))
        {
            return false;
        }

        rule = new InternetFirewallOffRuleSnapshot(
            name,
            displayName,
            ReadString(el, "Direction"),
            ReadString(el, "Action"),
            enabled,
            ReadString(el, "Profile"),
            ReadNullableString(el, "Program"),
            ReadString(el, "Protocol"),
            ReadNullableString(el, "LocalPort"),
            ReadNullableString(el, "RemotePort"),
            ReadString(el, "RemoteAddress"),
            ReadString(el, "Group"));
        return true;
    }

    private static bool TryReadRequiredBool(JsonElement el, string name, out bool value)
    {
        value = false;
        if (!el.TryGetProperty(name, out var en))
        {
            return false;
        }

        switch (en.ValueKind)
        {
            case JsonValueKind.True:
                value = true;
                return true;
            case JsonValueKind.False:
                value = false;
                return true;
            case JsonValueKind.String:
                var s = en.GetString();
                if (string.Equals(s, "True", StringComparison.OrdinalIgnoreCase))
                {
                    value = true;
                    return true;
                }

                if (string.Equals(s, "False", StringComparison.OrdinalIgnoreCase))
                {
                    value = false;
                    return true;
                }

                return false;
            default:
                return false;
        }
    }

    private static string? ReadNullableString(JsonElement el, string name)
    {
        if (!el.TryGetProperty(name, out var p) || p.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        var s = p.GetString();
        return string.IsNullOrWhiteSpace(s) ? null : s;
    }

    internal static string Norm(string? value) => (value ?? "").Trim();

    internal static string NormProgram(string? value)
    {
        var v = Norm(value);
        if (string.IsNullOrEmpty(v) || string.Equals(v, "Any", StringComparison.OrdinalIgnoreCase))
        {
            return "";
        }

        return v;
    }

    internal static string NormProtocol(string? value)
    {
        var v = Norm(value);
        return string.IsNullOrEmpty(v) ? "" : v;
    }

    internal static string NormPort(string? value)
    {
        var v = Norm(value);
        return string.IsNullOrEmpty(v) || string.Equals(v, "Any", StringComparison.OrdinalIgnoreCase) ? "" : v;
    }

    internal static bool ProfilesEquivalent(string desired, string actual)
    {
        var d = Norm(desired);
        var a = Norm(actual);
        if (string.Equals(d, "Any", StringComparison.OrdinalIgnoreCase))
        {
            return string.Equals(a, "Any", StringComparison.OrdinalIgnoreCase);
        }

        var dSet = new HashSet<string>(SplitList(d), StringComparer.OrdinalIgnoreCase);
        var aSet = new HashSet<string>(SplitList(a), StringComparer.OrdinalIgnoreCase);
        return dSet.SetEquals(aSet);
    }

    private static IEnumerable<string> SplitList(string value)
        => value.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0);

    internal static bool RemoteAddressesEquivalent(string desired, string actual)
    {
        var d = NormalizeRemoteAddressTokens(desired);
        var a = NormalizeRemoteAddressTokens(actual);
        if (string.Equals(d, "Any", StringComparison.OrdinalIgnoreCase)
            || string.Equals(a, "Any", StringComparison.OrdinalIgnoreCase))
        {
            return string.Equals(d, a, StringComparison.OrdinalIgnoreCase);
        }

        var dSet = new HashSet<string>(SplitList(d), StringComparer.OrdinalIgnoreCase);
        var aSet = new HashSet<string>(SplitList(a), StringComparer.OrdinalIgnoreCase);
        return dSet.SetEquals(aSet);
    }

    internal static string NormalizeRemoteAddressTokens(string? value)
    {
        var v = Norm(value);
        if (v.Length == 0)
        {
            return v;
        }

        return string.Join(
            ",",
            v.Replace(' ', ',').Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()));
    }
}

/// <summary>Single source of truth for drift rule content field matching (C# compare only; no PowerShell checks are emitted).</summary>
internal static class InternetFirewallDriftRuleContent
{
    internal static bool MatchRuleContent(InternetFirewallOffRuleSnapshot desired, InternetFirewallOffRuleSnapshot actual)
        => FieldMatch("DisplayName", desired, actual)
            && FieldMatch("Direction", desired, actual)
            && FieldMatch("Action", desired, actual)
            && FieldMatch("Enabled", desired, actual)
            && FieldMatch("Profile", desired, actual)
            && FieldMatch("Group", desired, actual)
            && FieldMatch("Program", desired, actual)
            && FieldMatch("Protocol", desired, actual)
            && FieldMatch("LocalPort", desired, actual)
            && FieldMatch("RemotePort", desired, actual)
            && FieldMatch("RemoteAddress", desired, actual);

    private static bool FieldMatch(string field, InternetFirewallOffRuleSnapshot desired, InternetFirewallOffRuleSnapshot actual)
    {
        switch (field)
        {
            case "DisplayName":
                return string.Equals(
                    InternetFirewallDriftCompare.Norm(desired.DisplayName),
                    InternetFirewallDriftCompare.Norm(actual.DisplayName),
                    StringComparison.OrdinalIgnoreCase);
            case "Direction":
                return string.Equals(
                    InternetFirewallDriftCompare.Norm(desired.Direction),
                    InternetFirewallDriftCompare.Norm(actual.Direction),
                    StringComparison.OrdinalIgnoreCase);
            case "Action":
                return string.Equals(
                    InternetFirewallDriftCompare.Norm(desired.Action),
                    InternetFirewallDriftCompare.Norm(actual.Action),
                    StringComparison.OrdinalIgnoreCase);
            case "Enabled":
                return desired.Enabled == actual.Enabled;
            case "Profile":
                return InternetFirewallDriftCompare.ProfilesEquivalent(desired.Profile, actual.Profile);
            case "Group":
                return string.Equals(
                    InternetFirewallDriftCompare.Norm(desired.Group),
                    InternetFirewallDriftCompare.Norm(actual.Group),
                    StringComparison.OrdinalIgnoreCase);
            case "Program":
                return string.Equals(
                    InternetFirewallDriftCompare.NormProgram(desired.Program),
                    InternetFirewallDriftCompare.NormProgram(actual.Program),
                    StringComparison.OrdinalIgnoreCase);
            case "Protocol":
                return string.Equals(
                    InternetFirewallDriftCompare.NormProtocol(desired.Protocol),
                    InternetFirewallDriftCompare.NormProtocol(actual.Protocol),
                    StringComparison.OrdinalIgnoreCase);
            case "LocalPort":
                return string.Equals(
                    InternetFirewallDriftCompare.NormPort(desired.LocalPort),
                    InternetFirewallDriftCompare.NormPort(actual.LocalPort),
                    StringComparison.OrdinalIgnoreCase);
            case "RemotePort":
                return string.Equals(
                    InternetFirewallDriftCompare.NormPort(desired.RemotePort),
                    InternetFirewallDriftCompare.NormPort(actual.RemotePort),
                    StringComparison.OrdinalIgnoreCase);
            case "RemoteAddress":
                return InternetFirewallDriftCompare.RemoteAddressesEquivalent(desired.RemoteAddress, actual.RemoteAddress);
            default:
                return true;
        }
    }
}
