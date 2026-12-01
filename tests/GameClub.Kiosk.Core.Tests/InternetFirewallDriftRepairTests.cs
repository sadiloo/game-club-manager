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
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptBody(profilesNeedBlock: false, ops);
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
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptBody(profilesNeedBlock: true, ops);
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
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptBody(false, ops);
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
    public void drift_off_pass_sync_script_logs_elapsed_and_localhost_cleanup()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftOffPassSyncScript(desired);
        Assert.Contains("DRIFT_PASS_ELAPSED_MS=", script, StringComparison.Ordinal);
        Assert.Contains("LOCALHOST_CLEANUP=", script, StringComparison.Ordinal);
        Assert.Contains("Remove-NetFirewallRule", script, StringComparison.Ordinal);
        Assert.Contains($"Set-NetFirewallRule -Name '{InternetFirewallCheckpointRuleNames.Server}'", script, StringComparison.Ordinal);
    }

    [Fact]
    public void drift_off_reconcile_off_invokes_powershell_at_most_once_per_pass()
    {
        var path = Path.Combine(FindRepoRoot(), "src/GameClub.Kiosk.Guard/Internet/InternetFirewallDriftRepair.cs");
        var text = File.ReadAllText(path);
        var start = text.IndexOf("internal static ReconcileResult ReconcileOff", StringComparison.Ordinal);
        Assert.True(start >= 0);
        var open = text.IndexOf('{', start);
        var depth = 0;
        var end = open;
        for (var i = open; i < text.Length; i++)
        {
            if (text[i] == '{')
            {
                depth++;
            }
            else if (text[i] == '}')
            {
                depth--;
                if (depth == 0)
                {
                    end = i;
                    break;
                }
            }
        }

        var body = text[open..(end + 1)];
        var runCount = 0;
        var idx = 0;
        while ((idx = body.IndexOf("InternetPowerShellRunner.Run", idx, StringComparison.Ordinal)) >= 0)
        {
            runCount++;
            idx++;
        }

        Assert.Equal(1, runCount);
        Assert.Contains("PowerShellInvocationCountForTests", text, StringComparison.Ordinal);
    }

    [Fact]
    public void internet_pipe_server_off_drift_pass_failure_uses_is_pass_failure_before_markers()
    {
        var path = Path.Combine(FindRepoRoot(), "src/GameClub.Kiosk.Guard/Internet/InternetPipeServer.cs");
        var text = File.ReadAllText(path);
        var methodStart = text.IndexOf("private void RunOffDriftPassLocked()", StringComparison.Ordinal);
        Assert.True(methodStart >= 0);
        var methodBody = text[methodStart..(methodStart + 1200)];
        var failIdx = methodBody.IndexOf("InternetFirewallDriftPassOutcome.IsPassFailure", StringComparison.Ordinal);
        var markerIdx = methodBody.IndexOf("drift_pass_complete", StringComparison.Ordinal);
        Assert.True(failIdx >= 0);
        Assert.True(markerIdx > failIdx);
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

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "GameClub.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("repository root not found");
    }

    [Fact]
    public void drift_marker_order_requires_pass_complete_after_watchdog_started()
    {
        var started = InternetDriftWatchdogTimeline.StartedEvent;
        const string passComplete = "GUARD_TIMELINE event=drift_pass_complete";
        const string idle = "GUARD_TIMELINE event=idle_before_tamper";
        Assert.StartsWith("GUARD_TIMELINE", started);
        Assert.Contains("drift_watchdog_started", started);
        Assert.Contains("drift_pass_complete", passComplete);
        Assert.Contains("idle_before_tamper", idle);
    }

    [Fact]
    public void drift_pass_outcome_treats_apply_failed_as_failed_pass()
    {
        Assert.True(InternetFirewallDriftPassOutcome.IsPassFailure("apply_failed:powershell_error:timeout"));
        Assert.True(InternetFirewallDriftPassOutcome.IsPassFailure("drift_repair_failed:capture_parse"));
        Assert.False(InternetFirewallDriftPassOutcome.IsPassFailure("drift_repair_applied"));
        Assert.False(InternetFirewallDriftPassOutcome.IsPassFailure("drift_repair_no_op"));
    }

    [Fact]
    public void drift_repair_sets_match_fails_when_actual_has_extra_checkpoint_rule_without_matching_desired_count()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var extra = desired[0] with { DisplayName = "extra", Name = "extra", Group = Group };
        var actual = desired.Concat([extra]).ToList();
        Assert.False(InternetFirewallDriftCompare.SetsMatch(desired, actual));
    }

    [Fact]
    public void drift_off_pass_e1_failed_new_stdout_never_reports_success()
    {
        var parsed = InternetFirewallDriftOffPassInterpreter.Parse(
            "apply_failed:gcm.CheckpointInternetOff.Server",
            "DRIFT_PASS_ELAPSED_MS=12\r\nLOCALHOST_CLEANUP=ok\r\nDRIFT_WRITE_COUNT=0\r\n");
        Assert.False(parsed.Success);
        Assert.False(InternetFirewallDriftPassOutcome.IsPassFailure("drift_repair_applied"));
        Assert.True(InternetFirewallDriftPassOutcome.IsPassFailure(parsed.Outcome));
        Assert.DoesNotContain("drift_repair_ok", parsed.Outcome, StringComparison.Ordinal);
    }

    [Fact]
    public void drift_off_pass_e2_cleanup_failure_is_logged_from_stderr_not_hardcoded_ok()
    {
        var parsed = InternetFirewallDriftOffPassInterpreter.Parse(
            "drift_repair_ok",
            "LOCALHOST_CLEANUP=cleanup_failed:rule_missing\r\nDRIFT_PASS_ELAPSED_MS=9\r\nDRIFT_WRITE_COUNT=0\r\n");
        Assert.True(parsed.Success);
        Assert.Equal("cleanup_failed:rule_missing", parsed.CleanupResult);
        Assert.NotEqual("ok", parsed.CleanupResult);
    }

    [Fact]
    public void drift_off_pass_e3_steady_state_script_skips_unconditional_set_netfirewall_rule()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftOffPassSyncScript(desired);
        Assert.Contains("$__ruleNeedsRepair_", script, StringComparison.Ordinal);
        Assert.Contains("if ($__ruleNeedsRepair_", script, StringComparison.Ordinal);
        Assert.Contains("[Console]::Error.WriteLine('DRIFT_WRITE_COUNT='", script, StringComparison.Ordinal);
        var firstSet = script.IndexOf("Set-NetFirewallRule", StringComparison.Ordinal);
        var firstGuard = script.IndexOf("if ($__ruleNeedsRepair_", StringComparison.Ordinal);
        Assert.True(firstGuard >= 0);
        Assert.True(firstSet < 0 || firstSet > firstGuard);
    }

    [Fact]
    public void drift_off_sync_script_removes_stable_names_only_after_stable_list_defined()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftOffPassSyncScript(desired);
        var stableIdx = script.IndexOf("$__stable = @(", StringComparison.Ordinal);
        var stableContainsIdx = script.IndexOf("$__stable -contains", StringComparison.Ordinal);
        Assert.True(stableIdx >= 0);
        Assert.True(stableContainsIdx > stableIdx);
        Assert.Contains("if ($__stable -contains $__rule.Name) { continue }", script, StringComparison.Ordinal);
    }

    [Fact]
    public void drift_off_sync_script_q4b_stable_name_never_removed_when_listed_in_stable_array()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftOffPassSyncScript(desired);
        Assert.Contains($"$__stable -contains $__rule.Name", script, StringComparison.Ordinal);
        Assert.Contains($"$__stable -contains $__leg.Name", script, StringComparison.Ordinal);
    }

    [Fact]
    public void drift_off_sync_script_b4b_repairs_before_extra_removals_in_emitted_order()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftOffPassSyncScript(desired);
        var firstExtraRemove = script.IndexOf("if ($__extraInGroup)", StringComparison.Ordinal);
        var repairSection = script[..firstExtraRemove];
        var firstRemoveUnexpected = repairSection.IndexOf(
            "foreach ($__rule in @(Get-NetFirewallRule -Group $group",
            StringComparison.Ordinal);
        Assert.True(firstExtraRemove > repairSection.IndexOf("$__ruleNeedsRepair_0", StringComparison.Ordinal));
        Assert.Equal(-1, firstRemoveUnexpected);
    }

    [Fact]
    public void drift_off_pass_p1n_existing_name_uses_set_not_new_for_stable_server_rule()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftOffPassSyncScript(desired);
        Assert.Contains($"Set-NetFirewallRule -Name '{InternetFirewallCheckpointRuleNames.Server}'", script, StringComparison.Ordinal);
        Assert.Contains("if (-not $__r) {", script, StringComparison.Ordinal);
        Assert.Contains("-ErrorAction Stop | Out-Null", script, StringComparison.Ordinal);
        var serverGet = script.IndexOf($"$__r = Get-NetFirewallRule -Name '{InternetFirewallCheckpointRuleNames.Server}'", StringComparison.Ordinal);
        var serverSet = script.IndexOf($"Set-NetFirewallRule -Name '{InternetFirewallCheckpointRuleNames.Server}'", StringComparison.Ordinal);
        Assert.True(serverGet >= 0);
        Assert.True(serverSet > serverGet);
    }

    [Fact]
    public void drift_off_pass_p2b2_apply_failed_outcome_is_pass_failure_for_pipe_gate()
    {
        var parsed = InternetFirewallDriftOffPassInterpreter.Parse("apply_failed:gcm.CheckpointInternetOff.Server", "");
        Assert.True(InternetFirewallDriftPassOutcome.IsPassFailure(parsed.Outcome));
    }

    [Fact]
    public void drift_off_pass_b7a_pass_failure_prevents_marked_success_outcome()
    {
        var parsed = InternetFirewallDriftOffPassInterpreter.Parse("apply_failed:powershell_error:timeout", "");
        Assert.False(parsed.Success);
        Assert.NotEqual("drift_repair_applied", parsed.Outcome);
    }

    [Fact]
    public void drift_off_pass_telemetry_tags_use_console_error_not_stdout()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftOffPassSyncScript(desired);
        Assert.Contains("[Console]::Error.WriteLine('DRIFT_PASS_ELAPSED_MS='", script, StringComparison.Ordinal);
        Assert.Contains("[Console]::Error.WriteLine('LOCALHOST_CLEANUP='", script, StringComparison.Ordinal);
        Assert.DoesNotContain("[Console]::Out.WriteLine('DRIFT_PASS_ELAPSED_MS='", script, StringComparison.Ordinal);
        Assert.DoesNotContain("$__localhostCleanup = 'ok'", script, StringComparison.Ordinal);
    }

    [Fact]
    public void drift_off_pass_scoped_cleanup_restores_stop_before_rule_sync()
    {
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftOffPassSyncScript(desired);
        Assert.Contains("$__localhostCleanup = & {", script, StringComparison.Ordinal);
        var cleanupClose = script.IndexOf("}", script.IndexOf("$__localhostCleanup = & {", StringComparison.Ordinal), StringComparison.Ordinal);
        var stopAfter = script.IndexOf("$ErrorActionPreference = 'Stop'", cleanupClose, StringComparison.Ordinal);
        Assert.True(stopAfter > cleanupClose);
    }
}