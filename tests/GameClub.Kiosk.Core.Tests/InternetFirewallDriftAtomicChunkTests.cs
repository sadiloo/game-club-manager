using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using GameClub.Kiosk.Core.Guard;
using Xunit;
using Xunit.Abstractions;

namespace GameClub.Kiosk.Core.Tests;

[Trait("Category", "PcInternetFirewall")]
[Collection("PcInternetFirewallPwsh")]
public sealed class InternetFirewallDriftAtomicChunkTests
{
    private const string Group = InternetFirewallMergedOffScriptBuilder.GroupName;
    private readonly ITestOutputHelper _output;

    public InternetFirewallDriftAtomicChunkTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void drift_inplace_update_steps_never_orphan_associated_rule_variable()
    {
        Console.WriteLine("K1R13_F1_ORPHAN_USE_BODY_START");
        _output.WriteLine("K1R13_F1_ORPHAN_USE_BODY_START");
        var (desired, ops) = BuildInPlaceProgramPlan(40);
        var steps = InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptSteps(false, ops);
        Assert.True(
            steps.Count > 1,
            "K1R13_F1_PRECOND_SPLIT expected plan to split into multiple steps at real budget");
        Console.WriteLine("K1R13_F1_ORPHAN_USE_BEFORE_ASSERTS steps=" + steps.Count);
        _output.WriteLine("K1R13_F1_ORPHAN_USE_BEFORE_ASSERTS steps=" + steps.Count);

        for (var i = 0; i < steps.Count; i++)
        {
            var step = steps[i];
            var lines = step.Replace("\r\n", "\n").Split('\n');
            var assigned = false;
            for (var li = 0; li < lines.Length; li++)
            {
                var line = lines[li];
                if (line.Contains("$__gcmRule = Get-NetFirewallRule", StringComparison.Ordinal))
                {
                    assigned = true;
                }

                if (line.Contains("-AssociatedNetFirewallRule $__gcmRule", StringComparison.Ordinal))
                {
                    Assert.True(
                        assigned,
                        $"K1R13_F1_ORPHAN_USE step={i} line={li}: -AssociatedNetFirewallRule $__gcmRule without prior assignment in same step");
                }
            }
        }

        // Full op atomicity: every in-place Update's lines appear together in one step (kills M-F1b).
        foreach (var op in ops.Where(o => o.Kind == InternetFirewallDriftRepairOpKind.Update
                     && string.Equals(o.LegacyRuleNameToRemove, o.Rule.Name, StringComparison.Ordinal)))
        {
            var body = string.Join("\n", InternetFirewallMergedOffScriptBuilder.BuildInPlaceRuleUpdateLines(op.Rule));
            Assert.True(
                steps.Any(s => s.Replace("\r\n", "\n").Contains(body, StringComparison.Ordinal)),
                "K1R13_F1_OP_ATOMIC in-place op lines must stay in one step");
        }
    }

    [Fact]
    public void drift_inplace_40_steps_each_fresh_pwsh_reject_null_associated_and_converge()
    {
        Console.WriteLine("K1R13_F1_STEP_RC_BODY_START");
        _output.WriteLine("K1R13_F1_STEP_RC_BODY_START");
        var ps = DriftCapturePesterHost.ResolvePowerShellRequired();
        var (desired, ops) = BuildInPlaceProgramPlan(40);
        var steps = InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptSteps(false, ops);
        Assert.True(steps.Count > 1, "K1R13_F1_PRECOND_SPLIT");

        var statePath = Path.Combine(Path.GetTempPath(), "gcm-f1-state-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var seed = BuildDriftedActual(desired);
            InternetFirewallDriftRepairPwshHarness.WriteStateFile(statePath, seed);
            Console.WriteLine("K1R13_F1_STEP_RC_BEFORE_ASSERTS steps=" + steps.Count);
            _output.WriteLine("K1R13_F1_STEP_RC_BEFORE_ASSERTS steps=" + steps.Count);

            for (var i = 0; i < steps.Count; i++)
            {
                var script = InternetFirewallDriftRepairPwshHarness.BuildFileBackedHarness(statePath)
                    + "\n" + steps[i] + "\n";
                var run = DriftCapturePesterHost.RunEncoded(ps, script);
                Assert.True(
                    run.ExitCode == 0,
                    $"K1R13_F1_STEP_RC step={i} rc={run.ExitCode} stderr={run.Stderr} stdout={run.Stdout}");
                Assert.Contains("drift_repair_ok", run.Stdout, StringComparison.Ordinal);
            }

            var final = InternetFirewallDriftRepairPwshHarness.ReadStateFile(statePath);
            Assert.True(
                InternetFirewallDriftCompare.SetsMatch(desired, final),
                "K1R13_F1_FINAL_STATE desired vs harness state after per-step fresh pwsh");
        }
        finally
        {
            TryDelete(statePath);
        }
    }

