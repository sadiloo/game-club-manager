#if NET48
#nullable disable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace GameClub.Kiosk.Windows.IntegrationTests.Guard;

internal static class WindowsIntegrationRunPowerShell
{
    /// <summary>Default per-stream cap for exception messages and console echo (R-F5).</summary>
    internal const int StreamCaptureCapChars = 16_384;

    internal const int StreamCaptureHeadChars = 8_192;

    internal const int StreamCaptureTailChars = 8_192;

    private const int JobObjectExtendedLimitInformation = 9;

    private const uint JobObjectLimitKillOnJobClose = 0x2000;

    private static string Snapshot(StringBuilder buffer)
    {
        lock (buffer) { return buffer.ToString(); }
    }

    internal static string Run(string script, bool tolerateNonZeroExit = false, int timeoutMs = 60_000)
    {
        var encoded = Convert.ToBase64String(
            Encoding.Unicode.GetBytes("$ProgressPreference='SilentlyContinue'; " + script));
        var psi = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = $"-NoProfile -NonInteractive -EncodedCommand {encoded}",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        using var proc = Process.Start(psi) ?? throw new InvalidOperationException("powershell");
        // FU-5 / r2: contain the whole tree (incl. inheriting grandchildren) so timeout cleanup
        // is not limited to the root pid or to test pid-files after the root has exited.
        var job = TryCreateKillOnCloseJob(proc);
        try
        {
            var stdout = new StringBuilder();
            var stderr = new StringBuilder();
            var stdoutDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var stderrDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            proc.OutputDataReceived += (_, e) =>
            {
                if (e.Data is null)
                {
                    stdoutDone.TrySetResult(true);
                    return;
                }

                lock (stdout) { stdout.AppendLine(e.Data); }
            };
            proc.ErrorDataReceived += (_, e) =>
            {
                if (e.Data is null)
                {
                    stderrDone.TrySetResult(true);
                    return;
                }

                lock (stderr) { stderr.AppendLine(e.Data); }
            };
            var sw = Stopwatch.StartNew();
            proc.BeginOutputReadLine();
            proc.BeginErrorReadLine();
            if (!proc.WaitForExit(timeoutMs))
            {
                var outPartial = CapCapturedStream(Snapshot(stdout));
                var errPartial = CapCapturedStream(Snapshot(stderr));
                var killDetail = KillContainedTree(job, proc.Id);
                throw new InvalidOperationException(
                    $"CI_INTEGRATION_PWSH_TIMEOUT: PowerShell timed out after {timeoutMs} ms. stdout: {outPartial}. stderr: {errPartial}. {killDetail}. script: {script}");
            }

            // R-N1: wait for async reader EOF events, bounded by remaining deadline (supersedes Q2 unbounded WaitForExit).
            var remainingMs = timeoutMs - (int)sw.ElapsedMilliseconds;
            if (remainingMs < 0)
            {
                remainingMs = 0;
            }

            if (!Task.WaitAll(new Task[] { stdoutDone.Task, stderrDone.Task }, remainingMs))
            {
                var outPartial = CapCapturedStream(Snapshot(stdout));
                var errPartial = CapCapturedStream(Snapshot(stderr));
                var killDetail = KillContainedTree(job, proc.Id);
                throw new InvalidOperationException(
                    $"CI_INTEGRATION_PWSH_DRAIN_TIMEOUT: PowerShell timed out after {timeoutMs} ms. stdout: {outPartial}. stderr: {errPartial}. {killDetail}. script: {script}");
            }

            var outText = Snapshot(stdout);
            var errText = Snapshot(stderr);
            if (!string.IsNullOrWhiteSpace(errText))
            {
                Console.WriteLine($"RunPowerShell stderr exit={proc.ExitCode}: {CapCapturedStream(errText)}");
            }

            if (proc.ExitCode != 0 && !tolerateNonZeroExit)
            {
                throw new InvalidOperationException(
                    $"PowerShell exit {proc.ExitCode}. stdout: {CapCapturedStream(outText)}. stderr: {CapCapturedStream(errText)}. script: {script}");
            }

            return outText;
        }
        finally
        {
            // KILL_ON_JOB_CLOSE: any leftover job members (orphaned grandchildren) die with the handle.
            TryCloseJob(job);
        }
    }

