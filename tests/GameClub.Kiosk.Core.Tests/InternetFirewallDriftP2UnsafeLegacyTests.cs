using System;
using System.Collections.Generic;
using System.Linq;
using GameClub.Kiosk.Core.Guard;
using Xunit;
using Xunit.Abstractions;

namespace GameClub.Kiosk.Core.Tests;

[Trait("Category", "PcInternetFirewall")]
public sealed class InternetFirewallDriftP2UnsafeLegacyTests
{
    private const string Group = InternetFirewallMergedOffScriptBuilder.GroupName;
    private readonly ITestOutputHelper _output;

    public InternetFirewallDriftP2UnsafeLegacyTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void drift_pass_unsafe_legacy_update_name_fails_closed_without_throw()
    {
        Console.WriteLine("K1R13_P2_UNSAFE_LEGACY_BODY_START");
        _output.WriteLine("K1R13_P2_UNSAFE_LEGACY_BODY_START");
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var server = desired.Single(r => r.Name == InternetFirewallCheckpointRuleNames.Server);
        var unsafeLegacy = server with { Name = "evil*name", RemoteAddress = "Any" };
        var actual = desired.Select(r => r.Name == server.Name ? unsafeLegacy : r).ToList();
        var capture = BuildCapture(actual);
        var runner = new RecordingRunner(capture);
        Console.WriteLine("K1R13_P2_UNSAFE_LEGACY_BEFORE_ASSERTS");
        _output.WriteLine("K1R13_P2_UNSAFE_LEGACY_BEFORE_ASSERTS");

        InternetFirewallDriftPassResult? result = null;
        var threw = false;
        try
        {
            result = InternetFirewallOffDriftPass.Run(Group, ["203.0.113.10"], 5225, [], 60_000, runner);
        }
        catch (Exception)
        {
            threw = true;
        }

        Assert.False(threw, "K1R13_P2_NO_THROW Run must not throw for unsafe legacy name");
        Assert.NotNull(result);
        Assert.True(
            result!.Kind == InternetFirewallDriftPassResultKind.Failed
            && result.Outcome == "apply_failed:drift_repair_unsafe_rule_name",
            "K1R13_P2_UNSAFE_LEGACY expected Failed/apply_failed:drift_repair_unsafe_rule_name got "
            + result.Kind + "/" + result.Outcome);
        Assert.True(
            runner.RepairStepCount == 0,
            "K1R13_P2_NO_REPAIR_STEP repair steps invoked=" + runner.RepairStepCount);
        Assert.True(runner.CaptureStepCount >= 1, "capture still runs before plan");
    }

    [Fact]
    public void drift_pass_runner_exception_becomes_failed_outcome_not_throw()
    {
        Console.WriteLine("K1R13_P2_NO_THROW_BODY_START");
        _output.WriteLine("K1R13_P2_NO_THROW_BODY_START");
        var runner = new ThrowingRunner();
        Console.WriteLine("K1R13_P2_NO_THROW_BEFORE_ASSERTS");
        _output.WriteLine("K1R13_P2_NO_THROW_BEFORE_ASSERTS");
        InternetFirewallDriftPassResult? result = null;
        Exception? caught = null;
        try
        {
            result = InternetFirewallOffDriftPass.Run(Group, ["203.0.113.10"], 5225, [], 60_000, runner);
        }
        catch (Exception ex)
        {
            caught = ex;
        }

        Assert.True(caught is null, "K1R13_P2_NO_THROW Run must not throw: " + caught?.GetType().FullName);
        Assert.NotNull(result);
        Assert.True(
            result!.Kind == InternetFirewallDriftPassResultKind.Failed
            && result.Outcome == "apply_failed:drift_pass_exception",
            "K1R13_P2_NO_THROW expected apply_failed:drift_pass_exception got " + result.Kind + "/" + result.Outcome);
    }

