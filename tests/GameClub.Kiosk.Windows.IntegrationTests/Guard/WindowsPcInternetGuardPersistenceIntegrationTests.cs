#if NET48
#nullable disable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using GameClub.Kiosk.Core.Guard;
using GameClub.Kiosk.Core.Lease;
using GameClub.Kiosk.Core.Protocol;
using GameClub.Kiosk.Guard.Internet;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.OpenSsl;
using Org.BouncyCastle.Security;
using Xunit;
using Xunit.Abstractions;

namespace GameClub.Kiosk.Windows.IntegrationTests.Guard;

/// <summary>Brief §10.4.5–10.4.6 — Guard persistence, drift, and pipe replay on windows-2022.</summary>
[Collection(PcInternetFirewallWindowsIntegrationCollection.Name)]
[Trait("Category", "PcInternetFirewall")]
public sealed class WindowsPcInternetGuardPersistenceIntegrationTests
{
    private readonly ITestOutputHelper _output;

    public WindowsPcInternetGuardPersistenceIntegrationTests(ITestOutputHelper output) => _output = output;
    private static void RequireWindowsAdmin()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            FirewallTestConsoleDiagnostics.FailAssertion("Windows-only Guard internet integration.");
        }

        if (!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
        {
            FirewallTestConsoleDiagnostics.FailAssertion("Administrator elevation required for Guard internet integration.");
        }
    }

    private static string[] ResolveServerIps()
    {
        return Dns.GetHostAddresses("api.github.com")
            .Where(a => a.AddressFamily == AddressFamily.InterNetwork)
            .Select(a => a.ToString())
            .Distinct()
            .ToArray();
    }

    private static string ExportPublicKeyPem(RSA rsa)
    {
        var pub = DotNetUtilities.GetRsaPublicKey(rsa.ExportParameters(false));
        using var writer = new StringWriter();
        new PemWriter(writer).WriteObject(pub);
        return writer.ToString();
    }

    private static InternetGuardConfig BuildConfig(string publicKeyPem)
    {
        var ips = ResolveServerIps();
        Assert.True(ips.Length > 0, "Could not resolve api.github.com for server allow-list.");
        return new InternetGuardConfig
        {
            StationId = "CI-GUARD",
            ServerHost = "api.github.com",
            ServerPort = 443,
            ServerIps = ips,
            ServerPublicKeyPem = publicKeyPem,
            ExtraAllowPrograms = CiInternetFirewallTestHarness.ExtraAllowPrograms(),
        };
    }

    private const string TamperPreStateCaptureScript =
        "Write-Output '=== FW_PROFILES_PRE_TAMPER ==='; "
        + "Get-NetFirewallProfile -ErrorAction Stop | ForEach-Object { "
        + "Write-Output (\"PROFILE Name=$($_.Name) Enabled=$($_.Enabled) DefaultOutboundAction=$($_.DefaultOutboundAction)\") }; "
        + "Write-Output '=== FW_RULES_CHECKPOINT_INTERNET_OFF_PRE_TAMPER ==='; "
        + "Get-NetFirewallRule -Group 'Checkpoint Internet Off' -ErrorAction Stop | ForEach-Object { "
        + "Write-Output (\"RULE Name=$($_.Name) Enabled=$($_.Enabled) Action=$($_.Action) Direction=$($_.Direction)\") }";

    private const string TamperOpenEgressScript =
        "try { "
        + "Set-NetFirewallProfile -Name Domain -DefaultOutboundAction NotConfigured -ErrorAction Stop; "
        + "Set-NetFirewallProfile -Name Private -DefaultOutboundAction NotConfigured -ErrorAction Stop; "
        + "Set-NetFirewallProfile -Name Public -DefaultOutboundAction NotConfigured -ErrorAction Stop; "
        + "$rules = @(Get-NetFirewallRule -Group 'Checkpoint Internet Off' -ErrorAction Stop); "
        + "if ($rules.Count -eq 0) { throw [System.InvalidOperationException]::new('Checkpoint Internet Off rule group empty before rule remove') }; "
        + "$removed = 0; "
        + "foreach ($rule in @(Get-NetFirewallRule -Group 'Checkpoint Internet Off' -ErrorAction SilentlyContinue)) { "
        + "$name = $rule.Name; "
        + "if (-not (Get-NetFirewallRule -Name $name -ErrorAction SilentlyContinue)) { continue }; "
        + "Remove-NetFirewallRule -Name $name -ErrorAction Stop; $removed++ }; "
        + "if ($removed -lt 1) { throw [System.InvalidOperationException]::new('Checkpoint Internet Off tamper removed zero rules') }; "
        + "Write-Output (\"TAMPER_RULES_REMOVED_COUNT=\" + $removed); "
        + "exit 0 } catch { "
        + "Write-Output ('TAMPER_PS_EXIT_DIAGNOSTIC exit_code=1'); "
        + "Write-Output ('EXCEPTION_TYPE=' + $_.Exception.GetType().FullName); "
        + "Write-Output ('EXCEPTION_TOSTRING=' + $_.Exception.ToString()); "
        + "Write-Output ('SCRIPT_STACK_TRACE=' + $_.ScriptStackTrace); "
        + "if ($Error.Count -gt 0) { Write-Output ('ERROR_0_TOSTRING=' + $Error[0].ToString()) }; "
        + "Write-Output ('LASTEXITCODE=' + $LASTEXITCODE); "
        + "exit 1 }";

    private static int CountCheckpointOffRulesInCapture(string capture)
    {
        if (string.IsNullOrEmpty(capture))
        {
            return 0;
        }

        return capture.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Count(l => l.StartsWith("RULE Name=", StringComparison.Ordinal));
    }

    private static int ParseTamperRulesRemovedCount(string stdout)
    {
        if (string.IsNullOrEmpty(stdout))
        {
            return 0;
        }

        foreach (var line in stdout.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            const string prefix = "TAMPER_RULES_REMOVED_COUNT=";
            if (line.StartsWith(prefix, StringComparison.Ordinal)
                && int.TryParse(line.Substring(prefix.Length), out var count))
            {
                return count;
            }
        }

        return 0;
    }

    private static void TamperOpenEgressOrFail(string phase)
    {
        var preState = WindowsIntegrationRunPowerShell.RunResult(TamperPreStateCaptureScript);
        if (preState.ExitCode != 0)
        {
            FirewallTestConsoleDiagnostics.Fail(
                phase,
                $"phase={phase}: pre-tamper firewall state capture failed. "
                + $"exitCode={preState.ExitCode} stdout={preState.StdOut} stderr={preState.StdErr}",
                preState: preState,
                preStateScript: TamperPreStateCaptureScript);
        }

        var tamper = WindowsIntegrationRunPowerShell.RunResult(TamperOpenEgressScript);
        if (tamper.ExitCode == 0)
        {
            var removed = ParseTamperRulesRemovedCount(tamper.StdOut);
            if (removed < 1)
            {
                FirewallTestConsoleDiagnostics.Fail(
                    phase,
                    $"phase={phase}: egress tamper reported zero rules removed. "
                    + $"removed_count={removed} stdout={tamper.StdOut} preTamperState={preState.StdOut}",
                    tamper: tamper,
                    tamperScript: TamperOpenEgressScript,
                    preState: preState,
                    preStateScript: TamperPreStateCaptureScript);
            }

            return;
        }

        FirewallTestConsoleDiagnostics.Fail(
            phase,
            $"phase={phase}: egress tamper failed (single run). "
            + $"exitCode={tamper.ExitCode} stdout={tamper.StdOut} stderr={tamper.StdErr} "
            + $"preTamperState={preState.StdOut}",
            tamper: tamper,
            tamperScript: TamperOpenEgressScript,
            preState: preState,
            preStateScript: TamperPreStateCaptureScript);
    }

    [Fact(Timeout = 60_000)]
    public async Task internet_corrupt_guard_config_still_launches_shell_within_shell_gate()
    {
        RequireWindowsAdmin();
        var logOffset = GuardWatchdogTimelineReader.CurrentLogLength();
        Directory.CreateDirectory(Path.GetDirectoryName(InternetGuardPaths.ConfigPath)!);
        string prior = null;
        if (File.Exists(InternetGuardPaths.ConfigPath))
        {
            prior = File.ReadAllText(InternetGuardPaths.ConfigPath);
        }

        File.WriteAllText(InternetGuardPaths.ConfigPath, "{ not-valid-json");
        Process guard = null;
        try
        {
            guard = GuardProcessStart.StartGuard();
            var deadline = DateTime.UtcNow.AddSeconds(25);
            while (DateTime.UtcNow < deadline)
            {
                var launched = GuardWatchdogTimelineReader.ReadLinesSince(logOffset)
                    .Any(l => l.Contains("guard.restart", StringComparison.Ordinal)
                        && l.Contains("launched_pid_", StringComparison.Ordinal));
                if (launched)
                {
                    return;
                }

                await Task.Delay(500);
            }

            FirewallTestConsoleDiagnostics.FailAssertion(
                nameof(internet_corrupt_guard_config_still_launches_shell_within_shell_gate),
                "Corrupt internet guard config must not block kiosk shell launch (shell gate / MarkReady).");
        }
        finally
        {
            if (guard is not null)
            {
                GuardProcessLifecycle.StopGuardProcessTree(guard, TimeSpan.FromSeconds(8));
                guard.Dispose();
            }

            CiGuardKioskProcessCleanup.KillOrphanedGuardAndKiosk(nameof(internet_corrupt_guard_config_still_launches_shell_within_shell_gate));

            if (prior is not null)
            {
                File.WriteAllText(InternetGuardPaths.ConfigPath, prior);
            }
            else
            {
                TryDelete(InternetGuardPaths.ConfigPath);
            }
        }
    }

    [Fact(Timeout = 120_000)]
    public async Task internet_off_guard_process_restart_reasserts_before_pipe_ready()
    {
        RequireWindowsAdmin();
        var timeline = Stopwatch.StartNew();
        void GuardTimeline(string evt) =>
            Console.WriteLine($"GUARD_TIMELINE ms={timeline.ElapsedMilliseconds} event={evt}");

        using var rsa = RSA.Create(2048);
        var pub = ExportPublicKeyPem(rsa);
        var config = BuildConfig(pub);
        var applier = new InternetFirewallApplier();
        Process guard = null;
        Process guard2 = null;
        try
        {
            Assert.Equal("applied", applier.ApplyWithStoreEcho(config, on: false));
            Assert.False(TryTcp("1.1.1.1", 443, 2_000));
            GuardTimeline("initial_off_applied");

            var offPayload = new InternetCommandPayload
            {
                StationId = config.StationId,
                Epoch = Guid.NewGuid(),
                Version = 1,
                On = false,
                IssuedAtUtc = DateTime.UtcNow,
            };
            InternetVerifiedStateFile.Save(InternetGuardPaths.StatePath, offPayload);

            WriteInternetConfig(config);
            var guard1LogOffset = GuardWatchdogTimelineReader.CurrentLogLength();
            guard = GuardProcessStart.StartGuard();
            GuardTimeline($"guard1_start pid={guard.Id}");
            // Early reassert OFF apply measured 4.0–6.0 s in CI; 30 s is ~5× margin for deterministic wait.
            await GuardWatchdogTimelineReader.WaitForTimelineMarkerAsync(
                guard1LogOffset,
                "early_reassert_off_lock_exit",
                TimeSpan.FromSeconds(30));

            Assert.False(TryTcp("1.1.1.1", 443, 2_000), "OFF must persist while Guard is running.");
            GuardTimeline("guard1_stop_begin");
            GuardProcessLifecycle.StopGuardProcessTree(guard, TimeSpan.FromSeconds(8));
            guard.Dispose();
            guard = null;
            GuardTimeline("guard1_stop_end");
            GuardProcessLifecycle.StopOrphanedInternetPowerShell(TimeSpan.FromSeconds(5));
            await Task.Delay(500);
            CiGuardKioskProcessCleanup.KillOrphanedGuardAndKiosk(nameof(internet_off_guard_process_restart_reasserts_before_pipe_ready));
            AssertNoKioskShellRunning();

            var offGroupCountText = WindowsIntegrationRunPowerShell.Run(
                "(Get-NetFirewallRule -Group 'Checkpoint Internet Off' -ErrorAction SilentlyContinue | Measure-Object).Count").Trim();
            Assert.True(
                int.TryParse(offGroupCountText, out var offGroupCount) && offGroupCount > 0,
                "precondition: Checkpoint Internet Off rule group must be non-empty before tamper.");

            TamperOpenEgressOrFail(nameof(internet_off_guard_process_restart_reasserts_before_pipe_ready));
            Assert.True(TryTcp("1.1.1.1", 443, 3_000), "Sanity: profile tamper must temporarily open egress.");
            GuardTimeline("tamper_egress_open");

            CiGuardKioskProcessCleanup.KillOrphanedGuardAndKiosk(nameof(internet_off_guard_process_restart_reasserts_before_pipe_ready) + "_pre_guard2");
            AssertNoKioskShellRunning();
            var guard2LogOffset = GuardWatchdogTimelineReader.CurrentLogLength();
            guard2 = GuardProcessStart.StartGuard();
            GuardTimeline($"guard2_start pid={guard2.Id}");
            await GuardWatchdogTimelineReader.WaitForTimelineMarkerAsync(
                guard2LogOffset,
                "GUARD_TIMELINE event=pipe_listening",
                TimeSpan.FromSeconds(20));
            GuardTimeline("pipe_listening_seen");

            var pipeClient = new GuardInternetClient();
            await pipeClient.GetStatusAsync();
            GuardTimeline("guard2_status_ok");

            await GuardWatchdogTimelineReader.WaitForTimelineMarkerAsync(
                guard2LogOffset,
                "early_reassert_off_lock_enter",
                TimeSpan.FromSeconds(20));
            var offDuringHold = Sign(rsa, new InternetCommandPayload
            {
                StationId = config.StationId,
                Epoch = offPayload.Epoch,
                Version = offPayload.Version + 1,
                On = false,
                IssuedAtUtc = DateTime.UtcNow,
            });
            _ = pipeClient.ApplyAsync(offDuringHold);
            GuardTimeline("guard2_off_apply_during_hold");

            var restored = DateTime.UtcNow.AddSeconds(15);
            while (DateTime.UtcNow < restored)
            {
                if (!TryTcp("1.1.1.1", 443, 500))
                {
                    GuardTimeline($"first_egress_blocked ms={timeline.ElapsedMilliseconds}");
                    await GuardWatchdogTimelineReader.WaitForTimelineMarkerAsync(
                        guard2LogOffset,
                        "guard.restart launched_pid_",
                        TimeSpan.FromSeconds(15));
                    await GuardWatchdogTimelineReader.WaitForTimelineMarkerAsync(
                        guard2LogOffset,
                        "GUARD_TIMELINE event=pipe_ready",
                        TimeSpan.FromSeconds(30));
                    GuardWatchdogTimelineReader.AssertExactlyOneGuardRestart(guard2LogOffset);
                    GuardWatchdogTimelineReader.AssertPipeRestartHandlingOrder(
                        guard2LogOffset,
                        line => GuardTimeline($"watchdog {line}"));
                    GuardWatchdogTimelineReader.AssertEarlyOffReassertBeforePipeReady(
                        guard2LogOffset,
                        line => GuardTimeline($"watchdog {line}"));
                    return;
                }

                await Task.Delay(500);
            }

            GuardTimeline("timeout egress_still_open");
            foreach (var line in GuardWatchdogTimelineReader.ReadLinesSince(guard2LogOffset))
            {
                if (line.Contains("GUARD_TIMELINE", StringComparison.Ordinal)
                    || line.Contains("PIPE_TIMELINE", StringComparison.Ordinal))
                {
                    GuardTimeline($"watchdog {line}");
                }
            }

            FirewallTestConsoleDiagnostics.FailAssertion(
                nameof(internet_off_guard_process_restart_reasserts_before_pipe_ready),
                "Guard restart must re-assert OFF rules before serving pipe (egress still blocked within 10s).");
        }
        finally
        {
            if (guard2 is not null)
            {
                GuardProcessLifecycle.StopGuardProcessTree(guard2, TimeSpan.FromSeconds(8));
                guard2.Dispose();
            }

            if (guard is not null)
            {
                GuardProcessLifecycle.StopGuardProcessTree(guard, TimeSpan.FromSeconds(8));
                guard.Dispose();
            }

            CiGuardKioskProcessCleanup.KillOrphanedGuardAndKiosk(nameof(internet_off_guard_process_restart_reasserts_before_pipe_ready));

            applier.RunResetScript();
            TryDelete(InternetGuardPaths.ConfigPath);
            TryDelete(InternetGuardPaths.StatePath);
        }
    }

    private static string CaptureFirewallRuleStateForDiagnostics()
    {
        return WindowsIntegrationRunPowerShell.RunResult(TamperPreStateCaptureScript).StdOut?.Trim() ?? "(capture failed)";
    }

    private string BuildDriftWatchdogFailureReport(
        string phase,
        int harnessIntervalMs,
        DateTime restoreDeadlineUtc,
        DateTime tamperUtc,
        IReadOnlyList<string> egressCheckLines,
        long watchdogLogOffset)
    {
        var watchdogLines = GuardWatchdogTimelineReader.ReadLinesSince(watchdogLogOffset)
            .Where(l => l.Contains("drift", StringComparison.OrdinalIgnoreCase)
                || l.Contains("PIPE_TIMELINE", StringComparison.Ordinal)
                || l.Contains("early_reassert", StringComparison.OrdinalIgnoreCase)
                || l.Contains("reconcile", StringComparison.OrdinalIgnoreCase)
                || l.Contains("pipe_gate", StringComparison.Ordinal))
            .ToList();
        var sb = new StringBuilder();
        sb.AppendLine($"phase={phase}");
        sb.AppendLine($"harness_interval_ms={harnessIntervalMs}");
        sb.AppendLine($"restore_deadline_utc={restoreDeadlineUtc:O} now_utc={DateTime.UtcNow:O}");
        sb.AppendLine($"tamper_utc={tamperUtc:O}");
        sb.AppendLine("egress_checks:");
        foreach (var line in egressCheckLines)
        {
            sb.AppendLine("  " + line);
        }

        sb.AppendLine("watchdog_timeline:");
        foreach (var line in watchdogLines)
        {
            sb.AppendLine("  " + line);
        }

        sb.AppendLine("firewall_state_at_failure:");
        sb.AppendLine(CaptureFirewallRuleStateForDiagnostics());
        return sb.ToString();
    }

    [Fact(Timeout = 90_000)]
    public async Task internet_off_drift_restores_deleted_rule_within_harness_interval()
    {
        RequireWindowsAdmin();
        var prior = Environment.GetEnvironmentVariable("CHECKPOINT_INTERNET_DRIFT_INTERVAL_MS");
        Environment.SetEnvironmentVariable("CHECKPOINT_INTERNET_DRIFT_INTERVAL_MS", "3000");
        const int harnessIntervalMs = 3000;
        using var rsa = RSA.Create(2048);
        var pub = ExportPublicKeyPem(rsa);
        var config = BuildConfig(pub);
        var applier = new InternetFirewallApplier();
        CancellationTokenSource cts = null;
        Thread pipeThread = null;
        var watchdogLogOffset = GuardWatchdogTimelineReader.CurrentLogLength();
        try
        {
            Assert.Equal("applied", applier.ApplyWithStoreEcho(config, on: false));
            var offPayload = new InternetCommandPayload
            {
                StationId = config.StationId,
                Epoch = Guid.NewGuid(),
                Version = 1,
                On = false,
                IssuedAtUtc = DateTime.UtcNow,
            };
            InternetVerifiedStateFile.Save(InternetGuardPaths.StatePath, offPayload);

            cts = new CancellationTokenSource();
            var server = new InternetPipeServer(config);
            pipeThread = new Thread(() => server.Run(cts.Token)) { IsBackground = true, Name = "TestInternetPipe" };
            pipeThread.Start();

            await GuardWatchdogTimelineReader.WaitForDriftWatchdogStartedOrFailAsync(
                watchdogLogOffset,
                TimeSpan.FromSeconds(60),
                nameof(internet_off_drift_restores_deleted_rule_within_harness_interval),
                _output,
                pollMs: 100,
                firewallGroupSnapshot: CaptureFirewallRuleStateForDiagnostics);

            var idleWaitOffset = GuardWatchdogTimelineReader.CurrentLogLength();
            await GuardWatchdogTimelineReader.WaitForTimelineMarkerOrFailAsync(
                idleWaitOffset,
                "GUARD_TIMELINE event=idle_before_tamper",
                TimeSpan.FromSeconds(60),
                nameof(internet_off_drift_restores_deleted_rule_within_harness_interval) + ":idle_before_tamper",
                _output,
                pollMs: 100,
                firewallGroupSnapshot: CaptureFirewallRuleStateForDiagnostics);

            var preTamperRules = CountCheckpointOffRulesInCapture(
                WindowsIntegrationRunPowerShell.RunResult(TamperPreStateCaptureScript).StdOut);
            TamperOpenEgressOrFail(nameof(internet_off_drift_restores_deleted_rule_within_harness_interval));
            var watchdogLogOffsetAfterTamper = GuardWatchdogTimelineReader.CurrentLogLength();
            var postTamperRules = CountCheckpointOffRulesInCapture(CaptureFirewallRuleStateForDiagnostics());
            Assert.True(
                preTamperRules > postTamperRules,
                $"Tamper must drop Checkpoint Internet Off rule count (before={preTamperRules} after={postTamperRules}).");
            var tamperUtc = DateTime.UtcNow;
            Assert.True(TryTcp("1.1.1.1", 443, 2_000), "Profile tamper must temporarily allow egress.");

            var restoreDeadline = DateTime.UtcNow.AddSeconds(15);
            var egressCheckLines = new List<string>();
            while (DateTime.UtcNow < restoreDeadline)
            {
                var now = DateTime.UtcNow;
                var tcpOpen = TryTcp("1.1.1.1", 443, 500);
                egressCheckLines.Add($"utc={now:O} tcp_1_1_1_1_443_open={tcpOpen} rule_state={CaptureFirewallRuleStateForDiagnostics().Replace('\n', '|')}");
                if (!tcpOpen)
                {
                    var sinceTamper = GuardWatchdogTimelineReader.ReadLinesSince(watchdogLogOffsetAfterTamper);
                    Assert.True(
                        sinceTamper.Any(l =>
                            l.Contains("drift_watchdog_immediate_reassert", StringComparison.Ordinal)
                            || l.Contains("pipe_gate_acquire role=drift", StringComparison.Ordinal)),
                        "Drift watchdog must log a restore pass after tamper (immediate reassert or drift gate).");
                    Assert.True(
                        sinceTamper.Any(l => l.Contains("drift_repair_applied single_pass=1", StringComparison.Ordinal)),
                        "Drift watchdog must log drift repair after tamper (new log lines only).");
                    return;
                }

                await Task.Delay(500);
            }

            var report = BuildDriftWatchdogFailureReport(
                nameof(internet_off_drift_restores_deleted_rule_within_harness_interval),
                harnessIntervalMs,
                restoreDeadline,
                tamperUtc,
                egressCheckLines,
                watchdogLogOffset);
            FirewallTestConsoleDiagnostics.FailAssertion(
                nameof(internet_off_drift_restores_deleted_rule_within_harness_interval),
                "Drift watchdog must restore OFF rules within 15s when harness interval is 3s. " + report,
                _output);
        }
        finally
        {
            InternetPipeServerTestTeardown.Stop(cts, pipeThread);
            applier.RunResetScript();
            TryDelete(InternetGuardPaths.StatePath);
            Environment.SetEnvironmentVariable("CHECKPOINT_INTERNET_DRIFT_INTERVAL_MS", prior);
        }
    }

    [Fact(Timeout = 90_000)]
    public async Task internet_off_drift_watchdog_starts_when_early_reassert_apply_hangs()
    {
        RequireWindowsAdmin();
        var priorDrift = Environment.GetEnvironmentVariable("CHECKPOINT_INTERNET_DRIFT_INTERVAL_MS");
        var priorWait = Environment.GetEnvironmentVariable("CHECKPOINT_INTERNET_DRIFT_START_WAIT_MS");
        var priorReconcile = Environment.GetEnvironmentVariable("CHECKPOINT_INTERNET_RECONCILE_TIMEOUT_MS");
        Environment.SetEnvironmentVariable("CHECKPOINT_INTERNET_DRIFT_INTERVAL_MS", "500");
        Environment.SetEnvironmentVariable("CHECKPOINT_INTERNET_DRIFT_START_WAIT_MS", "2000");
        Environment.SetEnvironmentVariable("CHECKPOINT_INTERNET_RECONCILE_TIMEOUT_MS", "2000");
        using var rsa = RSA.Create(2048);
        var config = BuildConfig(ExportPublicKeyPem(rsa));
        var hung = new HungEarlyReassertInternetFirewallApplier();
        CancellationTokenSource cts = null;
        Thread pipeThread = null;
        var logOffset = GuardWatchdogTimelineReader.CurrentLogLength();
        try
        {
            Assert.Equal("applied", hung.ApplyWithStoreEcho(config, on: false));
            var offPayload = new InternetCommandPayload
            {
                StationId = config.StationId,
                Epoch = Guid.NewGuid(),
                Version = 1,
                On = false,
                IssuedAtUtc = DateTime.UtcNow,
            };
            InternetVerifiedStateFile.Save(InternetGuardPaths.StatePath, offPayload);
            cts = new CancellationTokenSource();
            pipeThread = new Thread(() => new InternetPipeServer(config, hung).Run(cts.Token))
            {
                IsBackground = true,
                Name = "TestInternetPipeHungEarly",
            };
            pipeThread.Start();

            await GuardWatchdogTimelineReader.WaitForDriftWatchdogStartedOrFailAsync(
                logOffset,
                TimeSpan.FromSeconds(15),
                nameof(internet_off_drift_watchdog_starts_when_early_reassert_apply_hangs),
                _output,
                firewallGroupSnapshot: CaptureFirewallRuleStateForDiagnostics);

            var startedLines = GuardWatchdogTimelineReader.ReadLinesSince(logOffset)
                .Where(l => l.Contains(InternetDriftWatchdogTimeline.StartedEvent, StringComparison.Ordinal))
                .ToList();
            Assert.Contains(startedLines, l => l.Contains("reason=early_reassert_timeout", StringComparison.Ordinal)
                || l.Contains("reason=ready", StringComparison.Ordinal));

            hung.Release();
            await GuardWatchdogTimelineReader.WaitForEarlyReassertOffSuccessOrFailAsync(
                logOffset,
                TimeSpan.FromSeconds(15),
                nameof(internet_off_drift_watchdog_starts_when_early_reassert_apply_hangs),
                _output,
                firewallGroupSnapshot: CaptureFirewallRuleStateForDiagnostics);
        }
        finally
        {
            hung.Release();
            InternetPipeServerTestTeardown.Stop(cts, pipeThread);
            Environment.SetEnvironmentVariable("CHECKPOINT_INTERNET_DRIFT_INTERVAL_MS", priorDrift);
            Environment.SetEnvironmentVariable("CHECKPOINT_INTERNET_DRIFT_START_WAIT_MS", priorWait);
            Environment.SetEnvironmentVariable("CHECKPOINT_INTERNET_RECONCILE_TIMEOUT_MS", priorReconcile);
            new InternetFirewallApplier().RunResetScript();
            TryDelete(InternetGuardPaths.StatePath);
        }
    }

    [Fact(Timeout = 120_000)]
    public async Task internet_off_drift_starts_when_reconcile_hangs_and_restores_deleted_rule()
    {
        RequireWindowsAdmin();
        var priorDrift = Environment.GetEnvironmentVariable("CHECKPOINT_INTERNET_DRIFT_INTERVAL_MS");
        var priorWait = Environment.GetEnvironmentVariable("CHECKPOINT_INTERNET_DRIFT_START_WAIT_MS");
        var priorReconcile = Environment.GetEnvironmentVariable("CHECKPOINT_INTERNET_RECONCILE_TIMEOUT_MS");
        Environment.SetEnvironmentVariable("CHECKPOINT_INTERNET_DRIFT_INTERVAL_MS", "3000");
        Environment.SetEnvironmentVariable("CHECKPOINT_INTERNET_DRIFT_START_WAIT_MS", "2000");
        Environment.SetEnvironmentVariable("CHECKPOINT_INTERNET_RECONCILE_TIMEOUT_MS", "2000");
        using var rsa = RSA.Create(2048);
        var config = BuildConfig(ExportPublicKeyPem(rsa));
        var applier = new InternetFirewallApplier();
        var hangRelease = new ManualResetEventSlim(false);
        CancellationTokenSource cts = null;
        Thread pipeThread = null;
        var logOffset = GuardWatchdogTimelineReader.CurrentLogLength();
        try
        {
            Assert.Equal("applied", applier.ApplyWithStoreEcho(config, on: false));
            var offPayload = new InternetCommandPayload
            {
                StationId = config.StationId,
                Epoch = Guid.NewGuid(),
                Version = 1,
                On = false,
                IssuedAtUtc = DateTime.UtcNow,
            };
            InternetVerifiedStateFile.Save(InternetGuardPaths.StatePath, offPayload);
            cts = new CancellationTokenSource();
            pipeThread = new Thread(() => new InternetPipeServer(
                    config,
                    applier,
                    new InternetPipeServerReconcileTestInjections(hangRelease))
                .Run(cts.Token))
            {
                IsBackground = true,
                Name = "TestInternetPipeHungReconcile",
            };
            pipeThread.Start();

            await GuardWatchdogTimelineReader.WaitForDriftWatchdogStartedOrFailAsync(
                logOffset,
                TimeSpan.FromSeconds(20),
                nameof(internet_off_drift_starts_when_reconcile_hangs_and_restores_deleted_rule),
                _output,
                firewallGroupSnapshot: CaptureFirewallRuleStateForDiagnostics);

            var startedLine = GuardWatchdogTimelineReader.ReadLinesSince(logOffset)
                .First(l => l.Contains(InternetDriftWatchdogTimeline.StartedEvent, StringComparison.Ordinal));
            Assert.Contains("reason=", startedLine, StringComparison.Ordinal);
            Assert.True(
                startedLine.Contains("reconcile_timeout", StringComparison.Ordinal)
                || startedLine.Contains("early_reassert_timeout", StringComparison.Ordinal),
                "watchdog must start bounded; line=" + startedLine);

            var idleWaitOffset = GuardWatchdogTimelineReader.CurrentLogLength();
            await GuardWatchdogTimelineReader.WaitForTimelineMarkerOrFailAsync(
                idleWaitOffset,
                "GUARD_TIMELINE event=idle_before_tamper",
                TimeSpan.FromSeconds(20),
                nameof(internet_off_drift_starts_when_reconcile_hangs_and_restores_deleted_rule) + ":idle_before_tamper",
                _output,
                pollMs: 100,
                firewallGroupSnapshot: CaptureFirewallRuleStateForDiagnostics);

            TamperOpenEgressOrFail(nameof(internet_off_drift_starts_when_reconcile_hangs_and_restores_deleted_rule));
            Assert.True(TryTcp("1.1.1.1", 443, 2_000), "Tamper must open egress.");

            var watchdogLogOffsetAfterTamper = GuardWatchdogTimelineReader.CurrentLogLength();
            var deadline = DateTime.UtcNow.AddSeconds(15);
            while (DateTime.UtcNow < deadline)
            {
                if (!TryTcp("1.1.1.1", 443, 500))
                {
                    var restoreLog = GuardWatchdogTimelineReader.ReadLinesSince(watchdogLogOffsetAfterTamper);
                    Assert.True(
                        restoreLog.Any(l => l.Contains("drift_watchdog_immediate_reassert", StringComparison.Ordinal)
                            || l.Contains("pipe_gate_acquire role=drift", StringComparison.Ordinal)),
                        "Drift must restore after tamper.");
                    Assert.True(
                        restoreLog.Any(l => l.Contains("drift_repair_applied single_pass=1", StringComparison.Ordinal)),
                        "Drift must restore after tamper (new log lines only).");
                    return;
                }

                await Task.Delay(500);
            }

            Assert.Fail("Drift must close egress within 15s after tamper when reconcile hang released.");
        }
        finally
        {
            hangRelease.Set();
            InternetPipeServerTestTeardown.Stop(cts, pipeThread);
            Environment.SetEnvironmentVariable("CHECKPOINT_INTERNET_DRIFT_INTERVAL_MS", priorDrift);
            Environment.SetEnvironmentVariable("CHECKPOINT_INTERNET_DRIFT_START_WAIT_MS", priorWait);
            Environment.SetEnvironmentVariable("CHECKPOINT_INTERNET_RECONCILE_TIMEOUT_MS", priorReconcile);
            applier.RunResetScript();
            TryDelete(InternetGuardPaths.StatePath);
        }
    }

    [Fact(Timeout = 90_000)]
    public async Task internet_on_drift_starts_when_reconcile_hangs()
    {
        RequireWindowsAdmin();
        var priorWait = Environment.GetEnvironmentVariable("CHECKPOINT_INTERNET_DRIFT_START_WAIT_MS");
        var priorReconcile = Environment.GetEnvironmentVariable("CHECKPOINT_INTERNET_RECONCILE_TIMEOUT_MS");
        Environment.SetEnvironmentVariable("CHECKPOINT_INTERNET_DRIFT_START_WAIT_MS", "2000");
        Environment.SetEnvironmentVariable("CHECKPOINT_INTERNET_RECONCILE_TIMEOUT_MS", "2000");
        using var rsa = RSA.Create(2048);
        var config = BuildConfig(ExportPublicKeyPem(rsa));
        var applier = new InternetFirewallApplier();
        var hangRelease = new ManualResetEventSlim(false);
        CancellationTokenSource cts = null;
        Thread pipeThread = null;
        var logOffset = GuardWatchdogTimelineReader.CurrentLogLength();
        try
        {
            Assert.Equal("applied", applier.ApplyWithStoreEcho(config, on: true));
            var onPayload = new InternetCommandPayload
            {
                StationId = config.StationId,
                Epoch = Guid.NewGuid(),
                Version = 1,
                On = true,
                IssuedAtUtc = DateTime.UtcNow,
            };
            InternetVerifiedStateFile.Save(InternetGuardPaths.StatePath, onPayload);
            cts = new CancellationTokenSource();
            pipeThread = new Thread(() => new InternetPipeServer(
                    config,
                    applier,
                    new InternetPipeServerReconcileTestInjections(hangRelease))
                .Run(cts.Token))
            {
                IsBackground = true,
                Name = "TestInternetPipeOnHungReconcile",
            };
            pipeThread.Start();

            await GuardWatchdogTimelineReader.WaitForDriftWatchdogStartedOrFailAsync(
                logOffset,
                TimeSpan.FromSeconds(20),
                nameof(internet_on_drift_starts_when_reconcile_hangs),
                _output,
                firewallGroupSnapshot: CaptureFirewallRuleStateForDiagnostics);

            var startedLine = GuardWatchdogTimelineReader.ReadLinesSince(logOffset)
                .First(l => l.Contains(InternetDriftWatchdogTimeline.StartedEvent, StringComparison.Ordinal));
            Assert.Contains("reason=", startedLine, StringComparison.Ordinal);
            Assert.Contains("reconcile_timeout", startedLine, StringComparison.Ordinal);
            Assert.DoesNotContain("drift_watchdog_aborted", startedLine, StringComparison.Ordinal);
        }
        finally
        {
            hangRelease.Set();
            InternetPipeServerTestTeardown.Stop(cts, pipeThread);
            Environment.SetEnvironmentVariable("CHECKPOINT_INTERNET_DRIFT_START_WAIT_MS", priorWait);
            Environment.SetEnvironmentVariable("CHECKPOINT_INTERNET_RECONCILE_TIMEOUT_MS", priorReconcile);
            applier.RunResetScript();
            TryDelete(InternetGuardPaths.StatePath);
        }
    }

    /// <summary>Rule deleted before pipe watchdog starts (no concurrent drift during tamper).</summary>
    [Fact(Timeout = 90_000)]
    public async Task internet_off_drift_restores_rule_deleted_before_pipe_watchdog_start()
    {
        RequireWindowsAdmin();
        var prior = Environment.GetEnvironmentVariable("CHECKPOINT_INTERNET_DRIFT_INTERVAL_MS");
        Environment.SetEnvironmentVariable("CHECKPOINT_INTERNET_DRIFT_INTERVAL_MS", "3000");
        using var rsa = RSA.Create(2048);
        var pub = ExportPublicKeyPem(rsa);
        var config = BuildConfig(pub);
        var applier = new InternetFirewallApplier();
        CancellationTokenSource cts = null;
        Thread pipeThread = null;
        try
        {
            Assert.Equal("applied", applier.ApplyWithStoreEcho(config, on: false));
            var offPayload = new InternetCommandPayload
            {
                StationId = config.StationId,
                Epoch = Guid.NewGuid(),
                Version = 1,
                On = false,
                IssuedAtUtc = DateTime.UtcNow,
            };
            InternetVerifiedStateFile.Save(InternetGuardPaths.StatePath, offPayload);

            TamperOpenEgressOrFail(nameof(internet_off_drift_restores_rule_deleted_before_pipe_watchdog_start));
            Assert.True(TryTcp("1.1.1.1", 443, 2_000), "Profile tamper must temporarily allow egress.");

            cts = new CancellationTokenSource();
            var server = new InternetPipeServer(config);
            pipeThread = new Thread(() => server.Run(cts.Token)) { IsBackground = true, Name = "TestInternetPipe" };
            pipeThread.Start();

            var deadline = DateTime.UtcNow.AddSeconds(15);
            while (DateTime.UtcNow < deadline)
            {
                await Task.Delay(500);
                if (!TryTcp("1.1.1.1", 443, 500))
                {
                    return;
                }
            }

            FirewallTestConsoleDiagnostics.FailAssertion(
                nameof(internet_off_drift_restores_rule_deleted_before_pipe_watchdog_start),
                "Drift watchdog must restore OFF rules within 15s when harness interval is 3s.");
        }
        finally
        {
            InternetPipeServerTestTeardown.Stop(cts, pipeThread);
            applier.RunResetScript();
            TryDelete(InternetGuardPaths.StatePath);
            Environment.SetEnvironmentVariable("CHECKPOINT_INTERNET_DRIFT_INTERVAL_MS", prior);
        }
    }

    [Fact(Timeout = 60_000)]
    public async Task internet_pipe_ready_logged_when_early_reassert_completes_without_pipe_client()
    {
        RequireWindowsAdmin();
        CiGuardKioskProcessCleanup.KillOrphanedGuardAndKiosk(nameof(internet_pipe_ready_logged_when_early_reassert_completes_without_pipe_client));
        AssertNoKioskShellRunning();
        using var rsa = RSA.Create(2048);
        var pub = ExportPublicKeyPem(rsa);
        var config = BuildConfig(pub);
        var applier = new InternetFirewallApplier();
        CancellationTokenSource cts = null;
        Thread pipeThread = null;
        try
        {
            Assert.Equal("applied", applier.ApplyWithStoreEcho(config, on: false));
            var offPayload = new InternetCommandPayload
            {
                StationId = config.StationId,
                Epoch = Guid.NewGuid(),
                Version = 1,
                On = false,
                IssuedAtUtc = DateTime.UtcNow,
            };
            InternetVerifiedStateFile.Save(InternetGuardPaths.StatePath, offPayload);
            WriteInternetConfig(config);

            var logOffset = GuardWatchdogTimelineReader.CurrentLogLength();
            cts = new CancellationTokenSource();
            pipeThread = new Thread(() => new InternetPipeServer(config).Run(cts.Token)) { IsBackground = true };
            pipeThread.Start();

            await GuardWatchdogTimelineReader.WaitForTimelineMarkerAsync(
                logOffset,
                "early_reassert_off_lock_exit",
                TimeSpan.FromSeconds(30));
            await GuardWatchdogTimelineReader.WaitForTimelineMarkerAsync(
                logOffset,
                "GUARD_TIMELINE event=pipe_ready",
                TimeSpan.FromSeconds(5));

            var sinceStart = GuardWatchdogTimelineReader.ReadLinesSince(logOffset);
            Assert.False(
                sinceStart.Any(l => l.Contains("pipe_read_ok", StringComparison.Ordinal)),
                "no foreign pipe request (pipe_read_ok) must appear during no-client pipe_ready test");
        }
        finally
        {
            InternetPipeServerTestTeardown.Stop(cts, pipeThread);
            applier.RunResetScript();
            TryDelete(InternetGuardPaths.ConfigPath);
            TryDelete(InternetGuardPaths.StatePath);
        }
    }

    [Fact(Timeout = 90_000)]
    public async Task internet_off_egress_stays_blocked_when_checkpoint_server_process_killed()
    {
        RequireWindowsAdmin();
        if (!int.TryParse(Environment.GetEnvironmentVariable("GAMECLUB_SERVER_PID"), out var serverPid)
            || string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("GAMECLUB_SERVER_DLL")))
        {
            FirewallTestConsoleDiagnostics.FailAssertion(
                "GAMECLUB_SERVER_PID and GAMECLUB_SERVER_DLL must be set on windows-2022 integration.");
        }

        var applier = new InternetFirewallApplier();
        var config = BuildConfig("");
        Process relaunched = null;
        try
        {
            Assert.Equal("applied", applier.ApplyWithStoreEcho(config, on: false));
            Assert.False(TryTcp("1.1.1.1", 443, 2_000));
            var server = Process.GetProcessById(serverPid);
            server.Kill();
            server.WaitForExit(15_000);
            await Task.Delay(2_000);
            Assert.False(TryTcp("1.1.1.1", 443, 2_000), "L3: OFF rule must stay on the PC when Checkpoint server is unreachable.");

            var dll = Environment.GetEnvironmentVariable("GAMECLUB_SERVER_DLL");
            var hostArgs = Environment.GetEnvironmentVariable("GAMECLUB_SERVER_HOST_ARGS");
            if (string.IsNullOrWhiteSpace(hostArgs))
            {
                hostArgs = "--pc-band day";
            }

            Console.WriteLine($"live_server_guard_restart {hostArgs}");
            var execArgs = $"exec \"{dll}\" {hostArgs}";
            var psi = new ProcessStartInfo("dotnet", execArgs)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            foreach (System.Collections.DictionaryEntry entry in Environment.GetEnvironmentVariables())
            {
                var key = entry.Key as string;
                if (!string.IsNullOrEmpty(key) && key.StartsWith("GAMECLUB_", StringComparison.Ordinal))
                {
                    psi.EnvironmentVariables[key] = entry.Value?.ToString() ?? "";
                }
            }

            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CHECKPOINT_SERVER_URL")))
            {
                psi.EnvironmentVariables["ASPNETCORE_URLS"] = Environment.GetEnvironmentVariable("CHECKPOINT_SERVER_URL");
            }

            relaunched = Process.Start(psi);
            Assert.NotNull(relaunched);
        }
        finally
        {
            applier.RunResetScript();
        }
    }

    [Fact(Timeout = 90_000)]
    public async Task internet_pipe_status_answers_within_2s_while_early_reassert_holds()
    {
        RequireWindowsAdmin();
        using var rsa = RSA.Create(2048);
        var pub = ExportPublicKeyPem(rsa);
        var config = BuildConfig(pub);
        var applier = new DelayedEarlyReassertInternetFirewallApplier(offApplyDelayMs: 5_000);
        CancellationTokenSource cts = null;
        Thread pipeThread = null;
        try
        {
            var epoch = Guid.NewGuid();
            var off = Sign(rsa, new InternetCommandPayload
            {
                StationId = config.StationId,
                Epoch = epoch,
                Version = 1,
                On = false,
                IssuedAtUtc = DateTime.UtcNow,
            });
            Assert.Equal("applied", applier.ApplyWithStoreEcho(config, on: false));
            InternetVerifiedStateFile.Save(InternetGuardPaths.StatePath, off.Payload);
            WriteInternetConfig(config);

            var logOffset = GuardWatchdogTimelineReader.CurrentLogLength();
            cts = new CancellationTokenSource();
            pipeThread = new Thread(() => new InternetPipeServer(config, applier).Run(cts.Token)) { IsBackground = true };
            pipeThread.Start();
            await GuardWatchdogTimelineReader.WaitForTimelineMarkerAsync(
                logOffset,
                "early_reassert_off_lock_enter",
                TimeSpan.FromSeconds(20));

            var sw = Stopwatch.StartNew();
            var status = await new GuardInternetClient().GetStatusAsync(default);
            sw.Stop();
            Assert.True(sw.ElapsedMilliseconds < 2_000, $"status blocked {sw.ElapsedMilliseconds}ms during early reassert");
            using var doc = JsonDocument.Parse(status);
            Assert.True(doc.RootElement.TryGetProperty("pending", out var pending) && pending.GetBoolean());
            Assert.Equal("early_reassert", doc.RootElement.GetProperty("phase").GetString());

            var onCommand = Sign(rsa, new InternetCommandPayload
            {
                StationId = config.StationId,
                Epoch = epoch,
                Version = 2,
                On = true,
                IssuedAtUtc = DateTime.UtcNow,
            });
            var applyTask = new GuardInternetClient().ApplyAsync(onCommand);
            var applyResponse = await applyTask;
            Assert.Contains("applied", applyResponse, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            InternetPipeServerTestTeardown.Stop(cts, pipeThread);
            new InternetFirewallApplier().RunResetScript();
            TryDelete(InternetGuardPaths.ConfigPath);
            TryDelete(InternetGuardPaths.StatePath);
        }
    }

    [Fact(Timeout = 120_000)]
    public async Task internet_pipe_mutating_apply_fifo_during_early_reassert_hold()
    {
        RequireWindowsAdmin();
        using var rsa = RSA.Create(2048);
        var pub = ExportPublicKeyPem(rsa);
        var config = BuildConfig(pub);
        var applier = new DelayedEarlyReassertInternetFirewallApplier(offApplyDelayMs: 5_000);
        CancellationTokenSource cts = null;
        Thread pipeThread = null;
        try
        {
            var epoch = Guid.NewGuid();
            var off = Sign(rsa, new InternetCommandPayload
            {
                StationId = config.StationId,
                Epoch = epoch,
                Version = 1,
                On = false,
                IssuedAtUtc = DateTime.UtcNow,
            });
            Assert.Equal("applied", applier.ApplyWithStoreEcho(config, on: false));
            InternetVerifiedStateFile.Save(InternetGuardPaths.StatePath, off.Payload);
            WriteInternetConfig(config);

            var logOffset = GuardWatchdogTimelineReader.CurrentLogLength();
            cts = new CancellationTokenSource();
            pipeThread = new Thread(() => new InternetPipeServer(config, applier).Run(cts.Token)) { IsBackground = true };
            pipeThread.Start();
            await GuardWatchdogTimelineReader.WaitForTimelineMarkerAsync(
                logOffset,
                "early_reassert_off_lock_enter",
                TimeSpan.FromSeconds(20));

            var onCommand = Sign(rsa, new InternetCommandPayload
            {
                StationId = config.StationId,
                Epoch = epoch,
                Version = 2,
                On = true,
                IssuedAtUtc = DateTime.UtcNow,
            });
            var offCommand = Sign(rsa, new InternetCommandPayload
            {
                StationId = config.StationId,
                Epoch = epoch,
                Version = 3,
                On = false,
                IssuedAtUtc = DateTime.UtcNow,
            });

            var client = new GuardInternetClient();
            var onTask = client.ApplyAsync(onCommand);
            await Task.Delay(100);
            var offTask = client.ApplyAsync(offCommand);

            var statusSw = Stopwatch.StartNew();
            var status = await client.GetStatusAsync(default);
            statusSw.Stop();
            Assert.True(statusSw.ElapsedMilliseconds < 2_000, $"status blocked {statusSw.ElapsedMilliseconds}ms");
            using (var statusDoc = JsonDocument.Parse(status))
            {
                Assert.True(statusDoc.RootElement.TryGetProperty("pending", out var pending) && pending.GetBoolean());
                Assert.True(
                    statusDoc.RootElement.GetProperty("phase").GetString() is "early_reassert" or "applying",
                    $"unexpected phase during hold: {status}");
            }

            var onResponse = await onTask;
            var offResponse = await offTask;
            Assert.Contains("applied", onResponse, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("applied", offResponse, StringComparison.OrdinalIgnoreCase);

            var timeline = GuardWatchdogTimelineReader.ReadLinesSince(logOffset);
            Assert.Contains(timeline, l => l.Contains("pipe_request_status_immediate", StringComparison.Ordinal));

            int TicketFrom(string line)
            {
                var marker = "ticket=";
                var start = line.IndexOf(marker, StringComparison.Ordinal);
                Assert.True(start >= 0, $"missing ticket= in {line}");
                start += marker.Length;
                var end = start;
                while (end < line.Length && (char.IsDigit(line[end]) || line[end] == '-'))
                {
                    end++;
                }

                return int.Parse(line.Substring(start, end - start));
            }

            var holdReleases = timeline
                .Where(l => l.Contains("pipe_request_hold_release ticket=", StringComparison.Ordinal))
                .Select(l => TicketFrom(l))
                .ToList();
            Assert.Equal(2, holdReleases.Count);
            Assert.True(holdReleases[1] > holdReleases[0], $"apply FIFO order violated tickets={string.Join(",", holdReleases)}");
        }
        finally
        {
            InternetPipeServerTestTeardown.Stop(cts, pipeThread);
            new InternetFirewallApplier().RunResetScript();
            TryDelete(InternetGuardPaths.ConfigPath);
            TryDelete(InternetGuardPaths.StatePath);
        }
    }

    [Fact(Timeout = 120_000)]
    public async Task internet_pipe_on_apply_during_early_off_reassert_waits_for_lock_exit()
    {
        RequireWindowsAdmin();
        using var rsa = RSA.Create(2048);
        var pub = ExportPublicKeyPem(rsa);
        var config = BuildConfig(pub);
        var applier = new DelayedEarlyReassertInternetFirewallApplier(offApplyDelayMs: 4_000);
        CancellationTokenSource cts = null;
        Thread pipeThread = null;
        try
        {
            var epoch = Guid.NewGuid();
            var off = Sign(rsa, new InternetCommandPayload
            {
                StationId = config.StationId,
                Epoch = epoch,
                Version = 1,
                On = false,
                IssuedAtUtc = DateTime.UtcNow,
            });
            Assert.Equal("applied", applier.ApplyWithStoreEcho(config, on: false));
            InternetVerifiedStateFile.Save(InternetGuardPaths.StatePath, off.Payload);
            WriteInternetConfig(config);

            var logOffset = GuardWatchdogTimelineReader.CurrentLogLength();
            cts = new CancellationTokenSource();
            var server = new InternetPipeServer(config, applier);
            pipeThread = new Thread(() => server.Run(cts.Token)) { IsBackground = true };
            pipeThread.Start();
            await GuardWatchdogTimelineReader.WaitForTimelineMarkerAsync(
                logOffset,
                "early_reassert_off_lock_enter",
                TimeSpan.FromSeconds(20));

            var onCommand = Sign(rsa, new InternetCommandPayload
            {
                StationId = config.StationId,
                Epoch = epoch,
                Version = 2,
                On = true,
                IssuedAtUtc = DateTime.UtcNow,
            });
            var client = new GuardInternetClient();
            var applyTask = client.ApplyAsync(onCommand);

            await GuardWatchdogTimelineReader.WaitForTimelineMarkerAsync(
                logOffset,
                "early_reassert_off_lock_exit",
                TimeSpan.FromSeconds(25));
            var response = await applyTask;
            Assert.Contains("\"on\":true", response, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("applied", response, StringComparison.OrdinalIgnoreCase);

            var lockExitIdx = GuardWatchdogTimelineReader.ReadLinesSince(logOffset)
                .Select((line, idx) => (line, idx))
                .First(p => p.line.Contains("early_reassert_off_lock_exit", StringComparison.Ordinal)).idx;
            var handledIdx = GuardWatchdogTimelineReader.ReadLinesSince(logOffset)
                .Select((line, idx) => (line, idx))
                .First(p => p.line.Contains("GUARD_TIMELINE event=pipe_request_handled", StringComparison.Ordinal)).idx;
            Assert.True(lockExitIdx < handledIdx, "ON apply must not be handled before early_reassert_off_lock_exit");
            Assert.True(TryTcp("1.1.1.1", 443, 2_000), "ON apply during early reassert must open egress after hold release.");
        }
        finally
        {
            InternetPipeServerTestTeardown.Stop(cts, pipeThread);
            new InternetFirewallApplier().RunResetScript();
            TryDelete(InternetGuardPaths.ConfigPath);
            TryDelete(InternetGuardPaths.StatePath);
        }
    }

    [Fact(Timeout = 90_000)]
    public async Task internet_pipe_on_apply_rejected_when_early_reassert_fails()
    {
        RequireWindowsAdmin();
        using var rsa = RSA.Create(2048);
        var pub = ExportPublicKeyPem(rsa);
        var config = BuildConfig(pub);
        var setup = new InternetFirewallApplier();
        CancellationTokenSource cts = null;
        Thread pipeThread = null;
        try
        {
            var epoch = Guid.NewGuid();
            var off = Sign(rsa, new InternetCommandPayload
            {
                StationId = config.StationId,
                Epoch = epoch,
                Version = 1,
                On = false,
                IssuedAtUtc = DateTime.UtcNow,
            });
            Assert.Equal("applied", setup.ApplyWithStoreEcho(config, on: false));
            InternetVerifiedStateFile.Save(InternetGuardPaths.StatePath, off.Payload);
            WriteInternetConfig(config);

            var logOffset = GuardWatchdogTimelineReader.CurrentLogLength();
            cts = new CancellationTokenSource();
            var throwing = new ThrowingEarlyReassertInternetFirewallApplier();
            var server = new InternetPipeServer(config, throwing);
            pipeThread = new Thread(() => server.Run(cts.Token)) { IsBackground = true };
            pipeThread.Start();

            await GuardWatchdogTimelineReader.WaitForTimelineMarkerAsync(
                logOffset,
                "GUARD_TIMELINE event=early_reassert_off_failed",
                TimeSpan.FromSeconds(25));

            var onCommand = Sign(rsa, new InternetCommandPayload
            {
                StationId = config.StationId,
                Epoch = epoch,
                Version = 2,
                On = true,
                IssuedAtUtc = DateTime.UtcNow,
            });
            var client = new GuardInternetClient();
            var response = await client.ApplyAsync(onCommand);
            Assert.Contains("apply_failed:early_reassert_off", response, StringComparison.OrdinalIgnoreCase);
            Assert.False(TryTcp("1.1.1.1", 443, 2_000), "ON apply must not open egress when early reassert failed.");
        }
        finally
        {
            InternetPipeServerTestTeardown.Stop(cts, pipeThread);
            setup.RunResetScript();
            TryDelete(InternetGuardPaths.ConfigPath);
            TryDelete(InternetGuardPaths.StatePath);
        }
    }

    [Fact(Timeout = 120_000)]
    public async Task internet_pipe_on_apply_allowed_after_off_apply_when_early_reassert_failed()
    {
        RequireWindowsAdmin();
        using var rsa = RSA.Create(2048);
        var pub = ExportPublicKeyPem(rsa);
        var config = BuildConfig(pub);
        var setup = new InternetFirewallApplier();
        CancellationTokenSource cts = null;
        Thread pipeThread = null;
        try
        {
            var epoch = Guid.NewGuid();
            var off = Sign(rsa, new InternetCommandPayload
            {
                StationId = config.StationId,
                Epoch = epoch,
                Version = 1,
                On = false,
                IssuedAtUtc = DateTime.UtcNow,
            });
            Assert.Equal("applied", setup.ApplyWithStoreEcho(config, on: false));
            InternetVerifiedStateFile.Save(InternetGuardPaths.StatePath, off.Payload);
            WriteInternetConfig(config);

            var logOffset = GuardWatchdogTimelineReader.CurrentLogLength();
            cts = new CancellationTokenSource();
            var throwing = new ThrowingEarlyReassertInternetFirewallApplier();
            var server = new InternetPipeServer(config, throwing);
            pipeThread = new Thread(() => server.Run(cts.Token)) { IsBackground = true };
            pipeThread.Start();

            await GuardWatchdogTimelineReader.WaitForTimelineMarkerAsync(
                logOffset,
                "GUARD_TIMELINE event=early_reassert_off_failed",
                TimeSpan.FromSeconds(25));

            var offAgain = Sign(rsa, new InternetCommandPayload
            {
                StationId = config.StationId,
                Epoch = epoch,
                Version = 2,
                On = false,
                IssuedAtUtc = DateTime.UtcNow,
            });
            var client = new GuardInternetClient();
            var offResponse = await client.ApplyAsync(offAgain);
            Assert.Contains("applied", offResponse, StringComparison.OrdinalIgnoreCase);
            await GuardWatchdogTimelineReader.WaitForTimelineMarkerAsync(
                logOffset,
                "GUARD_TIMELINE event=early_reassert_refusal_cleared",
                TimeSpan.FromSeconds(30));

            var onCommand = Sign(rsa, new InternetCommandPayload
            {
                StationId = config.StationId,
                Epoch = epoch,
                Version = 3,
                On = true,
                IssuedAtUtc = DateTime.UtcNow,
            });
            var onResponse = await client.ApplyAsync(onCommand);
            Assert.Contains("applied", onResponse, StringComparison.OrdinalIgnoreCase);
            Assert.True(TryTcp("1.1.1.1", 443, 2_000), "ON apply must open egress after refusal cleared.");
        }
        finally
        {
            InternetPipeServerTestTeardown.Stop(cts, pipeThread);
            setup.RunResetScript();
            TryDelete(InternetGuardPaths.ConfigPath);
            TryDelete(InternetGuardPaths.StatePath);
        }
    }

    [Fact(Timeout = 60_000)]
    public async Task internet_pipe_rejects_older_signed_on_while_still_off()
    {
        RequireWindowsAdmin();
        using var rsa = RSA.Create(2048);
        var pub = ExportPublicKeyPem(rsa);
        var config = BuildConfig(pub);
        var applier = new InternetFirewallApplier();
        CancellationTokenSource cts = null;
        Thread pipeThread = null;
        try
        {
            var epoch = Guid.NewGuid();
            var off = Sign(rsa, new InternetCommandPayload
            {
                StationId = config.StationId,
                Epoch = epoch,
                Version = 2,
                On = false,
                IssuedAtUtc = DateTime.UtcNow,
            });
            Assert.Equal("applied", applier.ApplyWithStoreEcho(config, on: false));
            InternetVerifiedStateFile.Save(InternetGuardPaths.StatePath, off.Payload);
            WriteInternetConfig(config);

            cts = new CancellationTokenSource();
            var logOffset = GuardWatchdogTimelineReader.CurrentLogLength();
            var server = new InternetPipeServer(config);
            pipeThread = new Thread(() => server.Run(cts.Token)) { IsBackground = true };
            pipeThread.Start();
            await GuardWatchdogTimelineReader.WaitForTimelineMarkerAsync(
                logOffset,
                "GUARD_TIMELINE event=pipe_listening",
                TimeSpan.FromSeconds(20));

            var staleOn = Sign(rsa, new InternetCommandPayload
            {
                StationId = config.StationId,
                Epoch = epoch,
                Version = 1,
                On = true,
                IssuedAtUtc = DateTime.UtcNow.AddMinutes(-5),
            });
            var client = new GuardInternetClient();
            var response = await client.ApplyAsync(staleOn);
            Assert.Contains("rejected_stale", response, StringComparison.OrdinalIgnoreCase);
            Assert.False(TryTcp("1.1.1.1", 443, 2_000), "Stale ON must be rejected; firewall stays OFF.");
        }
        finally
        {
            InternetPipeServerTestTeardown.Stop(cts, pipeThread);
            applier.RunResetScript();
            TryDelete(InternetGuardPaths.ConfigPath);
            TryDelete(InternetGuardPaths.StatePath);
        }
    }

    private static SignedInternetCommand Sign(RSA rsa, InternetCommandPayload payload)
    {
        var canonical = LeaseVerifier.CanonicalJson(payload);
        var sig = Convert.ToBase64String(rsa.SignData(Encoding.UTF8.GetBytes(canonical), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
        return new SignedInternetCommand { Payload = payload, SignatureBase64 = sig };
    }

    private static void WriteInternetConfig(InternetGuardConfig config)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(InternetGuardPaths.ConfigPath));
        File.WriteAllText(InternetGuardPaths.ConfigPath, JsonSerializer.Serialize(config));
    }

    private static bool TryTcp(string host, int port, int timeoutMs)
    {
        try
        {
            using var client = new TcpClient();
            return client.ConnectAsync(host, port).Wait(timeoutMs) && client.Connected;
        }
        catch
        {
            return false;
        }
    }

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
            // best-effort
        }
    }

    private static void AssertNoKioskShellRunning()
    {
        var shells = Process.GetProcessesByName("GameClub.Kiosk");
        try
        {
            Assert.True(
                shells.Length == 0,
                $"precondition: no GameClub.Kiosk process; pids={string.Join(",", shells.Select(p => p.Id.ToString()))}");
        }
        finally
        {
            foreach (var proc in shells)
            {
                proc.Dispose();
            }
        }
    }

    [Fact]
    public void drift_off_reconcile_off_instance_fake_shell_applies_failed_without_drift_repair_ok()
    {
        var calls = 0;
        var reconciler = new InternetFirewallOffDriftReconciler
        {
            PowerShellRunOverride = (script, budget) =>
            {
                calls++;
                return new InternetPowerShellRunner.RunTelemetry(
                    "apply_failed:gcm.CheckpointInternetOff.Server",
                    1,
                    2,
                    "LOCALHOST_CLEANUP=cleanup_failed:simulated\r\nDRIFT_PASS_ELAPSED_MS=5\r\nDRIFT_WRITE_COUNT=0\r\n");
            }
        };

        var cfg = new InternetGuardConfig
        {
            ServerIps = new[] { "203.0.113.10" },
            ServerPort = 5225,
            ExtraAllowPrograms = Array.Empty<string>(),
        };

        var result = reconciler.ReconcileOff(cfg, 3000);
        Assert.Equal(1, calls);
        Assert.True(InternetFirewallDriftPassOutcome.IsPassFailure(result.Outcome));
    }

}
#endif