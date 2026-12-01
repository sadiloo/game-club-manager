using System;
using System.Linq;
using GameClub.Kiosk.Core.Guard;

namespace GameClub.Kiosk.Guard.Internet;

internal static class InternetFirewallDriftRepair
{
    internal sealed record ReconcileResult(bool Changed, string Outcome);

    internal static ReconcileResult ReconcileOff(InternetGuardConfig config, int budgetMs)
    {
        if (config.ServerIps.Length == 0 || config.ServerPort <= 0)
        {
            return new ReconcileResult(false, "firewall_not_configured");
        }

        var readback = InternetFirewallOffApplyReadback.Capture(config, captureTimeoutMs: budgetMs);
        var captureScript = InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript();
        var captureJson = InternetPowerShellRunner.Run(captureScript, budgetMs, stepName: "drift_capture_rules");
        if (!InternetFirewallDriftCompare.TryParseRulesJson(captureJson, out var actualRules))
        {
            GuardWatchdogLog.Append("drift_repair capture_parse_failed");
            return new ReconcileResult(true, "drift_repair_failed:capture_parse");
        }

        var desired = InternetFirewallOffDesiredRules.Build(
            InternetFirewallMergedOffScriptBuilder.GroupName,
            config.ServerIps,
            config.ServerPort,
            config.ExtraAllowPrograms);

        _ = InternetPowerShellRunner.Run(
            InternetFirewallMergedOffScriptBuilder.BuildLocalhostCleanupScript(),
            budgetMs,
            stepName: "drift_localhost_cleanup");

        var profilesNeedBlock = !readback.Model.AllActiveProfilesBlock || readback.Model.AnyLocalhostProfileBlock;
        if (InternetFirewallDriftCompare.SetsMatch(desired, actualRules) && !profilesNeedBlock)
        {
            GuardWatchdogLog.Append("drift_repair_no_op");
            return new ReconcileResult(false, "drift_repair_no_op");
        }

        var ops = InternetFirewallDriftCompare.PlanRepair(desired, actualRules).ToList();
        var ordered = ops
            .Where(o => o.Kind is InternetFirewallDriftRepairOpKind.Add or InternetFirewallDriftRepairOpKind.Update)
            .Concat(ops.Where(o => o.Kind == InternetFirewallDriftRepairOpKind.Remove))
            .ToList();
        var repairBody = InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptBody(profilesNeedBlock, ordered);
        var script = repairBody;
        var raw = InternetPowerShellRunner.Run(script, budgetMs, stepName: "drift_repair_off");
        if (!raw.Contains("drift_repair_ok", StringComparison.Ordinal))
        {
            GuardWatchdogLog.Append("drift_repair_failed script_result=" + raw);
            return new ReconcileResult(
                true,
                raw.StartsWith("apply_failed", StringComparison.Ordinal) ? raw : "drift_repair_failed");
        }

        GuardWatchdogLog.Append("drift_repair_applied op_count=" + ordered.Count);
        return new ReconcileResult(true, "drift_repair_applied");
    }
}