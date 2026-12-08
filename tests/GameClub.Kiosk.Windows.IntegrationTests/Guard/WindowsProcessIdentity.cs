#if NET48
#nullable disable
using System;
using System.Diagnostics;
using System.IO;

namespace GameClub.Kiosk.Windows.IntegrationTests.Guard;

/// <summary>
/// r7 RED stub: r6 helper logic moved as-is (3 s filetime tolerance; missing/unparseable
/// record = PID-only match). GREEN replaces IsSameProcess with exact equality and
/// unknown = not same. See specs/006-harness-ps-stderr ASSUMPTIONS / R7-B3.
/// </summary>
internal static class WindowsProcessIdentity
{
    /// <summary>3 seconds expressed in FILETIME (100 ns) units — stub tolerance only.</summary>
    private const long StubToleranceFiletime = 30_000_000L;

    internal static long? ReadRecordedStart(string path)
    {
        if (path == null || !File.Exists(path))
        {
            return null;
        }

        try
        {
            var text = File.ReadAllText(path).Trim();
            if (string.IsNullOrEmpty(text))
            {
                return null;
            }

            if (long.TryParse(text, out var fileTime))
            {
                return fileTime;
            }
        }
        catch
        {
        }

        return null;
    }

    internal static long? TryGetOsStart(int pid)
    {
        try
        {
            return Process.GetProcessById(pid).StartTime.ToFileTimeUtc();
        }
        catch (ArgumentException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>
    /// Stub: process exists and (no record → PID-only true; record → |Δfiletime| &lt; 3 s).
    /// </summary>
    internal static bool IsSameProcess(int pid, long? recordedStart)
    {
        var osStart = TryGetOsStart(pid);
        if (!osStart.HasValue)
        {
            return false;
        }

        if (!recordedStart.HasValue)
        {
            // r6 as-is: missing record → treat as same process (PID only).
            return true;
        }

        var delta = osStart.Value - recordedStart.Value;
        return delta > -StubToleranceFiletime && delta < StubToleranceFiletime;
    }
}
#endif
