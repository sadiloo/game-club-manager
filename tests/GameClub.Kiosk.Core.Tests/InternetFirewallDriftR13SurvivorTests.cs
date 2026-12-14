using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using GameClub.Kiosk.Core.Guard;
using Xunit;
using Xunit.Abstractions;

namespace GameClub.Kiosk.Core.Tests;

[Trait("Category", "PcInternetFirewall")]
[Collection("PcInternetFirewallPwsh")]
public sealed class InternetFirewallDriftR13SurvivorTests
{
    private const string Group = InternetFirewallMergedOffScriptBuilder.GroupName;
    private readonly ITestOutputHelper _output;

    public InternetFirewallDriftR13SurvivorTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void e2_numeric_rule_enabled_fails_parse()
    {
        Console.WriteLine("K1R13_M2_E2_BODY_START");
        _output.WriteLine("K1R13_M2_E2_BODY_START");
        var json = """{"rules":[{"Name":"gcm.x","DisplayName":"X","Direction":"Outbound","Action":"Allow","Enabled":2,"Profile":"Any","Program":"Any","Protocol":"TCP","LocalPort":"Any","RemotePort":"5225","RemoteAddress":"203.0.113.10","Group":"Checkpoint Internet Off"}],"profiles":[{"Name":"Domain","Enabled":true,"DefaultOutboundAction":"Block","AllowLocalFirewallRules":"False"},{"Name":"Private","Enabled":true,"DefaultOutboundAction":"Block","AllowLocalFirewallRules":"False"},{"Name":"Public","Enabled":true,"DefaultOutboundAction":"Block","AllowLocalFirewallRules":"False"}]}""";
        Console.WriteLine("K1R13_M2_E2_BEFORE_ASSERTS");
        _output.WriteLine("K1R13_M2_E2_BEFORE_ASSERTS");
        Assert.True(
            !InternetFirewallDriftCompare.TryParseCaptureJson(json, out _, out _),
            "K1R13_M2_E2 numeric Enabled must fail parse");
    }

    [Fact]
    public void e3_profile_missing_enabled_fails_parse()
    {
        Console.WriteLine("K1R13_M2_E3_BODY_START");
        _output.WriteLine("K1R13_M2_E3_BODY_START");
        var json = """{"rules":[],"profiles":[{"Name":"Domain","DefaultOutboundAction":"Block","AllowLocalFirewallRules":"False"},{"Name":"Private","Enabled":true,"DefaultOutboundAction":"Block","AllowLocalFirewallRules":"False"},{"Name":"Public","Enabled":true,"DefaultOutboundAction":"Block","AllowLocalFirewallRules":"False"}]}""";
        Console.WriteLine("K1R13_M2_E3_BEFORE_ASSERTS");
        _output.WriteLine("K1R13_M2_E3_BEFORE_ASSERTS");
        Assert.True(
            !InternetFirewallOffProfileDrift.TryParseProfilesJson(json, out _),
            "K1R13_M2_E3 missing profile Enabled must fail parse");
    }

    [Fact]
    public void f14_capture_enabled_maps_true_1_and_string_true()
    {
        Console.WriteLine("K1R13_M2_F14_BODY_START");
        _output.WriteLine("K1R13_M2_F14_BODY_START");
        var ps = DriftCapturePesterHost.ResolvePowerShellRequired();
        var product = InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript();
        // Literal script-text pins (kill F14): PS -eq coerces 1/'True' to $true, so runtime alone
        // cannot distinguish Enabled=($r.Enabled -eq $true) from the three-disjunct product form.
        Assert.True(
            product.Contains("($r.Enabled -eq $true)", StringComparison.Ordinal),
            "K1R13_M2_F14 script must contain -eq $true disjunct");
        Assert.True(
            product.Contains("($r.Enabled -eq 1)", StringComparison.Ordinal),
            "K1R13_M2_F14 script must contain -eq 1 disjunct");
        Assert.True(
            product.Contains("([string]$r.Enabled -ieq 'True')", StringComparison.Ordinal),
            "K1R13_M2_F14 script must contain -ieq 'True' disjunct");
        // Extract the Enabled expression region by executing a minimal mock rule for each form.
        foreach (var (form, expectTrue) in new (object, bool)[]
                 {
                     ("$true", true),
                     (1, true),
                     ("'True'", true),
                     ("'False'", false),
                     (0, false),
                 })
        {
            var prep = $@"
function Get-NetFirewallRule {{ param($Group,$ErrorAction) @([pscustomobject]@{{ Name='gcm.t'; DisplayName='T'; Direction='Outbound'; Action='Allow'; Enabled={form}; Profile='Any'; Group='{Group}' }}) }}
function Get-NetFirewallAddressFilter {{ param($AssociatedNetFirewallRule) [pscustomobject]@{{ RemoteAddress='Any' }} }}
function Get-NetFirewallPortFilter {{ param($AssociatedNetFirewallRule) [pscustomobject]@{{ Protocol='Any'; LocalPort='Any'; RemotePort='Any' }} }}
function Get-NetFirewallApplicationFilter {{ param($AssociatedNetFirewallRule) [pscustomobject]@{{ Program='Any' }} }}
function Get-NetFirewallProfile {{ param($Name,$ErrorAction) [pscustomobject]@{{ Enabled=$true; DefaultOutboundAction='Block'; AllowLocalFirewallRules='False' }} }}
";
            var run = DriftCapturePesterHost.RunCaptureScriptWithPrependedMocks(ps, product, prep);
            Assert.Equal(0, run.ExitCode);
            Assert.True(
                InternetFirewallDriftCompare.TryParseCaptureJson(run.Stdout, out var rules, out _),
                "K1R13_M2_F14 parse form=" + form);
            Console.WriteLine("K1R13_M2_F14_BEFORE_ASSERTS form=" + form);
            _output.WriteLine("K1R13_M2_F14_BEFORE_ASSERTS form=" + form);
            Assert.True(
                rules[0].Enabled == expectTrue,
                "K1R13_M2_F14 form=" + form + " expected Enabled=" + expectTrue + " got " + rules[0].Enabled);
        }
    }

