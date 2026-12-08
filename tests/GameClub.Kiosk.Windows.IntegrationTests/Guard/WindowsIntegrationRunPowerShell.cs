#if NET48
#nullable disable
using System;
using System.Diagnostics;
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
        var stdout = new StringBuilder();
        var stderr = new StringBuilder();
        using var stdoutDone = new ManualResetEventSlim(false);
        using var stderrDone = new ManualResetEventSlim(false);
        proc.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null)
            {
                stdoutDone.Set();
                return;
            }

            stdout.AppendLine(e.Data);
        };
        proc.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null)
            {
                stderrDone.Set();
                return;
            }

            stderr.AppendLine(e.Data);
        };
        var sw = Stopwatch.StartNew();
        proc.BeginOutputReadLine();
        proc.BeginErrorReadLine();
        if (!proc.WaitForExit(timeoutMs))
        {
            var outPartial = CapCapturedStream(stdout.ToString());
            var errPartial = CapCapturedStream(stderr.ToString());
            var killDetail = TryTaskKillTree(proc.Id);
            throw new InvalidOperationException(
                $"PowerShell timed out after {timeoutMs} ms. stdout: {outPartial}. stderr: {errPartial}. {killDetail}. script: {script}");
        }

        // R-N1: wait for async reader EOF events, bounded by remaining deadline (supersedes Q2 unbounded WaitForExit).
        var remainingMs = timeoutMs - (int)sw.ElapsedMilliseconds;
        if (remainingMs < 0)
        {
            remainingMs = 0;
        }

        if (!WaitHandle.WaitAll(new[] { stdoutDone.WaitHandle, stderrDone.WaitHandle }, remainingMs))
        {
            var outPartial = CapCapturedStream(stdout.ToString());
            var errPartial = CapCapturedStream(stderr.ToString());
            var killDetail = TryTaskKillTree(proc.Id);
            throw new InvalidOperationException(
                $"PowerShell timed out after {timeoutMs} ms. stdout: {outPartial}. stderr: {errPartial}. {killDetail}. script: {script}");
        }

        var outText = stdout.ToString();
        var errText = stderr.ToString();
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
}
#endif
