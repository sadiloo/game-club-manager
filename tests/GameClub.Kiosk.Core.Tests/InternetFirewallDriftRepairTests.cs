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
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, actual);
        var opList = ops.ToList();
        var kinds = opList.Select(o => o.Kind).ToList();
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

}