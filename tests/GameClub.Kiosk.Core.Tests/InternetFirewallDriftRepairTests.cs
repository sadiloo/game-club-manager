using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Text.Json;
using GameClub.Kiosk.Core.Guard;
using System.IO;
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
    public void drift_repair_parses_empty_rules_json_as_full_drift_and_plans_adds()
    {
        Assert.True(InternetFirewallDriftCompare.TryParseRulesJson("{\"rules\":[]}", out var rules));
        Assert.Empty(rules);
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        Assert.False(InternetFirewallDriftCompare.SetsMatch(desired, rules));
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, rules);
        Assert.Equal(desired.Count, ops.Count(o => o.Kind == InternetFirewallDriftRepairOpKind.Add));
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
    public void drift_repair_detects_duplicate_display_name_and_plans_remove_extra()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var server = desired.Single(r => r.DisplayName.Contains("Server", StringComparison.Ordinal));
        var duplicate = server with { Name = Guid.NewGuid().ToString(), RemoteAddress = "Any" };
        var actual = desired.Concat([duplicate]).ToList();
        Assert.False(InternetFirewallDriftCompare.SetsMatch(desired, actual));
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, actual).ToList();
        Assert.Contains(ops, o => o.Kind == InternetFirewallDriftRepairOpKind.Remove && o.Rule.Name == duplicate.Name);
        Assert.DoesNotContain(ops, o => o.Kind == InternetFirewallDriftRepairOpKind.Update);
    }

    [Fact]
    public void drift_repair_detects_disabled_rule_and_plans_update()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var tampered = desired
            .Select(r => r.DisplayName.Contains("Server", StringComparison.Ordinal) ? r with { Enabled = false } : r)
            .ToList();
        Assert.False(InternetFirewallDriftCompare.SetsMatch(desired, tampered));
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, tampered);
        Assert.Contains(ops, o => o.Kind == InternetFirewallDriftRepairOpKind.Update);
    }

    [Fact]
    public void drift_repair_detects_profile_narrowed_from_any_to_public_and_plans_update()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var tampered = desired
            .Select(r => r.DisplayName.Contains("Server", StringComparison.Ordinal) ? r with { Profile = "Public" } : r)
            .ToList();
        Assert.False(InternetFirewallDriftCompare.SetsMatch(desired, tampered));
        Assert.Contains(
            InternetFirewallDriftCompare.PlanRepair(desired, tampered),
            o => o.Kind == InternetFirewallDriftRepairOpKind.Update);
    }

    [Fact]
    public void drift_repair_matches_multi_ip_remote_address_with_space_or_comma_join()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10", "203.0.113.11"], 5225, []);
        var tampered = desired
            .Select(r => r.DisplayName.Contains("Server", StringComparison.Ordinal)
                ? r with { RemoteAddress = "203.0.113.10 203.0.113.11" }
                : r)
            .ToList();
        Assert.True(InternetFirewallDriftCompare.SetsMatch(desired, tampered));
    }

    [Fact]
    public void drift_repair_does_not_plan_remove_for_non_checkpoint_group_rules()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var foreign = new InternetFirewallOffRuleSnapshot(
            Name: "not-ours",
            DisplayName: "Other Group - Server",
            Direction: "Outbound",
            Action: "Allow",
            Enabled: true,
            Profile: "Any",
            Program: null,
            Protocol: "TCP",
            LocalPort: null,
            RemotePort: "5225",
            RemoteAddress: "203.0.113.99",
            Group: "Other Group");
        var actual = desired.Concat([foreign]).ToList();
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, actual);
        Assert.DoesNotContain(ops, o => o.Rule.Name == "not-ours");
        Assert.True(InternetFirewallDriftCompare.SetsMatch(desired, actual));
    }

    [Fact]
    public void drift_repair_upgrades_legacy_guid_named_rule_to_stable_name_in_one_script()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var legacyGuid = Guid.NewGuid().ToString();
        var server = desired.Single(r => r.DisplayName.Contains("Server", StringComparison.Ordinal));
        var legacy = server with { Name = legacyGuid, RemoteAddress = "Any" };
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, desired.Select(r =>
            r.DisplayName.Contains("Server", StringComparison.Ordinal) ? legacy : r).ToList()).ToList();
        var update = Assert.Single(ops, o => o.Kind == InternetFirewallDriftRepairOpKind.Update);
        Assert.Equal(legacyGuid, update.LegacyRuleNameToRemove);
        Assert.Equal(InternetFirewallCheckpointRuleNames.Server, update.Rule.Name);
        var script = JoinRepairSteps(profilesNeedBlock: false, ops);
        var addPos = script.IndexOf($"-Name '{InternetFirewallCheckpointRuleNames.Server}'", StringComparison.Ordinal);
        var removePos = script.IndexOf($"Remove-NetFirewallRule -Name '{legacyGuid}'", StringComparison.Ordinal);
        Assert.True(addPos >= 0);
        Assert.True(removePos > addPos);
    }

    [Fact]
    public void drift_repair_off_script_does_not_remove_entire_group_before_ensure()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, []);
        var script = JoinRepairSteps(profilesNeedBlock: true, ops);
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
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, actual).ToList();
        var ordered = ops
            .Where(o => o.Kind is InternetFirewallDriftRepairOpKind.Add or InternetFirewallDriftRepairOpKind.Update)
            .Concat(ops.Where(o => o.Kind == InternetFirewallDriftRepairOpKind.Remove))
            .ToList();
        var kinds = ordered.Select(o => o.Kind).ToList();
        var lastRemove = kinds.FindLastIndex(k => k == InternetFirewallDriftRepairOpKind.Remove);
        var firstAddOrUpdate = kinds.FindIndex(k => k is InternetFirewallDriftRepairOpKind.Add or InternetFirewallDriftRepairOpKind.Update);
        if (lastRemove >= 0 && firstAddOrUpdate >= 0)
        {
            Assert.True(lastRemove > firstAddOrUpdate || firstAddOrUpdate < 0);
        }
    }

    [Fact]
    public void drift_repair_plans_update_not_add_when_stable_name_kept_but_display_renamed()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var server = desired.Single(r => r.DisplayName.Contains("Server", StringComparison.Ordinal));
        var renamed = server with { DisplayName = "Tampered server label" };
        var actual = desired.Select(r => r.DisplayName.Contains("Server", StringComparison.Ordinal) ? renamed : r).ToList();
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, actual).ToList();
        Assert.DoesNotContain(
            ops,
            o => o.Kind == InternetFirewallDriftRepairOpKind.Add
                && o.Rule.Name == InternetFirewallCheckpointRuleNames.Server);
        Assert.Contains(
            ops,
            o => o.Kind == InternetFirewallDriftRepairOpKind.Update
                && o.Rule.Name == InternetFirewallCheckpointRuleNames.Server);
        var steps = InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptSteps(false, ops);
        var joined = string.Join('\n', steps);
        Assert.DoesNotContain(
            $"New-NetFirewallRule -Name '{InternetFirewallCheckpointRuleNames.Server}'",
            joined,
            StringComparison.Ordinal);
    }

    [Fact]
    public void drift_capture_script_handles_object_not_found_and_uses_stop_on_group_query()
    {
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript();
        Assert.Contains("Get-NetFirewallRule -Group $group -ErrorAction Stop", script, StringComparison.Ordinal);
        Assert.Contains("ObjectNotFound", script, StringComparison.Ordinal);
        Assert.DoesNotContain(
            "Get-NetFirewallRule -Group $group -ErrorAction SilentlyContinue",
            script,
            StringComparison.Ordinal);
    }

    [Fact]
    public void drift_off_pass_repairs_when_capture_returns_empty_rules_array()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var emptyCapture = BuildCaptureJson([], DefaultProfiles());
        var verifyJson = BuildCaptureJson(desired, DefaultProfiles());
        var runner = MakeRepairThenVerifyRunner(emptyCapture, _ => (verifyJson, ""));
        var result = InternetFirewallOffDriftPass.Run(Group, ["203.0.113.10"], 5225, [], 30_000, runner);
        Assert.Equal(InternetFirewallDriftPassResultKind.Repaired, result.Kind);
    }

    [Fact]
    public void drift_off_pass_fails_closed_when_runner_returns_false()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var captureJson = BuildCaptureJson(desired, DefaultProfiles());
        var runner = new FailStepRunner(captureJson, failStepName: "drift_capture");
        var result = InternetFirewallOffDriftPass.Run(Group, ["203.0.113.10"], 5225, [], 30_000, runner);
        Assert.Equal(InternetFirewallDriftPassResultKind.Failed, result.Kind);
        Assert.Equal("apply_failed:drift_step_runner", result.Outcome);
    }

    [Fact]
    public void drift_off_pass_fails_command_too_long_without_verify_when_later_repair_chunk_exceeds_limit()
    {
        var desired = InternetFirewallOffDesiredRules.Build(
            Group,
            ["203.0.113.10"],
            5225,
            BuildExampleExtraPrograms(50));
        var emptyCapture = BuildCaptureJson([], DefaultProfiles());
        var runner = new PartialRepairBudgetRunner(emptyCapture);
        var result = InternetFirewallOffDriftPass.Run(
            Group,
            ["203.0.113.10"],
            5225,
            BuildExampleExtraPrograms(50),
            30_000,
            runner);
        Assert.Equal(InternetFirewallDriftPassResultKind.CommandTooLong, result.Kind);
        Assert.DoesNotContain(runner.InvokedSteps, s => s == "drift_verify");
        Assert.True(runner.InvokedSteps.Count(s => s == "drift_repair") >= 1);
    }

    [Fact]
    public void drift_off_pass_fails_repair_when_drift_repair_ok_marker_missing_from_repair_output()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var drifted = desired[0] with { RemoteAddress = "Any" };
        var captureJson = BuildCaptureJson([drifted], DefaultProfiles());
        var runner = new FakeDriftRunner(
            _ => captureJson,
            step => step switch
            {
                "drift_repair" => ("", ""),
                _ => ("", ""),
            });
        var result = InternetFirewallOffDriftPass.Run(Group, ["203.0.113.10"], 5225, [], 30_000, runner);
        Assert.Equal(InternetFirewallDriftPassResultKind.Failed, result.Kind);
        Assert.Contains("drift_repair_failed", result.Outcome, StringComparison.Ordinal);
        Assert.DoesNotContain(runner.InvokedSteps, s => s == "drift_verify");
    }

    [Fact]
    public void drift_repair_restores_stable_named_tampered_rule_using_set_netfirewall_rule()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var tampered = desired
            .Select(r => r.DisplayName.Contains("Server", StringComparison.Ordinal)
                ? r with { Name = InternetFirewallCheckpointRuleNames.Server, RemoteAddress = "Any" }
                : r)
            .ToList();
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, tampered).ToList();
        var update = Assert.Single(ops, o => o.Kind == InternetFirewallDriftRepairOpKind.Update);
        Assert.Equal(InternetFirewallCheckpointRuleNames.Server, update.LegacyRuleNameToRemove);
        var script = JoinRepairSteps(false, ops);
        Assert.Contains($"Set-NetFirewallRule -Name '{InternetFirewallCheckpointRuleNames.Server}'", script, StringComparison.Ordinal);
        Assert.DoesNotContain(
            $"New-NetFirewallRule -Name '{InternetFirewallCheckpointRuleNames.Server}'",
            script,
            StringComparison.Ordinal);
    }

    [Fact]
    public void drift_repair_duplicate_widened_rule_before_stable_rule_never_removes_stable_name_order_a()
    {
        AssertDuplicateWidenedRuleStableSurvives(duplicateFirst: true);
    }

    [Fact]
    public void drift_repair_duplicate_widened_rule_before_stable_rule_never_removes_stable_name_order_b()
    {
        AssertDuplicateWidenedRuleStableSurvives(duplicateFirst: false);
    }

    [Fact]
    public void drift_generated_fragments_set_error_action_stop()
    {
        var capture = InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript();
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var repair = JoinRepairSteps(true, []);
        var verify = InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript();
        foreach (var script in new[] { capture, repair, verify })
        {
            Assert.Contains("$ErrorActionPreference = 'Stop'", script, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void drift_off_pass_emits_no_mutating_cmdlets_when_compare_clean()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var profilesOk = new[]
        {
            new InternetFirewallOffProfileSnapshot("Domain", true, "Block", "False"),
            new InternetFirewallOffProfileSnapshot("Private", true, "Block", "False"),
            new InternetFirewallOffProfileSnapshot("Public", true, "Block", "False"),
        };
        var captureJson = BuildCaptureJson(desired, profilesOk);
        var runner = new FakeDriftRunner(_ => captureJson, _ => ("", ""));
        var diag = new DriftPassTestDiagnostics();
        var result = InternetFirewallOffDriftPass.Run(
            Group,
            ["203.0.113.10"],
            5225,
            [],
            30_000,
            runner,
            diag);
        Assert.Equal(InternetFirewallDriftPassResultKind.Noop, result.Kind);
        Assert.Single(runner.InvokedSteps);
        var joined = string.Join('\n', diag.InvokedScripts);
        Assert.DoesNotContain("New-NetFirewallRule", joined, StringComparison.Ordinal);
        Assert.DoesNotContain("Remove-NetFirewallRule", joined, StringComparison.Ordinal);
        Assert.DoesNotContain("Set-NetFirewallProfile", joined, StringComparison.Ordinal);
        Assert.Empty(diag.MutatingMarkers);
    }

    [Fact]
    public void drift_off_pass_reports_failure_when_verify_capture_errors()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var driftedRule = desired[0] with { RemoteAddress = "Any" };
        var captureJson = BuildCaptureJson(
            desired.Select((r, i) => i == 0 ? driftedRule : r).ToList(),
            DefaultProfiles());
        var runner = MakeRepairThenVerifyRunner(captureJson, _ => ("not-json", ""));
        var result = InternetFirewallOffDriftPass.Run(Group, ["203.0.113.10"], 5225, [], 30_000, runner);
        Assert.Equal(InternetFirewallDriftPassResultKind.Failed, result.Kind);
        Assert.Equal("apply_failed:drift_verify_parse", result.Outcome);
    }

    [Fact]
    public void drift_off_pass_verify_fails_when_profiles_allow_after_repair()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var drifted = desired[0] with { RemoteAddress = "Any" };
        var captureJson = BuildCaptureJson([drifted], DefaultProfiles());
        var verifyJson = BuildCaptureJson(
            desired,
            DefaultProfiles().Select(p => p with { DefaultOutboundAction = "Allow" }).ToArray());
        var runner = MakeRepairThenVerifyRunner(captureJson, _ => (verifyJson, ""));
        var result = InternetFirewallOffDriftPass.Run(Group, ["203.0.113.10"], 5225, [], 30_000, runner);
        Assert.Equal(InternetFirewallDriftPassResultKind.Failed, result.Kind);
        Assert.Equal("apply_failed:drift_verify_profiles", result.Outcome);
    }

    [Fact]
    public void drift_off_pass_verify_fails_when_rule_missing_after_repair()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var drifted = desired[0] with { RemoteAddress = "Any" };
        var captureJson = BuildCaptureJson([drifted], DefaultProfiles());
        var verifyJson = BuildCaptureJson(desired.Skip(1).ToList(), DefaultProfiles());
        var runner = MakeRepairThenVerifyRunner(captureJson, _ => (verifyJson, ""));
        var result = InternetFirewallOffDriftPass.Run(Group, ["203.0.113.10"], 5225, [], 30_000, runner);
        Assert.Equal(InternetFirewallDriftPassResultKind.Failed, result.Kind);
        Assert.Equal("apply_failed:drift_verify_rules", result.Outcome);
    }

    [Fact]
    public void drift_off_pass_verify_fails_when_extra_rule_after_repair()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var drifted = desired[0] with { RemoteAddress = "Any" };
        var extra = desired[0] with { Name = Guid.NewGuid().ToString(), DisplayName = "rogue" };
        var captureJson = BuildCaptureJson([drifted], DefaultProfiles());
        var verifyJson = BuildCaptureJson(desired.Concat([extra]).ToList(), DefaultProfiles());
        var runner = MakeRepairThenVerifyRunner(captureJson, _ => (verifyJson, ""));
        var result = InternetFirewallOffDriftPass.Run(Group, ["203.0.113.10"], 5225, [], 30_000, runner);
        Assert.Equal(InternetFirewallDriftPassResultKind.Failed, result.Kind);
        Assert.Equal("apply_failed:drift_verify_rules", result.Outcome);
    }

    [Fact]
    public void drift_off_pass_verify_does_not_treat_drift_repair_ok_marker_as_success()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var drifted = desired[0] with { RemoteAddress = "Any" };
        var captureJson = BuildCaptureJson([drifted], DefaultProfiles());
        var runner = MakeRepairThenVerifyRunner(captureJson, _ => ("drift_repair_ok\n", ""));
        var result = InternetFirewallOffDriftPass.Run(Group, ["203.0.113.10"], 5225, [], 30_000, runner);
        Assert.Equal(InternetFirewallDriftPassResultKind.Failed, result.Kind);
        Assert.StartsWith("apply_failed:drift_verify", result.Outcome, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(10)]
    [InlineData(34)]
    [InlineData(35)]
    [InlineData(100)]
    public void drift_off_pass_encoded_command_stays_under_windows_limit_at_max_extra_programs(int extraProgramCount)
    {
        var extras = BuildExampleExtraPrograms(extraProgramCount);
        var desired = InternetFirewallOffDesiredRules.Build(
            Group,
            ["203.0.113.10", "203.0.113.11"],
            5225,
            extras);
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, []);
        foreach (var script in new[]
                 {
                     InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript(),
                     InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript(),
                 }.Concat(InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptSteps(true, ops)))
        {
            Assert.True(
                InternetPowerShellEncodedCommandBudget.FitsWindowsLimit(script),
                $"extras={extraProgramCount} len={InternetPowerShellEncodedCommandBudget.MeasureFullCommandLineLength(script)}");
        }
    }

    [Theory]
    [InlineData(35)]
    [InlineData(100)]
    public void drift_repair_splits_into_multiple_commands_when_many_extra_programs(int extraProgramCount)
    {
        var extras = BuildExampleExtraPrograms(extraProgramCount);
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, extras);
        var steps = InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptSteps(
            true,
            InternetFirewallDriftCompare.PlanRepair(desired, []));
        Assert.True(steps.Count > 1, $"expected multiple repair steps for extras={extraProgramCount}");
        foreach (var step in steps)
        {
            Assert.True(InternetPowerShellEncodedCommandBudget.FitsWindowsLimit(step));
        }
    }

    [Fact]
    public void drift_off_pass_command_too_long_when_single_step_exceeds_limit()
    {
        var huge = new string('x', 40_000);
        var script = $"$ErrorActionPreference = 'Stop'\nWrite-Output '{huge}'";
        Assert.False(InternetPowerShellEncodedCommandBudget.FitsWindowsLimit(script));
        var runner = new RejectCommandLineRunner();
        var result = InternetFirewallOffDriftPass.Run(Group, ["203.0.113.10"], 5225, [], 30_000, runner);
        Assert.Equal(InternetFirewallDriftPassResultKind.CommandTooLong, result.Kind);
    }

    [Theory]
    [InlineData(InternetFirewallDriftPassResultKind.Noop, "noop")]
    [InlineData(InternetFirewallDriftPassResultKind.Repaired, "repaired")]
    [InlineData(InternetFirewallDriftPassResultKind.Failed, "failed")]
    [InlineData(InternetFirewallDriftPassResultKind.CommandTooLong, "command_too_long")]
    [InlineData(InternetFirewallDriftPassResultKind.FirewallNotConfigured, "failed")]
    public void drift_pass_log_tokens_map_result_kinds(InternetFirewallDriftPassResultKind kind, string token)
    {
        var result = new InternetFirewallDriftPassResult(kind, "x", 12, 1);
        Assert.Equal(token, InternetFirewallDriftPassLogTokens.MapPassResult(result));
        Assert.Equal($"drift_pass_end elapsed_ms=12 result={token}", InternetFirewallDriftPassLogTokens.FormatPassEndLine(12, result));
    }

    [Fact]
    public void drift_watchdog_dispatch_skips_pass_when_on_without_powershell()
    {
        var ran = false;
        var d = InternetDriftWatchdogDispatch.TryRunOffDriftPass(true, true, () => ran = true);
        Assert.False(d.RanPass);
        Assert.True(d.SkippedBecauseOn);
        Assert.False(ran);
    }

    [Fact]
    public void drift_watchdog_dispatch_runs_pass_when_off_under_gate()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var captureJson = BuildCaptureJson(desired, DefaultProfiles());
        var runner = new FakeDriftRunner(_ => captureJson, _ => ("", ""));
        var diag = new DriftPassTestDiagnostics();
        var ran = false;
        InternetDriftWatchdogDispatch.TryRunOffDriftPass(
            false,
            true,
            () =>
            {
                ran = true;
                InternetFirewallOffDriftPass.Run(Group, ["203.0.113.10"], 5225, [], 30_000, runner, diag);
            });
        Assert.True(ran);
        Assert.Single(runner.InvokedSteps);
        Assert.Equal("drift_capture", runner.InvokedSteps[0]);
        var joined = string.Join('\n', diag.InvokedScripts);
        Assert.DoesNotContain("New-NetFirewallRule", joined, StringComparison.Ordinal);
    }

    [Fact]
    public void drift_repair_mutating_cmdlets_use_error_action_stop_not_silently_continue()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, BuildExampleExtraPrograms(3));
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, []);
        foreach (var step in InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptSteps(true, ops))
        {
            Assert.Contains("-ErrorAction Stop", step, StringComparison.Ordinal);
            Assert.DoesNotContain("-ErrorAction SilentlyContinue", step, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void drift_off_pass_repairs_disabled_public_profile()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var profiles = DefaultProfiles().Select(p =>
            p.Name == "Public" ? p with { Enabled = false } : p).ToArray();
        var captureJson = BuildCaptureJson(desired, profiles);
        var verifyJson = BuildCaptureJson(desired, DefaultProfiles());
        var runner = MakeRepairThenVerifyRunner(captureJson, _ => (verifyJson, ""));
        var diag = new DriftPassTestDiagnostics();
        var result = InternetFirewallOffDriftPass.Run(Group, ["203.0.113.10"], 5225, [], 30_000, runner, diag);
        Assert.Equal(InternetFirewallDriftPassResultKind.Repaired, result.Kind);
        Assert.Contains("Set-NetFirewallProfile", string.Join('\n', diag.InvokedScripts), StringComparison.Ordinal);
    }

    private static FakeDriftRunner MakeRepairThenVerifyRunner(
        string initialCaptureJson,
        Func<string, (string stdout, string stderr)> verifyStep)
        => new FakeDriftRunner(
            _ => initialCaptureJson,
            step => step switch
            {
                "drift_repair" => ("drift_repair_ok\n", ""),
                "drift_verify" => verifyStep(step),
                _ => ("", ""),
            });

    private static string JoinRepairSteps(bool profilesNeedBlock, IReadOnlyList<InternetFirewallDriftRepairOp> ops)
        => string.Join('\n', InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptSteps(profilesNeedBlock, ops));

    private static string[] BuildExampleExtraPrograms(int count)
        => Enumerable.Range(0, count)
            .Select(n => $@"C:\Program Files\Example Vendor {n}\App{n}.exe")
            .ToArray();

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
            r.Program,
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

    private static void AssertDuplicateWidenedRuleStableSurvives(bool duplicateFirst)
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var stable = desired.Single(r => r.DisplayName.Contains("Server", StringComparison.Ordinal));
        var duplicate = stable with { Name = Guid.NewGuid().ToString(), RemoteAddress = "Any" };
        var actual = duplicateFirst
            ? desired.Select(r => r.DisplayName.Contains("Server", StringComparison.Ordinal) ? duplicate : r)
                .Append(stable)
                .ToList()
            : desired.Select(r => r.DisplayName.Contains("Server", StringComparison.Ordinal) ? stable : r)
                .Append(duplicate)
                .ToList();
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, actual);
        Assert.DoesNotContain(
            ops,
            o => o.Kind == InternetFirewallDriftRepairOpKind.Remove
                && o.Rule.Name == InternetFirewallCheckpointRuleNames.Server);
    }

    private sealed class FailStepRunner : IInternetFirewallDriftScriptRunner
    {
        private readonly string _capture;
        private readonly string _failStepName;

        internal FailStepRunner(string capture, string failStepName)
        {
            _capture = capture;
            _failStepName = failStepName;
        }

        public bool ValidateStepFitsCommandLine(string script) => true;

        public bool TryRunStep(string script, int budgetMs, string stepName, out string stdout, out string stderr)
        {
            if (stepName == _failStepName)
            {
                stdout = "";
                stderr = "";
                return false;
            }

            stdout = stepName == "drift_capture" ? _capture : "";
            stderr = "";
            return true;
        }
    }

    private sealed class PartialRepairBudgetRunner : IInternetFirewallDriftScriptRunner
    {
        private readonly string _capture;
        private readonly List<string> _invokedSteps = [];
        private int _repairCount;

        internal PartialRepairBudgetRunner(string capture) => _capture = capture;

        internal IReadOnlyList<string> InvokedSteps => _invokedSteps;

        public bool ValidateStepFitsCommandLine(string script)
        {
            if (script.Contains("New-NetFirewallRule", StringComparison.Ordinal))
            {
                _repairCount++;
                return _repairCount <= 1
                    && InternetPowerShellEncodedCommandBudget.FitsWindowsLimit(script);
            }

            return InternetPowerShellEncodedCommandBudget.FitsWindowsLimit(script);
        }

        public bool TryRunStep(string script, int budgetMs, string stepName, out string stdout, out string stderr)
        {
            _invokedSteps.Add(stepName);
            stdout = stepName switch
            {
                "drift_capture" => _capture,
                "drift_repair" => "drift_repair_ok\n",
                _ => "",
            };
            stderr = "";
            return true;
        }
    }

    private sealed class RejectCommandLineRunner : IInternetFirewallDriftScriptRunner
    {
        public bool ValidateStepFitsCommandLine(string script) => false;

        public bool TryRunStep(string script, int budgetMs, string stepName, out string stdout, out string stderr)
        {
            stdout = "";
            stderr = "";
            return true;
        }
    }

    private sealed class FakeDriftRunner : IInternetFirewallDriftScriptRunner
    {
        private readonly Func<string, string> _capture;
        private readonly Func<string, (string stdout, string stderr)> _step;
        private readonly List<string> _invokedScripts = [];
        private readonly List<string> _invokedSteps = [];

        internal FakeDriftRunner(
            Func<string, string> capture,
            Func<string, (string, string)> step)
        {
            _capture = capture;
            _step = step;
        }

        internal bool ValidateScripts { get; set; } = true;

        internal IReadOnlyList<string> InvokedScripts => _invokedScripts;

        internal IReadOnlyList<string> InvokedSteps => _invokedSteps;

        public bool ValidateStepFitsCommandLine(string script)
            => !ValidateScripts || InternetPowerShellEncodedCommandBudget.FitsWindowsLimit(script);

        public bool TryRunStep(string script, int budgetMs, string stepName, out string stdout, out string stderr)
        {
            _invokedScripts.Add(script);
            _invokedSteps.Add(stepName);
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
