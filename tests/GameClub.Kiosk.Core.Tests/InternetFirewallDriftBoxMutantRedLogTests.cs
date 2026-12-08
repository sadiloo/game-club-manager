using System;
using System.Collections.Generic;
using System.Linq;
using GameClub.Kiosk.Core.Guard;
using Xunit;

namespace GameClub.Kiosk.Core.Tests;

/// <summary>Intentional failures with box mutants applied (handoff RED logs).</summary>
[Trait("Category", "PcInternetFirewall")]
[Trait("Category", "MutantRed")]
[Collection("PcInternetFirewallPwsh")]
public sealed class InternetFirewallDriftBoxMutantRedLogTests
{
    private const string Group = InternetFirewallMergedOffScriptBuilder.GroupName;

    [Fact]
    public void red_F6_capture_enabled_always_true()
        => InternetFirewallDriftBoxMutantKillTestsHarness.AssertEnabledFidelity(
            DriftBoxMutators.F6_CaptureEnabledAlwaysTrue,
            serverEnabledMock: false);

    [Fact]
    public void red_F8_capture_action_allow()
        => InternetFirewallDriftBoxMutantKillTestsHarness.AssertActionFidelity(
            DriftBoxMutators.F8_CaptureActionAllow,
            "Block");

    [Fact]
    public void red_F9_capture_direction_outbound()
        => InternetFirewallDriftBoxMutantKillTestsHarness.AssertDirectionFidelity(
            DriftBoxMutators.F9_CaptureDirectionOutbound,
            "Inbound");

    [Fact]
    public void red_F10_capture_group_dropped()
        => InternetFirewallDriftBoxMutantKillTestsHarness.AssertGroupFidelity(DriftBoxMutators.F10_CaptureGroupDropped);

    [Fact]
    public void red_F11_capture_profile_enabled_true()
        => InternetFirewallDriftBoxMutantKillTestsHarness.AssertDomainProfileEnabledFidelity(
            DriftBoxMutators.F11_CaptureProfileEnabledTrue,
            domainEnabledMock: false);

    [Fact]
    public void red_F12_capture_profile_outbound_block()
        => InternetFirewallDriftBoxMutantKillTestsHarness.AssertDomainOutboundFidelity(
            DriftBoxMutators.F12_CaptureProfileOutboundBlock,
            "Block");

    [Fact]
    public void red_F13_capture_profile_allowlocal_false()
        => InternetFirewallDriftBoxMutantKillTestsHarness.AssertDomainAllowLocalFidelity(
            DriftBoxMutators.F13_CaptureProfileAllowlocalFalse,
            "False");

    [Fact]
    public void red_K7_compare_ignores_action()
    {
        var server = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, [])[0];
        Assert.False(DriftCompareBoxMutators.RulesMatchIgnoringAction(server, server with { Action = "Block" }));
    }

    [Fact]
    public void red_K8_compare_ignores_direction()
    {
        var server = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, [])[0];
        Assert.False(DriftCompareBoxMutators.RulesMatchIgnoringDirection(server, server with { Direction = "Inbound" }));
    }

    [Fact]
    public void red_K9_compare_ignores_group()
    {
        var server = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, [])[0];
        Assert.False(DriftCompareBoxMutators.RulesMatchIgnoringGroup(server, server with { Group = "X" }));
    }

    [Fact]
    public void red_K11_setsmatch_allows_duplicate_display()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var server = desired.Single(r => r.DisplayName.Contains("Server", StringComparison.Ordinal));
        var duplicate = server with { Name = Guid.NewGuid().ToString("N"), RemoteAddress = "Any" };
        Assert.False(DriftCompareBoxMutators.SetsMatchAllowDuplicateDisplay(desired, desired.Concat(new[] { duplicate }).ToList()));
    }

    [Fact]
    public void red_K12_profiles_ignore_allowlocal()
        => Assert.False(DriftCompareBoxMutators.ProfilesMatchIgnoreAllowLocal(
            new[]
            {
                new InternetFirewallOffProfileSnapshot("Domain", true, "Block", "True"),
                new InternetFirewallOffProfileSnapshot("Private", true, "Block", "False"),
                new InternetFirewallOffProfileSnapshot("Public", true, "Block", "False"),
            }));

    [Fact]
    public void red_K15_profiles_missing_profile_ok()
        => Assert.False(DriftCompareBoxMutators.ProfilesMatchMissingOk(
            new[] { new InternetFirewallOffProfileSnapshot("Domain", true, "Block", "False") }));

    [Fact]
    public void red_R7_steps_remove_silently_continue()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var stray = desired[0] with { Name = Guid.NewGuid().ToString("N"), DisplayName = "Stray dup display" };
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, desired.Append(stray).ToList());
        var step = InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptSteps(false, ops)
            .First(s => s.Contains("Remove-NetFirewallRule", StringComparison.Ordinal));
        var ps = DriftCapturePesterHost.ResolvePowerShellRequired();
        var mutant = DriftBoxMutators.R7_StepsRemoveSilentlyContinue(step);
        const string prep = @"
