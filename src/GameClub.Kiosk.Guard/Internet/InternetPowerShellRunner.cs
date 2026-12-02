using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using GameClub.Kiosk.Core.Guard;
using GameClub.Kiosk.Guard;

namespace GameClub.Kiosk.Guard.Internet;

internal static class InternetPowerShellRunner
{
    [ThreadStatic]
    private static bool ReconcilePathThread;

    internal static int RunCallCount;
    internal static int ReconcileRunCallCount;
    internal static int ReconcileRunCallCountAtAbandon = -1;

    internal static bool ThrowAfterScriptWriteForTests;

    internal readonly struct RunTelemetry
    {
        internal RunTelemetry(string output, long psStartMs, long wallMs, string stderr)
        {
            Output = output;
            PsStartMs = psStartMs;
            WallMs = wallMs;
            Stderr = stderr ?? "";
        }

        public string Output { get; }
        public long PsStartMs { get; }
        public long WallMs { get; }
        public string Stderr { get; }
    }

    internal static void SetReconcilePathThread(bool active) => ReconcilePathThread = active;

    internal static void ResetReconcileRunTelemetry()
    {
        Interlocked.Exchange(ref ReconcileRunCallCount, 0);
        Interlocked.Exchange(ref ReconcileRunCallCountAtAbandon, -1);
    }

    private static int _inFlightRootPid;
    private static int _killInFlightGeneration;

    internal static void MarkAbandonBoundary()
    {
        var atAbandon = Volatile.Read(ref ReconcileRunCallCount);
        Interlocked.Exchange(ref ReconcileRunCallCountAtAbandon, atAbandon);
        GuardWatchdogLog.Append($"reconcile_abandon_runner_calls={atAbandon}");
        RequestKillInFlight("abandon_boundary");
    }

    internal static void RequestKillInFlight(string reason)
    {
        Interlocked.Increment(ref _killInFlightGeneration);
        var pid = Volatile.Read(ref _inFlightRootPid);
        if (pid <= 0)
        {
            return;
        }

        GuardWatchdogLog.Append($"powershell_kill_inflight reason={reason} pid={pid}");
        InternetPowerShellProcessTree.KillTree(pid);
    }

    private static bool ShouldCancelInFlight(int generationAtStart)
        => generationAtStart != Volatile.Read(ref _killInFlightGeneration)
           || (ReconcilePathThread && IsReconcileAbandoned());

    internal static bool IsReconcileAbandoned()
        => Volatile.Read(ref ReconcileRunCallCountAtAbandon) >= 0;

    internal static string WrapScript(string script) =>
        "$ProgressPreference = 'SilentlyContinue'\n"
        + "$InformationPreference = 'SilentlyContinue'\n"
        + script;

    internal static string BuildFileInvocationArguments(string scriptPath)
        => $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{scriptPath}\"";

    internal static int MeasureDriftOffPassCommandLineLength(string[] extraAllowPrograms)
    {
        var desired = InternetFirewallOffDesiredRules.Build(
            InternetFirewallMergedOffScriptBuilder.GroupName,
            ["203.0.113.10"],
            5225,
            extraAllowPrograms);
        _ = InternetFirewallMergedOffScriptBuilder.BuildDriftOffPassSyncScript(desired);
        var scriptPath = Path.Combine(
            InternetGuardPaths.ProgramDataGuard,
            "ps",
            $"{Guid.NewGuid():N}.ps1");
        var arguments = BuildFileInvocationArguments(scriptPath);
        return "powershell.exe".Length + 1 + arguments.Length;
    }

    private static string ScriptDirectory =>
        Path.Combine(InternetGuardPaths.ProgramDataGuard, "ps");

