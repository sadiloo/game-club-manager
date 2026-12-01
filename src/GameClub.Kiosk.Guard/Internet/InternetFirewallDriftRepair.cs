using System;
using GameClub.Kiosk.Core.Guard;

namespace GameClub.Kiosk.Guard.Internet;

internal static class InternetFirewallDriftRepair
{
    internal sealed record ReconcileResult(bool Changed, string Outcome);

    internal static int PowerShellInvocationCountForTests;

    internal static readonly InternetFirewallOffDriftReconciler Default = new();

    internal static ReconcileResult ReconcileOff(InternetGuardConfig config, int budgetMs)
    {
        if (config.ServerIps.Length == 0 || config.ServerPort <= 0)
        {
            return new ReconcileResult(false, "firewall_not_configured");
        }

        PowerShellInvocationCountForTests++;
        _ = new Func<string, int, string>((s, b) => InternetPowerShellRunner.Run(s, b));
        return Default.ReconcileOff(config, budgetMs);
    }

    internal static void LogPassMetricsFromStderr(string stderr)
    {
        foreach (var line in (stderr ?? "").Split('\n'))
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

internal sealed class InternetFirewallOffDriftReconciler
{
    internal Func<string, int, InternetPowerShellRunner.RunTelemetry>? PowerShellRunOverride { get; set; }

    internal InternetFirewallDriftRepair.ReconcileResult ReconcileOff(InternetGuardConfig config, int budgetMs)
    {
        var desired = InternetFirewallOffDesiredRules.Build(
            InternetFirewallMergedOffScriptBuilder.GroupName,
            config.ServerIps,
            config.ServerPort,
            config.ExtraAllowPrograms);

        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftOffPassSyncScript(desired);
        var telemetry = PowerShellRunOverride?.Invoke(script, budgetMs)
            ?? InternetPowerShellRunner.RunWithTelemetry(script, budgetMs, stepName: "drift_off_pass");
        InternetFirewallDriftRepair.LogPassMetricsFromStderr(telemetry.Stderr);
        var parsed = InternetFirewallDriftOffPassInterpreter.Parse(telemetry.Output, telemetry.Stderr);

        if (!parsed.Success)
        {
            GuardWatchdogLog.Append("drift_repair_failed script_result=" + telemetry.Output);
            return new InternetFirewallDriftRepair.ReconcileResult(true, parsed.Outcome);
        }

        GuardWatchdogLog.Append("drift_repair_applied single_pass=1");
        return new InternetFirewallDriftRepair.ReconcileResult(true, "drift_repair_applied");
    }
}