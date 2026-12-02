using System;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;
using GameClub.Kiosk.Core.Guard;
using GameClub.Kiosk.Guard;
using Microsoft.Win32;

namespace GameClub.Kiosk.Guard.Internet;

internal interface IInternetPowerShellExecutionPolicyReader
{
    string? ReadMachinePolicy();

    string? ReadUserPolicy();

    int? ReadMachineEnableScripts();

    int? ReadUserEnableScripts();
}

internal sealed class InternetPowerShellRunOptions
{
    internal static InternetPowerShellRunOptions Default { get; } = new();

    internal IInternetPowerShellExecutionPolicyReader? ExecutionPolicyReader { get; init; }

    internal Action? ThrowAfterScriptWrite { get; init; }

    internal Action? ThrowBeforeScriptMove { get; init; }

    internal Action<HeldScriptDirectories>? AfterVerifyBeforeWrite { get; init; }

    internal Action<string>? ScriptPathWritten { get; init; }

    internal Action<string>? ProcessArgumentsCaptured { get; init; }

    internal string? CheckpointRootOverride { get; init; }

    internal Func<DateTime>? UtcNow { get; init; }

    internal TimeSpan OrphanSweepMinAge { get; init; } = TimeSpan.FromMinutes(10);
}

internal sealed class HeldScriptDirectories : IDisposable
{
    internal SafeFileHandle? CheckpointHandle { get; set; }

    internal SafeFileHandle? GuardHandle { get; set; }

    internal SafeFileHandle? PsHandle { get; set; }

    internal string CheckpointPath { get; set; } = "";

    internal string GuardPath { get; set; } = "";

    internal string PsPath { get; set; } = "";

    internal string? ValidateBoundPaths()
    {
        var checkpointError = ValidateDirectoryHandle(CheckpointHandle, CheckpointPath, "checkpoint");
        if (checkpointError is not null)
        {
            return checkpointError;
        }

        var guardError = ValidateDirectoryHandle(GuardHandle, GuardPath, "guard");
        if (guardError is not null)
        {
            return guardError;
        }

        var psError = ValidatePsDirectoryHandle();
        if (psError is not null)
        {
            return psError;
        }

        return null;
    }

    private string? ValidatePsDirectoryHandle()
    {
        if (PsHandle is null || PsHandle.IsInvalid)
        {
            return "script_dir_acl ps_handle_missing";
        }

        if (InternetPowerShellRunner.IsReparsePointHandle(PsHandle))
        {
            return "script_dir_acl ps_reparse";
        }

        if (!InternetPowerShellRunner.TryGetFinalPath(PsHandle, out var finalPath))
        {
            return "script_dir_acl ps_handle_final_path_failed";
        }

        if (!InternetPowerShellRunner.PathsEqual(
                InternetPowerShellRunner.NormalizeFinalPath(finalPath),
                InternetPowerShellRunner.NormalizeFinalPath(PsPath)))
        {
            return "script_dir_acl ps_handle_path_mismatch";
        }

        if (!InternetPowerShellRunner.VerifyPsProtectedDacl(PsPath))
        {
            return "script_dir_acl ps_acl_verify_failed";
        }

        if (!InternetPowerShellRunner.TryPathsReferToSameDirectory(PsHandle, PsPath))
        {
            return "script_dir_acl ps_path_detached";
        }

        return null;
    }