function Remove-NetFirewallRule {
  param($Name, $ErrorAction = 'Stop')
  if ($ErrorAction -eq 'Stop') { throw [System.Management.Automation.ItemNotFoundException]::new('rule missing') }
}
";
        Assert.NotEqual(0, DriftCapturePesterHost.RunEncoded(ps, prep + mutant).ExitCode);
    }
}

internal static class InternetFirewallDriftBoxMutantKillTestsHarness
{
    internal static void AssertEnabledFidelity(Func<string, string> mutate, bool serverEnabledMock)
        => RunRuleAssert(mutate, InternetFirewallDriftBoxMutantKillTests.BuildMocksWithServerEnabled(serverEnabledMock), rules =>
            Assert.False(rules.Single(r => r.Name == InternetFirewallCheckpointRuleNames.Server).Enabled));

    internal static void AssertActionFidelity(Func<string, string> mutate, string mockAction)
        => RunRuleAssert(mutate, InternetFirewallDriftBoxMutantKillTests.BuildMocksWithServerAction(mockAction), rules =>
            Assert.Equal(mockAction, rules.Single(r => r.Name == InternetFirewallCheckpointRuleNames.Server).Action, StringComparer.OrdinalIgnoreCase));

    internal static void AssertDirectionFidelity(Func<string, string> mutate, string mockDirection)
        => RunRuleAssert(mutate, InternetFirewallDriftBoxMutantKillTests.BuildMocksWithServerDirection(mockDirection), rules =>
            Assert.Equal(mockDirection, rules.Single(r => r.Name == InternetFirewallCheckpointRuleNames.Server).Direction, StringComparer.OrdinalIgnoreCase));

    internal static void AssertGroupFidelity(Func<string, string> mutate)
    {
        var group = InternetFirewallMergedOffScriptBuilder.GroupName;
        var desired = InternetFirewallOffDesiredRules.Build(group, ["203.0.113.10"], 5225, []);
        RunRuleAssert(mutate, InternetFirewallDriftBoxMutantKillTests.BuildFullFirewallMocks(desired), rules =>
            Assert.Equal(group, rules[0].Group, StringComparer.OrdinalIgnoreCase));
    }

    internal static void AssertDomainProfileEnabledFidelity(Func<string, string> mutate, bool domainEnabledMock)
    {
        var desired = InternetFirewallOffDesiredRules.Build(InternetFirewallMergedOffScriptBuilder.GroupName, ["203.0.113.10"], 5225, []);
        RunProfileAssert(
            mutate,
            InternetFirewallDriftBoxMutantKillTests.BuildFullFirewallMocks(desired, domainProfileEnabled: domainEnabledMock),
            profiles => Assert.False(profiles.Single(p => p.Name == "Domain").Enabled));
    }

    internal static void AssertDomainOutboundFidelity(Func<string, string> mutate, string outbound)
    {
        var desired = InternetFirewallOffDesiredRules.Build(InternetFirewallMergedOffScriptBuilder.GroupName, ["203.0.113.10"], 5225, []);
        RunProfileAssert(
            mutate,
            InternetFirewallDriftBoxMutantKillTests.BuildFullFirewallMocks(desired, domainOutbound: outbound),
            profiles => Assert.Equal(outbound, profiles.Single(p => p.Name == "Domain").DefaultOutboundAction, StringComparer.OrdinalIgnoreCase));
    }

    internal static void AssertDomainAllowLocalFidelity(Func<string, string> mutate, string allowLocal)
    {
        var desired = InternetFirewallOffDesiredRules.Build(InternetFirewallMergedOffScriptBuilder.GroupName, ["203.0.113.10"], 5225, []);
        RunProfileAssert(
            mutate,
            InternetFirewallDriftBoxMutantKillTests.BuildFullFirewallMocks(desired, allowLocal: allowLocal),
            profiles => Assert.Equal(allowLocal, profiles.Single(p => p.Name == "Domain").AllowLocalFirewallRules, StringComparer.OrdinalIgnoreCase));
    }

    private static void RunRuleAssert(
        Func<string, string> mutate,
        string prep,
        Action<IReadOnlyList<InternetFirewallOffRuleSnapshot>> assertCapturedRules)
    {
        var ps = DriftCapturePesterHost.ResolvePowerShellRequired();
        var product = mutate(InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript());
        var run = DriftCapturePesterHost.RunCaptureScriptWithPrependedMocks(ps, product, prep);
        Assert.True(run.ExitCode == 0, run.Stdout + run.Stderr);
        Assert.True(InternetFirewallDriftCompare.TryParseCaptureJson(run.Stdout, out var rules, out _));
        assertCapturedRules(rules);
    }

    private static void RunProfileAssert(
        Func<string, string> mutate,
        string prep,
        Action<IReadOnlyList<InternetFirewallOffProfileSnapshot>> assertProfiles)
    {
        var ps = DriftCapturePesterHost.ResolvePowerShellRequired();
        var product = mutate(InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript());
        var run = DriftCapturePesterHost.RunCaptureScriptWithPrependedMocks(ps, product, prep);
        Assert.True(run.ExitCode == 0, run.Stdout + run.Stderr);
        Assert.True(InternetFirewallDriftCompare.TryParseCaptureJson(run.Stdout, out _, out var profiles));
        assertProfiles(profiles);
    }
}