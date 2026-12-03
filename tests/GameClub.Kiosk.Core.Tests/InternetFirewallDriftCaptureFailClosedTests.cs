using System;
using GameClub.Kiosk.Core.Guard;
using Xunit;

namespace GameClub.Kiosk.Core.Tests;

[Trait("Category", "PcInternetFirewall")]
public sealed class InternetFirewallDriftCaptureFailClosedTests
{
    private const string Group = InternetFirewallMergedOffScriptBuilder.GroupName;

    [Fact]
    public void drift_capture_script_catch_does_not_fail_open_on_all_exceptions()
    {
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript();
        DriftCaptureScriptContracts.AssertFailClosedGroupCatch(script);
        DriftCaptureScriptContracts.AssertFilterCmdletsUseErrorActionStop(script);
    }

    [Fact]
    public void drift_off_pass_fails_when_capture_returns_non_object_not_found_powershell_error()
    {
        var desiredProfiles = InternetFirewallDriftRepairTestsHelpers.DefaultProfiles();
        var errorStdout = InternetPowerShellCompletedOutcome.ResolveOutput(
            1,
            "",
            "#< CLIXML\r\n<Objs Version=\"1.1.3.1\" xmlns=\"http://schemas.microsoft.com/powershell/2004/04\"><S S=\"Error\">Access is denied</S></Objs>");
        var runner = new FailClosedCaptureRunner(errorStdout, desiredProfiles);
        var result = InternetFirewallOffDriftPass.Run(
            Group,
            ["203.0.113.10"],
            5225,
            [],
            30_000,
            runner);
        Assert.Equal(InternetFirewallDriftPassResultKind.Failed, result.Kind);
        Assert.NotEqual("noop", result.Outcome);
        Assert.NotEqual("repaired", result.Outcome);
        Assert.StartsWith("apply_failed:", result.Outcome, StringComparison.Ordinal);
    }

    [Fact]
    public void drift_off_pass_fails_when_address_filter_error_prevents_valid_capture_json()
    {
        var err = InternetPowerShellCompletedOutcome.ResolveOutput(1, "", "Get-NetFirewallAddressFilter : failure");
        var runner = new FailClosedCaptureRunner(err, InternetFirewallDriftRepairTestsHelpers.DefaultProfiles());
        var result = InternetFirewallOffDriftPass.Run(Group, ["203.0.113.10"], 5225, [], 30_000, runner);
        Assert.Equal(InternetFirewallDriftPassResultKind.Failed, result.Kind);
        Assert.NotEqual("noop", result.Outcome);
        Assert.NotEqual("repaired", result.Outcome);
    }

    [Fact]
    public void drift_off_pass_fails_when_port_filter_error_prevents_valid_capture_json()
    {
        var err = InternetPowerShellCompletedOutcome.ResolveOutput(1, "", "Get-NetFirewallPortFilter : failure");
        var runner = new FailClosedCaptureRunner(err, InternetFirewallDriftRepairTestsHelpers.DefaultProfiles());
        var result = InternetFirewallOffDriftPass.Run(Group, ["203.0.113.10"], 5225, [], 30_000, runner);
        Assert.Equal(InternetFirewallDriftPassResultKind.Failed, result.Kind);
    }

    [Fact]
    public void drift_off_pass_fails_when_application_filter_error_prevents_valid_capture_json()
    {
        var err = InternetPowerShellCompletedOutcome.ResolveOutput(1, "", "Get-NetFirewallApplicationFilter : failure");
        var runner = new FailClosedCaptureRunner(err, InternetFirewallDriftRepairTestsHelpers.DefaultProfiles());
        var result = InternetFirewallOffDriftPass.Run(Group, ["203.0.113.10"], 5225, [], 30_000, runner);
        Assert.Equal(InternetFirewallDriftPassResultKind.Failed, result.Kind);
    }

    [Fact]
    public void drift_off_pass_runner_failure_sets_elapsed_ms_zero()
    {
        var runner = new FailClosedCaptureRunner("", InternetFirewallDriftRepairTestsHelpers.DefaultProfiles(), failRun: true);
        var result = InternetFirewallOffDriftPass.Run(Group, ["203.0.113.10"], 5225, [], 30_000, runner);
        Assert.Equal(InternetFirewallDriftPassResultKind.Failed, result.Kind);
        Assert.Equal("apply_failed:drift_step_runner", result.Outcome);
        Assert.Equal(0, result.ElapsedMs);
    }