    internal string? ValidateScriptFile(string? scriptPath)
    {
        if (string.IsNullOrEmpty(scriptPath) || PsHandle is null || PsHandle.IsInvalid)
        {
            return "script_dir_acl script_path_missing";
        }

        var scriptPathNonNull = scriptPath!;

        if (!InternetPowerShellRunner.TryGetFinalPath(PsHandle, out var psFinal))
        {
            return "script_dir_acl ps_handle_final_path_failed";
        }

        if (!InternetPowerShellRunner.TryGetFinalPathForFile(scriptPathNonNull, out var scriptFinal))
        {
            return "script_dir_acl script_path_final_failed";
        }

        var psPrefix = InternetPowerShellRunner.NormalizeFinalPath(psFinal).TrimEnd('\\') + "\\";
        var scriptNormalized = InternetPowerShellRunner.NormalizeFinalPath(scriptFinal);
        if (!scriptNormalized.StartsWith(psPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return "script_dir_acl script_outside_ps";
        }

        if (InternetPowerShellRunner.IsReparsePointPath(scriptPathNonNull))
        {
            return "script_dir_acl script_reparse";
        }

        return null;
    }

    public void Dispose()
    {
        PsHandle?.Dispose();
        GuardHandle?.Dispose();
        CheckpointHandle?.Dispose();
        PsHandle = null;
        GuardHandle = null;
        CheckpointHandle = null;
    }

    private static string? ValidateDirectoryHandle(SafeFileHandle? handle, string expectedPath, string label)
    {
        if (handle is null || handle.IsInvalid)
        {
            return $"script_dir_acl {label}_handle_missing";
        }

        if (InternetPowerShellRunner.IsReparsePointHandle(handle))
        {
            return $"script_dir_acl {label}_reparse";
        }

        if (!InternetPowerShellRunner.TryGetFinalPath(handle, out var finalPath))
        {
            return $"script_dir_acl {label}_handle_final_path_failed";
        }

        if (!InternetPowerShellRunner.PathsEqual(
                InternetPowerShellRunner.NormalizeFinalPath(finalPath),
                InternetPowerShellRunner.NormalizeFinalPath(expectedPath)))
        {
            return $"script_dir_acl {label}_handle_path_mismatch";
        }

        if (!InternetPowerShellRunner.VerifyAncestorDirectory(expectedPath))
        {
            return $"script_dir_acl {label}_acl_verify_failed";
        }

        if (!InternetPowerShellRunner.TryPathsReferToSameDirectory(handle, expectedPath))
        {
            return $"script_dir_acl {label}_path_detached";
        }

        return null;
    }
}

internal sealed class WindowsRegistryExecutionPolicyReader : IInternetPowerShellExecutionPolicyReader
{
    public string? ReadMachinePolicy()
        => Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Policies\Microsoft\Windows\PowerShell")
            ?.GetValue("ExecutionPolicy") as string;

    public string? ReadUserPolicy()
        => Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Policies\Microsoft\Windows\PowerShell")
            ?.GetValue("ExecutionPolicy") as string;

    public int? ReadMachineEnableScripts()
        => ReadEnableScripts(Registry.LocalMachine);

    public int? ReadUserEnableScripts()
        => ReadEnableScripts(Registry.CurrentUser);

    private static int? ReadEnableScripts(RegistryKey hiveRoot)
    {
        var raw = hiveRoot.OpenSubKey(@"SOFTWARE\Policies\Microsoft\Windows\PowerShell")
            ?.GetValue("EnableScripts");
        return raw switch
        {
            null => null,
            int i => i,
            _ => int.TryParse(raw.ToString(), out var n) ? n : null,
        };
    }
}

internal readonly struct InternetPowerShellResolvedPaths
{
    internal InternetPowerShellResolvedPaths(string checkpointRoot)
    {
        CheckpointRoot = checkpointRoot;
        GuardDirectory = Path.Combine(checkpointRoot, "guard");
        ScriptDirectory = Path.Combine(checkpointRoot, "guard", "ps");
    }

    internal string CheckpointRoot { get; }
    internal string GuardDirectory { get; }
    internal string ScriptDirectory { get; }
}

internal static class InternetPowerShellRunner
{
    private static readonly InternetPowerShellRunnerInstance RunnerInstance = new();

    internal sealed class InternetPowerShellRunnerInstance
    {
        internal readonly object OrphanSweepGate = new();

        internal int OrphanSweepCompleted;
    }

