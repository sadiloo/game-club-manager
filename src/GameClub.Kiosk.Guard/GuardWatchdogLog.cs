using System;
using System.IO;
using System.Text;
using System.Threading;

namespace GameClub.Kiosk.Guard;

internal static class GuardWatchdogLog
{
    private static readonly object Sync = new object();
    private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    /// <summary>
    /// Bounded retry: keep total wait well under AC-4's 2000 ms hard bound, and tight enough
    /// that unlocked AppendAllText (M-01b) still loses lines under AC-1 stress.
    /// </summary>
    private const int MaxAttempts = 4;

    private static readonly int[] BackoffMsAfterFailedAttempt = { 15, 30, 60 };

    /// <summary>
    /// Test-only seam: invoked with the 1-based attempt number at the start of each write
    /// attempt. Null in production (side-effect-free).
    /// </summary>
    internal static Action<int>? OnWriteAttempt;

    /// <summary>
    /// Test-only seam: invoked with the 1-based attempt number when a write attempt catches
    /// <see cref="IOException"/>. Null in production (side-effect-free).
    /// </summary>
    internal static Action<int>? OnWriteAttemptFailed;

    private static readonly string LogPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "Checkpoint",
        "guard",
        "watchdog.log");

    internal static void Append(string message)
    {
        AppendToPath(LogPath, message);
    }

    internal static void AppendToPath(string path, string message)
    {
        try
        {
            lock (Sync)
            {
                var dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                var line = $"{DateTime.UtcNow:O} {message}{Environment.NewLine}";
                for (var attempt = 1; attempt <= MaxAttempts; attempt++)
                {
                    try
                    {
                        OnWriteAttempt?.Invoke(attempt);
                        using (var stream = new FileStream(
                            path,
                            FileMode.Append,
                            FileAccess.Write,
                            FileShare.ReadWrite | FileShare.Delete))
                        using (var writer = new StreamWriter(stream, Utf8NoBom))
                        {
                            writer.Write(line);
                            writer.Flush();
                        }

                        return;
                    }
                    catch (IOException)
                    {
                        OnWriteAttemptFailed?.Invoke(attempt);
                        if (attempt >= MaxAttempts)
                        {
                            break;
                        }

                        Thread.Sleep(BackoffMsAfterFailedAttempt[attempt - 1]);
                    }
                }
            }
        }
        catch
        {
            /* non-fatal */
        }
    }
}