    [Theory]
    [InlineData("apply_failed:drift_repair_unsafe_rule_name", true)]
    [InlineData("apply_failed:drift_pass_exception", true)]
    [InlineData("noop", false)]
    [InlineData("repaired", false)]
    [InlineData("command_too_long", false)]
    [InlineData("apply_failed:drift_repair_failed", false)]
    [InlineData("apply_failed:drift_capture_parse", false)]
    public void drift_fallback_policy_requires_full_reassert_only_for_two_outcomes(string outcome, bool expected)
    {
        Console.WriteLine("K1R13_P2_POLICY_" + outcome + "_BODY_START");
        _output.WriteLine("K1R13_P2_POLICY_" + outcome + "_BODY_START");
        var kind = outcome switch
        {
            "noop" => InternetFirewallDriftPassResultKind.Noop,
            "repaired" => InternetFirewallDriftPassResultKind.Repaired,
            "command_too_long" => InternetFirewallDriftPassResultKind.CommandTooLong,
            _ => InternetFirewallDriftPassResultKind.Failed,
        };
        var result = new InternetFirewallDriftPassResult(kind, outcome, 1, 0);
        Console.WriteLine("K1R13_P2_POLICY_" + outcome + "_BEFORE_ASSERTS");
        _output.WriteLine("K1R13_P2_POLICY_" + outcome + "_BEFORE_ASSERTS");
        Assert.True(
            InternetFirewallDriftFallbackPolicy.RequiresFullReassert(result) == expected,
            "K1R13_P2_POLICY_" + outcome + " expected=" + expected);
    }

    private static string BuildCapture(IReadOnlyList<InternetFirewallOffRuleSnapshot> rules)
    {
        var ruleObjs = rules.Select(r => new Dictionary<string, object?>
        {
            ["Name"] = r.Name,
            ["DisplayName"] = r.DisplayName,
            ["Direction"] = r.Direction,
            ["Action"] = r.Action,
            ["Enabled"] = r.Enabled,
            ["Profile"] = r.Profile,
            ["Group"] = r.Group,
            ["Program"] = string.IsNullOrWhiteSpace(r.Program) ? "Any" : r.Program,
            ["Protocol"] = r.Protocol,
            ["LocalPort"] = r.LocalPort ?? "Any",
            ["RemotePort"] = r.RemotePort ?? "Any",
            ["RemoteAddress"] = r.RemoteAddress,
        }).ToList();
        var profiles = new[] { "Domain", "Private", "Public" }.Select(n => new Dictionary<string, object?>
        {
            ["Name"] = n,
            ["Enabled"] = true,
            ["DefaultOutboundAction"] = "Block",
            ["AllowLocalFirewallRules"] = "False",
        }).ToList();
        return System.Text.Json.JsonSerializer.Serialize(new { rules = ruleObjs, profiles });
    }

    private sealed class RecordingRunner : IInternetFirewallDriftScriptRunner
    {
        private readonly string _capture;
        public int CaptureStepCount { get; private set; }
        public int RepairStepCount { get; private set; }

        public RecordingRunner(string capture) => _capture = capture;

        public bool ValidateStepFitsCommandLine(string script) => true;

        public bool TryRunStep(string script, int budgetMs, string stepName, out string stdout, out string stderr)
        {
            stderr = "";
            if (script.Contains("ConvertTo-Json", StringComparison.Ordinal)
                && !script.Contains("drift_repair_ok", StringComparison.Ordinal))
            {
                CaptureStepCount++;
                stdout = _capture;
                return true;
            }

            RepairStepCount++;
            stdout = "drift_repair_ok";
            return true;
        }
    }

    private sealed class ThrowingRunner : IInternetFirewallDriftScriptRunner
    {
        public bool ValidateStepFitsCommandLine(string script) => true;

        public bool TryRunStep(string script, int budgetMs, string stepName, out string stdout, out string stderr)
        {
            throw new InvalidOperationException("simulated runner boom");
        }
    }
}
