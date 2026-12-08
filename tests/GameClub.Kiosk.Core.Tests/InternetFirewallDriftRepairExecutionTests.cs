using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GameClub.Kiosk.Core.Guard;
using Xunit;

namespace GameClub.Kiosk.Core.Tests;

[Trait("Category", "PcInternetFirewall")]
[Collection("PcInternetFirewallPwsh")]
public sealed class InternetFirewallDriftRepairExecutionTests
{
    private const string Group = InternetFirewallMergedOffScriptBuilder.GroupName;

    [Fact]
    public void drift_repair_new_failure_leaves_legacy_rule_unremoved()
    {
        var ps = DriftCapturePesterHost.ResolvePowerShellRequired();
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var legacyGuid = Guid.NewGuid().ToString();
        var server = desired.Single(r => r.Name == InternetFirewallCheckpointRuleNames.Server);
        var legacy = server with { Name = legacyGuid, RemoteAddress = "Any" };
        var ops = InternetFirewallDriftCompare.PlanRepair(
            desired,
            desired.Select(r => r.Name == server.Name ? legacy : r).ToList()).ToList();
        var steps = InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptSteps(false, ops);
        var script = new StringBuilder(InternetFirewallDriftRepairPwshHarness.BuildStatefulPrefix(
            new Dictionary<string, InternetFirewallOffRuleSnapshot> { [legacyGuid] = legacy },
            throwOnNew: true));
        script.AppendLine("try {");
        script.AppendLine(steps[0]);
        script.AppendLine("} catch { } finally { Write-RuleState }");
        var run = DriftCapturePesterHost.RunEncoded(ps, script.ToString());
        Assert.Contains("RULE_COUNT=1", run.Stdout, StringComparison.Ordinal);
        Assert.Contains($"NAME={legacyGuid}", run.Stdout, StringComparison.Ordinal);
        Assert.DoesNotContain("REMOVED=1", run.Stdout, StringComparison.Ordinal);
    }

    [Fact]
    public void drift_repair_split_steps_second_chunk_runs_after_first_ok()
    {
        var ps = DriftCapturePesterHost.ResolvePowerShellRequired();
        var desired = InternetFirewallOffDesiredRules.Build(
            Group,
            ["203.0.113.10"],
            5225,
            Enumerable.Range(0, 40).Select(i => $@"C:\Vendor{i}\App{i}.exe").ToArray());
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, []).ToList();
        var steps = InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptSteps(true, ops);
        Assert.True(steps.Count > 1, "precondition: oversized plan must split");
        var script = new StringBuilder(InternetFirewallDriftRepairPwshHarness.BuildEmptyHarness());
        foreach (var step in steps)
        {
            script.AppendLine(step);
        }

        var run = DriftCapturePesterHost.RunEncoded(ps, script.ToString());
        Assert.Equal(0, run.ExitCode);
        var markerCount = run.Stdout.Split('\n').Count(l => l.Contains("drift_repair_ok", StringComparison.Ordinal));
        Assert.Equal(steps.Count, markerCount);
    }

    [Fact]
    public void drift_repair_partial_failure_does_not_leave_widened_rogue_rule()
    {
        var ps = DriftCapturePesterHost.ResolvePowerShellRequired();
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var server = desired.Single(r => r.Name == InternetFirewallCheckpointRuleNames.Server);
        var widened = server with { RemoteAddress = "Any" };
        var rogueId = Guid.NewGuid().ToString("N");
        var rogue = server with { Name = rogueId, DisplayName = "rogue", RemoteAddress = "198.51.100.0" };
        var actual = desired.Select(r => r.Name == server.Name ? widened : r).Append(rogue).ToList();
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, actual).ToList();
        var steps = InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptSteps(false, ops);
        var seed = actual.ToDictionary(r => r.Name, r => r);
        var script = new StringBuilder(InternetFirewallDriftRepairPwshHarness.BuildStatefulPrefix(seed, throwOnNew: false, failRemoveName: rogueId));
        script.AppendLine("try {");
        script.AppendLine(steps[0]);
        script.AppendLine("} catch { Write-Output 'REPAIR_FAILED' } finally { Write-RuleState }");
        var run = DriftCapturePesterHost.RunEncoded(ps, script.ToString());
        Assert.Contains("REPAIR_FAILED", run.Stdout, StringComparison.Ordinal);
        Assert.Contains($"NAME={rogueId}", run.Stdout, StringComparison.Ordinal);
    }
}