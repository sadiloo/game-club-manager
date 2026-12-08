using System.Linq;
using GameClub.Kiosk.Core.Guard;
using Xunit;

namespace GameClub.Kiosk.Core.Tests;

[Trait("Category", "PcInternetFirewall")]
public sealed class InternetFirewallDriftInPlaceRepairPinTests
{
    private const string Group = InternetFirewallMergedOffScriptBuilder.GroupName;

    [Fact]
    public void drift_in_place_server_tcp_pins_P2b_set_rule_and_tcp_filters()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var server = desired.Single(r => r.Name == InternetFirewallCheckpointRuleNames.Server);
        var tampered = server with { RemoteAddress = "Any" };
        var actual = desired.Select(r => r.Name == server.Name ? tampered : r).ToList();
        var op = Assert.Single(InternetFirewallDriftCompare.PlanRepair(desired, actual));
        var script = string.Join('\n', InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptSteps(false, [op]));
        Assert.Contains($"Set-NetFirewallRule -Name '{InternetFirewallCheckpointRuleNames.Server}'", script, System.StringComparison.Ordinal);
        Assert.Contains("Set-NetFirewallPortFilter -AssociatedNetFirewallRule $__gcmRule -Protocol TCP", script, System.StringComparison.Ordinal);
        Assert.Contains("-LocalPort 'Any'", script, System.StringComparison.Ordinal);
        Assert.Contains("-RemotePort '5225'", script, System.StringComparison.Ordinal);
        Assert.Contains("Set-NetFirewallApplicationFilter -AssociatedNetFirewallRule $__gcmRule -Program Any", script, System.StringComparison.Ordinal);
        Assert.Contains("'203.0.113.10'", script, System.StringComparison.Ordinal);
    }

    [Fact]
    public void drift_in_place_program_rule_pins_P2c_program_filters()
    {
        var path = @"C:\Program Files\Vendor\App.exe";
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, [path]);
        var program = desired.Single(r => !string.IsNullOrWhiteSpace(r.Program));
        var tampered = program with { DisplayName = "mutated" };
        var actual = desired.Select(r => r.Name == program.Name ? tampered : r).ToList();
        var op = Assert.Single(InternetFirewallDriftCompare.PlanRepair(desired, actual));
        var script = string.Join('\n', InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptSteps(false, [op]));
        Assert.Contains($"Set-NetFirewallApplicationFilter -AssociatedNetFirewallRule $__gcmRule -Program '{path.Replace("'", "''")}'", script, System.StringComparison.Ordinal);
        Assert.Contains("Set-NetFirewallPortFilter -AssociatedNetFirewallRule $__gcmRule -Protocol Any", script, System.StringComparison.Ordinal);
        Assert.Contains("-RemoteAddress 'Any'", script, System.StringComparison.Ordinal);
    }

    [Fact]
    public void drift_in_place_dhcp_udp_pins_P2d_udp_ports()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var dhcp = desired.Single(r => r.Protocol == "UDP");
        var tampered = dhcp with { RemoteAddress = "192.0.2.55" };
        var actual = desired.Select(r => r.Name == dhcp.Name ? tampered : r).ToList();
        var op = Assert.Single(InternetFirewallDriftCompare.PlanRepair(desired, actual));
        var script = string.Join('\n', InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptSteps(false, [op]));
        Assert.Contains("Set-NetFirewallPortFilter -AssociatedNetFirewallRule $__gcmRule -Protocol UDP", script, System.StringComparison.Ordinal);
        Assert.Contains("-LocalPort '68' -RemotePort '67'", script, System.StringComparison.Ordinal);
        Assert.Contains("-RemoteAddress 'Any'", script, System.StringComparison.Ordinal);
    }

    [Fact]
    public void drift_new_server_tcp_pins_P2f_localport_on_add()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, []).ToList();
        var serverAdd = Assert.Single(ops, o => o.Kind == InternetFirewallDriftRepairOpKind.Add
            && o.Rule.Name == InternetFirewallCheckpointRuleNames.Server);
        var script = string.Join(
            '\n',
            InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptSteps(false, [serverAdd]));
        Assert.Contains($"-Name '{InternetFirewallCheckpointRuleNames.Server}'", script, System.StringComparison.Ordinal);
        Assert.Contains("-Protocol TCP -LocalPort 'Any' -RemoteAddress", script, System.StringComparison.Ordinal);
    }
}
