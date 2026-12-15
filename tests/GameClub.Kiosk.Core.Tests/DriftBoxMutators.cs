using System;
using System.Collections.Generic;
using System.Linq;
using GameClub.Kiosk.Core.Guard;

namespace GameClub.Kiosk.Core.Tests;

/// <summary>String mutants matching S51-K1 box gate survivor names (applied only in tests).</summary>
internal static class DriftBoxMutators
{
    internal static string F7_CaptureProfileAlwaysAny(string captureScript)
        => captureScript.Replace(
            "Profile = [string]$r.Profile",
            "Profile = 'Any'",
            StringComparison.Ordinal);

    internal static string F6_CaptureEnabledAlwaysTrue(string captureScript)
        => captureScript.Replace(
            "Enabled = (($r.Enabled -eq $true) -or ($r.Enabled -eq 1) -or ([string]$r.Enabled -ieq 'True'))",
            "Enabled = $true",
            StringComparison.Ordinal);

    internal static string F8_CaptureActionAllow(string captureScript)
        => captureScript.Replace(
            "Action = [string]$r.Action",
            "Action = 'Allow'",
            StringComparison.Ordinal);

    internal static string F9_CaptureDirectionOutbound(string captureScript)
        => captureScript.Replace(
            "Direction = [string]$r.Direction",
            "Direction = 'Outbound'",
            StringComparison.Ordinal);

    internal static string F10_CaptureGroupDropped(string captureScript)
        => captureScript.Replace(
            "    Group = [string]$r.Group",
            "    Group = ''",
            StringComparison.Ordinal);

    internal static string F11_CaptureProfileEnabledTrue(string captureScript)
        => captureScript.Replace(
            "Enabled = (($a.Enabled -eq $true) -or ($a.Enabled -eq 1) -or ([string]$a.Enabled -ieq 'True'))",
            "Enabled = $true",
            StringComparison.Ordinal);

    internal static string F12_CaptureProfileOutboundBlock(string captureScript)
        => captureScript.Replace(
            "DefaultOutboundAction = [string]$a.DefaultOutboundAction",
            "DefaultOutboundAction = 'Allow'",
            StringComparison.Ordinal);

    internal static string F13_CaptureProfileAllowlocalFalse(string captureScript)
        => captureScript.Replace(
            "AllowLocalFirewallRules = [string]$a.AllowLocalFirewallRules",
            "AllowLocalFirewallRules = 'True'",
            StringComparison.Ordinal);

    internal static string R7_StepsRemoveSilentlyContinue(string repairStep)
        => repairStep.Replace(
            "-ErrorAction Stop",
            "-ErrorAction SilentlyContinue",
            StringComparison.Ordinal);
}

/// <summary>Compare/profile mutants matching box survivors (mirrors removed checks).</summary>
internal static class DriftCompareBoxMutators
{
    internal static bool RulesMatchIgnoringAction(InternetFirewallOffRuleSnapshot desired, InternetFirewallOffRuleSnapshot actual)
        => InternetFirewallDriftCompare.RulesMatchContent(desired, actual with { Action = desired.Action });

    internal static bool RulesMatchIgnoringDirection(InternetFirewallOffRuleSnapshot desired, InternetFirewallOffRuleSnapshot actual)
        => InternetFirewallDriftCompare.RulesMatchContent(desired, actual with { Direction = desired.Direction });

    internal static bool RulesMatchIgnoringGroup(InternetFirewallOffRuleSnapshot desired, InternetFirewallOffRuleSnapshot actual)
        => InternetFirewallDriftCompare.RulesMatchContent(desired, actual with { Group = desired.Group });

    internal static bool SetsMatchIgnoringAction(
        IReadOnlyList<InternetFirewallOffRuleSnapshot> desired,
        IReadOnlyList<InternetFirewallOffRuleSnapshot> actual)
        => SetsMatchWithRuleComparer(desired, actual, (d, a) => InternetFirewallDriftCompare.RulesMatchContent(d, a with { Action = d.Action }));

    internal static bool SetsMatchIgnoringDirection(
        IReadOnlyList<InternetFirewallOffRuleSnapshot> desired,
        IReadOnlyList<InternetFirewallOffRuleSnapshot> actual)
        => SetsMatchWithRuleComparer(desired, actual, (d, a) => InternetFirewallDriftCompare.RulesMatchContent(d, a with { Direction = d.Direction }));

    internal static bool SetsMatchIgnoringGroup(
        IReadOnlyList<InternetFirewallOffRuleSnapshot> desired,
        IReadOnlyList<InternetFirewallOffRuleSnapshot> actual)
        => SetsMatchWithRuleComparer(desired, actual, (d, a) => InternetFirewallDriftCompare.RulesMatchContent(d, a with { Group = d.Group }));

    internal static bool SetsMatchAllowDuplicateDisplay(
        IReadOnlyList<InternetFirewallOffRuleSnapshot> desired,
        IReadOnlyList<InternetFirewallOffRuleSnapshot> actual)
    {
        var checkpointActual = CheckpointRules(actual);

        foreach (var d in desired)
        {
            var sameDisplay = checkpointActual
                .Where(a => string.Equals(
                    InternetFirewallDriftCompare.Norm(d.DisplayName),
                    InternetFirewallDriftCompare.Norm(a.DisplayName),
                    StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (sameDisplay.Count < 1)
            {
                return false;
            }

            if (!InternetFirewallDriftCompare.RulesMatchContent(d, sameDisplay[0]))
            {
                return false;
            }
        }

        return true;
    }

    internal static bool ProfilesMatchIgnoreAllowLocal(IReadOnlyList<InternetFirewallOffProfileSnapshot> profiles)
    {
        foreach (var name in new[] { "Domain", "Private", "Public" })
        {
            var match = profiles.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
            if (match is null || !match.Enabled)
            {
                return false;
            }

            if (!string.Equals(match.DefaultOutboundAction, "Block", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    internal static bool ProfilesMatchMissingOk(IReadOnlyList<InternetFirewallOffProfileSnapshot> profiles)
        => true;

    private static bool SetsMatchWithRuleComparer(
        IReadOnlyList<InternetFirewallOffRuleSnapshot> desired,
        IReadOnlyList<InternetFirewallOffRuleSnapshot> actual,
        Func<InternetFirewallOffRuleSnapshot, InternetFirewallOffRuleSnapshot, bool> contentMatch)
    {
        var checkpointActual = CheckpointRules(actual);
        if (desired.Count != checkpointActual.Count)
        {
            return false;
        }

        foreach (var d in desired)
        {
            var sameDisplay = checkpointActual
                .Where(a => string.Equals(
                    InternetFirewallDriftCompare.Norm(d.DisplayName),
                    InternetFirewallDriftCompare.Norm(a.DisplayName),
                    StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (sameDisplay.Count != 1)
            {
                return false;
            }

            if (!contentMatch(d, sameDisplay[0]))
            {
                return false;
            }
        }

        return true;
    }

    private static List<InternetFirewallOffRuleSnapshot> CheckpointRules(IReadOnlyList<InternetFirewallOffRuleSnapshot> actual)
        => actual
            .Where(a => string.Equals(
                InternetFirewallDriftCompare.Norm(a.Group),
                InternetFirewallMergedOffScriptBuilder.GroupName,
                StringComparison.OrdinalIgnoreCase))
            .ToList();
}
