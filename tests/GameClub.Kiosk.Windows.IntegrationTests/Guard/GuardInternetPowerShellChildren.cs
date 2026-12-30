#if NET48
#nullable disable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using Xunit;

namespace GameClub.Kiosk.Windows.IntegrationTests.Guard;

/// <summary>
/// Lists and waits for powershell.exe children of a Guard process (including -EncodedCommand
/// launches that StopOrphanedInternetPowerShell cannot match by command-line text).
/// </summary>
internal static class GuardInternetPowerShellChildren
{
    internal static IReadOnlyList<int> ListPowerShellChildPids(int parentPid)
    {
        var pids = new HashSet<int>();
        foreach (var row in SnapshotProcesses())
        {
            if (row.ParentPid == parentPid
                && row.Name.Equals("powershell.exe", StringComparison.OrdinalIgnoreCase))
            {
                pids.Add(row.Pid);
            }
        }

        return pids.OrderBy(p => p).ToList();
    }

    internal static void LogObserved(string label, int guardPid, IReadOnlyList<int> childPids)
    {
        Console.WriteLine(
            $"TAMPER_SEAM {label} guard1_pid={guardPid} child_ps_count={childPids.Count} "
            + $"child_ps_pids={string.Join(",", childPids.Select(p => p.ToString()))}");
    }

    /// <summary>
    /// Waits until each recorded PowerShell child has exited (process handle / gone).
    /// Hang-guard fails with a distinct message; no sleep-as-settle for the race itself.
    /// </summary>
    internal static void WaitForExit(IReadOnlyList<int> childPids, TimeSpan budget)
    {
        var deadline = DateTime.UtcNow.Add(budget);
        foreach (var pid in childPids)
        {
            var remaining = deadline - DateTime.UtcNow;
            if (remaining <= TimeSpan.Zero)
            {
                Assert.Fail(
                    $"TAMPER_SEAM_HANG_GUARD: timed out waiting for guard1 PowerShell child pid={pid} "
                    + $"(budget={(int)budget.TotalSeconds}s; remaining children may still race the tamper).");
            }

            try
            {
                using var proc = Process.GetProcessById(pid);
                var waitMs = (int)Math.Max(1, remaining.TotalMilliseconds);
                if (!proc.WaitForExit(waitMs))
                {
                    Assert.Fail(
                        $"TAMPER_SEAM_HANG_GUARD: guard1 PowerShell child pid={pid} still running after "
                        + $"{(int)budget.TotalSeconds}s; cannot run tamper while reconcile apply may race.");
                }

                Console.WriteLine($"TAMPER_SEAM waited_child_ps pid={pid} exited=true exitCode={SafeExitCode(proc)}");
            }
            catch (ArgumentException)
            {
                Console.WriteLine($"TAMPER_SEAM waited_child_ps pid={pid} exited=true already_gone=true");
            }
        }
    }

    private static string SafeExitCode(Process proc)
    {
        try
        {
            return proc.ExitCode.ToString();
        }
        catch
        {
            return "n/a";
        }
    }

    private static List<ProcessRow> SnapshotProcesses()
    {
        var rows = new List<ProcessRow>();
        var snapshot = CreateToolhelp32Snapshot(0x00000002, 0);
        if (snapshot == IntPtr.Zero || snapshot == new IntPtr(-1))
        {
            return rows;
        }

        try
        {
            var entry = new PROCESSENTRY32 { dwSize = (uint)Marshal.SizeOf<PROCESSENTRY32>() };
            if (!Process32First(snapshot, ref entry))
            {
                return rows;
            }

            do
            {
                rows.Add(new ProcessRow(
                    (int)entry.th32ProcessID,
                    (int)entry.th32ParentProcessID,
                    entry.szExeFile ?? ""));
            }
            while (Process32Next(snapshot, ref entry));
        }
        finally
        {
            CloseHandle(snapshot);
        }

        return rows;
    }

    private readonly struct ProcessRow
    {
        internal readonly int Pid;
        internal readonly int ParentPid;
        internal readonly string Name;

        internal ProcessRow(int pid, int parentPid, string name)
        {
            Pid = pid;
            ParentPid = parentPid;
            Name = name;
        }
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