    [Fact]
    public void drift_capture_b6sneaky_fail_open_mutant_fails_contract()
    {
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript();
        var sneaky = DriftCaptureScriptContracts.ApplyB6SneakyMutant(script);
        Assert.ThrowsAny<Exception>(() => DriftCaptureScriptContracts.AssertFailClosedGroupCatch(sneaky));
    }

    [Theory]
    [InlineData("Get-NetFirewallAddressFilter")]
    [InlineData("Get-NetFirewallPortFilter")]
    [InlineData("Get-NetFirewallApplicationFilter")]
    public void drift_capture_filter_silently_continue_mutant_fails_contract(string cmdlet)
    {
        var script = InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript();
        var mutant = DriftCaptureScriptContracts.ApplyFilterSilentlyContinueMutant(script, cmdlet);
        Assert.ThrowsAny<Exception>(() => DriftCaptureScriptContracts.AssertFilterCmdletsUseErrorActionStop(mutant));
    }
}

internal static class DriftCaptureScriptContracts
{
    internal static void AssertFailClosedGroupCatch(string script)
    {
        if (script.Contains("-or $true", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("capture catch must not fail open with -or $true");
        }

        var catchIdx = script.IndexOf("} catch {", StringComparison.Ordinal);
        if (catchIdx < 0)
        {
            throw new InvalidOperationException("capture script missing catch block");
        }

        var catchBlock = script[catchIdx..];
        if (!catchBlock.Contains("ObjectNotFound", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("capture catch must handle ObjectNotFound");
        }

        if (!catchBlock.Contains("throw", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("capture catch must rethrow non-ObjectNotFound errors");
        }
    }

    internal static void AssertFilterCmdletsUseErrorActionStop(string script)
    {
        foreach (var cmdlet in new[]
                 {
                     "Get-NetFirewallAddressFilter",
                     "Get-NetFirewallPortFilter",
                     "Get-NetFirewallApplicationFilter",
                 })
        {
            if (!script.Contains($"{cmdlet} -AssociatedNetFirewallRule $r -ErrorAction Stop", StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"capture must use Stop on {cmdlet}");
            }

            if (script.Contains($"{cmdlet} -AssociatedNetFirewallRule $r -ErrorAction SilentlyContinue", StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"capture must not use SilentlyContinue on {cmdlet}");
            }
        }
    }

    internal static string ApplyB6SneakyMutant(string script)
        => script.Replace(
            "CmdletizationQuery_NotFound*') {",
            "CmdletizationQuery_NotFound*' -or $true) {",
            StringComparison.Ordinal);

    internal static string ApplyFilterSilentlyContinueMutant(string script, string cmdlet)
        => script.Replace(
            $"{cmdlet} -AssociatedNetFirewallRule $r -ErrorAction Stop",
            $"{cmdlet} -AssociatedNetFirewallRule $r -ErrorAction SilentlyContinue",
            StringComparison.Ordinal);
}

internal static class InternetFirewallDriftRepairTestsHelpers
{
    internal static InternetFirewallOffProfileSnapshot[] DefaultProfiles()
        =>
        [
            new("Domain", true, "Block", "False"),
            new("Private", true, "Block", "False"),
            new("Public", true, "Block", "False"),
        ];
}

internal sealed class FailClosedCaptureRunner : IInternetFirewallDriftScriptRunner
{
    private readonly string _captureStdout;
    private readonly bool _failRun;

    internal FailClosedCaptureRunner(
        string captureStdout,
        InternetFirewallOffProfileSnapshot[] profiles,
        bool failRun = false)
    {
        _captureStdout = captureStdout;
        _failRun = failRun;
    }

    public bool ValidateStepFitsCommandLine(string script) => true;

    public bool TryRunStep(string script, int budgetMs, string stepName, out string stdout, out string stderr)
    {
        if (_failRun && stepName == "drift_capture")
        {
            stdout = "";
            stderr = "";
            return false;
        }

        stdout = stepName == "drift_capture"
            ? _captureStdout
            : "";
        stderr = "";
        return true;
    }
}