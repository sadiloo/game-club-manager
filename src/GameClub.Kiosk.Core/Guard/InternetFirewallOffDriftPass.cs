using System;
using System.Collections.Generic;
using System.Diagnostics;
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
    int PowerShellStepCount,
    string? Detail = null);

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

public interface IInternetFirewallDriftPassDiagnostics
{
    void RecordInvokedScript(string script);

    void RecordMutatingMarker(string marker);
}

public static class InternetFirewallOffDriftPass
{
    public static InternetFirewallDriftPassResult Run(
        string groupName,
        string[] serverIps,
        int serverPort,
        string[] extraAllowPrograms,
        int budgetMs,
        IInternetFirewallDriftScriptRunner runner,
        IInternetFirewallDriftPassDiagnostics? diagnostics = null)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            return RunCore(groupName, serverIps, serverPort, extraAllowPrograms, budgetMs, runner, diagnostics, sw);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            var detail = ex.GetType().FullName + ": " + Truncate(ex.Message, 200);
            return new InternetFirewallDriftPassResult(
                InternetFirewallDriftPassResultKind.Failed,
                InternetFirewallDriftFallbackPolicy.PassExceptionOutcome,
                sw.ElapsedMilliseconds,
                0,
                detail);
        }
    }

    private static InternetFirewallDriftPassResult RunCore(
        string groupName,
        string[] serverIps,
        int serverPort,
        string[] extraAllowPrograms,
        int budgetMs,
        IInternetFirewallDriftScriptRunner runner,
        IInternetFirewallDriftPassDiagnostics? diagnostics,
        Stopwatch sw)
    {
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
        if (!TryInvoke(runner, captureScript, budgetMs, "drift_capture", ref stepCount, diagnostics, out var captureOut, out _, out var captureFailure))
        {
            return captureFailure ?? FailTooLong(sw, stepCount);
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
        if (ContainsUnsafeRemoveRuleName(ops))
        {
            return new InternetFirewallDriftPassResult(
                InternetFirewallDriftPassResultKind.Failed,
                InternetFirewallDriftFallbackPolicy.UnsafeRuleNameOutcome,
                sw.ElapsedMilliseconds,
                stepCount);
        }

        var repairSteps = InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptSteps(
            profilesNeedBlock: !profilesMatch,
            ops);
        // apply_failed:drift_repair_empty removed (r13): unreachable because !rulesMatch implies
        // PlanRepair returns a non-empty op list (SetsMatch/PlanRepair coupling; see K1R13_M2_R13 proof),
        // and profilesNeedBlock alone emits a header step. Empty ops + matching profiles never reach here.
        foreach (var repairScript in repairSteps)
        {
            if (!TryInvoke(runner, repairScript, budgetMs, "drift_repair", ref stepCount, diagnostics, out var repairOut, out _, out var repairFailure))
            {
                return repairFailure ?? FailTooLong(sw, stepCount);
            }

            RecordMutatingMarkers(repairScript, diagnostics);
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
        if (!TryInvoke(runner, verifyScript, budgetMs, "drift_verify", ref stepCount, diagnostics, out var verifyOut, out _, out var verifyFailure))
        {
            return verifyFailure ?? FailTooLong(sw, stepCount);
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

    private static string Truncate(string? message, int maxChars)
    {
        message ??= "";
        return message.Length <= maxChars ? message : message.Substring(0, maxChars);
    }

    private static bool ContainsUnsafeRemoveRuleName(IReadOnlyList<InternetFirewallDriftRepairOp> ops)
    {
        foreach (var op in ops)
        {
            if (op.Kind == InternetFirewallDriftRepairOpKind.Remove)
            {
                if (!InternetFirewallDriftRuleName.IsSafeForCmdletName(op.Rule.Name))
                {
                    return true;
                }
            }

            if (op.Kind == InternetFirewallDriftRepairOpKind.Update
                && !string.IsNullOrWhiteSpace(op.LegacyRuleNameToRemove))
            {
                var legacy = op.LegacyRuleNameToRemove!;
                if (!InternetFirewallDriftRuleName.IsSafeForCmdletName(legacy))
                {
                    return true;
                }
            }
        }

        return false;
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
        IInternetFirewallDriftPassDiagnostics? diagnostics,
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

        diagnostics?.RecordInvokedScript(script);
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

    private static InternetFirewallDriftPassResult FailTooLong(Stopwatch sw, int stepCount)
        => new(
            InternetFirewallDriftPassResultKind.CommandTooLong,
            "command_too_long",
            sw.ElapsedMilliseconds,
            stepCount);

    private static void RecordMutatingMarkers(string script, IInternetFirewallDriftPassDiagnostics? diagnostics)
    {
        if (diagnostics is null)
        {
            return;
        }

        foreach (var marker in new[] { "New-NetFirewallRule", "Remove-NetFirewallRule", "Set-NetFirewallRule", "Set-NetFirewallProfile" })
        {
            if (script.Contains(marker, StringComparison.Ordinal))
            {
                diagnostics.RecordMutatingMarker(marker);
            }
        }
    }
}
