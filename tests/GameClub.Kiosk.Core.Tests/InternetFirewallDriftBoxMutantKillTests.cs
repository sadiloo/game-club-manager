using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GameClub.Kiosk.Core.Guard;
using Xunit;

namespace GameClub.Kiosk.Core.Tests;

[Trait("Category", "PcInternetFirewall")]
[Collection("PcInternetFirewallPwsh")]
public sealed class InternetFirewallDriftBoxMutantKillTests
{
    private const string Group = InternetFirewallMergedOffScriptBuilder.GroupName;

    [Fact]
    public void box_F6_capture_enabled_always_true_kill()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var prep = BuildMocksWithServerEnabled(false);
        AssertCaptureScriptFailsToMatch(
            desired,
            prep,
            static s => s,
            rules => Assert.False(rules.Single(r => r.Name == InternetFirewallCheckpointRuleNames.Server).Enabled));
    }

    [Fact]
    public void box_F8_capture_action_allow_kill()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var prep = BuildMocksWithServerAction("Block");
        AssertCaptureScriptFailsToMatch(
            desired,
            prep,
            static s => s,
            rules => Assert.Equal("Block", rules.Single(r => r.Name == InternetFirewallCheckpointRuleNames.Server).Action, StringComparer.OrdinalIgnoreCase));
    }

    [Fact]
    public void box_F9_capture_direction_outbound_kill()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var prep = BuildMocksWithServerDirection("Inbound");
        AssertCaptureScriptFailsToMatch(
            desired,
            prep,
            static s => s,
            rules => Assert.Equal("Inbound", rules.Single(r => r.Name == InternetFirewallCheckpointRuleNames.Server).Direction, StringComparer.OrdinalIgnoreCase));
    }

    [Fact]
    public void box_F10_capture_group_dropped_kill()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var prep = BuildFullFirewallMocks(desired);
        AssertCaptureScriptFailsToMatch(
            desired,
            prep,
            static s => s,
            rules => Assert.False(string.IsNullOrWhiteSpace(rules[0].Group)),
            expectSetsMismatch: false);
    }

    [Fact]
    public void box_F11_capture_profile_enabled_true_kill()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var prep = BuildFullFirewallMocks(desired, domainProfileEnabled: false);
        AssertCaptureProfilesFailOffDesired(
            prep,
            static s => s,
            profiles => Assert.False(profiles.Single(p => p.Name == "Domain").Enabled));
    }

    [Fact]
    public void box_F12_capture_profile_outbound_block_kill()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var prep = BuildFullFirewallMocks(desired, domainOutbound: "Allow");
        AssertCaptureProfilesFailOffDesired(
            prep,
            static s => s,
            profiles => Assert.Equal("Allow", profiles.Single(p => p.Name == "Domain").DefaultOutboundAction, StringComparer.OrdinalIgnoreCase));
    }

    [Fact]
    public void box_F13_capture_profile_allowlocal_false_kill()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var prep = BuildFullFirewallMocks(desired, allowLocal: "True");
        AssertCaptureProfilesFailOffDesired(
            prep,
            static s => s,
            profiles => Assert.Equal("True", profiles.Single(p => p.Name == "Domain").AllowLocalFirewallRules, StringComparer.OrdinalIgnoreCase));
    }

    [Fact]
    public void box_K7_compare_ignores_action_kill()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var server = desired.Single(r => r.Name == InternetFirewallCheckpointRuleNames.Server);
        var tampered = server with { Action = "Block" };
        Assert.False(InternetFirewallDriftCompare.RulesMatchContent(server, tampered));
        Assert.True(DriftCompareBoxMutators.RulesMatchIgnoringAction(server, tampered));
    }

    [Fact]
    public void box_K8_compare_ignores_direction_kill()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var server = desired.Single(r => r.Name == InternetFirewallCheckpointRuleNames.Server);
        var tampered = server with { Direction = "Inbound" };
        Assert.False(InternetFirewallDriftCompare.RulesMatchContent(server, tampered));
        Assert.True(DriftCompareBoxMutators.RulesMatchIgnoringDirection(server, tampered));
    }

    [Fact]
    public void box_K9_compare_ignores_group_kill()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var server = desired.Single(r => r.Name == InternetFirewallCheckpointRuleNames.Server);
        var tampered = server with { Group = "Other Group" };
        Assert.False(InternetFirewallDriftCompare.RulesMatchContent(server, tampered));
        Assert.True(DriftCompareBoxMutators.RulesMatchIgnoringGroup(server, tampered));
    }

    [Fact]
    public void box_K11_setsmatch_allows_duplicate_display_kill()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var server = desired.Single(r => r.DisplayName.Contains("Server", StringComparison.Ordinal));
        var duplicate = server with { Name = Guid.NewGuid().ToString("N"), RemoteAddress = "Any" };
        var actual = desired.Concat(new[] { duplicate }).ToList();
        Assert.False(InternetFirewallDriftCompare.SetsMatch(desired, actual));
        Assert.True(DriftCompareBoxMutators.SetsMatchAllowDuplicateDisplay(desired, actual));
    }

    [Fact]
    public void box_K12_profiles_ignore_allowlocal_kill()
    {
        var profiles = BuildProfiles(allowLocal: "True");
        Assert.False(InternetFirewallOffProfileDrift.ProfilesMatchOffDesired(profiles));
        Assert.True(DriftCompareBoxMutators.ProfilesMatchIgnoreAllowLocal(profiles));
    }

    [Fact]
    public void box_K15_profiles_missing_profile_ok_kill()
    {
        var profiles = BuildProfiles().Where(p => !string.Equals(p.Name, "Public", StringComparison.OrdinalIgnoreCase)).ToList();
        Assert.False(InternetFirewallOffProfileDrift.ProfilesMatchOffDesired(profiles));
        Assert.True(DriftCompareBoxMutators.ProfilesMatchMissingOk(profiles));
    }

    [Fact]
    public void box_R7_steps_remove_silently_continue_kill()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var stray = desired[0] with { Name = Guid.NewGuid().ToString("N"), DisplayName = "Stray dup display" };
        var actual = desired.Append(stray).ToList();
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, actual);
        Assert.Contains(ops, o => o.Kind == InternetFirewallDriftRepairOpKind.Remove);
        var step = InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptSteps(false, ops)
            .First(s => s.Contains("Remove-NetFirewallRule", StringComparison.Ordinal));
        Assert.Contains("-ErrorAction Stop", step, StringComparison.Ordinal);
        var ps = DriftCapturePesterHost.ResolvePowerShellRequired();
        var mutant = DriftBoxMutators.R7_StepsRemoveSilentlyContinue(step);
        const string prep = @"
