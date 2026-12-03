using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text.Json;
using GameClub.Kiosk.Core.Guard;
using Xunit;

namespace GameClub.Kiosk.Core.Tests;

[Trait("Category", "PcInternetFirewall")]
public sealed class InternetFirewallDriftR6ProductTests
{
    private const string Group = InternetFirewallMergedOffScriptBuilder.GroupName;

    [Fact]
    public void drift_windows_readback_program_any_matches_desired_no_drift()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var windowsRules = desired.Select(ToWindowsCaptureRuleShape).ToList();
        var json = BuildCaptureJson(windowsRules, DefaultProfiles());
        Assert.True(InternetFirewallDriftCompare.TryParseCaptureJson(json, out var parsed, out var profiles));
        Assert.True(InternetFirewallDriftCompare.SetsMatch(desired, parsed));
        Assert.True(InternetFirewallOffProfileDrift.ProfilesMatchOffDesired(profiles));
    }

    [Theory]
    [InlineData("$(whoami)")]
    [InlineData("'; calc.exe")]
    [InlineData(@"C:\$Recycle.Bin\evil.exe")]
    [InlineData("mix' \"quotes")]
  public void drift_repair_script_literals_escape_injection_payloads(string payload)
    {
        var rule = new InternetFirewallOffRuleSnapshot(
            Name: InternetFirewallCheckpointRuleNames.Server,
            DisplayName: payload,
            Direction: "Outbound",
            Action: "Allow",
            Enabled: true,
            Profile: "Any",
            Program: null,
            Protocol: "TCP",
            LocalPort: null,
            RemotePort: "5225",
            RemoteAddress: payload,
            Group: Group);
        var ops = new[] { new InternetFirewallDriftRepairOp(InternetFirewallDriftRepairOpKind.Add, rule) };
        var script = string.Join('\n', InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptSteps(false, ops));
        Assert.Contains($"-DisplayName {InternetFirewallPowerShellLiteral.SingleQuoted(payload)}", script, StringComparison.Ordinal);
        Assert.Contains($"-RemoteAddress {InternetFirewallPowerShellLiteral.SingleQuoted(payload)}", script, StringComparison.Ordinal);
        Assert.DoesNotContain($"-DisplayName \"{payload}", script, StringComparison.Ordinal);
        Assert.DoesNotContain($"-RemoteAddress {payload} -", script, StringComparison.Ordinal);
    }

    [Fact]
    public void drift_capture_parse_fails_when_rule_enabled_missing()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var json = BuildCaptureJsonMissingRuleField(desired, "Enabled");
        Assert.False(InternetFirewallDriftCompare.TryParseCaptureJson(json, out _, out _));
        var runner = new FakeDriftRunner(_ => json, _ => ("", ""));
        var result = InternetFirewallOffDriftPass.Run(Group, ["203.0.113.10"], 5225, [], 30_000, runner);
        Assert.Equal(InternetFirewallDriftPassResultKind.Failed, result.Kind);
        Assert.Equal("apply_failed:drift_capture_parse", result.Outcome);
    }

    [Fact]
    public void drift_capture_parse_fails_when_display_name_missing()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var json = BuildCaptureJsonWithEmptyDisplayName(desired);
        Assert.False(InternetFirewallDriftCompare.TryParseCaptureJson(json, out _, out _));
    }

    [Fact]
    public void drift_off_pass_fails_on_unsafe_wildcard_remove_rule_name()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var rogue = desired[0] with { Name = "rogue*", DisplayName = "rogue", Group = Group };
        var actual = desired.Concat([rogue]).ToList();
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, actual);
        Assert.Contains(ops, o => o.Kind == InternetFirewallDriftRepairOpKind.Remove);
        var capture = BuildCaptureJson(actual, DefaultProfiles());
        var runner = new FakeDriftRunner(_ => capture, _ => ("drift_repair_ok\n", ""));
        var result = InternetFirewallOffDriftPass.Run(Group, ["203.0.113.10"], 5225, [], 30_000, runner);
        Assert.Equal(InternetFirewallDriftPassResultKind.Failed, result.Kind);
        Assert.Equal("apply_failed:drift_repair_unsafe_rule_name", result.Outcome);
    }

    [Fact]
    public void drift_capture_emits_program_any_for_programless_rules()
    {
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript();
        Assert.Contains("else { 'Any' }", script, StringComparison.Ordinal);
    }

    private static InternetFirewallOffRuleSnapshot ToWindowsCaptureRuleShape(InternetFirewallOffRuleSnapshot rule)
        => rule with
        {
            Program = string.IsNullOrWhiteSpace(rule.Program) ? "Any" : rule.Program,
            LocalPort = rule.LocalPort ?? (string.Equals(rule.Protocol, "UDP", StringComparison.OrdinalIgnoreCase) ? "68" : null),
            RemotePort = rule.RemotePort ?? (string.Equals(rule.Protocol, "UDP", StringComparison.OrdinalIgnoreCase) ? "67" : rule.RemotePort),
        };

    private static InternetFirewallOffProfileSnapshot[] DefaultProfiles()
        =>
        [
            new("Domain", true, "Block", "False"),
            new("Private", true, "Block", "False"),
            new("Public", true, "Block", "False"),
        ];

    private static string BuildCaptureJson(
        IReadOnlyList<InternetFirewallOffRuleSnapshot> rules,
        IReadOnlyList<InternetFirewallOffProfileSnapshot> profiles)
    {
        var ruleObjects = rules.Select(r => new
        {
            r.Name,
            r.DisplayName,
            r.Direction,
            r.Action,
            r.Enabled,
            r.Profile,
            Program = r.Program,
            r.Protocol,
            r.LocalPort,
            r.RemotePort,
            r.RemoteAddress,
            r.Group,
        });
        var profileObjects = profiles.Select(p => new
        {
            p.Name,
            p.Enabled,
            p.DefaultOutboundAction,
            p.AllowLocalFirewallRules,
        });
        return JsonSerializer.Serialize(new { rules = ruleObjects, profiles = profileObjects });
    }

    private static string BuildCaptureJsonMissingRuleField(
        IReadOnlyList<InternetFirewallOffRuleSnapshot> rules,
        string omitField)
    {
        using var stream = new MemoryStream();
        using var writer = new Utf8JsonWriter(stream);
        writer.WriteStartObject();
        writer.WriteStartArray("rules");
        foreach (var r in rules)
        {
            writer.WriteStartObject();
            void W(string n, string v)
            {
                if (!string.Equals(n, omitField, StringComparison.Ordinal))
                {
                    writer.WriteString(n, v);
                }
            }

            W("Name", r.Name);
            W("DisplayName", r.DisplayName);
            W("Direction", r.Direction);
            W("Action", r.Action);
            if (!string.Equals("Enabled", omitField, StringComparison.Ordinal))
            {
                writer.WriteBoolean("Enabled", r.Enabled);
            }

            W("Profile", r.Profile);
            W("Protocol", r.Protocol);
            W("RemoteAddress", r.RemoteAddress);
            W("Group", r.Group);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteStartArray("profiles");
        foreach (var p in DefaultProfiles())
        {
            writer.WriteStartObject();
            writer.WriteString("Name", p.Name);
            writer.WriteBoolean("Enabled", p.Enabled);
            writer.WriteString("DefaultOutboundAction", p.DefaultOutboundAction);
            writer.WriteString("AllowLocalFirewallRules", p.AllowLocalFirewallRules);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
        writer.Flush();
        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }

    private static string BuildCaptureJsonWithEmptyDisplayName(IReadOnlyList<InternetFirewallOffRuleSnapshot> rules)
    {
        var r = rules[0] with { DisplayName = "" };
        return BuildCaptureJson(rules.Select((x, i) => i == 0 ? r : x).ToList(), DefaultProfiles());
    }

    private sealed class FakeDriftRunner : IInternetFirewallDriftScriptRunner
    {
        private readonly Func<string, string> _capture;
        private readonly Func<string, (string, string)> _step;

        internal FakeDriftRunner(Func<string, string> capture, Func<string, (string, string)> step)
        {
            _capture = capture;
            _step = step;
        }

        public bool ValidateStepFitsCommandLine(string script) => true;

        public bool TryRunStep(string script, int budgetMs, string stepName, out string stdout, out string stderr)
        {
            if (stepName == "drift_capture")
            {
                stdout = _capture(script);
                stderr = "";
                return true;
            }

            (stdout, stderr) = _step(stepName);
            return true;
        }
    }
}