    [Theory]
    [InlineData(16)]
    [InlineData(18)]
    [InlineData(30)]
    [InlineData(100)]
    public void drift_inplace_one_pass_repairs_all_then_noop(int n)
    {
        var id = "K1R13_F1_ONEPASS_N" + n;
        Console.WriteLine(id + "_BODY_START");
        _output.WriteLine(id + "_BODY_START");
        var programs = Enumerable.Range(0, n).Select(i => $@"C:\Games\App{i}\game.exe").ToArray();
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, programs);
        var actual = BuildDriftedActual(desired);
        var runner = new FileBackedSimRunner(actual);
        Console.WriteLine(id + "_BEFORE_ASSERTS");
        _output.WriteLine(id + "_BEFORE_ASSERTS");

        var first = InternetFirewallOffDriftPass.Run(Group, ["203.0.113.10"], 5225, programs, 60_000, runner);
        Assert.True(
            first.Kind == InternetFirewallDriftPassResultKind.Repaired,
            $"{id} expected Repaired got Kind={first.Kind} Outcome={first.Outcome} steps={first.PowerShellStepCount}");
        Assert.True(
            runner.AllowAnyProgramHoleCount() == 0,
            $"{id} allow-any holes remain={runner.AllowAnyProgramHoleCount()}");