    private static void EnsureScriptDirectory()
    {
        var dir = ScriptDirectory;
        if (!Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                ApplyScriptDirectoryAcl(dir);
            }
        }
    }

    private static void ApplyScriptDirectoryAcl(string dir)
    {
        var dInfo = new DirectoryInfo(dir);
        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        security.AddAccessRule(new FileSystemAccessRule(
            new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
            FileSystemRights.FullControl,
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
            PropagationFlags.None,
            AccessControlType.Allow));
        security.AddAccessRule(new FileSystemAccessRule(
            new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
            FileSystemRights.FullControl,
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
            PropagationFlags.None,
            AccessControlType.Allow));
        dInfo.SetAccessControl(security);
    }

    private static string WriteScriptFileAtomic(string body)
    {
        EnsureScriptDirectory();
        var finalName = Path.Combine(ScriptDirectory, $"{Guid.NewGuid():N}.ps1");
        var tempName = finalName + ".tmp";
        File.WriteAllText(tempName, body, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        File.Move(tempName, finalName);
        return finalName;
    }

    public static string Run(string script, int timeoutMs = 120_000, string? stepName = null)
        => RunWithTelemetry(script, timeoutMs, stepName).Output;

    internal static RunTelemetry RunWithTelemetry(string script, int timeoutMs = 120_000, string? stepName = null)
    {
        var stepSw = Stopwatch.StartNew();
        var psStartSw = Stopwatch.StartNew();
        Interlocked.Increment(ref RunCallCount);
        if (ReconcilePathThread)
        {
            Interlocked.Increment(ref ReconcileRunCallCount);
        }

        Process? proc = null;
        string? scriptPath = null;
        long psStartMs = 0;
        var stderr = "";
        try
        {
            scriptPath = WriteScriptFileAtomic(WrapScript(script));
            if (ThrowAfterScriptWriteForTests)
            {
                throw new InvalidOperationException("ThrowAfterScriptWriteForTests");
            }

            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = BuildFileInvocationArguments(scriptPath),
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            proc = Process.Start(psi) ?? throw new InvalidOperationException("powershell start failed");
            psStartMs = psStartSw.ElapsedMilliseconds;
            var pid = proc.Id;
            Volatile.Write(ref _inFlightRootPid, pid);
            var killGenAtStart = Volatile.Read(ref _killInFlightGeneration);
            var stdoutTask = Task.Run(() => proc.StandardOutput.ReadToEnd());
            var stderrTask = Task.Run(() => proc.StandardError.ReadToEnd());

            var waitDeadline = Environment.TickCount + timeoutMs;
            var exited = false;
            while (Environment.TickCount < waitDeadline)
            {
                if (ShouldCancelInFlight(killGenAtStart))
                {
                    var step = string.IsNullOrWhiteSpace(stepName) ? "powershell" : stepName;
                    GuardWatchdogLog.Append(
                        $"powershell_cancelled step={step} pid={pid} reason=inflight_kill");
                    InternetPowerShellProcessTree.KillTree(pid);
                    return new RunTelemetry(
                        "apply_failed:powershell_cancelled",
                        psStartMs,
                        stepSw.ElapsedMilliseconds,
                        stderr);
                }

                if (proc.WaitForExit(50))
                {
                    exited = true;
                    break;
                }
            }

            if (!exited && !proc.HasExited)
            {
                var step = string.IsNullOrWhiteSpace(stepName) ? "powershell" : stepName;
                GuardWatchdogLog.Append(
                    $"powershell_timeout step={step} pid={pid} budget_ms={timeoutMs}");
                InternetPowerShellProcessTree.KillTree(pid);
                return new RunTelemetry("apply_failed:powershell_timeout", psStartMs, stepSw.ElapsedMilliseconds, stderr);
            }

            var stdout = stdoutTask.GetAwaiter().GetResult();
            stderr = stderrTask.GetAwaiter().GetResult() ?? "";
            var stepLabel = string.IsNullOrWhiteSpace(stepName) ? "powershell" : stepName;
            var output = InternetPowerShellCompletedOutcome.ResolveOutput(proc.ExitCode, stdout, stderr);
            if (proc.ExitCode != 0)
            {
                var decoded = InternetPowerShellCompletedOutcome.FormatFailureDetail(stderr, stdout);
                GuardWatchdogLog.Append(
                    $"powershell_step step={stepLabel} outcome=failed exit_code={proc.ExitCode} decoded_stderr={decoded}");
                return new RunTelemetry(output, psStartMs, stepSw.ElapsedMilliseconds, stderr);
            }
            GuardWatchdogLog.Append(
                $"powershell_step step={stepLabel} outcome=ok elapsed_ms={stepSw.ElapsedMilliseconds} budget_ms={timeoutMs}");
            return new RunTelemetry(output, psStartMs, stepSw.ElapsedMilliseconds, stderr);
        }
        catch (Exception ex)
        {
            return new RunTelemetry(
                $"apply_failed:powershell_error:{ex.Message}",
                psStartMs,
                stepSw.ElapsedMilliseconds,
                stderr);
        }
        finally
        {
            if (proc is not null
                && Volatile.Read(ref _inFlightRootPid) == proc.Id)
            {
                Interlocked.Exchange(ref _inFlightRootPid, 0);
            }

            proc?.Dispose();
            if (!string.IsNullOrEmpty(scriptPath))
            {
                try
                {
                    if (File.Exists(scriptPath))
                    {
                        File.Delete(scriptPath);
                    }
                }
                catch
                {
                    /* best effort */
                }
            }
        }
    }
}