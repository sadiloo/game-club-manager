using System;
using System.Collections.Generic;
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

    internal Action<InternetPowerShellResolvedPaths>? BeforeDirectoryHandlesOpen { get; init; }

    internal OrphanSweepState OrphanSweep { get; } = new();

    internal Action<string>? ScriptPathWritten { get; init; }

    internal Action<string>? ProcessArgumentsCaptured { get; init; }

    internal string? CheckpointRootOverride { get; init; }

    internal Func<DateTime>? UtcNow { get; init; }

    internal TimeSpan OrphanSweepMinAge { get; init; } = TimeSpan.FromMinutes(10);
}

internal sealed class OrphanSweepState
{
    internal readonly object Gate = new();

    internal int Completed;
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
            var (aclError, held) = PrepareScriptDirectoriesOrFail(paths, options);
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
        var sweep = options.OrphanSweep;
        if (Interlocked.Exchange(ref sweep.Completed, 1) == 1)
        {
            return;
        }

        lock (sweep.Gate)
        {
            var utcNow = options.UtcNow is not null ? options.UtcNow() : DateTime.UtcNow;
            InternetPowerShellScriptDirectoryMaintenance.SweepStaleScriptFiles(
                paths.ScriptDirectory,
                utcNow,
                options.OrphanSweepMinAge);
        }
    }

    private static (string? Error, HeldScriptDirectories? Held) PrepareScriptDirectoriesOrFail(
        InternetPowerShellResolvedPaths paths,
        InternetPowerShellRunOptions options)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            Directory.CreateDirectory(paths.ScriptDirectory);
            return (null, null);
        }

        HeldScriptDirectories? openedHeld = null;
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

            if (Directory.Exists(paths.ScriptDirectory) && !VerifyPsProtectedDacl(paths.ScriptDirectory))
            {
                TryDeleteOurPsDirectory(paths);
            }

            if (!Directory.Exists(paths.ScriptDirectory))
            {
                Directory.CreateDirectory(paths.ScriptDirectory);
            }

            if (!EnsurePsProtectedDaclOnDirectory(paths.ScriptDirectory))
            {
                TryDeleteOurPsDirectory(paths);
                Directory.CreateDirectory(paths.ScriptDirectory);
                if (!EnsurePsProtectedDaclOnDirectory(paths.ScriptDirectory))
                {
                    return ("script_dir_acl ps_harden_failed", null);
                }
            }

            options.BeforeDirectoryHandlesOpen?.Invoke(paths);

            openedHeld = OpenHeldScriptDirectories(paths);
            if (openedHeld.CheckpointHandle is null || openedHeld.GuardHandle is null || openedHeld.PsHandle is null
                || openedHeld.CheckpointHandle.IsInvalid || openedHeld.GuardHandle.IsInvalid
                || openedHeld.PsHandle.IsInvalid)
            {
                openedHeld.Dispose();
                return ("script_dir_acl directory_handle_open_failed", null);
            }

            var heldError = openedHeld.ValidateBoundPaths();
            if (heldError is not null)
            {
                openedHeld.Dispose();
                return (heldError, null);
            }

            return (null, openedHeld);
        }
        catch (Exception ex)
        {
            openedHeld?.Dispose();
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

    private static bool EnsurePsProtectedDaclOnDirectory(string dir)
    {
        using var handle = OpenDirectorySecurityHandle(dir);
        if (handle is null)
        {
            return false;
        }

        if (IsReparsePointHandle(handle))
        {
            return false;
        }

        if (VerifyPsProtectedDacl(dir))
        {
            return true;
        }

        if (!TakeOwnershipOnDirectoryHandle(handle))
        {
            return false;
        }

        return ApplyPsProtectedDaclOnHandle(handle) && VerifyPsProtectedDacl(dir);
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
        if (VerifyAncestorDirectory(dir))
        {
            return true;
        }

        if (!TryFixAncestorDirectory(dir))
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
        using var handle = OpenDirectorySecurityHandle(dir);
        if (handle is null || IsReparsePointHandle(handle))
        {
            return false;
        }

        if (!TryReadDescriptorBytesFromHandle(handle, out var descriptorBytes, out var raw))
        {
            return false;
        }

        if (raw.Owner is null || !IsAdminOwner(raw.Owner))
        {
            if (!TakeOwnershipOnDirectoryHandle(handle))
            {
                return false;
            }

            if (!TryReadDescriptorBytesFromHandle(handle, out descriptorBytes, out raw))
            {
                return false;
            }
        }

        if (!TryStripExplicitNonAdminWritesInDescriptor(descriptorBytes, out var updatedBytes, out var modified))
        {
            return false;
        }

        if (!modified)
        {
            return true;
        }

        var securityInfo = DaclSecurityInformation;
        if ((raw.ControlFlags & ControlFlags.DiscretionaryAclProtected) != 0)
        {
            securityInfo |= ProtectedDaclSecurityInformation;
        }

        return TryApplyDescriptorBytesOnHandle(handle, updatedBytes!, securityInfo);
    }

    private static bool IsAdminOwner(SecurityIdentifier sid)
        => sid.Equals(SystemSid) || sid.Equals(AdminsSid) || sid.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid);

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
    private const uint ReadControl = 0x00020000;
    private const uint WriteDac = 0x00040000;
    private const uint WriteOwner = 0x00080000;
    private const uint FileShareRead = 0x00000001;
    private const uint FileShareWrite = 0x00000002;
    private const uint OpenExisting = 3;
    private const uint FileFlagBackupSemantics = 0x02000000;
    private const uint FileFlagOpenReparsePoint = 0x00200000;

    private const int SeFileObject = 1;
    private const int OwnerSecurityInformation = 0x00000001;
    private const int DaclSecurityInformation = 0x00000004;
    private const int ProtectedDaclSecurityInformation = unchecked((int)0x80000000);

    private const uint ErrorNotAllAssigned = 1300;

    private const string SeTakeOwnershipPrivilege = "SeTakeOwnershipPrivilege";
    private const string SeRestorePrivilege = "SeRestorePrivilege";

    private const uint TokenAdjustPrivileges = 0x0020;
    private const uint TokenQuery = 0x0008;
    private const uint SePrivilegeEnabled = 0x00000002;

    /// <summary>CI run 46861555275 drift off pass elapsed ~7012–7212 ms; 3× planning floor (same rule as ApplyMergedPowerShellBudgetMs).</summary>
    internal const int MeasuredDriftOffPassMs = 7_212;

    internal const int DriftOffPassPowerShellBudgetFloorMs = MeasuredDriftOffPassMs * 3;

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
            FileFlagBackupSemantics | FileFlagOpenReparsePoint,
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

    private static SafeFileHandle? OpenDirectorySecurityHandle(string directoryPath)
    {
        if (TryReadDirectoryOwnerSid(directoryPath, out var owner)
            && owner is not null
            && !IsAdminOwner(owner))
        {
            SafeFileHandle? privileged = null;
            if (!RunWithPrivileges(
                    new[] { SeTakeOwnershipPrivilege },
                    () =>
                    {
                        privileged = OpenDirectorySecurityHandleCore(directoryPath);
                        return privileged is not null;
                    }))
            {
                return null;
            }

            return privileged;
        }

        return OpenDirectorySecurityHandleCore(directoryPath);
    }

    private static bool TryReadDirectoryOwnerSid(string directoryPath, out SecurityIdentifier? owner)
    {
        owner = null;
        try
        {
            var info = new DirectoryInfo(directoryPath);
            var security = info.GetAccessControl(AccessControlSections.Owner);
            owner = security.GetOwner(typeof(SecurityIdentifier)) as SecurityIdentifier;
            return owner is not null;
        }
        catch
        {
            return false;
        }
    }

    private static SafeFileHandle? OpenDirectorySecurityHandleCore(string directoryPath)
    {
        var path = Path.GetFullPath(directoryPath);
        if (!path.StartsWith(@"\\", StringComparison.Ordinal))
        {
            path = @"\\?\" + path;
        }

        var handle = CreateFile(
            path,
            ReadControl | WriteDac | WriteOwner,
            FileShareRead | FileShareWrite,
            IntPtr.Zero,
            OpenExisting,
            FileFlagBackupSemantics | FileFlagOpenReparsePoint,
            IntPtr.Zero);
        if (handle.IsInvalid)
        {
            handle.Dispose();
            return null;
        }

        return handle;
    }

    internal static SafeFileHandle? OpenDirectorySecurityHandleForTests(string directoryPath)
        => OpenDirectorySecurityHandle(directoryPath);

    private static bool TakeOwnershipOnDirectoryHandle(SafeFileHandle handle)
    {
        if (!TryReadDescriptorBytesFromHandle(handle, out _, out var raw))
        {
            return false;
        }

        if (raw.Owner is not null && IsAdminOwner(raw.Owner))
        {
            return true;
        }

        return RunWithPrivileges(
            new[] { SeTakeOwnershipPrivilege },
            () => ApplyDirectorySecurityOnHandle(
                handle,
                BuildOwnerOnlyDescriptor(AdminsSid),
                OwnerSecurityInformation));
    }

    private static bool ApplyPsProtectedDaclOnHandle(SafeFileHandle handle)
        => ApplyDirectorySecurityOnHandle(
            handle,
            BuildPsProtectedDescriptor(),
            OwnerSecurityInformation | DaclSecurityInformation | ProtectedDaclSecurityInformation);

    private static DirectorySecurity BuildOwnerOnlyDescriptor(SecurityIdentifier owner)
    {
        var security = new DirectorySecurity();
        security.SetOwner(owner);
        return security;
    }

    internal static DirectorySecurity BuildPsProtectedDescriptorForTests()
        => BuildPsProtectedDescriptor();

    private static DirectorySecurity BuildPsProtectedDescriptor()
    {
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
        return security;
    }

    internal static bool TryReadDescriptorBytesFromHandle(
        SafeFileHandle handle,
        out byte[] descriptorBytes,
        out RawSecurityDescriptor raw)
    {
        descriptorBytes = Array.Empty<byte>();
        raw = null!;
        var rc = GetSecurityInfo(
            handle.DangerousGetHandle(),
            SeFileObject,
            OwnerSecurityInformation | DaclSecurityInformation,
            out _,
            out _,
            out _,
            out _,
            out var descriptor);
        if (rc != 0 || descriptor == IntPtr.Zero)
        {
            if (descriptor != IntPtr.Zero)
            {
                LocalFree(descriptor);
            }

            return false;
        }

        try
        {
            var length = GetSecurityDescriptorLength(descriptor);
            if (length == 0)
            {
                return false;
            }

            descriptorBytes = new byte[(int)length];
            Marshal.Copy(descriptor, descriptorBytes, 0, (int)length);
            raw = new RawSecurityDescriptor(descriptorBytes, 0);
            return true;
        }
        finally
        {
            LocalFree(descriptor);
        }
    }

    internal static bool TryExportDescriptorForms(
        DirectorySecurity security,
        AccessControlSections sections,
        out string sddl,
        out byte[] binary)
    {
        sddl = security.GetSecurityDescriptorSddlForm(sections);
        if (string.IsNullOrEmpty(sddl))
        {
            binary = Array.Empty<byte>();
            GuardWatchdogLog.Append("script_dir_acl sddl_empty");
            return false;
        }

        if (!ConvertStringSecurityDescriptorToSecurityDescriptor(sddl, 1, out var sd, out _))
        {
            binary = Array.Empty<byte>();
            return false;
        }

        try
        {
            var length = GetSecurityDescriptorLength(sd);
            if (length == 0)
            {
                binary = Array.Empty<byte>();
                GuardWatchdogLog.Append("script_dir_acl sddl_empty");
                return false;
            }

            binary = new byte[(int)length];
            Marshal.Copy(sd, binary, 0, (int)length);
            return true;
        }
        finally
        {
            LocalFree(sd);
        }
    }

    internal static bool TryStripExplicitNonAdminWritesInDescriptor(
        byte[] descriptorBytes,
        out byte[]? resultBytes,
        out bool modified)
    {
        modified = false;
        resultBytes = descriptorBytes;
        var raw = new RawSecurityDescriptor(descriptorBytes, 0);
        if (raw.DiscretionaryAcl is null)
        {
            return true;
        }

        var rebuilt = new List<GenericAce>();
        foreach (KnownAce ace in raw.DiscretionaryAcl)
        {
            if (ace is not CommonAce commonAce)
            {
                var blob = new byte[ace.BinaryLength];
                ace.GetBinaryForm(blob, 0);
                rebuilt.Add(GenericAce.CreateFromBinaryForm(blob, 0));
                continue;
            }

            if (commonAce.AceType == AceType.AccessDenied
                || (commonAce.AceFlags & AceFlags.Inherited) != 0
                || commonAce.AceType != AceType.AccessAllowed)
            {
                rebuilt.Add(CopyGenericAce(commonAce));
                continue;
            }

            var sid = AceSecurityIdentifier(commonAce);
            if (IsAdminOwner(sid) || sid.Equals(CreatorOwnerSid) || sid.Equals(CreatorGroupSid))
            {
                rebuilt.Add(CopyGenericAce(commonAce));
                continue;
            }

            var rights = AccessMaskToFileSystemRights(commonAce.AccessMask);
            if ((rights & NonAdminExplicitStripRights) == 0)
            {
                rebuilt.Add(CopyGenericAce(commonAce));
                continue;
            }

            modified = true;
            var trimmed = rights & ~NonAdminExplicitStripRights;
            if (trimmed == (FileSystemRights)0)
            {
                continue;
            }

            var trimmedMask = FileSystemRightsToAccessMask(trimmed);
            rebuilt.Add(GenericAce.CreateFromBinaryForm(PatchAceAccessMask(commonAce, trimmedMask), 0));
        }

        if (!modified)
        {
            return true;
        }

        var newDacl = new RawAcl(2, rebuilt.Count);
        foreach (var ace in rebuilt)
        {
            newDacl.InsertAce(newDacl.Count, ace);
        }

        var merged = new RawSecurityDescriptor(
            raw.ControlFlags,
            raw.Owner,
            raw.Group,
            newDacl,
            raw.SystemAcl);
        resultBytes = new byte[merged.BinaryLength];
        merged.GetBinaryForm(resultBytes, 0);
        return true;
    }

    private static SecurityIdentifier AceSecurityIdentifier(CommonAce ace)
        => ace.SecurityIdentifier;

    private static GenericAce CopyGenericAce(GenericAce ace)
    {
        var blob = new byte[ace.BinaryLength];
        ace.GetBinaryForm(blob, 0);
        return GenericAce.CreateFromBinaryForm(blob, 0);
    }

    private static byte[] PatchAceAccessMask(CommonAce ace, int newMask)
    {
        var blob = new byte[ace.BinaryLength];
        ace.GetBinaryForm(blob, 0);
        Buffer.BlockCopy(BitConverter.GetBytes(newMask), 0, blob, 4, sizeof(int));
        return blob;
    }

    internal static int FindAccessDeniedAceMask(RawSecurityDescriptor raw)
    {
        if (raw.DiscretionaryAcl is null)
        {
            return 0;
        }

        foreach (KnownAce ace in raw.DiscretionaryAcl)
        {
            if (ace is CommonAce ca && ca.AceType == AceType.AccessDenied)
            {
                return ca.AccessMask;
            }
        }

        return 0;
    }

    internal static int FindFirstNonAdminAllowAceMask(RawSecurityDescriptor raw)
    {
        if (raw.DiscretionaryAcl is null)
        {
            return 0;
        }

        foreach (KnownAce ace in raw.DiscretionaryAcl)
        {
            if (ace is not CommonAce ca || ca.AceType != AceType.AccessAllowed)
            {
                continue;
            }

            var sid = AceSecurityIdentifier(ca);
            if (IsAdminOwner(sid))
            {
                continue;
            }

            return ca.AccessMask;
        }

        return 0;
    }

    private static FileSystemRights AccessMaskToFileSystemRights(int accessMask)
    {
        const int genericAll = 0x10000000;
        if ((accessMask & genericAll) != 0)
        {
            return FileSystemRights.FullControl;
        }

        FileSystemRights rights = 0;
        if ((accessMask & 0x0001) != 0)
        {
            rights |= FileSystemRights.ReadData;
        }

        if ((accessMask & 0x0002) != 0)
        {
            rights |= FileSystemRights.WriteData;
        }

        if ((accessMask & 0x0004) != 0)
        {
            rights |= FileSystemRights.AppendData;
        }

        if ((accessMask & 0x0008) != 0)
        {
            rights |= FileSystemRights.ReadExtendedAttributes;
        }

        if ((accessMask & 0x0010) != 0)
        {
            rights |= FileSystemRights.WriteExtendedAttributes;
        }

        if ((accessMask & 0x0020) != 0)
        {
            rights |= FileSystemRights.ExecuteFile;
        }

        if ((accessMask & 0x0080) != 0)
        {
            rights |= FileSystemRights.ReadAttributes;
        }

        if ((accessMask & 0x0100) != 0)
        {
            rights |= FileSystemRights.WriteAttributes;
        }

        if ((accessMask & 0x0040) != 0)
        {
            rights |= FileSystemRights.DeleteSubdirectoriesAndFiles;
        }

        if ((accessMask & 0x00010000) != 0)
        {
            rights |= FileSystemRights.Delete;
        }

        if ((accessMask & 0x00040000) != 0)
        {
            rights |= FileSystemRights.ChangePermissions;
        }

        if ((accessMask & 0x00080000) != 0)
        {
            rights |= FileSystemRights.TakeOwnership;
        }

        return rights;
    }

    private static int FileSystemRightsToAccessMask(FileSystemRights rights)
    {
        var mask = 0;
        if ((rights & FileSystemRights.ReadData) != 0)
        {
            mask |= 0x0001;
        }

        if ((rights & FileSystemRights.WriteData) != 0)
        {
            mask |= 0x0002;
        }

        if ((rights & FileSystemRights.AppendData) != 0)
        {
            mask |= 0x0004;
        }

        if ((rights & FileSystemRights.ReadExtendedAttributes) != 0)
        {
            mask |= 0x0008;
        }

        if ((rights & FileSystemRights.WriteExtendedAttributes) != 0)
        {
            mask |= 0x0010;
        }

        if ((rights & FileSystemRights.ExecuteFile) != 0)
        {
            mask |= 0x0020;
        }

        if ((rights & FileSystemRights.ReadAttributes) != 0)
        {
            mask |= 0x0080;
        }

        if ((rights & FileSystemRights.WriteAttributes) != 0)
        {
            mask |= 0x0100;
        }

        if ((rights & FileSystemRights.DeleteSubdirectoriesAndFiles) != 0)
        {
            mask |= 0x0040;
        }

        if ((rights & FileSystemRights.Delete) != 0)
        {
            mask |= 0x00010000;
        }

        if ((rights & FileSystemRights.ChangePermissions) != 0)
        {
            mask |= 0x00040000;
        }

        if ((rights & FileSystemRights.TakeOwnership) != 0)
        {
            mask |= 0x00080000;
        }

        if (rights == FileSystemRights.FullControl)
        {
            mask = 0x10000000;
        }

        return mask;
    }

    internal static bool TryApplyDescriptorBytesOnHandle(SafeFileHandle handle, byte[] descriptorBytes, int securityInfo)
    {
        if (descriptorBytes.Length == 0)
        {
            GuardWatchdogLog.Append("script_dir_acl sddl_empty");
            return false;
        }

        var pin = GCHandle.Alloc(descriptorBytes, GCHandleType.Pinned);
        try
        {
            var sdPtr = pin.AddrOfPinnedObject();
            IntPtr ownerPtr = IntPtr.Zero;
            IntPtr daclPtr = IntPtr.Zero;
            var sdInfo = securityInfo & ~ProtectedDaclSecurityInformation;
            if ((sdInfo & OwnerSecurityInformation) != 0
                && !GetSecurityDescriptorOwner(sdPtr, out ownerPtr, out _))
            {
                return false;
            }

            if ((sdInfo & DaclSecurityInformation) != 0)
            {
                if (!GetSecurityDescriptorDacl(sdPtr, out var daclPresent, out daclPtr, out _) || !daclPresent)
                {
                    return false;
                }
            }

            var setInfo = securityInfo;
            if ((setInfo & DaclSecurityInformation) != 0 && (securityInfo & ProtectedDaclSecurityInformation) != 0)
            {
                setInfo |= ProtectedDaclSecurityInformation;
            }

            var rc = SetSecurityInfo(
                handle.DangerousGetHandle(),
                SeFileObject,
                setInfo,
                ownerPtr,
                IntPtr.Zero,
                daclPtr,
                IntPtr.Zero);
            return rc == 0;
        }
        finally
        {
            pin.Free();
        }
    }

    private static bool ApplyDirectorySecurityOnHandle(SafeFileHandle handle, DirectorySecurity security, int securityInfo)
    {
        AccessControlSections sections = 0;
        if ((securityInfo & OwnerSecurityInformation) != 0)
        {
            sections |= AccessControlSections.Owner;
        }

        if ((securityInfo & DaclSecurityInformation) != 0
            || (securityInfo & ProtectedDaclSecurityInformation) != 0)
        {
            sections |= AccessControlSections.Access;
        }

        var sddl = security.GetSecurityDescriptorSddlForm(sections);
        if (string.IsNullOrEmpty(sddl))
        {
            GuardWatchdogLog.Append("script_dir_acl sddl_empty");
            return false;
        }

        if (!ConvertStringSecurityDescriptorToSecurityDescriptor(sddl, 1, out var sd, out _))
        {
            return false;
        }

        try
        {
            var length = GetSecurityDescriptorLength(sd);
            if (length == 0)
            {
                GuardWatchdogLog.Append("script_dir_acl sddl_empty");
                return false;
            }

            var binary = new byte[(int)length];
            Marshal.Copy(sd, binary, 0, (int)length);
            return TryApplyDescriptorBytesOnHandle(handle, binary, securityInfo);
        }
        finally
        {
            LocalFree(sd);
        }
    }

    private static bool RunWithPrivileges(string[] privilegeNames, Func<bool> work)
    {
        if (!OpenProcessToken(Process.GetCurrentProcess().Handle, TokenAdjustPrivileges | TokenQuery, out var token))
        {
            return false;
        }

        var restore = new List<(LUID Luid, uint Attributes)>();
        var restoreFailed = false;
        var workResult = false;
        var enabled = false;
        try
        {
            foreach (var name in privilegeNames)
            {
                if (!LookupPrivilegeValue(null, name, out var luid)
                    || !TryAdjustSinglePrivilege(token, luid, SePrivilegeEnabled, out var wasEnabled))
                {
                    return false;
                }

                restore.Add((luid, wasEnabled ? SePrivilegeEnabled : 0u));
            }

            enabled = true;
            workResult = work();
        }
        finally
        {
            if (enabled)
            {
                foreach (var (luid, attributes) in restore)
                {
                    if (!TryAdjustSinglePrivilege(token, luid, attributes, out _))
                    {
                        restoreFailed = true;
                        GuardWatchdogLog.Append("script_dir_acl privilege_restore_failed");
                    }
                }
            }

            token.Dispose();
        }

        return workResult && !restoreFailed;
    }

    private static bool TryAdjustSinglePrivilege(
        SafeAccessTokenHandle token,
        LUID luid,
        uint attributes,
        out bool wasPreviouslyEnabled)
    {
        wasPreviouslyEnabled = false;
        if (!QueryPrivilegeState(token, luid, out wasPreviouslyEnabled))
        {
            return false;
        }

        var request = new TOKEN_PRIVILEGES_ONE
        {
            PrivilegeCount = 1,
            Privilege = new LUID_AND_ATTRIBUTES { Luid = luid, Attributes = attributes },
        };
        if (!AdjustTokenPrivileges(
                token,
                false,
                ref request,
                (uint)Marshal.SizeOf(typeof(TOKEN_PRIVILEGES_ONE)),
                out _,
                out _))
        {
            return false;
        }

        var err = Marshal.GetLastWin32Error();
        if (err == ErrorNotAllAssigned && attributes == SePrivilegeEnabled)
        {
            return false;
        }

        return true;
    }

    private static bool QueryPrivilegeState(SafeAccessTokenHandle token, LUID luid, out bool wasEnabled)
    {
        wasEnabled = false;
        var len = 0;
        GetTokenInformation(token, TOKEN_INFORMATION_CLASS.TokenPrivileges, IntPtr.Zero, 0, out len);
        var buffer = Marshal.AllocHGlobal(len);
        try
        {
            if (!GetTokenInformation(token, TOKEN_INFORMATION_CLASS.TokenPrivileges, buffer, len, out _))
            {
                return false;
            }

            var count = (uint)Marshal.ReadInt32(buffer);
            var offset = IntPtr.Add(buffer, Marshal.SizeOf(typeof(uint)));
            for (var i = 0; i < count; i++)
            {
                var attr = Marshal.PtrToStructure<LUID_AND_ATTRIBUTES>(offset);
                if (attr.Luid.LowPart == luid.LowPart && attr.Luid.HighPart == luid.HighPart)
                {
                    wasEnabled = (attr.Attributes & SePrivilegeEnabled) != 0;
                    return true;
                }

                offset = IntPtr.Add(offset, Marshal.SizeOf(typeof(LUID_AND_ATTRIBUTES)));
            }

            return true;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool OpenProcessToken(IntPtr processHandle, uint desiredAccess, out SafeAccessTokenHandle tokenHandle);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool LookupPrivilegeValue(string? lpSystemName, string lpName, out LUID lpLuid);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool AdjustTokenPrivileges(
        SafeAccessTokenHandle tokenHandle,
        bool disableAllPrivileges,
        ref TOKEN_PRIVILEGES_ONE newState,
        uint bufferLength,
        out TOKEN_PRIVILEGES_ONE previousState,
        out uint returnLength);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool GetTokenInformation(
        SafeAccessTokenHandle tokenHandle,
        TOKEN_INFORMATION_CLASS tokenInformationClass,
        IntPtr tokenInformation,
        int tokenInformationLength,
        out int returnLength);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern uint GetSecurityInfo(
        IntPtr handle,
        int objectType,
        int securityInfo,
        out IntPtr pSidOwner,
        out IntPtr pSidGroup,
        out IntPtr pDacl,
        out IntPtr pSacl,
        out IntPtr ppSecurityDescriptor);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern uint SetSecurityInfo(
        IntPtr handle,
        int objectType,
        int securityInfo,
        IntPtr psidOwner,
        IntPtr psidGroup,
        IntPtr pDacl,
        IntPtr pSacl);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern uint GetSecurityDescriptorLength(IntPtr pSecurityDescriptor);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool GetSecurityDescriptorOwner(IntPtr pSecurityDescriptor, out IntPtr pOwner, out bool lpbOwnerDefaulted);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool GetSecurityDescriptorDacl(
        IntPtr pSecurityDescriptor,
        out bool lpbDaclPresent,
        out IntPtr pDacl,
        out bool lpbDaclDefaulted);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool ConvertStringSecurityDescriptorToSecurityDescriptor(
        string stringSecurityDescriptor,
        uint stringSdRevision,
        out IntPtr securityDescriptor,
        out uint securityDescriptorSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr LocalFree(IntPtr hMem);

    [StructLayout(LayoutKind.Sequential)]
    private struct LUID
    {
        public uint LowPart;
        public int HighPart;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LUID_AND_ATTRIBUTES
    {
        public LUID Luid;
        public uint Attributes;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TOKEN_PRIVILEGES_ONE
    {
        public uint PrivilegeCount;
        public LUID_AND_ATTRIBUTES Privilege;
    }

    private enum TOKEN_INFORMATION_CLASS
    {
        TokenPrivileges = 3,
    }

}