        var second = InternetFirewallOffDriftPass.Run(Group, ["203.0.113.10"], 5225, programs, 60_000, runner);
        Assert.True(
            second.Kind == InternetFirewallDriftPassResultKind.Noop,
            $"{id} second pass expected Noop got Kind={second.Kind} Outcome={second.Outcome}");
    }


    [Fact]
    public void drift_rename_update_new_and_remove_stay_atomic_in_one_step()
    {
        Console.WriteLine("K1R13_F1_PAIR_SPLIT_BODY_START");
        _output.WriteLine("K1R13_F1_PAIR_SPLIT_BODY_START");
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, []);
        var server = desired.Single(r => r.Name == InternetFirewallCheckpointRuleNames.Server);
        var legacyGuid = Guid.NewGuid().ToString("D");
        var legacy = server with { Name = legacyGuid, RemoteAddress = "Any" };
        var actual = desired.Select(r => r.Name == server.Name ? legacy : r).ToList();
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, actual).ToList();
        Assert.Contains(ops, o => o.Kind == InternetFirewallDriftRepairOpKind.Update
            && o.LegacyRuleNameToRemove == legacyGuid
            && o.Rule.Name == server.Name);
        // Pad with many in-place program updates so budget forces multiple steps.
        var programs = Enumerable.Range(0, 40).Select(i => $@"C:\Pad\App{i}.exe").ToArray();
        var desiredPad = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, programs);
        var actualPad = desiredPad.Select(r => string.IsNullOrWhiteSpace(r.Program) ? r : r with { Program = null }).ToList();
        // Replace server in pad sets with the legacy rename scenario.
        actualPad = actualPad.Select(r => r.Name == server.Name ? legacy : r).ToList();
        var opsPad = InternetFirewallDriftCompare.PlanRepair(desiredPad, actualPad).ToList();
        var steps = InternetFirewallMergedOffScriptBuilder.BuildDriftRepairScriptSteps(false, opsPad);
        Assert.True(steps.Count > 1, "K1R13_F1_PRECOND_SPLIT");
        Console.WriteLine("K1R13_F1_PAIR_SPLIT_BEFORE_ASSERTS steps=" + steps.Count);
        _output.WriteLine("K1R13_F1_PAIR_SPLIT_BEFORE_ASSERTS steps=" + steps.Count);
        var stepWithNew = steps.Single(s => s.Contains("New-NetFirewallRule", StringComparison.Ordinal)
            && s.Contains(server.Name, StringComparison.Ordinal));
        Assert.True(
            stepWithNew.Contains("Remove-NetFirewallRule", StringComparison.Ordinal)
            && stepWithNew.Contains(legacyGuid, StringComparison.Ordinal),
            "K1R13_F1_PAIR_SPLIT New-then-Remove pair split across steps");
    }

    internal static (IReadOnlyList<InternetFirewallOffRuleSnapshot> Desired, List<InternetFirewallDriftRepairOp> Ops)
        BuildInPlaceProgramPlan(int programCount)
    {
        var programs = Enumerable.Range(0, programCount).Select(i => $@"C:\Games\App{i}\game.exe").ToArray();
        var desired = InternetFirewallOffDesiredRules.Build(Group, ["203.0.113.10"], 5225, programs);
        var actual = BuildDriftedActual(desired);
        var ops = InternetFirewallDriftCompare.PlanRepair(desired, actual).ToList();
        Assert.Equal(programCount, ops.Count(o => o.Kind == InternetFirewallDriftRepairOpKind.Update));
        return (desired, ops);
    }

    internal static List<InternetFirewallOffRuleSnapshot> BuildDriftedActual(
        IReadOnlyList<InternetFirewallOffRuleSnapshot> desired)
        => desired
            .Select(r => string.IsNullOrWhiteSpace(r.Program)
                ? r
                : r with { Program = null })
            .ToList();

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // best effort
        }
    }

    /// <summary>
    /// Capture/verify via C# JSON from state; repair steps via fresh pwsh + file-backed harness
    /// that rejects null -AssociatedNetFirewallRule (Windows semantics).
    /// </summary>
    private sealed class FileBackedSimRunner : IInternetFirewallDriftScriptRunner
    {
        private readonly string _statePath;
        private List<InternetFirewallOffRuleSnapshot> _rules;
        private readonly Dictionary<string, (bool Enabled, string DefaultOutbound, string AllowLocal)> _profiles =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["Domain"] = (true, "Block", "False"),
                ["Private"] = (true, "Block", "False"),
                ["Public"] = (true, "Block", "False"),
            };

        public FileBackedSimRunner(List<InternetFirewallOffRuleSnapshot> seed)
        {
            _rules = seed.ToList();
            _statePath = Path.Combine(Path.GetTempPath(), "gcm-f1-pass-" + Guid.NewGuid().ToString("N") + ".json");
            InternetFirewallDriftRepairPwshHarness.WriteStateFile(_statePath, _rules);
        }

        public int AllowAnyProgramHoleCount()
            => _rules.Count(r =>
                r.Name.StartsWith("gcm.CheckpointInternetOff.Program.", StringComparison.Ordinal)
                && string.IsNullOrWhiteSpace(r.Program));

        public bool ValidateStepFitsCommandLine(string script)
            => InternetPowerShellEncodedCommandBudget.FitsWindowsLimit(script);

        public bool TryRunStep(string script, int budgetMs, string stepName, out string stdout, out string stderr)
        {
            stdout = "";
            stderr = "";
            if (script.Contains("ConvertTo-Json", StringComparison.Ordinal)
                && !script.Contains("drift_repair_ok", StringComparison.Ordinal))
            {
                stdout = BuildCaptureJson();
                return true;
            }

            var ps = DriftCapturePesterHost.ResolvePowerShellRequired();
            InternetFirewallDriftRepairPwshHarness.WriteStateFile(_statePath, _rules);
            var full = InternetFirewallDriftRepairPwshHarness.BuildFileBackedHarness(_statePath) + "\n" + script;
            var run = DriftCapturePesterHost.RunEncoded(ps, full);
            stdout = run.Stdout;
            stderr = run.Stderr;
            if (run.ExitCode != 0)
            {
                return true; // pass interprets missing marker as Failed
            }

            _rules = InternetFirewallDriftRepairPwshHarness.ReadStateFile(_statePath).ToList();
            return true;
        }

        private string BuildCaptureJson()
        {
            var rules = _rules.Select(r => new Dictionary<string, object?>
            {
                ["Name"] = r.Name,
                ["DisplayName"] = r.DisplayName,
                ["Direction"] = r.Direction,
                ["Action"] = r.Action,
                ["Enabled"] = r.Enabled,
                ["Profile"] = r.Profile,
                ["Group"] = r.Group,
                ["Program"] = string.IsNullOrWhiteSpace(r.Program) ? "Any" : r.Program,
                ["Protocol"] = r.Protocol,
                ["LocalPort"] = r.LocalPort ?? "Any",
                ["RemotePort"] = r.RemotePort ?? "Any",
                ["RemoteAddress"] = string.IsNullOrWhiteSpace(r.RemoteAddress) ? "Any" : r.RemoteAddress,
            }).ToList();
            var profiles = _profiles.Select(kv => new Dictionary<string, object?>
            {
                ["Name"] = kv.Key,
                ["Enabled"] = kv.Value.Enabled,
                ["DefaultOutboundAction"] = kv.Value.DefaultOutbound,
                ["AllowLocalFirewallRules"] = kv.Value.AllowLocal,
            }).ToList();
            return JsonSerializer.Serialize(new { rules, profiles });
        }
    }
}
