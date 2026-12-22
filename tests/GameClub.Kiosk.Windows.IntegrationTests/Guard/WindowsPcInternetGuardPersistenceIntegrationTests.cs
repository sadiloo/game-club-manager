#if NET48
#nullable disable
using System;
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

namespace GameClub.Kiosk.Windows.IntegrationTests.Guard;

/// <summary>Brief §10.4.5–10.4.6 — Guard persistence, drift, and pipe replay on windows-2022.</summary>
[Collection(PcInternetFirewallWindowsIntegrationCollection.Name)]
[Trait("Category", "PcInternetFirewall")]
public sealed class WindowsPcInternetGuardPersistenceIntegrationTests
{
    private static void RequireWindowsAdmin()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            Assert.Fail("Windows-only Guard internet integration.");
        }

        if (!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
        {
            Assert.Fail("Administrator elevation required for Guard internet integration.");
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

    private const string TamperOpenEgressScript =
        "Set-NetFirewallProfile -Name Domain,Private,Public -DefaultOutboundAction NotConfigured; "
        + "Get-NetFirewallRule -Group 'Checkpoint Internet Off' | Select-Object -First 1 | Remove-NetFirewallRule -ErrorAction SilentlyContinue";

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

            Assert.Fail("Corrupt internet guard config must not block kiosk shell launch (shell gate / MarkReady).");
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

            // ADJ-1/ADJ-5: after early_reassert_off_lock_exit, guard1 reconcile_work starts
            // apply_merged_off (-EncodedCommand). Wait for that gate so child PS listing sees it.
            await GuardWatchdogTimelineReader.WaitForTimelineMarkerAsync(
                guard1LogOffset,
                "pipe_gate_acquire role=reconcile_work",
                TimeSpan.FromSeconds(15));
            LogGuard1ReconcileWindow(guard1LogOffset);
            var guard1Pid = guard.Id;
            var guard1ChildPs = GuardInternetPowerShellChildren.ListPowerShellChildPids(guard1Pid);
            GuardInternetPowerShellChildren.LogObserved("before_guard1_stop", guard1Pid, guard1ChildPs);

            GuardTimeline("guard1_stop_begin");
            GuardProcessLifecycle.StopGuardProcessTree(guard, TimeSpan.FromSeconds(8));
            guard.Dispose();
            guard = null;
            GuardTimeline("guard1_stop_end");
            GuardProcessLifecycle.StopOrphanedInternetPowerShell(TimeSpan.FromSeconds(5));
            await Task.Delay(500);
            CiGuardKioskProcessCleanup.KillOrphanedGuardAndKiosk(nameof(internet_off_guard_process_restart_reasserts_before_pipe_ready));
            AssertNoKioskShellRunning();

            FirewallReconcileCompetingBarrier barrier = null;
            try
            {
                var redBarrier = IsTamperSeamRedMode();

                // Precondition before RED barrier so competing remove/re-add cannot empty the group first.
                var offGroupCountText = WindowsIntegrationRunPowerShell.Run(
                    "(Get-NetFirewallRule -Group 'Checkpoint Internet Off' -ErrorAction SilentlyContinue | Measure-Object).Count").Trim();
                Assert.True(
                    int.TryParse(offGroupCountText, out var offGroupCount) && offGroupCount > 0,
                    "precondition: Checkpoint Internet Off rule group must be non-empty before tamper.");

                if (redBarrier)
                {
                    // ADJ-2 RED: handshake competing Block/Off-group mutation; marker only after verify.
                    // Do not wait out guard1 children — the barrier is the forced contender.
                    GuardTimeline("tamper_seam_red_barrier_begin");
                    barrier = FirewallReconcileCompetingBarrier.Start();
                    barrier.WaitUntilEngaged(TimeSpan.FromSeconds(30));
                    GuardInternetPowerShellChildren.LogObserved("red_barrier_engaged", guard1Pid, guard1ChildPs);
                    barrier.ThrowIfBarrierExitedEarly("before_tamper");
                    // Same tamper commands as production; Stop makes concurrent firewall errors terminating
                    // so RED fails with PowerShell exit N (DEV-28 / OC-2 = A), not Sanity alone.
                    WindowsIntegrationRunPowerShell.Run(
                        "$ErrorActionPreference='Stop'; " + TamperOpenEgressScript);
                    barrier.ThrowIfBarrierExitedEarly("after_tamper");
                    Assert.Fail(
                        "RED expected PowerShell exit N from tamper while barrier engaged, but Run returned success.");
                }

                // ADJ-3 GREEN: event-wait until guard1's recorded reconcile PowerShell children exit
                // so they can no longer race the single-shot tamper at :192.
                GuardTimeline("tamper_seam_green_wait_child_ps_begin");
                GuardInternetPowerShellChildren.WaitForExit(guard1ChildPs, TimeSpan.FromSeconds(45));
                GuardTimeline("tamper_seam_green_wait_child_ps_end");
                GuardInternetPowerShellChildren.LogObserved("green_after_wait", guard1Pid, guard1ChildPs);

                WindowsIntegrationRunPowerShell.Run(TamperOpenEgressScript);
                Assert.True(TryTcp("1.1.1.1", 443, 3_000), "Sanity: profile tamper must temporarily open egress.");
                GuardTimeline("tamper_egress_open");
            }
            finally
            {
                barrier?.Dispose();
            }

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

            Assert.Fail("Guard restart must re-assert OFF rules before serving pipe (egress still blocked within 10s).");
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

    [Fact(Timeout = 90_000)]
    public async Task internet_off_drift_restores_deleted_rule_within_harness_interval()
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

            cts = new CancellationTokenSource();
            var server = new InternetPipeServer(config);
            pipeThread = new Thread(() => server.Run(cts.Token)) { IsBackground = true, Name = "TestInternetPipe" };
            pipeThread.Start();

            WindowsIntegrationRunPowerShell.Run(TamperOpenEgressScript);
            Assert.True(TryTcp("1.1.1.1", 443, 2_000), "Profile tamper must temporarily allow egress.");

            var deadline = DateTime.UtcNow.AddSeconds(15);
            while (DateTime.UtcNow < deadline)
            {
                await Task.Delay(500);
                if (!TryTcp("1.1.1.1", 443, 500))
                {
                    return;
                }
            }

            Assert.Fail("Drift watchdog must restore OFF rules within 15s when harness interval is 3s.");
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
            Assert.Fail("GAMECLUB_SERVER_PID and GAMECLUB_SERVER_DLL must be set on windows-2022 integration.");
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

    [Fact(Timeout = 60_000)]
    public async Task internet_off_drift_capture_script_returns_checkpoint_rules_after_apply()
    {
        await RunWithTestCancellation(static token =>
        {
            token.ThrowIfCancellationRequested();
            RequireWindowsAdmin();
            using var rsa = RSA.Create(2048);
            var pub = ExportPublicKeyPem(rsa);
            var config = BuildConfig(pub);
            var applier = new InternetFirewallApplier();
            try
            {
                token.ThrowIfCancellationRequested();
                Assert.Equal("applied", applier.ApplyWithStoreEcho(config, on: false));
                var script = InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript();
                var stdout = WindowsIntegrationRunPowerShell.Run(script);
                Assert.True(
                    InternetFirewallDriftCompare.TryParseCaptureJson(stdout, out var rules, out var profiles),
                    "capture script must emit parseable rules+profiles JSON");
                Assert.NotEmpty(rules);
                Assert.Equal(3, profiles.Count);
            }
            finally
            {
                applier.RunResetScript();
            }
        });
    }

    [Fact(Timeout = 90_000)]
    public async Task internet_off_drift_repairs_injected_deleted_server_rule()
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
            InternetVerifiedStateFile.Save(InternetGuardPaths.StatePath, new InternetCommandPayload
            {
                StationId = config.StationId,
                Epoch = Guid.NewGuid(),
                Version = 1,
                On = false,
                IssuedAtUtc = DateTime.UtcNow,
            });
            var deleteScript = @"
$ErrorActionPreference = 'Stop'
$group = 'Checkpoint Internet Off'
$server = Get-NetFirewallRule -Group $group -ErrorAction Stop | Where-Object { $_.DisplayName -like '*Server*' } | Select-Object -First 1
if (-not $server) { throw 'precondition: server rule missing before tamper' }
Remove-NetFirewallRule -Name $server.Name -ErrorAction Stop
$left = @(Get-NetFirewallRule -Group $group -ErrorAction Stop | Where-Object { $_.DisplayName -like '*Server*' })
if ($left.Count -gt 0) { throw 'precondition: server rule still present after delete' }
'deleted'
";
            Assert.Contains("deleted", WindowsIntegrationRunPowerShell.Run(deleteScript), StringComparison.Ordinal);
            cts = new CancellationTokenSource();
            pipeThread = new Thread(() => new InternetPipeServer(config).Run(cts.Token)) { IsBackground = true };
            pipeThread.Start();
            var deadline = DateTime.UtcNow.AddSeconds(20);
            while (DateTime.UtcNow < deadline)
            {
                await Task.Delay(400);
                var capture = WindowsIntegrationRunPowerShell.Run(InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript());
                if (InternetFirewallDriftCompare.TryParseCaptureJson(capture, out var rules, out _)
                    && rules.Any(r => r.DisplayName.Contains("Server", StringComparison.Ordinal)))
                {
                    return;
                }
            }

            Assert.Fail("Drift pass must restore server rule after display-name delete injection.");
        }
        finally
        {
            InternetPipeServerTestTeardown.Stop(cts, pipeThread);
            applier.RunResetScript();
            TryDelete(InternetGuardPaths.StatePath);
            Environment.SetEnvironmentVariable("CHECKPOINT_INTERNET_DRIFT_INTERVAL_MS", prior);
        }
    }

    [Fact(Timeout = 120_000)]
    public async Task internet_off_drift_repairs_when_all_group_rules_removed()
    {
        RequireWindowsAdmin();
        var prior = Environment.GetEnvironmentVariable("CHECKPOINT_INTERNET_DRIFT_INTERVAL_MS");
        Environment.SetEnvironmentVariable("CHECKPOINT_INTERNET_DRIFT_INTERVAL_MS", "2000");
        using var rsa = RSA.Create(2048);
        var pub = ExportPublicKeyPem(rsa);
        var config = BuildConfig(pub);
        var applier = new InternetFirewallApplier();
        CancellationTokenSource cts = null;
        Thread pipeThread = null;
        try
        {
            Assert.Equal("applied", applier.ApplyWithStoreEcho(config, on: false));
            InternetVerifiedStateFile.Save(InternetGuardPaths.StatePath, new InternetCommandPayload
            {
                StationId = config.StationId,
                Epoch = Guid.NewGuid(),
                Version = 1,
                On = false,
                IssuedAtUtc = DateTime.UtcNow,
            });
            var wipeScript = @"
$ErrorActionPreference = 'Stop'
$group = 'Checkpoint Internet Off'
$rules = @(Get-NetFirewallRule -Group $group -ErrorAction Stop)
$rules | Remove-NetFirewallRule -ErrorAction Stop
";
            WindowsIntegrationRunPowerShell.Run(wipeScript);
            cts = new CancellationTokenSource();
            pipeThread = new Thread(() => new InternetPipeServer(config).Run(cts.Token)) { IsBackground = true };
            pipeThread.Start();
            var deadline = DateTime.UtcNow.AddSeconds(25);
            while (DateTime.UtcNow < deadline)
            {
                await Task.Delay(400);
                var capture = WindowsIntegrationRunPowerShell.Run(InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript());
                if (InternetFirewallDriftCompare.TryParseCaptureJson(capture, out var rules, out _)
                    && rules.Count >= 2)
                {
                    return;
                }
            }

            Assert.Fail("Drift must repair full rule set after empty group capture.");
        }
        finally
        {
            InternetPipeServerTestTeardown.Stop(cts, pipeThread);
            applier.RunResetScript();
            TryDelete(InternetGuardPaths.StatePath);
            Environment.SetEnvironmentVariable("CHECKPOINT_INTERNET_DRIFT_INTERVAL_MS", prior);
        }
    }

    [Fact(Timeout = 120_000)]
    public async Task internet_off_drift_persian_extra_program_is_noop_after_apply()
    {
        await RunWithTestCancellation(token =>
        {
            token.ThrowIfCancellationRequested();
            RequireWindowsAdmin();
            var applier = new InternetFirewallApplier();
            using var rsa = RSA.Create(2048);
            var config = BuildConfig(ExportPublicKeyPem(rsa));
            var extras = (config.ExtraAllowPrograms ?? Array.Empty<string>())
                .Concat(new[] { @"C:\سلام\app.exe" })
                .ToArray();
            config.ExtraAllowPrograms = extras;
            config.ServerPort = 443;
            try
            {
                Assert.Equal("applied", applier.ApplyWithStoreEcho(config, on: false));
                var runner = new ProductGuardPowerShellDriftRunner();
                var result = InternetFirewallOffDriftPass.Run(
                    InternetFirewallMergedOffScriptBuilder.GroupName,
                    config.ServerIps,
                    config.ServerPort,
                    config.ExtraAllowPrograms,
                    120_000,
                    runner);
                var msg = "K1R18_PERSIAN_NOOP kind=" + result.Kind
                    + " outcome=" + result.Outcome
                    + " steps=" + result.PowerShellStepCount
                    + " elapsedMs=" + result.ElapsedMs;
                Console.WriteLine(msg);
                Assert.True(
                    result.Kind == InternetFirewallDriftPassResultKind.Noop,
                    msg);
            }
            finally
            {
                applier.RunResetScript();
            }
        });
    }

    [Fact(Timeout = 180_000)]
    public async Task internet_off_drift_split_repair_succeeds_with_hundred_extra_programs()
    {
        await RunWithTestCancellation(token =>
        {
            token.ThrowIfCancellationRequested();
            RequireWindowsAdmin();
            var applier = new InternetFirewallApplier();
            var extras = Enumerable.Range(0, 100)
                .Select(n => $@"C:\Program Files\Example Vendor {n}\App{n}.exe")
                .ToArray();
            using var rsa = RSA.Create(2048);
            var config = BuildConfig(ExportPublicKeyPem(rsa));
            config.ExtraAllowPrograms = extras;
            config.ServerPort = 443;
            try
            {
                Assert.Equal("applied", applier.ApplyWithStoreEcho(config, on: false));
                var wipe = @"
$ErrorActionPreference = 'Stop'
$g = 'Checkpoint Internet Off'
@(Get-NetFirewallRule -Group $g -ErrorAction Stop) | Remove-NetFirewallRule -ErrorAction Stop
";
                WindowsIntegrationRunPowerShell.Run(wipe);
                var runner = new InternetOffDriftRealPowerShellRunner();
                var result = InternetFirewallOffDriftPass.Run(
                    InternetFirewallMergedOffScriptBuilder.GroupName,
                    config.ServerIps,
                    config.ServerPort,
                    config.ExtraAllowPrograms,
                    120_000,
                    runner);
                if (result.Kind != InternetFirewallDriftPassResultKind.Repaired)
                {
                    try
                    {
                        var capture = InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript();
                        var captureOut = WindowsIntegrationRunPowerShell.Run(capture, tolerateNonZeroExit: true);
                        Console.WriteLine("K1R13_W100_CAPTURE_ON_FAIL len=" + captureOut.Length);
                        Console.WriteLine(
                            captureOut.Length > 4000 ? captureOut.Substring(0, 4000) : captureOut);
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine("K1R13_W100_CAPTURE_ON_FAIL_ERR " + ex.Message);
                    }
                }

                var kindMsg = "K1R13_W100_KIND outcome=" + result.Outcome
                    + " kind=" + result.Kind
                    + " steps=" + result.PowerShellStepCount
                    + " elapsedMs=" + result.ElapsedMs;
                Console.WriteLine(kindMsg);
                var stepsMsg = "K1R13_W100_STEPS split repair must invoke multiple steps; got "
                    + result.PowerShellStepCount;
                Console.WriteLine(stepsMsg);
                Assert.True(
                    result.Kind == InternetFirewallDriftPassResultKind.Repaired,
                    kindMsg);
                Assert.True(
                    result.PowerShellStepCount > 2,
                    stepsMsg);
            }
            finally
            {
                applier.RunResetScript();
            }
        });
    }

    [Fact(Timeout = 60_000)]
    public async Task internet_off_drift_pass_fails_when_product_capture_script_terminates_non_object_not_found()
    {
        await RunWithTestCancellation(token =>
        {
            token.ThrowIfCancellationRequested();
            RequireWindowsAdmin();
            var product = InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript();
            var prep = @"
function Get-NetFirewallRule { throw [System.UnauthorizedAccessException]::new('denied') }
function Get-NetFirewallProfile { param($Name) [pscustomobject]@{ Enabled=$true; DefaultOutboundAction='Block'; AllowLocalFirewallRules='False'} }
";
            var combined = prep + product;
            var runner = new ProductCaptureWindowsRunner(combined);
            var result = InternetFirewallOffDriftPass.Run(
                InternetFirewallMergedOffScriptBuilder.GroupName,
                ResolveServerIps(),
                443,
                [],
                30_000,
                runner);
            Assert.Equal(InternetFirewallDriftPassResultKind.Failed, result.Kind);
            Assert.NotEqual("noop", result.Outcome);
            Assert.NotEqual("repaired", result.Outcome);
            Assert.StartsWith("apply_failed:", result.Outcome, StringComparison.Ordinal);
        });
    }

    private sealed class ProductCaptureWindowsRunner : IInternetFirewallDriftScriptRunner
    {
        private readonly string _captureBody;

        internal ProductCaptureWindowsRunner(string captureBody) => _captureBody = captureBody;

        public bool ValidateStepFitsCommandLine(string script) => true;

        public bool TryRunStep(string script, int budgetMs, string stepName, out string stdout, out string stderr)
        {
            stdout = "";
            stderr = "";
            if (stepName != "drift_capture")
            {
                return true;
            }

            try
            {
                stdout = WindowsIntegrationRunPowerShell.Run(_captureBody);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    private sealed class ProductGuardPowerShellDriftRunner : IInternetFirewallDriftScriptRunner
    {
        public bool ValidateStepFitsCommandLine(string script)
            => InternetPowerShellEncodedCommandBudget.FitsWindowsLimit(script);

        public bool TryRunStep(string script, int budgetMs, string stepName, out string stdout, out string stderr)
        {
            var telemetry = InternetPowerShellRunner.RunWithTelemetry(script, budgetMs, stepName: stepName);
            stdout = telemetry.Output;
            stderr = telemetry.Stderr;
            Console.WriteLine(
                "K1R18_PERSIAN_STEP name=" + stepName
                + " outcomeLen=" + (stdout ?? "").Length
                + " stderrLen=" + (stderr ?? "").Length);
            return !InternetFirewallDriftStepOutcome.IsRunnerFailure(telemetry.Output);
        }
    }

    private sealed class InternetOffDriftRealPowerShellRunner : IInternetFirewallDriftScriptRunner
    {
        private int _stepIndex;

        public bool ValidateStepFitsCommandLine(string script)
            => InternetPowerShellEncodedCommandBudget.FitsWindowsLimit(script);

        public bool TryRunStep(string script, int budgetMs, string stepName, out string stdout, out string stderr)
        {
            var idx = _stepIndex++;
            var sw = Stopwatch.StartNew();
            stdout = "";
            stderr = "";
            var exit = 0;
            try
            {
                stdout = WindowsIntegrationRunPowerShell.Run(script, tolerateNonZeroExit: true);
            }
            catch (Exception ex)
            {
                exit = -1;
                stderr = ex.Message;
            }

            sw.Stop();
            var stdoutTail = stdout.Length <= 1500 ? stdout : stdout.Substring(stdout.Length - 1500);
            var stderrBound = stderr.Length <= 4000 ? stderr : stderr.Substring(0, 4000);
            Console.WriteLine(
                "K1R13_W100_STEP index=" + idx
                + " name=" + stepName
                + " scriptLen=" + script.Length
                + " elapsedMs=" + sw.ElapsedMilliseconds
                + " exit=" + exit);
            Console.WriteLine("K1R13_W100_STEP_STDOUT_TAIL " + stdoutTail);
            Console.WriteLine("K1R13_W100_STEP_STDERR " + stderrBound);
            return true;
        }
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

    /// <summary>
    /// Scratch RED proof only: set CHECKPOINT_TAMPER_SEAM_RED=1 to engage the competing
    /// Block/Off-group barrier before the single-shot tamper (ADJ-2). Default/GREEN is unset.
    /// </summary>
    private static bool IsTamperSeamRedMode()
    {
        var value = Environment.GetEnvironmentVariable("CHECKPOINT_TAMPER_SEAM_RED");
        return string.Equals(value, "1", StringComparison.Ordinal)
            || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>ADJ-5: emit guard1 reconcile_work / apply_merged lines from the watchdog window.</summary>
    private static void LogGuard1ReconcileWindow(long guard1LogOffset)
    {
        var lines = GuardWatchdogTimelineReader.ReadLinesSince(guard1LogOffset);
        var interesting = lines
            .Where(l =>
                l.Contains("reconcile", StringComparison.OrdinalIgnoreCase)
                || l.Contains("apply_merged", StringComparison.OrdinalIgnoreCase)
                || l.Contains("early_reassert", StringComparison.OrdinalIgnoreCase)
                || l.Contains("pipe_listening", StringComparison.OrdinalIgnoreCase)
                || l.Contains("pipe_ready", StringComparison.OrdinalIgnoreCase)
                || l.Contains("run_begin", StringComparison.OrdinalIgnoreCase))
            .ToList();
        Console.WriteLine($"TAMPER_SEAM reconcile_window_lines={interesting.Count}");
        foreach (var line in interesting)
        {
            Console.WriteLine($"TAMPER_SEAM watchdog {line}");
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

    private static async Task RunWithTestCancellation(Action<CancellationToken> body)
    {
        using var cts = new CancellationTokenSource();
        var work = Task.Run(() => body(cts.Token), cts.Token);
        try
        {
            await work.ConfigureAwait(false);
        }
        finally
        {
            cts.Cancel();
            try
            {
                await work.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        }
    }

}
#endif
