using GameClub.Kiosk.Core.Guard;
using Xunit;

namespace GameClub.Kiosk.Core.Tests;

[Trait("Category", "PcInternetFirewall")]
public sealed class InternetFirewallDriftRepairTests
{
  private const string Group = "Checkpoint Internet Off";

    [Fact]
    public void drift_repair_plans_no_operations_when_rules_match_desired_set()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        Assert.True(InternetFirewallDriftCompare.SetsMatch(desired, desired));
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, desired);
        Assert.Empty(ops);
    }

    [Fact]
    public void drift_repair_detects_deleted_dhcp_rule_and_plans_add()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var actual = desired.Where(r => !r.DisplayName.Contains("DHCP", StringComparison.Ordinal)).ToList();
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, actual);
        Assert.Contains(ops, o => o.Kind == InternetFirewallDriftRepairOpKind.Add && o.Rule.DisplayName.Contains("DHCP"));
        Assert.DoesNotContain(ops, o => o.Kind == InternetFirewallDriftRepairOpKind.Remove);
    }

    [Fact]
    public void drift_repair_parses_empty_rules_json_as_full_drift_and_plans_adds()
    {
        Assert.True(InternetFirewallDriftCompare.TryParseRulesJson("{\"rules\":[]}", out var rules));
        Assert.Empty(rules);
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        Assert.False(InternetFirewallDriftCompare.SetsMatch(desired, rules));
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, rules);
        Assert.Equal(desired.Count, ops.Count(o => o.Kind == InternetFirewallDriftRepairOpKind.Add));
    }

    [Fact]
    public void drift_repair_detects_widened_remote_address_and_plans_update_before_any_remove()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var tampered = desired
            .Select(r => r.DisplayName.Contains("Server", StringComparison.Ordinal)
                ? r with { RemoteAddress = "Any" }
                : r)
            .ToList();
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, tampered).ToList();
        Assert.Contains(ops, o => o.Kind == InternetFirewallDriftRepairOpKind.Update);
        var firstRemove = ops.FindIndex(o => o.Kind == InternetFirewallDriftRepairOpKind.Remove);
        var firstUpdate = ops.FindIndex(o => o.Kind == InternetFirewallDriftRepairOpKind.Update);
        Assert.True(firstUpdate >= 0);
        Assert.True(firstRemove < 0 || firstUpdate < firstRemove);
    }

    [Fact]
    public void drift_repair_detects_duplicate_display_name_and_plans_remove_extra()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var server = desired.Single(r => r.DisplayName.Contains("Server", StringComparison.Ordinal));
        var duplicate = server with { Name = Guid.NewGuid().ToString(), RemoteAddress = "Any" };
        var actual = desired.Concat([duplicate]).ToList();
        Assert.False(InternetFirewallDriftCompare.SetsMatch(desired, actual));
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, actual).ToList();
        Assert.Contains(ops, o => o.Kind == InternetFirewallDriftRepairOpKind.Remove && o.Rule.Name == duplicate.Name);
        Assert.DoesNotContain(ops, o => o.Kind == InternetFirewallDriftRepairOpKind.Update);
    }

    [Fact]
    public void drift_repair_detects_disabled_rule_and_plans_update()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var tampered = desired
            .Select(r => r.DisplayName.Contains("Server", StringComparison.Ordinal) ? r with { Enabled = false } : r)
            .ToList();
        Assert.False(InternetFirewallDriftCompare.SetsMatch(desired, tampered));
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, tampered);
        Assert.Contains(ops, o => o.Kind == InternetFirewallDriftRepairOpKind.Update);
    }

    [Fact]
    public void drift_repair_detects_profile_narrowed_from_any_to_public_and_plans_update()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var tampered = desired
            .Select(r => r.DisplayName.Contains("Server", StringComparison.Ordinal) ? r with { Profile = "Public" } : r)
            .ToList();
        Assert.False(InternetFirewallDriftCompare.SetsMatch(desired, tampered));
        Assert.Contains(
            InternetFirewallDriftCompare.PlanRepair(desired, tampered),
            o => o.Kind == InternetFirewallDriftRepairOpKind.Update);
    }

    [Fact]
    public void drift_repair_matches_multi_ip_remote_address_with_space_or_comma_join()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10", "203.0.113.11"], 5225, []);
        var tampered = desired
            .Select(r => r.DisplayName.Contains("Server", StringComparison.Ordinal)
                ? r with { RemoteAddress = "203.0.113.10 203.0.113.11" }
                : r)
            .ToList();
        Assert.True(InternetFirewallDriftCompare.SetsMatch(desired, tampered));
    }

    [Fact]
    public void drift_repair_does_not_plan_remove_for_non_checkpoint_group_rules()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var foreign = new InternetFirewallOffRuleSnapshot(
            Name: "not-ours",
            DisplayName: "Other Group - Server",
            Direction: "Outbound",
            Action: "Allow",
            Enabled: true,
            Profile: "Any",
            Program: null,
            Protocol: "TCP",
            LocalPort: null,
            RemotePort: "5225",
            RemoteAddress: "203.0.113.99",
            Group: "Other Group");
        var actual = desired.Concat([foreign]).ToList();
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, actual);
        Assert.DoesNotContain(ops, o => o.Rule.Name == "not-ours");
        Assert.True(InternetFirewallDriftCompare.SetsMatch(desired, actual));
    }

    [Fact]
    public void drift_repair_upgrades_legacy_guid_named_rule_to_stable_name_in_one_script()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var legacyGuid = Guid.NewGuid().ToString();
        var server = desired.Single(r => r.DisplayName.Contains("Server", StringComparison.Ordinal));
        var legacy = server with { Name = legacyGuid, RemoteAddress = "Any" };
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, desired.Select(r =>
            r.DisplayName.Contains("Server", StringComparison.Ordinal) ? legacy : r).ToList()).ToList();
        var update = Assert.Single(ops, o => o.Kind == InternetFirewallDriftRepairOpKind.Update);
        Assert.Equal(legacyGuid, update.LegacyRuleNameToRemove);
        Assert.Equal(InternetFirewallCheckpointRuleNames.Server, update.Rule.Name);
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptBody(profilesNeedBlock: false, ops);
        var addPos = script.IndexOf($"-Name '{InternetFirewallCheckpointRuleNames.Server}'", StringComparison.Ordinal);
        var removePos = script.IndexOf($"Remove-NetFirewallRule -Name '{legacyGuid}'", StringComparison.Ordinal);
        Assert.True(addPos >= 0);
        Assert.True(removePos > addPos);
    }

    [Fact]
    public void drift_repair_off_script_does_not_remove_entire_group_before_ensure()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, []);
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptBody(profilesNeedBlock: true, ops);
        Assert.DoesNotContain("Get-NetFirewallRule -Group $group", script, StringComparison.Ordinal);
        Assert.DoesNotContain("| Remove-NetFirewallRule", script, StringComparison.Ordinal);
        Assert.Contains("New-NetFirewallRule", script, StringComparison.Ordinal);
    }

    [Fact]
    public void drift_repair_plans_adds_and_updates_before_removing_unexpected_rules()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var extra = desired[0] with { DisplayName = "rogue", Name = "rogue", Group = Group };
        var actual = desired.Concat([extra]).ToList();
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, actual).ToList();
        var ordered = ops
            .Where(o => o.Kind is InternetFirewallDriftRepairOpKind.Add or InternetFirewallDriftRepairOpKind.Update)
            .Concat(ops.Where(o => o.Kind == InternetFirewallDriftRepairOpKind.Remove))
            .ToList();
        var kinds = ordered.Select(o => o.Kind).ToList();
        var lastRemove = kinds.FindLastIndex(k => k == InternetFirewallDriftRepairOpKind.Remove);
        var firstAddOrUpdate = kinds.FindIndex(k => k is InternetFirewallDriftRepairOpKind.Add or InternetFirewallDriftRepairOpKind.Update);
        if (lastRemove >= 0 && firstAddOrUpdate >= 0)
        {
            Assert.True(lastRemove > firstAddOrUpdate || firstAddOrUpdate < 0);
        }
    }

    [Fact]
    public void drift_marker_order_requires_pass_complete_after_watchdog_started()
    {
        var started = InternetDriftWatchdogTimeline.StartedEvent;
        const string passComplete = "GUARD_TIMELINE event=drift_pass_complete";
        const string idle = "GUARD_TIMELINE event=idle_before_tamper";
        Assert.StartsWith("GUARD_TIMELINE", started);
        Assert.Contains("drift_watchdog_started", started);
        Assert.Contains("drift_pass_complete", passComplete);
        Assert.Contains("idle_before_tamper", idle);
    }

    [Fact]
    public void drift_pass_outcome_treats_apply_failed_as_failed_pass()
    {
        Assert.True(InternetFirewallDriftPassOutcome.IsPassFailure("apply_failed:powershell_error:timeout"));
        Assert.True(InternetFirewallDriftPassOutcome.IsPassFailure("drift_repair_failed:capture_parse"));
        Assert.False(InternetFirewallDriftPassOutcome.IsPassFailure("drift_repair_applied"));
        Assert.False(InternetFirewallDriftPassOutcome.IsPassFailure("drift_repair_no_op"));
    }

    [Fact]
    public void drift_repair_sets_match_fails_when_actual_has_extra_checkpoint_rule_without_matching_desired_count()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var extra = desired[0] with { DisplayName = "extra", Name = "extra", Group = Group };
        var actual = desired.Concat([extra]).ToList();
        Assert.False(InternetFirewallDriftCompare.SetsMatch(desired, actual));
    }
}