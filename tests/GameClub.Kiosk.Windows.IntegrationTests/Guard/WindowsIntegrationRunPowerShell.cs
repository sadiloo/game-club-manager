#if NET48
#nullable disable
using System;
using System.Diagnostics;
using System.Text;

namespace GameClub.Kiosk.Windows.IntegrationTests.Guard;

internal static class WindowsIntegrationRunPowerShell
{
    internal static string Run(string script, bool tolerateNonZeroExit = false)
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
        if (!proc.WaitForExit(60_000))
        {
            try
            {
                Process.Start(new ProcessStartInfo("taskkill", $"/PID {proc.Id} /T /F")
                {
                    CreateNoWindow = true,
                    UseShellExecute = false,
                })?.WaitForExit(10_000);
            }
            catch
            {
                // best effort
            }

            throw new TimeoutException($"PowerShell timed out after 60s (pid={proc.Id})");
        }

        // When stdout/stderr are redirected asynchronously, the timed WaitForExit overload may
        // return before event handlers finish. Docs:
        // https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.process.waitforexit
        // "When standard output has been redirected to asynchronous event handlers, it is possible
        // that output processing will not have completed when this method returns. To ensure that
        // asynchronous event handling has been completed, call the WaitForExit() overload that
        // takes no parameter after receiving a true from this overload."
        proc.WaitForExit();

        var errText = stderr.ToString();
        if (!string.IsNullOrWhiteSpace(errText))
        {
            Console.WriteLine($"RunPowerShell stderr exit={proc.ExitCode}: {errText}");
        }

        if (proc.ExitCode != 0 && !tolerateNonZeroExit)
        {
            throw new InvalidOperationException(
                $"PowerShell exit {proc.ExitCode}. stderr: {errText}. script: {script}");
        }

        return stdout.ToString();
    }
}
#endif
