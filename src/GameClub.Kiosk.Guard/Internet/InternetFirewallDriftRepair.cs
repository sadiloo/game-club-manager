using System;
using System.Diagnostics;
using GameClub.Kiosk.Core.Guard;

namespace GameClub.Kiosk.Guard.Internet;

internal static class InternetFirewallDriftRepair
{
    internal sealed record ReconcileResult(
        bool RanPass,
        string PassResult,
        long ElapsedMs,
        InternetFirewallDriftPassResult? Pass = null);

    internal static int PowerShellInvocationCountForTests;

    public static ReconcileResult RunOffDriftPass(InternetGuardConfig config, int budgetMs)
    {
        var passSw = Stopwatch.StartNew();
        GuardWatchdogLog.Append("drift_pass_begin");
        var runner = new GuardDriftScriptRunner();
        var result = InternetFirewallOffDriftPass.Run(
            InternetFirewallMergedOffScriptBuilder.GroupName,
            config.ServerIps,
            config.ServerPort,
            config.ExtraAllowPrograms,
            budgetMs,
            runner);
        var passResult = InternetFirewallDriftPassLogTokens.MapPassResult(result);
        GuardWatchdogLog.Append(InternetFirewallDriftPassLogTokens.FormatPassEndLine(passSw.ElapsedMilliseconds, result));
        if (result.Kind == InternetFirewallDriftPassResultKind.Repaired)
        {
            GuardWatchdogLog.Append("drift_repair_ok");
        }

        if (result.Kind == InternetFirewallDriftPassResultKind.Failed)
        {
            GuardWatchdogLog.Append("drift_repair_failed script_result=" + result.Outcome);
            if (!string.IsNullOrEmpty(result.Detail))
            {
                GuardWatchdogLog.Append("drift_pass_exception_detail " + result.Detail);
            }
        }

        return new ReconcileResult(true, passResult, passSw.ElapsedMilliseconds, result);
    }

    private sealed class GuardDriftScriptRunner : IInternetFirewallDriftScriptRunner
    {
        internal Func<string, int, string, InternetPowerShellRunner.RunTelemetry>? Override { get; set; }

        public bool ValidateStepFitsCommandLine(string script)
            => InternetPowerShellEncodedCommandBudget.FitsWindowsLimit(script);

        public bool TryRunStep(string script, int budgetMs, string stepName, out string stdout, out string stderr)
        {
            PowerShellInvocationCountForTests++;
            var telemetry = Override?.Invoke(script, budgetMs, stepName)
                ?? InternetPowerShellRunner.RunWithTelemetry(script, budgetMs, stepName: stepName);
            stdout = telemetry.Output;
            stderr = telemetry.Stderr;
            return true;
        }
    }
}
