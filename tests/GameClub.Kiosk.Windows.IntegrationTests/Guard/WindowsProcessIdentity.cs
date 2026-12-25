#if NET48
#nullable disable
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace GameClub.Kiosk.Windows.IntegrationTests.Guard;

/// <summary>
/// C-IDENT (r7 GREEN): identity is (PID, OS StartTime.ToFileTimeUtc()) with exact equality.
/// Missing, empty, or unparseable start record ⇒ UNKNOWN ⇒ not the same process
/// (never killed, never reported as still running). Residual TOCTOU between the
/// identity check and taskkill is documented in follow-ups, not solved here.
/// </summary>
internal static class WindowsProcessIdentity
{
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
        catch (Win32Exception)
        {
            // Dying/inaccessible process: treat identity as unknown.
            return null;
        }
    }

    /// <summary>
    /// True only when the process is running and its OS FILETIME start equals the record exactly.
    /// </summary>
    internal static bool IsSameProcess(int pid, long? recordedStart)
    {
        if (!recordedStart.HasValue)
        {
            return false;
        }

        var osStart = TryGetOsStart(pid);
        if (!osStart.HasValue)
        {
            return false;
        }

        return osStart.Value == recordedStart.Value;
    }
}
#endif