    [Fact]
    public void k13_duplicate_display_name_not_accepted_as_keeper_set()
    {
        Console.WriteLine("K1R13_M2_K13_BODY_START");
        _output.WriteLine("K1R13_M2_K13_BODY_START");
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var server = desired.Single(r => r.Name == InternetFirewallCheckpointRuleNames.Server);
        var dup1 = server with { Name = Guid.NewGuid().ToString("D") };
        var dup2 = server with { Name = Guid.NewGuid().ToString("D") };
        var actual = desired.Where(r => r.Name != server.Name).Concat([dup1, dup2]).ToList();
        Console.WriteLine("K1R13_M2_K13_BEFORE_ASSERTS");
        _output.WriteLine("K1R13_M2_K13_BEFORE_ASSERTS");
        Assert.True(
            !InternetFirewallDriftCompare.SetsMatch(desired, actual),
            "K1R13_M2_K13 two same DisplayName must not match desired set");
    }

    [Fact]
    public void k18_remote_address_subset_and_superset_are_drift()
    {
        Console.WriteLine("K1R13_M2_K18_BODY_START");
        _output.WriteLine("K1R13_M2_K18_BODY_START");
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10", "203.0.113.11"], 5225, []);
        var server = desired.Single(r => r.Name == InternetFirewallCheckpointRuleNames.Server);
        var subset = desired.Select(r => r.Name == server.Name ? r with { RemoteAddress = "203.0.113.10" } : r).ToList();
        var superset = desired.Select(r => r.Name == server.Name ? r with { RemoteAddress = "203.0.113.10,203.0.113.11,203.0.113.12" } : r).ToList();
        Console.WriteLine("K1R13_M2_K18_BEFORE_ASSERTS");
        _output.WriteLine("K1R13_M2_K18_BEFORE_ASSERTS");
        Assert.True(!InternetFirewallDriftCompare.SetsMatch(desired, subset), "K1R13_M2_K18 subset is drift");
        Assert.True(!InternetFirewallDriftCompare.SetsMatch(desired, superset), "K1R13_M2_K18 superset is drift");
    }

    [Fact]
    public void r13_empty_repair_unreachable_when_rules_drift_plan_nonempty()
    {
        Console.WriteLine("K1R13_M2_R13_BODY_START");
        _output.WriteLine("K1R13_M2_R13_BODY_START");
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        Console.WriteLine("K1R13_M2_R13_BEFORE_ASSERTS");
        _output.WriteLine("K1R13_M2_R13_BEFORE_ASSERTS");
        // Lemma: !SetsMatch(desired, actual) => PlanRepair non-empty; empty-repair branch deleted.
        var cases = new List<(string id, IReadOnlyList<InternetFirewallOffRuleSnapshot> actual)>
        {
            ("missing", desired.Skip(1).ToList()),
            ("extra", desired.Append(desired[0] with { Name = "extra", DisplayName = "extra" }).ToList()),
            ("tamper", desired.Select(r => r.Name == InternetFirewallCheckpointRuleNames.Server ? r with { RemoteAddress = "Any" } : r).ToList()),
        };
        var d1 = desired[0] with { Name = Guid.NewGuid().ToString("D") };
        var d2 = desired[0] with { Name = Guid.NewGuid().ToString("D") };
        cases.Add(("dups", desired.Where(r => r.Name != desired[0].Name).Concat([d1, d2]).ToList()));
        foreach (var (id, actual) in cases)
        {
            Assert.False(InternetFirewallDriftCompare.SetsMatch(desired, actual), "K1R13_M2_R13 " + id);
            Assert.True(
                InternetFirewallDriftCompare.PlanRepair(desired, actual).Count > 0,
                "K1R13_M2_R13 " + id + " PlanRepair must be non-empty when SetsMatch is false");
        }
    }

    [Fact]
    public void r19_content_matching_legacy_guid_chosen_over_widened_sibling()
    {
        Console.WriteLine("K1R13_M2_R19_BODY_START");
        _output.WriteLine("K1R13_M2_R19_BODY_START");
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var server = desired.Single(r => r.Name == InternetFirewallCheckpointRuleNames.Server);
        var widened = server with { Name = Guid.NewGuid().ToString("D"), RemoteAddress = "Any" };
        var contentOk = server with { Name = Guid.NewGuid().ToString("D") };
        var actual = desired.Where(r => r.Name != server.Name).Concat([widened, contentOk]).ToList();
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, actual).ToList();
        Console.WriteLine("K1R13_M2_R19_BEFORE_ASSERTS");
        _output.WriteLine("K1R13_M2_R19_BEFORE_ASSERTS");
        Assert.True(
            !ops.Any(o => o.Kind == InternetFirewallDriftRepairOpKind.Add && o.Rule.Name == server.Name),
            "K1R13_M2_R19 must not Add duplicate stable rule when content-matching GUID exists");
        Assert.True(
            ops.Any(o => o.Kind == InternetFirewallDriftRepairOpKind.Remove && o.Rule.Name == widened.Name),
            "K1R13_M2_R19 must Remove the widened non-keeper");
        Assert.True(
            !ops.Any(o => o.Kind == InternetFirewallDriftRepairOpKind.Update && o.LegacyRuleNameToRemove == contentOk.Name),
            "K1R13_M2_R19 content-ok GUID keeper must not be Updated away");
    }
}
