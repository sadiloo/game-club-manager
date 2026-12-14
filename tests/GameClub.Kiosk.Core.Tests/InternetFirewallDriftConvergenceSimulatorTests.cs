using System;
using System.Collections.Generic;
using System.Linq;
using GameClub.Kiosk.Core.Guard;
using Xunit;

namespace GameClub.Kiosk.Core.Tests;

[Trait("Category", "PcInternetFirewall")]
public sealed class InternetFirewallDriftConvergenceSimulatorTests
{
    private const string Group = InternetFirewallMergedOffScriptBuilder.GroupName;

    public static TheoryData<string, string, object> SingleFieldDriftCases => new()
    {
        { "F06", "Program", @"C:\Windows\System32\cmd.exe" },
        { "F07", "LocalPort", "9999" },
        { "F15", "RemoteAddress", "198.51.100.0" },
        { "F17", "RemotePort", "9999" },
        { "F19", "DisplayName", "Tampered label" },
        { "F20", "Enabled", false },
        { "F21", "Protocol", "ICMP" },
        { "F22", "Profile", "Public" },
    };

    [Theory]
    [MemberData(nameof(SingleFieldDriftCases))]
    public void drift_simulator_single_field_converges_on_first_pass(string caseId, string field, object badValue)
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var server = desired.Single(r => r.Name == InternetFirewallCheckpointRuleNames.Server);
        var drifted = ApplyFieldMutation(server, field, badValue);
        var actual = desired.Select(r => r.Name == server.Name ? drifted : r).ToList();
        Assert.False(InternetFirewallDriftCompare.SetsMatch(desired, actual), caseId);
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, actual);
        Assert.NotEmpty(ops);
        var steps = InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptSteps(false, ops);
        Assert.NotEmpty(steps);
        FirewallSimulator.ApplyRepair(desired, actual, ops, steps);
        Assert.True(InternetFirewallDriftCompare.SetsMatch(desired, actual), caseId);
    }

    [Fact]
    public void drift_program_paths_dedup_case_insensitive_D2()
    {
        var path = @"C:\Program Files\Vendor\App.exe";
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, [path, path.ToUpperInvariant()]);
        var programRules = desired.Where(r => !string.IsNullOrWhiteSpace(r.Program)).ToList();
        Assert.Single(programRules);
    }

    [Fact]
    public void drift_program_paths_dedup_identical_D1()
    {
        var path = @"C:\Program Files\Vendor\App.exe";
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, [path, path]);
        Assert.Equal(3, desired.Count);
        Assert.Equal(1, desired.Count(r => r.Program is not null));
    }

    [Fact]
    public void drift_dhcp_remote_address_simulator_F07_family_converges()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var dhcp = desired.Single(r => r.Protocol == "UDP");
        var drifted = dhcp with { RemoteAddress = "192.0.2.1" };
        var actual = desired.Select(r => r.Name == dhcp.Name ? drifted : r).ToList();
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, actual);
        var steps = InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptSteps(false, ops);
        FirewallSimulator.ApplyRepair(desired, actual, ops, steps);
        Assert.True(InternetFirewallDriftCompare.SetsMatch(desired, actual));
    }

    [Fact]
    public void drift_repair_remote_address_matches_multi_ip_array_style()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10", "203.0.113.11"], 5225, []);
        var script = string.Join('\n', InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptSteps(
            false,
            InternetFirewallDriftCompare.PlanRepair(desired, [])));
        Assert.Contains("-RemoteAddress @(", script, StringComparison.Ordinal);
        Assert.Contains("'203.0.113.10'", script, StringComparison.Ordinal);
        Assert.Contains("'203.0.113.11'", script, StringComparison.Ordinal);
    }

    [Fact]
    public void drift_in_place_server_repair_script_clears_stray_program()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var server = desired.Single(r => r.Name == InternetFirewallCheckpointRuleNames.Server);
        var actual = desired.Select(r => r.Name == server.Name ? server with { Program = @"C:\Temp\x.exe" } : r).ToList();
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, actual);
        var script = string.Join('\n', InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptSteps(false, ops));
        Assert.Contains("-Program Any", script, StringComparison.OrdinalIgnoreCase);
    }

    private static InternetFirewallOffRuleSnapshot ApplyFieldMutation(
        InternetFirewallOffRuleSnapshot rule,
        string field,
        object value)
        => field switch
        {
            "Program" => rule with { Program = (string)value },
            "LocalPort" => rule with { LocalPort = (string)value },
            "RemoteAddress" => rule with { RemoteAddress = (string)value },
            "RemotePort" => rule with { RemotePort = (string)value },
            "DisplayName" => rule with { DisplayName = (string)value },
            "Enabled" => rule with { Enabled = (bool)value },
            "Protocol" => rule with { Protocol = (string)value },
            "Profile" => rule with { Profile = (string)value },
            _ => throw new ArgumentOutOfRangeException(nameof(field)),
        };

    private static class FirewallSimulator
    {
        internal static void ApplyRepair(
            IReadOnlyList<InternetFirewallOffRuleSnapshot> desired,
            List<InternetFirewallOffRuleSnapshot> actual,
            IReadOnlyList<InternetFirewallDriftRepairOp> ops,
            IReadOnlyList<string> steps)
        {
            _ = desired;
            if (DriftCapturePesterHost.TryResolvePowerShell(out var ps, out _))
            {
                var seed = actual.ToDictionary(r => r.Name, r => r);
                var script = new System.Text.StringBuilder(
                    InternetFirewallDriftRepairPwshHarness.BuildStatefulPrefix(seed, throwOnNew: false));
                foreach (var step in steps)
                {
                    script.AppendLine(step);
                }

                var run = DriftCapturePesterHost.RunEncoded(ps, script.ToString());
                if (run.ExitCode != 0)
                {
                    throw new InvalidOperationException(run.Stdout + run.Stderr);
                }
            }

            foreach (var op in ops)
            {
                switch (op.Kind)
                {
                    case InternetFirewallDriftRepairOpKind.Add:
                        actual.Add(op.Rule);
                        break;
                    case InternetFirewallDriftRepairOpKind.Remove:
                        actual.RemoveAll(r => string.Equals(r.Name, op.Rule.Name, StringComparison.Ordinal));
                        break;
                    case InternetFirewallDriftRepairOpKind.Update:
                        var idx = actual.FindIndex(r => string.Equals(r.Name, op.LegacyRuleNameToRemove ?? op.Rule.Name, StringComparison.Ordinal));
                        if (idx >= 0)
                        {
                            actual[idx] = op.Rule;
                        }

                        break;
                }
            }
        }
    }
}
