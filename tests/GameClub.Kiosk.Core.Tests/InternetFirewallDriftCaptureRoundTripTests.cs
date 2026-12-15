using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GameClub.Kiosk.Core.Guard;
using Xunit;

namespace GameClub.Kiosk.Core.Tests;

[Trait("Category", "PcInternetFirewall")]
[Collection("PcInternetFirewallPwsh")]
public sealed class InternetFirewallDriftCaptureRoundTripTests
{
    private const string Group = InternetFirewallMergedOffScriptBuilder.GroupName;

    [Fact]
    public void drift_capture_script_round_trip_asserts_emitted_rule_fields_F1_F13()
    {
        var ps = DriftCapturePesterHost.ResolvePowerShellRequired();
        var desired = InternetFirewallOffDesiredRules.Build(
            Group,
            ["203.0.113.10", "203.0.113.11"],
            5225,
            [@"C:\Program Files\Game\launcher.exe"]);
        var prep = BuildFullFirewallMocks(desired);
        var product = InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript();
        var run = DriftCapturePesterHost.RunCaptureScriptWithPrependedMocks(ps, product, prep);
        Assert.True(run.ExitCode == 0, run.Stdout + run.Stderr);
        Assert.True(InternetFirewallDriftCompare.TryParseCaptureJson(run.Stdout, out var rules, out _));
        Assert.True(InternetFirewallDriftCompare.SetsMatch(desired, rules));
        foreach (var key in new[] { "Name", "DisplayName", "Direction", "Action", "Enabled", "Program", "Protocol", "LocalPort", "RemotePort", "RemoteAddress", "Group" })
        {
            Assert.Contains($"\"{key}\"", run.Stdout, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void drift_capture_extra_program_under_persian_path_round_trips_noop()
    {
        var ps = DriftCapturePesterHost.ResolvePowerShellRequired();
        var persian = @"C:\سلام\app.exe";
        var desired = InternetFirewallOffDesiredRules.Build(
            Group,
            ["203.0.113.10"],
            443,
            [persian]);
        var prep = BuildFullFirewallMocks(desired);
        var product = InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript();
        var run = DriftCapturePesterHost.RunCaptureScriptWithPrependedMocks(ps, product, prep);
        Assert.True(run.ExitCode == 0, run.Stdout + run.Stderr);
        Assert.Contains("سلام", run.Stdout, StringComparison.Ordinal);
        Assert.True(InternetFirewallDriftCompare.TryParseCaptureJson(run.Stdout, out var rules, out _));
        Assert.True(
            InternetFirewallDriftCompare.SetsMatch(desired, rules),
            "persian extra-program capture must match desired (OEM '?' would drift)");
        Assert.Contains(rules, r => r.Program == persian);
    }

    private static string BuildFullFirewallMocks(IReadOnlyList<InternetFirewallOffRuleSnapshot> desired)
    {
        var sb = new StringBuilder();
        sb.AppendLine("$script:__rules = @(");
        for (var i = 0; i < desired.Count; i++)
        {
            var r = desired[i];
            sb.AppendLine("  [pscustomobject]@{");
            sb.AppendLine($"    Name = '{r.Name.Replace("'", "''")}'");
            sb.AppendLine($"    DisplayName = '{r.DisplayName.Replace("'", "''")}'");
            sb.AppendLine($"    Direction = '{r.Direction}'");
            sb.AppendLine($"    Action = '{r.Action}'");
            sb.AppendLine($"    Enabled = ${(r.Enabled ? "true" : "false")}");
            sb.AppendLine($"    Profile = '{r.Profile}'");
            sb.AppendLine($"    Group = '{r.Group.Replace("'", "''")}'");
            sb.AppendLine($"    __addr = '{r.RemoteAddress.Replace("'", "''")}'");
            sb.AppendLine($"    __protocol = '{r.Protocol}'");
            sb.AppendLine($"    __localPort = '{r.LocalPort ?? "Any"}'");
            sb.AppendLine($"    __remotePort = '{r.RemotePort ?? "Any"}'");
            sb.AppendLine($"    __program = '{(r.Program ?? "Any").Replace("'", "''")}'");
            sb.AppendLine(i < desired.Count - 1 ? "  }," : "  }");
        }

        sb.AppendLine(")");
        sb.AppendLine(@"function Get-NetFirewallRule { param($Group) $script:__rules }
function Get-NetFirewallAddressFilter { param($AssociatedNetFirewallRule) [pscustomobject]@{ RemoteAddress = $AssociatedNetFirewallRule.__addr } }
function Get-NetFirewallPortFilter { param($AssociatedNetFirewallRule) [pscustomobject]@{ Protocol = $AssociatedNetFirewallRule.__protocol; LocalPort = $AssociatedNetFirewallRule.__localPort; RemotePort = $AssociatedNetFirewallRule.__remotePort } }
function Get-NetFirewallApplicationFilter { param($AssociatedNetFirewallRule) [pscustomobject]@{ Program = $AssociatedNetFirewallRule.__program } }
function Get-NetFirewallProfile { param($Name) [pscustomobject]@{ Enabled = $true; DefaultOutboundAction = 'Block'; AllowLocalFirewallRules = 'False' } }
");
        return sb.ToString();
    }
}