function Remove-NetFirewallRule {
  param($Name, $ErrorAction = 'Stop')
  if ($ErrorAction -eq 'Stop') { throw [System.Management.Automation.ItemNotFoundException]::new('rule missing') }
}
";
        var noopWhenMissing = DriftCapturePesterHost.RunEncoded(ps, prep + mutant);
        Assert.Equal(0, noopWhenMissing.ExitCode);
        var failWhenMissing = DriftCapturePesterHost.RunEncoded(ps, prep + step);
        Assert.NotEqual(0, failWhenMissing.ExitCode);
    }

    private static void AssertCaptureScriptFailsToMatch(
        IReadOnlyList<InternetFirewallOffRuleSnapshot> desired,
        string prep,
        Func<string, string> mutate,
        Action<IReadOnlyList<InternetFirewallOffRuleSnapshot>> assertCapturedRules,
        bool expectSetsMismatch = true)
    {
        var ps = DriftCapturePesterHost.ResolvePowerShellRequired();
        var product = mutate(InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript());
        var run = DriftCapturePesterHost.RunCaptureScriptWithPrependedMocks(ps, product, prep);
        Assert.True(run.ExitCode == 0, run.Stdout + run.Stderr);
        Assert.True(InternetFirewallDriftCompare.TryParseCaptureJson(run.Stdout, out var rules, out _));
        assertCapturedRules(rules);
        if (expectSetsMismatch)
        {
            Assert.False(InternetFirewallDriftCompare.SetsMatch(desired, rules));
        }
        else
        {
            Assert.True(InternetFirewallDriftCompare.SetsMatch(desired, rules));
        }
    }

    private static void AssertCaptureProfilesFailOffDesired(
        string prep,
        Func<string, string> mutate,
        Action<IReadOnlyList<InternetFirewallOffProfileSnapshot>> assertProfiles)
    {
        var ps = DriftCapturePesterHost.ResolvePowerShellRequired();
        var product = mutate(InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript());
        var run = DriftCapturePesterHost.RunCaptureScriptWithPrependedMocks(ps, product, prep);
        Assert.True(run.ExitCode == 0, run.Stdout + run.Stderr);
        Assert.True(InternetFirewallDriftCompare.TryParseCaptureJson(run.Stdout, out _, out var profiles));
        assertProfiles(profiles);
        Assert.False(InternetFirewallOffProfileDrift.ProfilesMatchOffDesired(profiles));
    }

    private static IReadOnlyList<InternetFirewallOffProfileSnapshot> BuildProfiles(string allowLocal = "False")
        => new[]
        {
            new InternetFirewallOffProfileSnapshot("Domain", true, "Block", allowLocal),
            new InternetFirewallOffProfileSnapshot("Private", true, "Block", "False"),
            new InternetFirewallOffProfileSnapshot("Public", true, "Block", "False"),
        };

    internal static string BuildMocksWithServerEnabled(bool enabled)
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        return BuildFullFirewallMocks(desired, serverEnabledOverride: enabled);
    }

    internal static string BuildMocksWithServerAction(string action)
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        return BuildFullFirewallMocks(desired, serverActionOverride: action);
    }

    internal static string BuildMocksWithServerDirection(string direction)
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        return BuildFullFirewallMocks(desired, serverDirectionOverride: direction);
    }

    internal static string BuildFullFirewallMocks(
        IReadOnlyList<InternetFirewallOffRuleSnapshot> desired,
        bool? serverEnabledOverride = null,
        string? serverActionOverride = null,
        string? serverDirectionOverride = null,
        bool domainProfileEnabled = true,
        string domainOutbound = "Block",
        string allowLocal = "False")
    {
        var sb = new StringBuilder();
        sb.AppendLine("$script:__rules = @(");
        for (var i = 0; i < desired.Count; i++)
        {
            var r = desired[i];
            var enabled = serverEnabledOverride ?? r.Enabled;
            var action = serverActionOverride ?? r.Action;
            var direction = serverDirectionOverride ?? r.Direction;
            if (r.Name != InternetFirewallCheckpointRuleNames.Server)
            {
                enabled = r.Enabled;
                action = r.Action;
                direction = r.Direction;
            }

            sb.AppendLine("  [pscustomobject]@{");
            sb.AppendLine($"    Name = '{r.Name.Replace("'", "''")}'");
            sb.AppendLine($"    DisplayName = '{r.DisplayName.Replace("'", "''")}'");
            sb.AppendLine($"    Direction = '{direction}'");
            sb.AppendLine($"    Action = '{action}'");
            sb.AppendLine("    Enabled = " + (enabled ? "$true" : "$false"));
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
function Get-NetFirewallProfile { param($Name)
  $enabled = $true
  $outbound = 'Block'
  $allowLocal = '" + allowLocal + @"'
  if ($Name -eq 'Domain') {
    $enabled = " + (domainProfileEnabled ? "$true" : "$false") + @"
    $outbound = '" + domainOutbound + @"'
  }
  [pscustomobject]@{ Enabled = $enabled; DefaultOutboundAction = $outbound; AllowLocalFirewallRules = $allowLocal }
}
");
        return sb.ToString();
    }
}