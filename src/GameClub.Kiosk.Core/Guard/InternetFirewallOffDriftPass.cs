using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.Json;

namespace GameClub.Kiosk.Core.Guard;

public enum InternetFirewallDriftPassResultKind
{
    Noop,
    Repaired,
    Failed,
    CommandTooLong,
    FirewallNotConfigured,
}

public sealed record InternetFirewallDriftPassResult(
    InternetFirewallDriftPassResultKind Kind,
    string Outcome,
    long ElapsedMs,
    int PowerShellStepCount);

public interface IInternetFirewallDriftScriptRunner
{
    bool TryRunStep(
        string script,
        int budgetMs,
        string stepName,
        out string stdout,
        out string stderr);

    /// <summary>When false, stdout/stderr are empty and caller must fail closed with command_too_long.</summary>
    bool ValidateStepFitsCommandLine(string script);
}

public static class InternetFirewallOffDriftPass
{
    internal static readonly IList<string> InvokedScriptsForTests = new List<string>();

    internal static readonly IList<string> LastMutatingCmdletMarkersForTests = new List<string>();

    public static void ResetTestHooks()
    {
        InvokedScriptsForTests.Clear();
        LastMutatingCmdletMarkersForTests.Clear();
    }

    public static InternetFirewallDriftPassResult Run(
        string groupName,
        string[] serverIps,
        int serverPort,
        string[] extraAllowPrograms,
        int budgetMs,
        IInternetFirewallDriftScriptRunner runner)
    {
        var sw = Stopwatch.StartNew();
        if (serverIps.Length == 0 || serverPort <= 0)
        {
            return new InternetFirewallDriftPassResult(
                InternetFirewallDriftPassResultKind.FirewallNotConfigured,
                "firewall_not_configured",
                sw.ElapsedMilliseconds,
                0);
        }

        var stepCount = 0;
        var desired = InternetFirewallOffDesiredRules.Build(groupName, serverIps, serverPort, extraAllowPrograms);
        var captureScript = InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript();
        if (!TryInvoke(runner, captureScript, budgetMs, "drift_capture", ref stepCount, out var captureOut, out var captureErr, out var captureFailure))
        {
            return captureFailure ?? FailTooLongOrRun(sw, stepCount);
        }

        if (!TryParseCapture(captureOut, out var actualRules, out var actualProfiles))
        {
            return new InternetFirewallDriftPassResult(
                InternetFirewallDriftPassResultKind.Failed,
                "apply_failed:drift_capture_parse",
                sw.ElapsedMilliseconds,
                stepCount);
        }

        var rulesMatch = InternetFirewallDriftCompare.SetsMatch(desired, actualRules);
        var profilesMatch = InternetFirewallOffProfileDrift.ProfilesMatchOffDesired(actualProfiles);
        if (rulesMatch && profilesMatch)
        {
            return new InternetFirewallDriftPassResult(
                InternetFirewallDriftPassResultKind.Noop,
                "noop",
                sw.ElapsedMilliseconds,
                stepCount);
        }

        var ops = new List<InternetFirewallDriftRepairOp>(InternetFirewallDriftCompare.PlanRepair(desired, actualRules));
        var repairSteps = InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptSteps(
            profilesNeedBlock: !profilesMatch,
            ops);
        if (repairSteps.Count == 0)
        {
            return new InternetFirewallDriftPassResult(
                InternetFirewallDriftPassResultKind.Failed,
                "apply_failed:drift_repair_empty",
                sw.ElapsedMilliseconds,
                stepCount);
        }

        foreach (var repairScript in repairSteps)
        {
            if (!TryInvoke(runner, repairScript, budgetMs, "drift_repair", ref stepCount, out var repairOut, out _, out var repairFailure))
            {
                return repairFailure ?? FailTooLongOrRun(sw, stepCount);
            }

            RecordMutatingMarkers(repairScript);
            var parsedRepair = InternetFirewallDriftOffPassInterpreter.Parse(repairOut, "");
            if (!parsedRepair.Success)
            {
                return new InternetFirewallDriftPassResult(
                    InternetFirewallDriftPassResultKind.Failed,
                    parsedRepair.Outcome,
                    sw.ElapsedMilliseconds,
                    stepCount);
            }
        }

        var verifyScript = InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript();
        if (!TryInvoke(runner, verifyScript, budgetMs, "drift_verify", ref stepCount, out var verifyOut, out _, out var verifyFailure))
        {
            return verifyFailure ?? FailTooLongOrRun(sw, stepCount);
        }

        if (!InternetFirewallDriftVerify.TryVerifyCaptureMatchesDesired(verifyOut, desired, out var verifyOutcome))
        {
            return new InternetFirewallDriftPassResult(
                InternetFirewallDriftPassResultKind.Failed,
                verifyOutcome,
                sw.ElapsedMilliseconds,
                stepCount);
        }

        return new InternetFirewallDriftPassResult(
            InternetFirewallDriftPassResultKind.Repaired,
            "repaired",
            sw.ElapsedMilliseconds,
            stepCount);
    }

    private static bool TryParseCapture(
        string stdout,
        out IReadOnlyList<InternetFirewallOffRuleSnapshot> rules,
        out IReadOnlyList<InternetFirewallOffProfileSnapshot> profiles)
    {
        rules = [];
        profiles = [];
        if (!InternetFirewallDriftCompare.TryParseCaptureJson(stdout, out rules, out profiles))
        {
            return false;
        }

        return rules is not null && profiles is not null;
    }

    private static bool TryInvoke(
        IInternetFirewallDriftScriptRunner runner,
        string script,
        int budgetMs,
        string stepName,
        ref int stepCount,
        out string stdout,
        out string stderr,
        out InternetFirewallDriftPassResult? failureResult)
    {
        stdout = "";
        stderr = "";
        failureResult = null;
        if (!runner.ValidateStepFitsCommandLine(script))
        {
            return false;
        }

        InvokedScriptsForTests.Add(script);
        stepCount++;
        if (runner.TryRunStep(script, budgetMs, stepName, out stdout, out stderr))
        {
            return true;
        }

        failureResult = new InternetFirewallDriftPassResult(
            InternetFirewallDriftPassResultKind.Failed,
            "apply_failed:drift_step_runner",
            0,
            stepCount);
        return false;
    }

    private static InternetFirewallDriftPassResult FailTooLongOrRun(Stopwatch sw, int stepCount)
        => new(
            InternetFirewallDriftPassResultKind.CommandTooLong,
            "command_too_long",
            sw.ElapsedMilliseconds,
            stepCount);

    private static void RecordMutatingMarkers(string script)
    {
        foreach (var marker in new[] { "New-NetFirewallRule", "Remove-NetFirewallRule", "Set-NetFirewallRule", "Set-NetFirewallProfile" })
        {
            if (script.Contains(marker, StringComparison.Ordinal))
            {
                LastMutatingCmdletMarkersForTests.Add(marker);
            }
        }
    }
}