    [ThreadStatic]
    private static bool ReconcilePathThread;

    internal static int RunCallCount;
    internal static int ReconcileRunCallCount;
    internal static int ReconcileRunCallCountAtAbandon = -1;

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

    private static readonly SecurityIdentifier SystemSid = new(WellKnownSidType.LocalSystemSid, null);
    private static readonly SecurityIdentifier AdminsSid = new(WellKnownSidType.BuiltinAdministratorsSid, null);
    private static readonly SecurityIdentifier CreatorOwnerSid = new(WellKnownSidType.CreatorOwnerSid, null);
    private static readonly SecurityIdentifier CreatorGroupSid = new(WellKnownSidType.CreatorGroupSid, null);

    private static InternetPowerShellResolvedPaths ResolvePaths(InternetPowerShellRunOptions options)
    {
        var checkpoint = options.CheckpointRootOverride
                           ?? Path.Combine(
                               Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                               "Checkpoint");
        return new InternetPowerShellResolvedPaths(checkpoint);
    }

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

    public static string Run(string script, int timeoutMs = 120_000, string? stepName = null)
        => RunWithTelemetry(script, timeoutMs, stepName).Output;

    internal static int MeasureDriftOffPassCommandLineLength(string[] extraAllowPrograms)
    {
        var psDir = Path.Combine(InternetGuardPaths.ProgramDataGuard, "ps");
        return InternetPowerShellDriftFileInvocation.BuildDriftOffPassProcessCommandLine(psDir, extraAllowPrograms).Length;
    }

    internal static RunTelemetry RunWithTelemetry(
        string script,
        int timeoutMs = 120_000,
        string? stepName = null,
        InternetPowerShellRunOptions? options = null)
    {
        options ??= InternetPowerShellRunOptions.Default;
        var stepSw = Stopwatch.StartNew();
        var psStartSw = Stopwatch.StartNew();
        Interlocked.Increment(ref RunCallCount);
        if (ReconcilePathThread)
        {
            Interlocked.Increment(ref ReconcileRunCallCount);
        }

        Process? proc = null;
        string? scriptPath = null;
        string? tempScriptPath = null;
        long psStartMs = 0;
        var stderr = "";
        var paths = ResolvePaths(options);
        HeldScriptDirectories? heldDirectories = null;
        try
        {
            var (aclError, held) = PrepareScriptDirectoriesOrFail(paths);
            heldDirectories = held;
            if (aclError is not null)
            {
                GuardWatchdogLog.Append(aclError);
                return new RunTelemetry("apply_failed:script_dir_acl", psStartMs, stepSw.ElapsedMilliseconds, stderr);
            }

            EnsureOrphanSweepOnce(options, paths);

            var policyReader = options.ExecutionPolicyReader
                               ?? (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                                   ? new WindowsRegistryExecutionPolicyReader()
                                   : null);
            if (policyReader is not null)
            {
                var blocked = InternetPowerShellGpoExecutionPolicy.TryGetBlockedReason(
                    policyReader.ReadMachinePolicy(),
                    policyReader.ReadUserPolicy(),
                    policyReader.ReadMachineEnableScripts(),
                    policyReader.ReadUserEnableScripts());
                if (blocked is not null)
                {
                    GuardWatchdogLog.Append(blocked);
                    return new RunTelemetry("apply_failed:" + blocked, psStartMs, stepSw.ElapsedMilliseconds, stderr);
                }
            }

            if (heldDirectories is not null)
            {
                var boundError = heldDirectories.ValidateBoundPaths();
                if (boundError is not null)
                {
                    GuardWatchdogLog.Append(boundError);
                    return new RunTelemetry("apply_failed:script_dir_acl", psStartMs, stepSw.ElapsedMilliseconds, stderr);
                }

                options.AfterVerifyBeforeWrite?.Invoke(heldDirectories);

                boundError = heldDirectories.ValidateBoundPaths();
                if (boundError is not null)
                {
                    GuardWatchdogLog.Append(boundError);
                    return new RunTelemetry("apply_failed:script_dir_acl", psStartMs, stepSw.ElapsedMilliseconds, stderr);
                }
            }

            var scriptDirectory = heldDirectories?.PsPath ?? paths.ScriptDirectory;
            (scriptPath, tempScriptPath) = InternetPowerShellScriptDirectoryMaintenance.WriteScriptFileAtomic(
                scriptDirectory,
                WrapScript(script),
                options.ThrowBeforeScriptMove);
            if (scriptPath is null)
            {
                return new RunTelemetry("apply_failed:powershell_error:script_write_failed", psStartMs, stepSw.ElapsedMilliseconds, stderr);
            }

            if (heldDirectories is not null)
            {
                var scriptBoundError = heldDirectories.ValidateScriptFile(scriptPath);
                if (scriptBoundError is not null)
                {
                    GuardWatchdogLog.Append(scriptBoundError);
                    return new RunTelemetry("apply_failed:script_dir_acl", psStartMs, stepSw.ElapsedMilliseconds, stderr);
                }
            }

            options.ScriptPathWritten?.Invoke(scriptPath);
            options.ThrowAfterScriptWrite?.Invoke();

            var arguments = InternetPowerShellDriftFileInvocation.BuildFileArguments(scriptPath);
            options.ProcessArgumentsCaptured?.Invoke(arguments);
            var psi = new ProcessStartInfo
            {
                FileName = InternetPowerShellDriftFileInvocation.PowerShellExeFileName,
                Arguments = arguments,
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
            heldDirectories?.Dispose();
            if (proc is not null
                && Volatile.Read(ref _inFlightRootPid) == proc.Id)
            {
                Interlocked.Exchange(ref _inFlightRootPid, 0);
            }

            proc?.Dispose();
            TryDeleteFile(scriptPath);
            TryDeleteFile(tempScriptPath);
            if (!string.IsNullOrEmpty(scriptPath))
            {
                TryDeleteFile(scriptPath + ".tmp");
            }
        }
    }

    private static void TryDeleteFile(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            /* best effort */
        }
    }

