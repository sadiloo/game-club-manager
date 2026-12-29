#if NET48
#nullable disable
using System;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GameClub.Kiosk.Windows.IntegrationTests.Guard;

internal static class WindowsIntegrationRunPowerShell
{
    /// <summary>Test-only RED hook: prepends a grandchild that keeps stdout open after parent exits.</summary>
    internal const string PipeHoldDemoEnv = "GCM_INTEGRATION_PWSH_PIPE_HOLD_DEMO";

    internal const string DrainTimeoutMarker = "CI_INTEGRATION_PWSH_DRAIN_TIMEOUT";
    internal const string ExitTimeoutMarker = "CI_INTEGRATION_PWSH_TIMEOUT";

    private const int ExitWaitMs = 60_000;
    private const int DrainWaitMs = 5_000;

    internal static string Run(string script, bool tolerateNonZeroExit = false)
    {
        if (string.Equals(Environment.GetEnvironmentVariable(PipeHoldDemoEnv), "1", StringComparison.Ordinal))
        {
            script = BuildPipeHoldDemoPrelude() + script;
        }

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
        var stdoutTask = Task.Run(() => proc.StandardOutput.ReadToEnd());
        var stderrTask = Task.Run(() => proc.StandardError.ReadToEnd());

        if (!proc.WaitForExit(ExitWaitMs))
        {
            KillProcessTree(proc.Id);
            Task.WaitAll(new[] { stdoutTask, stderrTask }, DrainWaitMs);
            var last = LastConsoleLine(stdoutTask, stderrTask);
            throw new TimeoutException($"{ExitTimeoutMarker} after {ExitWaitMs}ms pid={proc.Id} last={last}");
        }

        if (!Task.WaitAll(new[] { stdoutTask, stderrTask }, DrainWaitMs))
        {
            KillProcessTree(proc.Id);
            var last = LastConsoleLine(stdoutTask, stderrTask);
            throw new TimeoutException($"{DrainTimeoutMarker} after exit pid={proc.Id} last={last}");
        }

        var errText = stderrTask.Result;
        if (!string.IsNullOrWhiteSpace(errText))
        {
            Console.WriteLine($"RunPowerShell stderr exit={proc.ExitCode}: {errText}");
        }

        if (proc.ExitCode != 0 && !tolerateNonZeroExit)
        {
            throw new InvalidOperationException(
                $"PowerShell exit {proc.ExitCode}. stderr: {errText}. script: {script}");
        }

        return stdoutTask.Result;
    }

    private static string BuildPipeHoldDemoPrelude()
    {
        return @"
$__gcmHold = New-Object System.Diagnostics.ProcessStartInfo
$__gcmHold.FileName = 'ping.exe'
$__gcmHold.Arguments = '-n 999 127.0.0.1'
$__gcmHold.UseShellExecute = $false
$__gcmHold.CreateNoWindow = $true
[void][System.Diagnostics.Process]::Start($__gcmHold)
Start-Sleep -Milliseconds 200
";
    }

    private static void KillProcessTree(int pid)
    {
        try
        {
            Process.Start(new ProcessStartInfo("taskkill", $"/PID {pid} /T /F")
            {
                CreateNoWindow = true,
                UseShellExecute = false,
            })?.WaitForExit(10_000);
        }
        catch
        {
            // best effort
        }
    }

    private static string LastConsoleLine(Task<string> stdoutTask, Task<string> stderrTask)
    {
        var chunks = new[] { stdoutTask, stderrTask }
            .Where(t => t.IsCompleted)
            .Select(t => t.Result)
            .Where(s => !string.IsNullOrWhiteSpace(s));
        foreach (var text in chunks)
        {
            var lines = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length > 0)
            {
                return lines[lines.Length - 1].Trim();
            }
        }

        return string.Empty;
    }
}
#endif