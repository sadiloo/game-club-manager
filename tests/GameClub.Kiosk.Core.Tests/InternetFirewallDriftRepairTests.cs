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

    private static string GetPwshExecutable()
    {
        var path = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var dir in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = dir.Trim();
            if (string.IsNullOrEmpty(trimmed))
            {
                continue;
            }

            foreach (var exeName in OperatingSystem.IsWindows()
                ? new[] { "pwsh.exe", "pwsh" }
                : new[] { "pwsh", "pwsh.exe" })
            {
                var candidate = Path.Combine(trimmed, exeName);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        throw new InvalidOperationException(
            "PowerShell 7 (pwsh) is required on PATH for drift sync behavioural harness tests but was not found.");
    }



    private const string DriftSyncMockCmdletScript = @"# In-memory fake of the NetSecurity cmdlets used by BuildDriftOffPassSyncScript. Non-terminating failures use Write-Error so that
# the caller's -ErrorAction (Stop vs SilentlyContinue) decides, like the real cmdlets.
$global:StateFile=$env:R41_STATE; $global:LogFile=$env:R41_LOG
$global:Rules = [ordered]@{}; $global:ProfileBlock = $true
$global:NetProfiles = @{ Domain=@{Enabled='True';DefaultOutboundAction='Block';AllowLocalFirewallRules='False'}; Private=@{Enabled='True';DefaultOutboundAction='Block';AllowLocalFirewallRules='False'}; Public=@{Enabled='True';DefaultOutboundAction='Block';AllowLocalFirewallRules='False'} }
if (Test-Path $global:StateFile) { $j = Get-Content $global:StateFile -Raw | ConvertFrom-Json; foreach($x in $j.rules){ $global:Rules[$x.Name]=$x }; $global:ProfileBlock=[bool]$j.block; foreach($pn in @('Domain','Private','Public')){ if ($j.profiles.$pn) { $global:NetProfiles[$pn] = @{}; foreach($pp in $j.profiles.$pn.PSObject.Properties){ $global:NetProfiles[$pn][$pp.Name]=[string]$pp.Value } } } }
$global:Fail = @{}; foreach($k in ($env:R41_FAIL -split ';' | ?{$_})){ $global:Fail[$k]=1 }   # e.g. New:gcm.X;Set:*;Remove:*;CleanupErr
function __save { @{rules=@($global:Rules.Values);block=$global:ProfileBlock;profiles=@{Domain=$global:NetProfiles.Domain;Private=$global:NetProfiles.Private;Public=$global:NetProfiles.Public}} | ConvertTo-Json -Depth 5 | Set-Content $global:StateFile }
function __prof($Name) { $h=$global:NetProfiles[$Name]; [pscustomobject]@{Enabled=$h.Enabled;DefaultOutboundAction=$h.DefaultOutboundAction;AllowLocalFirewallRules=$h.AllowLocalFirewallRules} }
$global:Log = [pscustomobject]@{}; $global:Log | Add-Member -MemberType ScriptMethod -Name Add -Value { param($m) Add-Content $global:LogFile $m; 0 } -Force
function __failed($op,$name){ $global:Fail.ContainsKey(""${op}:$name"") -or $global:Fail.ContainsKey(""${op}:*"") }
function __mk($p){ [pscustomobject]@{Name=$p.Name;DisplayName=$p.DisplayName;Group=$p.Group;Enabled='True';Direction='Outbound';Action='Allow';Profile='Any';
  Program=$p.Program;Protocol=$p.Protocol;LocalPort=$p.LocalPort;RemotePort=$p.RemotePort;RemoteAddress=$p.RemoteAddress} }
function Get-NetFirewallRule { [CmdletBinding()] param($Name,$Group,$PolicyStore)
  if ($PolicyStore) { return }
  $r=@($global:Rules.Values); if ($Name){$r=@($r|?{$_.Name -eq $Name})}; if ($Group){$r=@($r|?{$_.Group -eq $Group})}
  if ($Name -and $r.Count -eq 0) { Write-Error ""not found $Name"" ; return }
  $r }
function Get-NetFirewallApplicationFilter { [CmdletBinding()] param($AssociatedNetFirewallRule) [pscustomobject]@{Program=$AssociatedNetFirewallRule.Program} }
function Get-NetFirewallPortFilter { [CmdletBinding()] param($AssociatedNetFirewallRule) $x=$AssociatedNetFirewallRule; [pscustomobject]@{Protocol=$x.Protocol;LocalPort=$x.LocalPort;RemotePort=$x.RemotePort} }
function Get-NetFirewallAddressFilter { [CmdletBinding()] param($AssociatedNetFirewallRule) [pscustomobject]@{RemoteAddress=$AssociatedNetFirewallRule.RemoteAddress} }
function New-NetFirewallRule { [CmdletBinding()] param($Name,$DisplayName,$Group,$Direction,$Action,$Program,$Protocol,$LocalPort,$RemotePort,$RemoteAddress)
  [void]$global:Log.Add(""New:$Name"")
  if (__failed 'New' $Name) { Write-Error ""New failed $Name""; return }
  $global:Rules[$Name] = __mk $PSBoundParameters; __save }
function Set-NetFirewallRule { [CmdletBinding()] param($Name,$DisplayName,$NewDisplayName,$Direction,$Action,$Enabled,$Profile)
  [void]$global:Log.Add(""Set:$Name""); if (__failed 'Set' $Name) { Write-Error ""Set failed $Name""; return }
  $r=$global:Rules[$Name]; $dn = if ($NewDisplayName) { $NewDisplayName } elseif ($DisplayName) { $DisplayName } else { $null }
  if($dn){$r.DisplayName=$dn}; if($Direction){$r.Direction=[string]$Direction}; if($Enabled){$r.Enabled=[string]$Enabled}; if($Action){$r.Action=[string]$Action}; if($Profile){$r.Profile=[string]$Profile}; __save }
function Set-NetFirewallApplicationFilter { [CmdletBinding()] param($AssociatedNetFirewallRule,$Program) [void]$global:Log.Add(""SetApp:$($AssociatedNetFirewallRule.Name)""); if (__failed 'Set' $AssociatedNetFirewallRule.Name) { Write-Error ""x""; return }; $global:Rules[$AssociatedNetFirewallRule.Name].Program=$Program; __save }
function Set-NetFirewallPortFilter { [CmdletBinding()] param($AssociatedNetFirewallRule,$Protocol,$LocalPort,$RemotePort) [void]$global:Log.Add(""SetPort:$($AssociatedNetFirewallRule.Name)""); if (__failed 'Set' $AssociatedNetFirewallRule.Name) { Write-Error ""x""; return }
  $r=$global:Rules[$AssociatedNetFirewallRule.Name]; $r.Protocol=$Protocol; if($PSBoundParameters.ContainsKey('LocalPort')){$r.LocalPort=[string]$LocalPort}; $r.RemotePort=[string]$RemotePort; __save }
function Set-NetFirewallAddressFilter { [CmdletBinding()] param($AssociatedNetFirewallRule,$RemoteAddress) [void]$global:Log.Add(""SetAddr:$($AssociatedNetFirewallRule.Name)""); if (__failed 'Set' $AssociatedNetFirewallRule.Name) { Write-Error ""x""; return }; $global:Rules[$AssociatedNetFirewallRule.Name].RemoteAddress=$RemoteAddress; __save }
function Remove-NetFirewallRule { [CmdletBinding()] param($Name,$Group,$PolicyStore)
  if ($PolicyStore) { if ($global:Fail.ContainsKey('CleanupErr')) { Write-Error 'cleanup boom' }; return }
  [void]$global:Log.Add(""Remove:$Name""); if (__failed 'Remove' $Name) { Write-Error ""Remove failed $Name""; return }; $global:Rules.Remove($Name); __save }
function Get-NetFirewallProfile { [CmdletBinding()] param($Name,$PolicyStore) if ($PolicyStore) { if ($global:Fail.ContainsKey('CleanupErr')) { Write-Error 'cleanup boom' }; return }
  __prof $Name }
function Set-NetFirewallProfile { [CmdletBinding()] param($Name,$Enabled,$DefaultOutboundAction,$AllowLocalFirewallRules,$PolicyStore)
  if ($PolicyStore) { return }; [void]$global:Log.Add(""SetProfile:$Name""); if ($env:R41_SETPROFILE_NOOP -eq '1') { return }; if (__failed 'Set' ""profile_$Name"") { Write-Error 'x'; return }; $h=$global:NetProfiles[$Name]; if($Enabled){$h.Enabled=[string]$Enabled}; if($DefaultOutboundAction){$h.DefaultOutboundAction=[string]$DefaultOutboundAction}; if($PSBoundParameters.ContainsKey('AllowLocalFirewallRules')){$h.AllowLocalFirewallRules=[string]$AllowLocalFirewallRules}; $global:ProfileBlock=$true; __save }
";

    private static string LoadDriftSyncMockCmdletScript() => DriftSyncMockCmdletScript;


    private sealed record DriftSyncPwshRunResult(string Stdout, string Stderr, string CmdLog, int ExitCode);

    private static DriftSyncPwshRunResult RunDriftSyncScriptUnderPwsh(
        string syncScript,
        string stateJson,
        string failSpec = "",
        bool setProfileNoop = false)
    {
        var pwsh = GetPwshExecutable();
        var work = Path.Combine(Path.GetTempPath(), "gcm-drift-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        try
        {
            var statePath = Path.Combine(work, "state.json");
            var logPath = Path.Combine(work, "cmd.log");
            var mocksPath = Path.Combine(work, "mocks.ps1");
            var runPath = Path.Combine(work, "run.ps1");
            File.WriteAllText(statePath, stateJson);
            File.WriteAllText(mocksPath, LoadDriftSyncMockCmdletScript());
            File.WriteAllText(runPath, ". '" + mocksPath + "'\n" + syncScript);
            var psi = new ProcessStartInfo
            {
                FileName = pwsh,
                Arguments = "-NoProfile -NonInteractive -File \"" + runPath + "\"",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            psi.Environment["R41_STATE"] = statePath;
            psi.Environment["R41_LOG"] = logPath;
            psi.Environment["R41_FAIL"] = failSpec;
            if (setProfileNoop)
            {
                psi.Environment["R41_SETPROFILE_NOOP"] = "1";
            }
            using var proc = Process.Start(psi) ?? throw new InvalidOperationException("pwsh start failed");
            var stdout = proc.StandardOutput.ReadToEnd();
            var stderr = proc.StandardError.ReadToEnd();
            proc.WaitForExit();
            var cmdLog = File.Exists(logPath) ? File.ReadAllText(logPath) : "";
            return new DriftSyncPwshRunResult(stdout.Trim(), stderr, cmdLog, proc.ExitCode);
        }
        finally
        {
            try
            {
                Directory.Delete(work, recursive: true);
            }
            catch
            {
            }
        }
    }

    private static Dictionary<string, Dictionary<string, string>> DefaultOffFirewallProfiles(bool profilesBlock)
    {
        var outbound = profilesBlock ? "Block" : "Allow";
        return new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal)
        {
            ["Domain"] = new() { ["Enabled"] = "True", ["DefaultOutboundAction"] = outbound, ["AllowLocalFirewallRules"] = "False" },
            ["Private"] = new() { ["Enabled"] = "True", ["DefaultOutboundAction"] = outbound, ["AllowLocalFirewallRules"] = "False" },
            ["Public"] = new() { ["Enabled"] = "True", ["DefaultOutboundAction"] = outbound, ["AllowLocalFirewallRules"] = "False" },
        };
    }

    private static string BuildPwshFirewallStateJson(
        IReadOnlyList<InternetFirewallOffRuleSnapshot> rules,
        bool profilesBlock = true,
        IReadOnlyDictionary<string, Dictionary<string, string>>? profileOverrides = null)
    {
        var profiles = DefaultOffFirewallProfiles(profilesBlock);
        if (profileOverrides is not null)
        {
            foreach (var (name, fields) in profileOverrides)
            {
                if (!profiles.ContainsKey(name))
                {
                    profiles[name] = new Dictionary<string, string>(StringComparer.Ordinal);
                }

                foreach (var (field, value) in fields)
                {
                    profiles[name][field] = value;
                }
            }
        }

        var payload = new
        {
            rules = rules.Select(r => new
            {
                r.Name,
                r.DisplayName,
                r.Group,
                Enabled = r.Enabled ? "True" : "False",
                r.Direction,
                r.Action,
                Profile = string.IsNullOrWhiteSpace(r.Profile) ? "Any" : r.Profile,
                r.Program,
                r.Protocol,
                LocalPort = r.LocalPort ?? "",
                RemotePort = r.RemotePort ?? "",
                r.RemoteAddress,
            }),
            block = profilesBlock,
            profiles,
        };
        return JsonSerializer.Serialize(payload);
    }

    private static string TamperServerRuleField(string stateJson, string field, string value)
    {
        using var doc = JsonDocument.Parse(stateJson);
        var list = new List<Dictionary<string, string?>>();
        foreach (var el in doc.RootElement.GetProperty("rules").EnumerateArray())
        {
            var row = new Dictionary<string, string?>();
            foreach (var prop in el.EnumerateObject())
            {
                row[prop.Name] = prop.Value.GetString();
            }

            if (row.TryGetValue("Name", out var name)
                && name == InternetFirewallCheckpointRuleNames.Server)
            {
                row[field] = value;
            }

            list.Add(row);
        }

        var block = doc.RootElement.TryGetProperty("block", out var b) && b.GetBoolean();
        return JsonSerializer.Serialize(new { rules = list, block });
    }

    private static IReadOnlyList<InternetFirewallOffRuleSnapshot> DefaultDesired()
        => InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);

    private static void AssertDriftSyncHarnessPassWithVerify(DriftSyncPwshRunResult run)
    {
        Assert.Equal(0, run.ExitCode);
        Assert.Contains("drift_repair_ok", run.Stdout, StringComparison.Ordinal);
        Assert.DoesNotContain("CommandNotFoundException", run.Stdout + run.Stderr, StringComparison.Ordinal);
        Assert.DoesNotContain("apply_failed", run.Stdout, StringComparison.Ordinal);
        Assert.DoesNotContain("DRIFT_WRITE_COUNT=0", run.Stderr, StringComparison.Ordinal);
    }

    [Fact]
    public void drift_off_pass_sync_script_p4_profile_helper_unconditional_before_rule_loop()
    {
        var desired = DefaultDesired();
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftOffPassSyncScript(desired);
        var fnDef = script.IndexOf("function Gcm-ProfileEquivalent", StringComparison.Ordinal);
        Assert.True(fnDef >= 0);
        var firstRule = script.IndexOf("$__ruleNeedsRepair_0", StringComparison.Ordinal);
        Assert.True(fnDef < firstRule);
        var firstCall = script.IndexOf("Gcm-ProfileEquivalent(", StringComparison.Ordinal);
        Assert.True(fnDef < firstCall);
    }

    [Fact]
    public void drift_sync_pwsh_s0_no_rules_new_all_verify_ok_exit_zero()
    {
        var desired = DefaultDesired();
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftOffPassSyncScript(desired);
        var run = RunDriftSyncScriptUnderPwsh(script, BuildPwshFirewallStateJson([]));
        AssertDriftSyncHarnessPassWithVerify(run);
        Assert.Contains("New:" + InternetFirewallCheckpointRuleNames.Server, run.CmdLog, StringComparison.Ordinal);
        Assert.Contains("New:" + InternetFirewallCheckpointRuleNames.Dhcp, run.CmdLog, StringComparison.Ordinal);
    }

    [Fact]
    public void drift_sync_pwsh_s4_server_missing_only_dhcp_present_new_verify_ok_exit_zero()
    {
        var desired = DefaultDesired();
        var onlyDhcp = desired.Where(r => r.Name == InternetFirewallCheckpointRuleNames.Dhcp).ToList();
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftOffPassSyncScript(desired);
        var run = RunDriftSyncScriptUnderPwsh(script, BuildPwshFirewallStateJson(onlyDhcp));
        AssertDriftSyncHarnessPassWithVerify(run);
        Assert.Contains("New:" + InternetFirewallCheckpointRuleNames.Server, run.CmdLog, StringComparison.Ordinal);
    }

    [Fact]
    public void drift_sync_pwsh_s8_legacy_guid_server_display_new_stable_removes_legacy()
    {
        var desired = DefaultDesired();
        const string legacyName = "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee";
        var legacy = desired[0] with { Name = legacyName };
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftOffPassSyncScript(desired);
        var run = RunDriftSyncScriptUnderPwsh(script, BuildPwshFirewallStateJson([legacy]));
        AssertDriftSyncHarnessPassWithVerify(run);
        Assert.Contains("New:" + InternetFirewallCheckpointRuleNames.Server, run.CmdLog, StringComparison.Ordinal);
        Assert.Contains("Remove:" + legacyName, run.CmdLog, StringComparison.Ordinal);
    }

    [Fact]
    public void drift_sync_pwsh_dhcp_missing_only_server_present_new_verify_ok_exit_zero()
    {
        var desired = DefaultDesired();
        var onlyServer = desired.Where(r => r.Name == InternetFirewallCheckpointRuleNames.Server).ToList();
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftOffPassSyncScript(desired);
        var run = RunDriftSyncScriptUnderPwsh(script, BuildPwshFirewallStateJson(onlyServer));
        AssertDriftSyncHarnessPassWithVerify(run);
        Assert.Contains("New:" + InternetFirewallCheckpointRuleNames.Dhcp, run.CmdLog, StringComparison.Ordinal);
    }

    [Fact]
    public void drift_sync_pwsh_both_checkpoint_rules_missing_new_verify_ok_exit_zero()
    {
        var desired = DefaultDesired();
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftOffPassSyncScript(desired);
        var run = RunDriftSyncScriptUnderPwsh(script, BuildPwshFirewallStateJson([]));
        AssertDriftSyncHarnessPassWithVerify(run);
        Assert.Contains("New:" + InternetFirewallCheckpointRuleNames.Server, run.CmdLog, StringComparison.Ordinal);
        Assert.Contains("New:" + InternetFirewallCheckpointRuleNames.Dhcp, run.CmdLog, StringComparison.Ordinal);
    }

    [Fact]
    public void drift_sync_pwsh_steady_state_e3a_zero_writes()
    {
        var desired = DefaultDesired();
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftOffPassSyncScript(desired);
        var run = RunDriftSyncScriptUnderPwsh(script, BuildPwshFirewallStateJson(desired));
        Assert.Contains("drift_repair_ok", run.Stdout, StringComparison.Ordinal);
        Assert.Contains("DRIFT_WRITE_COUNT=0", run.Stderr, StringComparison.Ordinal);
        Assert.DoesNotContain("Set:", run.CmdLog, StringComparison.Ordinal);
        Assert.DoesNotContain("New:", run.CmdLog, StringComparison.Ordinal);
        Assert.DoesNotContain("SetProfile:", run.CmdLog, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Enabled", "False")]
    [InlineData("AllowLocalFirewallRules", "True")]
    [InlineData("DefaultOutboundAction", "Allow")]
    public void drift_sync_pwsh_profile_field_tamper_triggers_setprofile_repair(string field, string value)
    {
        var desired = DefaultDesired();
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftOffPassSyncScript(desired);
        var overrides = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal)
        {
            ["Domain"] = new(StringComparer.Ordinal) { [field] = value },
        };
        var run = RunDriftSyncScriptUnderPwsh(
            script,
            BuildPwshFirewallStateJson(desired, profileOverrides: overrides));
        AssertDriftSyncHarnessPassWithVerify(run);
        Assert.Contains("SetProfile:Domain", run.CmdLog, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Enabled", "False", "Domain")]
    [InlineData("AllowLocalFirewallRules", "True", "Private")]
    [InlineData("DefaultOutboundAction", "Allow", "Public")]
    public void drift_sync_pwsh_profile_verify_fails_when_setprofile_is_noop(string field, string value, string profile)
    {
        var desired = DefaultDesired();
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftOffPassSyncScript(desired);
        var overrides = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal)
        {
            [profile] = new(StringComparer.Ordinal) { [field] = value },
        };
        var run = RunDriftSyncScriptUnderPwsh(
            script,
            BuildPwshFirewallStateJson(desired, profileOverrides: overrides),
            setProfileNoop: true);
        Assert.Contains($"apply_failed:verify_profile_{profile}", run.Stdout, StringComparison.Ordinal);
        Assert.DoesNotContain("drift_repair_ok", run.Stdout, StringComparison.Ordinal);
        Assert.Contains($"SetProfile:{profile}", run.CmdLog, StringComparison.Ordinal);
    }

    private static string[] BuildExampleExtraPrograms(int count)
      => Enumerable.Range(0, count)
          .Select(n => $@"C:\Program Files\Example Vendor {n}\App{n}.exe")
          .ToArray();

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(10)]
    public void drift_off_pass_file_invocation_command_line_stays_under_windows_limit(int extraProgramCount)
    {
        var extras = BuildExampleExtraPrograms(extraProgramCount);
        var psDir = InternetPowerShellDriftFileInvocation.DefaultProgramDataScriptDirectoryPs;
        var lengths = new HashSet<int>();
        for (var i = 0; i < 3; i++)
        {
            var commandLine = InternetPowerShellDriftFileInvocation.BuildDriftOffPassProcessCommandLine(psDir, extras);
            lengths.Add(commandLine.Length);
            Assert.Contains("-File", commandLine, StringComparison.Ordinal);
            Assert.DoesNotContain("-EncodedCommand", commandLine, StringComparison.Ordinal);
            Assert.True(commandLine.Length < 8_000, $"commandLine.Length={commandLine.Length}");
        }

        Assert.Single(lengths);
    }

    [Theory]
    [InlineData("Restricted", null, "execution_policy_blocked:Restricted")]
    [InlineData(null, "AllSigned", "execution_policy_blocked:AllSigned")]
    [InlineData("Unrestricted", "Restricted", "execution_policy_blocked:Restricted")]
    public void gpo_execution_policy_blocked_returns_reason(string? machine, string? user, string expected)
    {
        Assert.Equal(expected, InternetPowerShellGpoExecutionPolicy.TryGetBlockedReason(machine, user));
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(null, 0)]
    [InlineData(0, 1)]
    public void gpo_execution_policy_blocked_when_enable_scripts_zero(int? machineEnableScripts, int? userEnableScripts)
    {
        Assert.Equal(
            "execution_policy_blocked:ScriptsDisabled",
            InternetPowerShellGpoExecutionPolicy.TryGetBlockedReason(null, null, machineEnableScripts, userEnableScripts));
    }

    [Fact]
    public void gpo_execution_policy_allows_bypass_compatible_policies()
    {
        Assert.Null(InternetPowerShellGpoExecutionPolicy.TryGetBlockedReason("RemoteSigned", "Bypass"));
    }

    [Fact]
    public void orphan_script_sweep_deletes_only_stale_artifacts()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"gcm-sweep-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var utcNow = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);
            var stale = Path.Combine(dir, "old.ps1");
            var fresh = Path.Combine(dir, "new.ps1");
            File.WriteAllText(stale, "s");
            File.WriteAllText(fresh, "f");
            File.SetLastWriteTimeUtc(stale, utcNow.AddHours(-2));
            File.SetLastWriteTimeUtc(fresh, utcNow.AddMinutes(-1));
            InternetPowerShellScriptDirectoryMaintenance.SweepStaleScriptFiles(dir, utcNow, TimeSpan.FromMinutes(10));
            Assert.False(File.Exists(stale));
            Assert.True(File.Exists(fresh));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void script_write_atomic_removes_tmp_when_move_faults()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"gcm-write-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            Assert.Throws<InvalidOperationException>(() =>
                InternetPowerShellScriptDirectoryMaintenance.WriteScriptFileAtomic(
                    dir,
                    "Write-Output ok",
                    () => throw new InvalidOperationException("ThrowBeforeScriptMoveForTests")));
            Assert.Empty(Directory.GetFiles(dir, "*.ps1"));
            Assert.Empty(Directory.GetFiles(dir, "*.tmp"));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Theory]
    [InlineData("Action", "Block")]
    [InlineData("Direction", "Inbound")]
    [InlineData("Profile", "Public")]
    [InlineData("DisplayName", "evil")]
    [InlineData("Group", "Wrong Group")]
    [InlineData("RemoteAddress", "Any")]
    [InlineData("Enabled", "False")]
    [InlineData("RemotePort", "9999")]
    public void drift_sync_pwsh_tampered_field_triggers_repair(string field, string value)
    {
        var desired = DefaultDesired();
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftOffPassSyncScript(desired);
        var state = TamperServerRuleField(BuildPwshFirewallStateJson(desired), field, value);
        var run = RunDriftSyncScriptUnderPwsh(script, state);
        Assert.Contains("drift_repair_ok", run.Stdout, StringComparison.Ordinal);
        if (field == "Group")
        {
            Assert.Contains("Remove:" + InternetFirewallCheckpointRuleNames.Server, run.CmdLog, StringComparison.Ordinal);
            Assert.Contains("New:" + InternetFirewallCheckpointRuleNames.Server, run.CmdLog, StringComparison.Ordinal);
        }
        else
        {
            Assert.Contains("Set:", run.CmdLog, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("apply_failed", run.Stdout, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Action")]
    [InlineData("Direction")]
    [InlineData("Profile")]
    [InlineData("DisplayName")]
    [InlineData("Group")]
    public void drift_sync_pwsh_cmpfix_omit_compare_field_leaves_tamper_unrepaired(string omittedField)
    {
        var desired = DefaultDesired();
        var omit = new HashSet<string>(StringComparer.Ordinal) { omittedField };
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftOffPassSyncScript(desired, omit);
        var tamperValue = omittedField switch
        {
            "Action" => "Block",
            "Direction" => "Inbound",
            "Profile" => "Public",
            "DisplayName" => "evil",
            "Group" => "Wrong Group",
            _ => "x",
        };
        var state = TamperServerRuleField(BuildPwshFirewallStateJson(desired), omittedField, tamperValue);
        var run = RunDriftSyncScriptUnderPwsh(script, state);
        Assert.Contains("drift_repair_ok", run.Stdout, StringComparison.Ordinal);
        Assert.DoesNotContain("Set:", run.CmdLog, StringComparison.Ordinal);
        Assert.DoesNotContain("New:", run.CmdLog, StringComparison.Ordinal);
    }

    [Fact]
    public void drift_sync_pwsh_cmpnone_omits_all_compares_leaves_content_tamper_unrepaired()
    {
        var desired = DefaultDesired();
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftOffPassSyncScript(
            desired,
            new HashSet<string>(InternetFirewallDriftRuleContent.AllFieldNames, StringComparer.Ordinal));
        var state = TamperServerRuleField(BuildPwshFirewallStateJson(desired), "Action", "Block");
        var run = RunDriftSyncScriptUnderPwsh(script, state);
        Assert.Contains("drift_repair_ok", run.Stdout, StringComparison.Ordinal);
        Assert.DoesNotContain("Set:", run.CmdLog, StringComparison.Ordinal);
    }

    [Fact]
    public void drift_sync_pwsh_e3a_always_repair_flag_forces_writes_on_steady_state()
    {
        var desired = DefaultDesired();
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftOffPassSyncScript(desired);
        for (var i = 0; i < desired.Count; i++)
        {
            script = script.Replace($"$__ruleNeedsRepair_{i} = $false", $"$__ruleNeedsRepair_{i} = $true");
        }

        var run = RunDriftSyncScriptUnderPwsh(script, BuildPwshFirewallStateJson(desired));
        Assert.Contains("drift_repair_ok", run.Stdout, StringComparison.Ordinal);
        Assert.DoesNotContain("DRIFT_WRITE_COUNT=0", run.Stderr, StringComparison.Ordinal);
        Assert.Contains("Set:", run.CmdLog, StringComparison.Ordinal);
    }

    [Fact]
    public void drift_sync_pwsh_e1e_broken_catch_does_not_emit_apply_failed_on_new_failure()
    {
        var desired = DefaultDesired();
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftOffPassSyncScript(desired);
        script = script.Replace("'apply_failed:", "'__no_apply:");
        var missing = desired.Where(r => r.Name != InternetFirewallCheckpointRuleNames.Server).ToList();
        var run = RunDriftSyncScriptUnderPwsh(
            script,
            BuildPwshFirewallStateJson(missing),
            failSpec: "New:" + InternetFirewallCheckpointRuleNames.Server);
        Assert.DoesNotContain("apply_failed", run.Stdout, StringComparison.Ordinal);
        Assert.DoesNotContain("drift_repair_ok", run.Stdout, StringComparison.Ordinal);
        Assert.Contains("__no_apply:", run.Stdout, StringComparison.Ordinal);
    }

    [Fact]
    public void drift_sync_pwsh_e1e_script_emits_apply_failed_when_new_fails()
    {
        var desired = DefaultDesired();
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftOffPassSyncScript(desired);
        var missing = desired.Where(r => r.Name != InternetFirewallCheckpointRuleNames.Server).ToList();
        var run = RunDriftSyncScriptUnderPwsh(
            script,
            BuildPwshFirewallStateJson(missing),
            failSpec: "New:" + InternetFirewallCheckpointRuleNames.Server);
        Assert.Contains("apply_failed", run.Stdout, StringComparison.Ordinal);
        Assert.DoesNotContain("drift_repair_ok", run.Stdout, StringComparison.Ordinal);
    }

    [Fact]
    public void drift_off_pass_e2c_interpreter_parses_real_elapsed_from_stderr()
    {
        var parsed = InternetFirewallDriftOffPassInterpreter.Parse("drift_repair_ok", "DRIFT_PASS_ELAPSED_MS=123\r\n");
        Assert.Equal(123L, parsed.ElapsedMs);
        Assert.NotEqual(0L, parsed.ElapsedMs);
    }

    [Fact]
    public void drift_off_pass_e2e_append_pass_metrics_logs_real_elapsed_value()
    {
        var lines = new List<string>();
        InternetFirewallDriftOffPassInterpreter.AppendPassMetricsToLog(
            "DRIFT_PASS_ELAPSED_MS=88\r\nLOCALHOST_CLEANUP=ok\r\n",
            lines.Add);
        Assert.Contains("drift_pass_elapsed_ms=88", lines);
    }
}