    private static void EnsureOrphanSweepOnce(InternetPowerShellRunOptions options, InternetPowerShellResolvedPaths paths)
    {
        if (Interlocked.Exchange(ref RunnerInstance.OrphanSweepCompleted, 1) == 1)
        {
            return;
        }

        lock (RunnerInstance.OrphanSweepGate)
        {
            var utcNow = options.UtcNow is not null ? options.UtcNow() : DateTime.UtcNow;
            InternetPowerShellScriptDirectoryMaintenance.SweepStaleScriptFiles(
                paths.ScriptDirectory,
                utcNow,
                options.OrphanSweepMinAge);
        }
    }

    private static (string? Error, HeldScriptDirectories? Held) PrepareScriptDirectoriesOrFail(InternetPowerShellResolvedPaths paths)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            Directory.CreateDirectory(paths.ScriptDirectory);
            return (null, null);
        }

        try
        {
            if (Directory.Exists(paths.CheckpointRoot) && IsReparsePoint(paths.CheckpointRoot))
            {
                return ("script_dir_acl checkpoint_root_reparse", null);
            }

            Directory.CreateDirectory(paths.CheckpointRoot);
            if (!HardenAncestorDirectory(paths.CheckpointRoot))
            {
                return ("script_dir_acl checkpoint_harden_failed", null);
            }

            RemoveReparsePointOnlyIfPresent(paths.GuardDirectory);
            Directory.CreateDirectory(paths.GuardDirectory);
            if (!HardenAncestorDirectory(paths.GuardDirectory))
            {
                return ("script_dir_acl guard_harden_failed", null);
            }

            RemoveReparsePointOnlyIfPresent(paths.ScriptDirectory);
            if (Directory.Exists(paths.ScriptDirectory) && !IsOurPsDirectory(paths.ScriptDirectory, paths))
            {
                return ("script_dir_acl ps_path_untrusted", null);
            }

            if (Directory.Exists(paths.ScriptDirectory) && !VerifyOrResetPsDirectoryAcl(paths.ScriptDirectory))
            {
                TryDeleteOurPsDirectory(paths);
            }

            if (!Directory.Exists(paths.ScriptDirectory))
            {
                Directory.CreateDirectory(paths.ScriptDirectory);
            }

            if (!ApplyPsProtectedDacl(paths.ScriptDirectory) || !VerifyPsProtectedDacl(paths.ScriptDirectory))
            {
                TryDeleteOurPsDirectory(paths);
                Directory.CreateDirectory(paths.ScriptDirectory);
                if (!TakeOwnershipIfNeeded(paths.ScriptDirectory))
                {
                    return ("script_dir_acl ps_harden_failed", null);
                }

                if (!ApplyPsProtectedDacl(paths.ScriptDirectory) || !VerifyPsProtectedDacl(paths.ScriptDirectory))
                {
                    return ("script_dir_acl ps_harden_failed", null);
                }
            }

            var held = OpenHeldScriptDirectories(paths);
            if (held.CheckpointHandle is null || held.GuardHandle is null || held.PsHandle is null
                || held.CheckpointHandle.IsInvalid || held.GuardHandle.IsInvalid || held.PsHandle.IsInvalid)
            {
                held.Dispose();
                return ("script_dir_acl directory_handle_open_failed", null);
            }

            var heldError = held.ValidateBoundPaths();
            if (heldError is not null)
            {
                held.Dispose();
                return (heldError, null);
            }

            return (null, held);
        }
        catch (Exception ex)
        {
            return ("script_dir_acl " + ex.Message.Replace(' ', '_'), null);
        }
    }

    private static HeldScriptDirectories OpenHeldScriptDirectories(InternetPowerShellResolvedPaths paths)
    {
        return new HeldScriptDirectories
        {
            CheckpointPath = paths.CheckpointRoot,
            GuardPath = paths.GuardDirectory,
            PsPath = paths.ScriptDirectory,
            CheckpointHandle = OpenDirectoryHandle(paths.CheckpointRoot),
            GuardHandle = OpenDirectoryHandle(paths.GuardDirectory),
            PsHandle = OpenDirectoryHandle(paths.ScriptDirectory),
        };
    }

    private static bool IsOurPsDirectory(string path, InternetPowerShellResolvedPaths paths)
    {
        using var handle = OpenDirectoryHandle(path);
        if (handle is null || handle.IsInvalid)
        {
            return false;
        }

        if (IsReparsePointHandle(handle))
        {
            return false;
        }

        if (!TryGetFinalPath(handle, out var finalPath))
        {
            return false;
        }

        return PathsEqual(NormalizeFinalPath(finalPath), NormalizeFinalPath(paths.ScriptDirectory));
    }

    private static void TryDeleteOurPsDirectory(InternetPowerShellResolvedPaths paths)
    {
        if (!Directory.Exists(paths.ScriptDirectory) || !IsOurPsDirectory(paths.ScriptDirectory, paths))
        {
            return;
        }

        if (IsReparsePoint(paths.ScriptDirectory))
        {
            RemoveReparsePointOnly(paths.ScriptDirectory);
            return;
        }

        Directory.Delete(paths.ScriptDirectory, recursive: true);
    }

    private static bool TakeOwnershipIfNeeded(string dir)
    {
        var dInfo = new DirectoryInfo(dir);
        var security = dInfo.GetAccessControl(AccessControlSections.Owner);
        var owner = security.GetOwner(typeof(SecurityIdentifier)) as SecurityIdentifier;
        if (owner is not null && IsAdminOwner(owner))
        {
            return true;
        }

        security.SetOwner(AdminsSid);
        dInfo.SetAccessControl(security);
        return true;
    }

    private static void RemoveReparsePointOnlyIfPresent(string path)
    {
        if (Directory.Exists(path) && IsReparsePoint(path))
        {
            RemoveReparsePointOnly(path);
        }
    }

    private static void RemoveReparsePointOnly(string path)
        => Directory.Delete(path);

    internal static bool IsReparsePoint(string path)
        => Directory.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) == FileAttributes.ReparsePoint;

    internal static bool IsReparsePointPath(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path))
        {
            return false;
        }

        return (File.GetAttributes(path) & FileAttributes.ReparsePoint) == FileAttributes.ReparsePoint;
    }

    private static readonly FileSystemRights NonAdminExplicitStripRights =
        FileSystemRights.WriteData | FileSystemRights.AppendData | FileSystemRights.CreateFiles
        | FileSystemRights.CreateDirectories | FileSystemRights.Delete | FileSystemRights.DeleteSubdirectoriesAndFiles
        | FileSystemRights.WriteAttributes | FileSystemRights.WriteExtendedAttributes
        | FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership;

    private static readonly FileSystemRights NonAdminTrustFailRights =
        FileSystemRights.Delete | FileSystemRights.DeleteSubdirectoriesAndFiles
        | FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership;

    private static bool HardenAncestorDirectory(string dir)
    {
        if (!VerifyAncestorDirectory(dir) && !TryFixAncestorDirectory(dir))
        {
            return false;
        }

        return VerifyAncestorDirectory(dir);
    }

    internal static bool VerifyAncestorDirectory(string dir)
    {
        if (!Directory.Exists(dir))
        {
            return false;
        }

        var dInfo = new DirectoryInfo(dir);
        var security = dInfo.GetAccessControl(AccessControlSections.Owner | AccessControlSections.Access);
        var owner = security.GetOwner(typeof(SecurityIdentifier)) as SecurityIdentifier;
        if (owner is null || !IsAdminOwner(owner))
        {
            return false;
        }

        foreach (FileSystemAccessRule rule in security.GetAccessRules(true, true, typeof(SecurityIdentifier)))
        {
            if (rule.AccessControlType != AccessControlType.Allow)
            {
                continue;
            }

            if ((rule.PropagationFlags & PropagationFlags.InheritOnly) != 0)
            {
                continue;
            }

            var sid = rule.IdentityReference as SecurityIdentifier ?? rule.IdentityReference.Translate(typeof(SecurityIdentifier)) as SecurityIdentifier;
            if (sid is null || IsAdminOwner(sid))
            {
                continue;
            }

            if (sid.Equals(CreatorOwnerSid) || sid.Equals(CreatorGroupSid))
            {
                continue;
            }

            if ((rule.FileSystemRights & NonAdminTrustFailRights) != 0)
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryFixAncestorDirectory(string dir)
    {
        var dInfo = new DirectoryInfo(dir);
        var security = dInfo.GetAccessControl(AccessControlSections.Owner | AccessControlSections.Access);
        var owner = security.GetOwner(typeof(SecurityIdentifier)) as SecurityIdentifier;
        if (owner is null || !IsAdminOwner(owner))
        {
            security.SetOwner(AdminsSid);
            dInfo.SetAccessControl(security);
            security = dInfo.GetAccessControl(AccessControlSections.Owner | AccessControlSections.Access);
        }

        var modified = false;
        foreach (var rule in security.GetAccessRules(false, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().ToList())
        {
            if (rule.AccessControlType != AccessControlType.Allow)
            {
                continue;
            }

            var sid = rule.IdentityReference as SecurityIdentifier
                      ?? rule.IdentityReference.Translate(typeof(SecurityIdentifier)) as SecurityIdentifier;
            if (sid is null || IsAdminOwner(sid))
            {
                continue;
            }

            if ((rule.FileSystemRights & NonAdminExplicitStripRights) == 0)
            {
                continue;
            }

            security.RemoveAccessRule(rule);
            modified = true;
            var trimmed = rule.FileSystemRights & ~NonAdminExplicitStripRights;
            if (trimmed != (FileSystemRights)0)
            {
                security.AddAccessRule(new FileSystemAccessRule(
                    rule.IdentityReference,
                    trimmed,
                    rule.InheritanceFlags,
                    rule.PropagationFlags,
                    AccessControlType.Allow));
            }
        }

        if (modified)
        {
            dInfo.SetAccessControl(security);
        }

        return true;
    }

    private static bool IsAdminOwner(SecurityIdentifier sid)
        => sid.Equals(SystemSid) || sid.Equals(AdminsSid) || sid.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid);

    private static bool VerifyOrResetPsDirectoryAcl(string dir)
    {
        if (VerifyPsProtectedDacl(dir))
        {
            return true;
        }

        TakeOwnershipIfNeeded(dir);
        return ApplyPsProtectedDacl(dir) && VerifyPsProtectedDacl(dir);
    }

    private static bool ApplyPsProtectedDacl(string dir)
    {
        var dInfo = new DirectoryInfo(dir);
        var security = new DirectorySecurity();
        security.SetOwner(AdminsSid);
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        security.AddAccessRule(new FileSystemAccessRule(
            SystemSid,
            FileSystemRights.FullControl,
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
            PropagationFlags.None,
            AccessControlType.Allow));
        security.AddAccessRule(new FileSystemAccessRule(
            AdminsSid,
            FileSystemRights.FullControl,
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
            PropagationFlags.None,
            AccessControlType.Allow));
        dInfo.SetAccessControl(security);
        return true;
    }

    internal static bool VerifyPsProtectedDacl(string dir)
    {
        var dInfo = new DirectoryInfo(dir);
        var security = dInfo.GetAccessControl(AccessControlSections.Access | AccessControlSections.Owner);
        var owner = security.GetOwner(typeof(SecurityIdentifier)) as SecurityIdentifier;
        if (owner is null || !IsAdminOwner(owner))
        {
            return false;
        }

        if (!security.AreAccessRulesProtected)
        {
            return false;
        }

        var allowRules = security.GetAccessRules(true, false, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().Where(r => r.AccessControlType == AccessControlType.Allow).ToList();
        if (allowRules.Count != 2)
        {
            return false;
        }

        var hasSystem = allowRules.Any(r =>
        {
            var sid = r.IdentityReference as SecurityIdentifier;
            return sid is not null && sid.Equals(SystemSid) && r.FileSystemRights == FileSystemRights.FullControl;
        });
        var hasAdmins = allowRules.Any(r =>
        {
            var sid = r.IdentityReference as SecurityIdentifier;
            return sid is not null && sid.Equals(AdminsSid) && r.FileSystemRights == FileSystemRights.FullControl;
        });
        return hasSystem && hasAdmins;
    }

    private const uint GenericRead = 0x80000000;
    private const uint FileShareRead = 0x00000001;
    private const uint FileShareWrite = 0x00000002;
    private const uint OpenExisting = 3;
    private const uint FileFlagBackupSemantics = 0x02000000;

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern SafeFileHandle CreateFile(
        string lpFileName,
        uint dwDesiredAccess,
        uint dwShareMode,
        IntPtr lpSecurityAttributes,
        uint dwCreationDisposition,
        uint dwFlagsAndAttributes,
        IntPtr hTemplateFile);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern int GetFinalPathNameByHandle(SafeFileHandle hFile, StringBuilder lpszFilePath, int cchFilePath, uint dwFlags);

    [StructLayout(LayoutKind.Sequential)]
    private struct ByHandleFileInformation
    {
        public uint FileAttributes;
        public uint CreationTimeLow;
        public uint CreationTimeHigh;
        public uint LastAccessTimeLow;
        public uint LastAccessTimeHigh;
        public uint LastWriteTimeLow;
        public uint LastWriteTimeHigh;
        public uint VolumeSerialNumber;
        public uint FileSizeHigh;
        public uint FileSizeLow;
        public uint NumberOfLinks;
        public uint FileIndexHigh;
        public uint FileIndexLow;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetFileInformationByHandle(
        SafeFileHandle hFile,
        out ByHandleFileInformation lpFileInformation);

    private static SafeFileHandle? OpenDirectoryHandle(string directoryPath)
    {
        var path = Path.GetFullPath(directoryPath);
        if (!path.StartsWith(@"\\", StringComparison.Ordinal))
        {
            path = @"\\?\" + path;
        }

        var handle = CreateFile(
            path,
            GenericRead,
            FileShareRead | FileShareWrite,
            IntPtr.Zero,
            OpenExisting,
            FileFlagBackupSemantics,
            IntPtr.Zero);
        if (handle.IsInvalid)
        {
            handle.Dispose();
            return null;
        }

        return handle;
    }

    private static SafeFileHandle? OpenFileHandleForProbe(string filePath)
    {
        var path = Path.GetFullPath(filePath);
        if (!path.StartsWith(@"\\", StringComparison.Ordinal))
        {
            path = @"\\?\" + path;
        }

        var handle = CreateFile(
            path,
            GenericRead,
            FileShareRead,
            IntPtr.Zero,
            OpenExisting,
            0,
            IntPtr.Zero);
        if (handle.IsInvalid)
        {
            handle.Dispose();
            return null;
        }

        return handle;
    }

    internal static bool TryGetFinalPath(SafeFileHandle handle, out string finalPath)
    {
        var buffer = new StringBuilder(512);
        var length = GetFinalPathNameByHandle(handle, buffer, buffer.Capacity, 0);
        if (length <= 0)
        {
            finalPath = "";
            return false;
        }

        if (length > buffer.Capacity)
        {
            buffer = new StringBuilder(length);
            length = GetFinalPathNameByHandle(handle, buffer, buffer.Capacity, 0);
            if (length <= 0)
            {
                finalPath = "";
                return false;
            }
        }

        finalPath = buffer.ToString();
        return true;
    }

    internal static bool TryGetFinalPathForFile(string filePath, out string finalPath)
    {
        using var handle = OpenFileHandleForProbe(filePath);
        if (handle is null)
        {
            finalPath = "";
            return false;
        }

        return TryGetFinalPath(handle, out finalPath);
    }

    internal static string NormalizeFinalPath(string path)
    {
        if (path.StartsWith(@"\\?\", StringComparison.Ordinal))
        {
            path = path.Substring(4);
        }

        if (path.StartsWith(@"\??\", StringComparison.Ordinal))
        {
            path = path.Substring(4);
        }

        return Path.GetFullPath(path).TrimEnd('\\');
    }

    internal static bool PathsEqual(string left, string right)
        => string.Equals(left.TrimEnd('\\'), right.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

    internal static bool IsReparsePointHandle(SafeFileHandle handle)
    {
        if (!GetFileInformationByHandle(handle, out var info))
        {
            return true;
        }

        return (info.FileAttributes & (uint)FileAttributes.ReparsePoint) != 0;
    }

    internal static bool TryPathsReferToSameDirectory(SafeFileHandle held, string expectedPath)
    {
        if (IsReparsePoint(expectedPath))
        {
            return false;
        }

        using var probe = OpenDirectoryHandle(expectedPath);
        if (probe is null || probe.IsInvalid)
        {
            return false;
        }

        if (!GetFileInformationByHandle(held, out var heldInfo))
        {
            return false;
        }

        if (!GetFileInformationByHandle(probe, out var probeInfo))
        {
            return false;
        }

        return heldInfo.VolumeSerialNumber == probeInfo.VolumeSerialNumber
               && heldInfo.FileIndexHigh == probeInfo.FileIndexHigh
               && heldInfo.FileIndexLow == probeInfo.FileIndexLow;
    }

}