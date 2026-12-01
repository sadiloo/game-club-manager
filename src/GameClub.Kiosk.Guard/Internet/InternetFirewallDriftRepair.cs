using System;
using GameClub.Kiosk.Core.Guard;

namespace GameClub.Kiosk.Guard.Internet;

internal static class InternetFirewallDriftRepair
{
    internal sealed record ReconcileResult(bool Changed, string Outcome);

    internal static int PowerShellInvocationCountForTests;

    internal static ReconcileResult ReconcileOff(InternetGuardConfig config, int budgetMs)
    {
        if (config.ServerIps.Length == 0 || config.ServerPort <= 0)
        {
            return new ReconcileResult(false, "firewall_not_configured");
        }

        var desired = InternetFirewallOffDesiredRules.Build(
            InternetFirewallMergedOffScriptBuilder.GroupName,
            config.ServerIps,
            config.ServerPort,
            config.ExtraAllowPrograms);

        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftOffPassSyncScript(desired);
        PowerShellInvocationCountForTests++;
        var raw = InternetPowerShellRunner.Run(script, budgetMs, stepName: "drift_off_pass");
        LogPassMetrics(raw);

        if (!raw.Contains("drift_repair_ok", StringComparison.Ordinal))
        {
            GuardWatchdogLog.Append("drift_repair_failed script_result=" + raw);
            return new ReconcileResult(
                true,
                raw.Trim().StartsWith("apply_failed", StringComparison.Ordinal) ? raw.Trim() : "drift_repair_failed");
        }

        GuardWatchdogLog.Append("drift_repair_applied single_pass=1");
        return new ReconcileResult(true, "drift_repair_applied");
    }

    private static void LogPassMetrics(string raw)
    {
        foreach (var line in raw.Split('\n'))
        {
            var trimmed = line.Trim();
            if (trimmed.StartsWith("DRIFT_PASS_ELAPSED_MS=", StringComparison.Ordinal))
            {
                GuardWatchdogLog.Append(
                    "drift_pass_elapsed_ms=" + trimmed.Substring("DRIFT_PASS_ELAPSED_MS=".Length));
            }

            if (trimmed.StartsWith("LOCALHOST_CLEANUP=", StringComparison.Ordinal))
            {
                GuardWatchdogLog.Append(
                    "drift_localhost_cleanup_result=" + trimmed.Substring("LOCALHOST_CLEANUP=".Length));
            }
        }
    }
}