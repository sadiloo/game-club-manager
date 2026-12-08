#if NET48
#nullable disable
using System;
using System.Diagnostics;
using System.Text;

namespace GameClub.Kiosk.Windows.IntegrationTests.Guard;

internal static class WindowsIntegrationRunPowerShell
{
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
        proc.OutputDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                stdout.AppendLine(e.Data);
            }
        };
        proc.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                stderr.AppendLine(e.Data);
            }
        };
        proc.BeginOutputReadLine();
        proc.BeginErrorReadLine();
        if (!proc.WaitForExit(timeoutMs))
        {
            var outPartial = stdout.ToString();
            var errPartial = stderr.ToString();
            var killDetail = TryTaskKillTree(proc.Id);
            throw new InvalidOperationException(
                $"PowerShell timed out after {timeoutMs} ms. stdout: {outPartial}. stderr: {errPartial}. {killDetail}. script: {script}");
        }

        proc.WaitForExit();
        var outText = stdout.ToString();
        var errText = stderr.ToString();
        if (!string.IsNullOrWhiteSpace(errText))
        {
            Console.WriteLine($"RunPowerShell stderr exit={proc.ExitCode}: {errText}");
        }

        if (proc.ExitCode != 0 && !tolerateNonZeroExit)
        {
            throw new InvalidOperationException(
                $"PowerShell exit {proc.ExitCode}. stdout: {outText}. stderr: {errText}. script: {script}");
        }

        return outText;
    }

    // C-SEAM (r6): optional taskKillExe for helper RED tests; default remains real taskkill.exe.
    // Run calls TryTaskKillTree(proc.Id) unchanged (L6 freeze).
    internal static string TryTaskKillTree(int pid, string taskKillExe = "taskkill.exe")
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
        using var kill = Process.Start(psi) ?? throw new InvalidOperationException("taskkill");
        kill.WaitForExit();
        var err = kill.StandardError.ReadToEnd();
        if (kill.ExitCode == 0)
        {
            return $"taskkill exit 0.";
        }

        return $"taskkill exit {kill.ExitCode}. taskkill stderr: {err}";
    }
}
#endif