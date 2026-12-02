using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace GameClub.Kiosk.Core.Guard;

/// <summary>Parsed firewall re-read snapshot for classifier wiring (PR40-R15).</summary>
public readonly struct InternetFirewallOffReadbackModel
{
    public bool AllActiveProfilesBlock { get; init; }
    public bool AnyActiveProfileBlock { get; init; }
    public bool AnyLocalhostProfileBlock { get; init; }
    public int ActiveStoreGuardRuleCount { get; init; }
    public int LocalhostStoreGuardRuleCount { get; init; }
    public bool CheckpointServerReachable { get; init; }
    public bool StateFilePresent { get; init; }

    public string? ClassifyOff(bool requireVerifiedStateFile)
        => InternetFirewallOffVerification.TryGetApplyFailedReason(
            AllActiveProfilesBlock,
            AnyLocalhostProfileBlock,
            ActiveStoreGuardRuleCount,
            CheckpointServerReachable,
            StateFilePresent,
            requestedOn: false,
            requireVerifiedStateFile);

    public string? ClassifyOnReset()
        => InternetFirewallOffVerification.TryGetOnResetFailedReason(
            AnyActiveProfileBlock,
            ActiveStoreGuardRuleCount);

    public static bool TryParseDiagnosticJson(
        string json,
        out InternetFirewallOffReadbackModel model,
        out string[] activeOut,
        out string[] localOut)
    {
        model = default;
        activeOut = [];
        localOut = [];
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            activeOut = ReadStringArray(root, "activeOut");
            localOut = ReadStringArray(root, "localOut");
            var activeRules = root.TryGetProperty("activeRuleCount", out var ar) ? ar.GetInt32() : 0;
            var localRules = root.TryGetProperty("localRuleCount", out var lr) ? lr.GetInt32() : 0;
            model = new InternetFirewallOffReadbackModel
            {
                AllActiveProfilesBlock = activeOut.Length == 3 && AllBlock(activeOut),
                AnyActiveProfileBlock = AnyBlock(activeOut),
                AnyLocalhostProfileBlock = AnyBlock(localOut),
                ActiveStoreGuardRuleCount = activeRules,
                LocalhostStoreGuardRuleCount = localRules,
                CheckpointServerReachable = root.TryGetProperty("checkpointServerReachable", out var reach) && reach.GetBoolean(),
                StateFilePresent = root.TryGetProperty("stateFilePresent", out var st) && st.GetBoolean(),
            };
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool AllBlock(string[] values)
    {
        foreach (var v in values)
        {
            if (!string.Equals(v, "Block", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    private static bool AnyBlock(IEnumerable<string> values)
        => values.Any(v => string.Equals(v, "Block", StringComparison.OrdinalIgnoreCase));

    private static string[] ReadStringArray(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var arr) || arr.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var list = new List<string>();
        foreach (var el in arr.EnumerateArray())
        {
            list.Add(el.GetString() ?? "");
        }

        return list.ToArray();
    }
}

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
        foreach (var program in extraAllowPrograms.Where(p => !string.IsNullOrWhiteSpace(p)))
        {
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

public static class InternetFirewallDriftPassOutcome
{
    public static bool IsPassFailure(string outcome)
        => !string.IsNullOrEmpty(outcome)
            && (outcome.StartsWith("drift_repair_failed", StringComparison.Ordinal)
                || outcome.StartsWith("apply_failed", StringComparison.Ordinal));
}

/// <summary>Parses drift-off pass stdout/stderr (stderr holds DRIFT_PASS_ELAPSED_MS and LOCALHOST_CLEANUP tags).</summary>
internal static class InternetFirewallDriftOffPassInterpreter
{
    internal sealed record ParsedPass(bool Success, string Outcome, string? CleanupResult, long? ElapsedMs, int? WriteCount);

    internal static ParsedPass Parse(string stdout, string stderr)
    {
        stdout ??= "";
        stderr ??= "";
        var cleanup = TryReadTag(stderr, "LOCALHOST_CLEANUP=");
        var elapsed = TryReadLongTag(stderr, "DRIFT_PASS_ELAPSED_MS=");
        var writes = TryReadIntTag(stderr, "DRIFT_WRITE_COUNT=");
        var trimmed = stdout.Trim();
        if (!trimmed.Contains("drift_repair_ok", StringComparison.Ordinal))
        {
            var outcome = trimmed.StartsWith("apply_failed", StringComparison.Ordinal)
                ? trimmed
                : "drift_repair_failed";
            return new ParsedPass(false, outcome, cleanup, elapsed, writes);
        }

        return new ParsedPass(true, "drift_repair_applied", cleanup, elapsed, writes);
    }

    internal static void AppendPassMetricsToLog(string stderr, Action<string> append)
    {
        foreach (var line in (stderr ?? "").Split('\n'))
        {
            var trimmed = line.Trim();
            if (trimmed.StartsWith("DRIFT_PASS_ELAPSED_MS=", StringComparison.Ordinal))
            {
                append("drift_pass_elapsed_ms=" + trimmed.Substring("DRIFT_PASS_ELAPSED_MS=".Length));
            }

            if (trimmed.StartsWith("LOCALHOST_CLEANUP=", StringComparison.Ordinal))
            {
                append("drift_localhost_cleanup_result=" + trimmed.Substring("LOCALHOST_CLEANUP=".Length));
            }
        }
    }

    private static string? TryReadTag(string text, string prefix)
    {
        foreach (var line in text.Split('\n'))
        {
            var trimmed = line.Trim();
            if (trimmed.StartsWith(prefix, StringComparison.Ordinal))
            {
                return trimmed.Substring(prefix.Length);
            }
        }

        return null;
    }

    private static long? TryReadLongTag(string text, string prefix)
    {
        var raw = TryReadTag(text, prefix);
        return long.TryParse(raw, out var v) ? v : null;
    }

    private static int? TryReadIntTag(string text, string prefix)
    {
        var raw = TryReadTag(text, prefix);
        return int.TryParse(raw, out var v) ? v : null;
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
                    if (TryParseRule(el, out var rule))
                    {
                        list.Add(rule);
                    }
                }
            }
            else if (doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("rules", out var rulesEl)
                && rulesEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var el in rulesEl.EnumerateArray())
                {
                    if (TryParseRule(el, out var rule))
                    {
                        list.Add(rule);
                    }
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

    private static bool TryParseRule(JsonElement el, out InternetFirewallOffRuleSnapshot rule)
    {
        rule = default!;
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

        rule = new InternetFirewallOffRuleSnapshot(
            ReadString(el, "Name"),
            ReadString(el, "DisplayName"),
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
        return !string.IsNullOrWhiteSpace(rule.DisplayName);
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

/// <summary>Single source of truth for drift rule content fields (C# compare + emitted PowerShell checks).</summary>
internal static class InternetFirewallDriftRuleContent
{
    internal static readonly HashSet<string> AllFieldNames = new HashSet<string>(StringComparer.Ordinal)
    {
        "DisplayName",
        "Direction",
        "Action",
        "Enabled",
        "Profile",
        "Group",
        "Program",
        "Protocol",
        "LocalPort",
        "RemotePort",
        "RemoteAddress",
    };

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
                    InternetFirewallDriftCompare.Norm(desired.Protocol),
                    InternetFirewallDriftCompare.Norm(actual.Protocol),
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

    /// <summary>Emit drift-pass helper functions once before any rule compare (P-4: must not live inside per-rule branches).</summary>
    internal static void AppendDriftPassScriptHelperFunctions(StringBuilder sb)
    {
        sb.AppendLine("function Gcm-ProfileEquivalent([string]$desired, [string]$actual) {");
        sb.AppendLine("  $d = if ($desired) { $desired.Trim() } else { '' }");
        sb.AppendLine("  $a = if ($actual) { $actual.Trim() } else { '' }");
        sb.AppendLine("  if ($d -ieq 'Any') { return ($a -ieq 'Any') }");
        sb.AppendLine("  $ds = @($d.Split(',') | ForEach-Object { $_.Trim() } | Where-Object { $_ }) | Sort-Object");
        sb.AppendLine("  $as = @($a.Split(',') | ForEach-Object { $_.Trim() } | Where-Object { $_ }) | Sort-Object");
        sb.AppendLine("  return (($ds -join ',') -ieq ($as -join ','))");
        sb.AppendLine("}");
    }

    internal static void AppendProfileEquivalenceFunctionIfNeeded(StringBuilder sb, ref bool emitted)
    {
        if (emitted)
        {
            return;
        }

        emitted = true;
        AppendDriftPassScriptHelperFunctions(sb);
    }

    internal static void AppendPowerShellMismatchCheck(
        StringBuilder sb,
        InternetFirewallOffRuleSnapshot desired,
        string flagVar,
        string ruleVar,
        ref bool profileFnEmitted,
        ISet<string>? omitFields = null,
        string? groupRepairFlagVar = null)
    {
        var omitted = omitFields ?? new HashSet<string>(StringComparer.Ordinal);
        _ = profileFnEmitted;
        if (!omitted.Contains("DisplayName"))
        {
            var display = desired.DisplayName.Replace("'", "''");
            sb.AppendLine($"  if ([string]{ruleVar}.DisplayName -ne '{display}') {{ {flagVar} = $true }}");
        }

        if (!omitted.Contains("Direction"))
        {
            var direction = desired.Direction.Replace("'", "''");
            sb.AppendLine($"  if ([string]{ruleVar}.Direction -ne '{direction}') {{ {flagVar} = $true }}");
        }

        if (!omitted.Contains("Action"))
        {
            var action = desired.Action.Replace("'", "''");
            sb.AppendLine($"  if ([string]{ruleVar}.Action -ne '{action}') {{ {flagVar} = $true }}");
        }

        if (!omitted.Contains("Group"))
        {
            var group = desired.Group.Replace("'", "''");
            var groupSet = groupRepairFlagVar is not null
                ? $" {{ {flagVar} = $true; {groupRepairFlagVar} = $true }}"
                : $" {{ {flagVar} = $true }}";
            sb.AppendLine($"  if ([string]{ruleVar}.Group -ne '{group}'){groupSet}");
        }

        if (!omitted.Contains("Profile"))
        {
            var profile = (string.IsNullOrWhiteSpace(desired.Profile) ? "Any" : desired.Profile).Replace("'", "''");
            sb.AppendLine($"  if (-not (Gcm-ProfileEquivalent '{profile}' ([string]{ruleVar}.Profile))) {{ {flagVar} = $true }}");
        }

        if (!omitted.Contains("Enabled"))
        {
            var enabledExpect = desired.Enabled ? "True" : "False";
            sb.AppendLine($"  $__en = [string]{ruleVar}.Enabled");
            sb.AppendLine($"  if ($__en -notin @('{enabledExpect}','{(desired.Enabled ? "1" : "0")}')) {{ {flagVar} = $true }}");
        }

        if (!string.IsNullOrWhiteSpace(desired.Program))
        {
            if (!omitted.Contains("Program"))
            {
                var program = desired.Program!.Replace("'", "''");
                sb.AppendLine($"  $__app = Get-NetFirewallApplicationFilter -AssociatedNetFirewallRule {ruleVar} -ErrorAction SilentlyContinue");
                sb.AppendLine($"  if (-not $__app -or [string]$__app.Program -ne '{program}') {{ {flagVar} = $true }}");
            }
        }
        else if (string.Equals(desired.Protocol, "UDP", StringComparison.OrdinalIgnoreCase))
        {
            var localPort = desired.LocalPort ?? "68";
            var remotePort = desired.RemotePort ?? "67";
            sb.AppendLine($"  $__port = Get-NetFirewallPortFilter -AssociatedNetFirewallRule {ruleVar} -ErrorAction SilentlyContinue");
            if (!omitted.Contains("Protocol"))
            {
                sb.AppendLine($"  if (-not $__port -or [string]$__port.Protocol -ne 'UDP') {{ {flagVar} = $true }}");
            }

            if (!omitted.Contains("LocalPort"))
            {
                sb.AppendLine($"  if (-not $__port -or [string]$__port.LocalPort -ne '{localPort}') {{ {flagVar} = $true }}");
            }

            if (!omitted.Contains("RemotePort"))
            {
                sb.AppendLine($"  if (-not $__port -or [string]$__port.RemotePort -ne '{remotePort}') {{ {flagVar} = $true }}");
            }
        }
        else
        {
            var remoteAddr = desired.RemoteAddress.Replace("'", "''");
            var remotePort = desired.RemotePort ?? "5225";
            var localPortTcp = desired.LocalPort ?? "";
            sb.AppendLine($"  $__addr = Get-NetFirewallAddressFilter -AssociatedNetFirewallRule {ruleVar} -ErrorAction SilentlyContinue");
            sb.AppendLine($"  $__port = Get-NetFirewallPortFilter -AssociatedNetFirewallRule {ruleVar} -ErrorAction SilentlyContinue");
            if (!omitted.Contains("RemoteAddress"))
            {
                sb.AppendLine(
                    $"  if (-not $__addr -or -not (('{remoteAddr}' -eq [string]$__addr.RemoteAddress) -or (('{remoteAddr}'.Replace(',',' ') -eq [string]$__addr.RemoteAddress)))) {{ {flagVar} = $true }}");
            }

            if (!omitted.Contains("Protocol"))
            {
                sb.AppendLine($"  if (-not $__port -or [string]$__port.Protocol -ne 'TCP') {{ {flagVar} = $true }}");
            }

            if (!omitted.Contains("LocalPort") && !string.IsNullOrEmpty(localPortTcp))
            {
                sb.AppendLine($"  if (-not $__port -or [string]$__port.LocalPort -ne '{localPortTcp.Replace("'", "''")}') {{ {flagVar} = $true }}");
            }

            if (!omitted.Contains("RemotePort"))
            {
                sb.AppendLine($"  if (-not $__port -or [string]$__port.RemotePort -ne '{remotePort}') {{ {flagVar} = $true }}");
            }
        }
    }
}