    internal static string CapCapturedStream(string text)
    {
        if (string.IsNullOrEmpty(text) || text.Length <= StreamCaptureCapChars)
        {
            return text ?? string.Empty;
        }

        var truncated = text.Length - StreamCaptureHeadChars - StreamCaptureTailChars;
        if (truncated < 1)
        {
            truncated = 1;
        }

        return text.Substring(0, StreamCaptureHeadChars)
            + $"[... {truncated} chars truncated ...]"
            + text.Substring(text.Length - StreamCaptureTailChars);
    }

    /// <summary>
    /// Kill <paramref name="rootPid"/> and every live descendant (toolhelp), deepest first.
    /// Used by harness timeout cleanup and by test finally — not limited to pid-file entries alone.
    /// </summary>
    internal static void KillProcessTreeFromRoot(int rootPid)
    {
        foreach (var pid in EnumerateDescendantPidsBottomUp(rootPid))
        {
            TryTaskKillTree(pid);
            TryForceKillPid(pid);
        }

        TryTaskKillTree(rootPid);
        TryForceKillPid(rootPid);
    }

    // C-SEAM (r6): optional taskKillExe for helper RED tests; default remains real taskkill.exe.
    // Run calls TryTaskKillTree(proc.Id) unchanged (L6' signature freeze).
    internal static string TryTaskKillTree(int pid, string taskKillExe = "taskkill.exe")
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = taskKillExe,
                Arguments = $"/T /F /PID {pid}",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };

            Process kill;
            try
            {
                kill = Process.Start(psi);
            }
            catch (Exception ex)
            {
                return $"taskkill start failed: {ex.Message}";
            }

            if (kill is null)
            {
                return "taskkill start failed: Process.Start returned null";
            }

            using (kill)
            {
                var stdoutTask = Task.Run(() => kill.StandardOutput.ReadToEnd());
                var stderrTask = Task.Run(() => kill.StandardError.ReadToEnd());
                if (!kill.WaitForExit(5_000))
                {
                    try
                    {
                        kill.Kill();
                    }
                    catch
                    {
                    }

                    return "taskkill wait timed out after 5000 ms";
                }

                Task.WaitAll(new Task[] { stdoutTask, stderrTask }, 1_000);
                var err = stderrTask.Status == TaskStatus.RanToCompletion ? stderrTask.Result : string.Empty;
                if (kill.ExitCode == 0)
                {
                    // Plain literal without trailing period so Run's "{killDetail}." is a single period (R-N4).
                    return "taskkill exit 0";
                }

                return $"taskkill exit {kill.ExitCode}. taskkill stderr: {err}";
            }
        }
        catch (Exception ex)
        {
            return $"taskkill failed: {ex.Message}";
        }
    }

    private static string KillContainedTree(IntPtr job, int rootPid)
    {
        // taskkill first while the root may still be alive so T012 can assert "taskkill exit 0".
        var killDetail = TryTaskKillTree(rootPid);
        // Then terminate the job / walk descendants so orphaned grandchildren (FU-5 / T014) die too.
        TryTerminateJob(job);
        KillProcessTreeFromRoot(rootPid);
        return killDetail;
    }

    private static void TryForceKillPid(int pid)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            if (!p.HasExited)
            {
                p.Kill();
                p.WaitForExit(5_000);
            }
        }
        catch (ArgumentException)
        {
        }
        catch (InvalidOperationException)
        {
        }
        catch (System.ComponentModel.Win32Exception)
        {
        }
    }

    private static List<int> EnumerateDescendantPidsBottomUp(int rootPid)
    {
        var parentOf = new Dictionary<int, int>();
        var snapshot = CreateToolhelp32Snapshot(0x00000002, 0);
        if (snapshot == IntPtr.Zero || snapshot == new IntPtr(-1))
        {
            return new List<int>();
        }

        try
        {
            var entry = new PROCESSENTRY32 { dwSize = (uint)Marshal.SizeOf<PROCESSENTRY32>() };
            if (!Process32First(snapshot, ref entry))
            {
                return new List<int>();
            }

            do
            {
                parentOf[(int)entry.th32ProcessID] = (int)entry.th32ParentProcessID;
            }
            while (Process32Next(snapshot, ref entry));
        }
        finally
        {
            CloseHandle(snapshot);
        }

        var childrenOf = new Dictionary<int, List<int>>();
        foreach (var kv in parentOf)
        {
            if (!childrenOf.TryGetValue(kv.Value, out var list))
            {
                list = new List<int>();
                childrenOf[kv.Value] = list;
            }

            list.Add(kv.Key);
        }

        var ordered = new List<int>();
        var stack = new Stack<int>();
        stack.Push(rootPid);
        var discovered = new List<int>();
        while (stack.Count > 0)
        {
            var current = stack.Pop();
            if (!childrenOf.TryGetValue(current, out var kids))
            {
                continue;
            }

            foreach (var kid in kids)
            {
                discovered.Add(kid);
                stack.Push(kid);
            }
        }

        // Deepest first: reverse DFS discovery order is not guaranteed depth; kill leaves via post-order.
        for (var i = discovered.Count - 1; i >= 0; i--)
        {
            ordered.Add(discovered[i]);
        }

        return ordered;
    }

    private static IntPtr TryCreateKillOnCloseJob(Process proc)
    {
        var job = CreateJobObject(IntPtr.Zero, null);
        if (job == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        var info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
        info.BasicLimitInformation.LimitFlags = JobObjectLimitKillOnJobClose;
        var size = Marshal.SizeOf<JOBOBJECT_EXTENDED_LIMIT_INFORMATION>();
        var ptr = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(info, ptr, false);
            if (!SetInformationJobObject(job, JobObjectExtendedLimitInformation, ptr, (uint)size))
            {
                CloseHandle(job);
                return IntPtr.Zero;
            }
        }
        finally
        {
            Marshal.FreeHGlobal(ptr);
        }

        try
        {
            if (!AssignProcessToJobObject(job, proc.Handle))
            {
                CloseHandle(job);
                return IntPtr.Zero;
            }
        }
        catch
        {
            CloseHandle(job);
            return IntPtr.Zero;
        }

        return job;
    }

    private static void TryTerminateJob(IntPtr job)
    {
        if (job == IntPtr.Zero)
        {
            return;
        }

        try
        {
            TerminateJobObject(job, 1);
        }
        catch
        {
        }
    }

    private static void TryCloseJob(IntPtr job)
    {
        if (job == IntPtr.Zero)
        {
            return;
        }

        try
        {
            CloseHandle(job);
        }
        catch
        {
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JOBOBJECT_BASIC_LIMIT_INFORMATION
    {
        public long PerProcessUserTimeLimit;
        public long PerJobUserTimeLimit;
        public uint LimitFlags;
        public UIntPtr MinimumWorkingSetSize;
        public UIntPtr MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public UIntPtr Affinity;
        public uint PriorityClass;
        public uint SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IO_COUNTERS
    {
        public ulong ReadOperationCount;
        public ulong WriteOperationCount;
        public ulong OtherOperationCount;
        public ulong ReadTransferCount;
        public ulong WriteTransferCount;
        public ulong OtherTransferCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
    {
        public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
        public IO_COUNTERS IoInfo;
        public UIntPtr ProcessMemoryLimit;
        public UIntPtr JobMemoryLimit;
        public UIntPtr PeakProcessMemoryUsed;
        public UIntPtr PeakJobMemoryUsed;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct PROCESSENTRY32
    {
        public uint dwSize;
        public uint cntUsage;
        public uint th32ProcessID;
        public IntPtr th32DefaultHeapID;
        public uint th32ModuleID;
        public uint cntThreads;
        public uint th32ParentProcessID;
        public int pcPriClassBase;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szExeFile;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateJobObject(IntPtr lpJobAttributes, string lpName);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetInformationJobObject(
        IntPtr hJob,
        int jobObjectInfoClass,
        IntPtr lpJobObjectInfo,
        uint cbJobObjectInfoLength);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AssignProcessToJobObject(IntPtr hJob, IntPtr hProcess);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool TerminateJobObject(IntPtr hJob, uint uExitCode);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern bool Process32First(IntPtr hSnapshot, ref PROCESSENTRY32 lppe);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern bool Process32Next(IntPtr hSnapshot, ref PROCESSENTRY32 lppe);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);
}
#endif
