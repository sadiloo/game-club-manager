using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using GameClub.Kiosk.Core.Guard;

namespace GameClub.Kiosk.Core.Tests;

internal sealed record PesterRunResult(int ExitCode, string Stdout, string Stderr, int? ExecutedCount, int? SkippedCount);

internal static class DriftCapturePesterHost
{
    internal const string ProductScriptEnv = "DRIFT_CAPTURE_PRODUCT_SCRIPT";
    internal const string PwshOverrideEnv = "CHECKPOINT_PWSH";

    private static string? _resolvedPowerShell;

    internal static string WriteProductCaptureScript()
    {
        var dir = Path.Combine(Path.GetTempPath(), "gcm-drift-capture-pester");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "DriftCaptureRules.product.ps1");
        File.WriteAllText(path, InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript(), Encoding.UTF8);
        return path;
    }

    internal static string ResolvePowerShellRequired()
    {
        if (!TryResolvePowerShell(out var exe, out var reason))
        {
            throw new InvalidOperationException(reason);
        }

        return exe;
    }

    internal static bool TryResolvePowerShell(out string exe, out string failureReason)
        => TryResolvePowerShell(Environment.GetEnvironmentVariable(PwshOverrideEnv), out exe, out failureReason);

    internal static bool TryResolvePowerShell(string? overridePath, out string exe, out string failureReason)
    {
        exe = "";
        failureReason = "";

        if (string.IsNullOrWhiteSpace(overridePath) && _resolvedPowerShell is not null)
        {
            exe = _resolvedPowerShell;
            return true;
        }

        if (!string.IsNullOrWhiteSpace(overridePath))
        {
            if (!File.Exists(overridePath))
            {
                failureReason =
                    $"{PwshOverrideEnv} is set to '{overridePath}' but that path does not exist; cannot run pwsh";
                return false;
            }

            if (!ProbeExecutable(overridePath))
            {
                failureReason =
                    $"{PwshOverrideEnv} is set to '{overridePath}' but that file is not a working pwsh executable";
                return false;
            }

            exe = overridePath;
            return true;
        }

        var fromPath = FindOnPath("pwsh");
        if (fromPath is not null && ProbeExecutable(fromPath))
        {
            exe = fromPath;
            _resolvedPowerShell = exe;
            return true;
        }

        var dotnetTool = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".dotnet",
            "tools",
            OperatingSystem.IsWindows() ? "pwsh.exe" : "pwsh");
        if (File.Exists(dotnetTool) && ProbeExecutable(dotnetTool))
        {
            exe = dotnetTool;
            _resolvedPowerShell = exe;
            return true;
        }

        failureReason = "pwsh not found on PATH; Pester gate cannot run";
        return false;
    }

    internal static string FindCheckpointPesterInvokerScript()
        => FindRepoFile("scripts", "windows", "Invoke-CheckpointPesterFile.ps1");

    internal static PesterRunResult RunPesterFile(string psExe, string pesterPath, string productScriptPath)
    {
        var invoke = FindCheckpointPesterInvokerScript();
        Environment.SetEnvironmentVariable(ProductScriptEnv, productScriptPath);
        var psi = new ProcessStartInfo(psExe, $"-NoProfile -File \"{invoke}\" -Path \"{pesterPath}\"")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        return RunWithAsyncDrain(psi);
    }

    internal static PesterRunResult RunCaptureScriptWithPrependedMocks(string psExe, string captureScript, string prepMocks)
    {
        var block = $@"
$ErrorActionPreference = 'Stop'
{prepMocks}
try {{
{captureScript}
}} catch {{
  Write-Output ""CAPTURE_FAILED:$($_.Exception.Message)""
  exit 1
}}
";
        return RunEncoded(psExe, block);
    }

    /// <summary>
    /// Runs a PowerShell script with -EncodedCommand when it fits the Windows CreateProcess
    /// budget; otherwise uses the shared stdin-Base64 bootstrap EncodedCommand (no temp files).
    /// </summary>
    internal static PesterRunResult RunEncoded(string psExe, string script)
    {
        var plan = InternetPowerShellLaunch.Plan(script);
        var psi = InternetPowerShellLaunch.CreateStartInfo(psExe, script);
        return RunWithAsyncDrain(psi, plan);
    }

    /// <summary>
    /// Command-line length of the harness+step execution helper (FileName + Arguments).
    /// Uses the same launch plan as RunEncoded (bootstrap EncodedCommand when over budget).
    /// </summary>
    internal static bool UseFileRunnerForHarnessSteps { get; set; } = true;

    internal static int MeasureHarnessStepCommandLineLength(string psExe, string harnessPlusStep)
    {
        if (!UseFileRunnerForHarnessSteps)
        {
            var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes("$ProgressPreference='SilentlyContinue'; " + harnessPlusStep));
            var encArgs = $"-NoProfile -NonInteractive -EncodedCommand {encoded}";
            return psExe.Length + 1 + encArgs.Length;
        }

        var plan = InternetPowerShellLaunch.Plan(harnessPlusStep);
        return psExe.Length + 1 + plan.Arguments.Length;
    }

    internal static PesterRunResult RunWithAsyncDrain(ProcessStartInfo psi)
        => RunWithAsyncDrain(psi, plan: null);

    internal static PesterRunResult RunWithAsyncDrain(ProcessStartInfo psi, InternetPowerShellLaunchPlan? plan)
    {
        using var proc = Process.Start(psi) ?? throw new InvalidOperationException("powershell start failed");
        var stdoutTask = Task.Run(() => InternetPowerShellLaunch.ReadToEndUtf8(proc.StandardOutput));
        var stderrTask = Task.Run(() => InternetPowerShellLaunch.ReadToEndUtf8(proc.StandardError));
        if (plan is not null)
        {
            InternetPowerShellLaunch.WriteAndCloseStdin(proc, plan);
        }
        if (!proc.WaitForExit(180_000))
        {
            try
            {
                proc.Kill(entireProcessTree: true);
            }
            catch
            {
                // best effort
            }

            throw new TimeoutException("pwsh process timed out");
        }

        Task.WaitAll(stdoutTask, stderrTask);
        var stdout = stdoutTask.Result;
        var stderr = stderrTask.Result;
        int? executed = null;
        int? skipped = null;
        var m = Regex.Match(stdout, @"total=(\d+)", RegexOptions.Multiline);
        if (m.Success)
        {
            executed = int.Parse(m.Groups[1].Value);
        }

        var skip = Regex.Match(stdout, @"skipped=(\d+)", RegexOptions.Multiline);
        if (skip.Success)
        {
            skipped = int.Parse(skip.Groups[1].Value);
        }

        var legacy = Regex.Match(stdout, @"PESTER_EXECUTED_COUNT=(\d+)", RegexOptions.Multiline);
        if (legacy.Success && executed is null)
        {
            executed = int.Parse(legacy.Groups[1].Value);
        }

        return new PesterRunResult(proc.ExitCode, stdout, stderr, executed, skipped);
    }

    private static string FindRepoFile(params string[] parts)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(new[] { dir.FullName }.Concat(parts).ToArray());
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new FileNotFoundException(string.Join('/', parts));
    }

    private static string? FindOnPath(string name)
    {
        var pathEnv = PathEnvironmentOverrideForTests ?? Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrEmpty(pathEnv))
        {
            return null;
        }

        foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var full = Path.Combine(dir, name);
            if (File.Exists(full))
            {
                return full;
            }

            if (OperatingSystem.IsWindows())
            {
                var withExe = full + ".exe";
                if (File.Exists(withExe))
                {
                    return withExe;
                }
            }
        }

        return null;
    }

    internal static void ClearResolvedPowerShellCacheForTests()
        => _resolvedPowerShell = null;

    /// <summary>
    /// Test-only PATH injection. Avoids mutating process-wide PATH (breaks parallel tests).
    /// </summary>
    internal static string? PathEnvironmentOverrideForTests { get; set; }

    internal static bool ProbeExecutable(string candidate)
    {
        try
        {
            var psi = new ProcessStartInfo(candidate, "-NoProfile -Command \"$PSVersionTable.PSVersion\"")
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            using var p = Process.Start(psi);
            if (p is null)
            {
                return false;
            }

            if (!p.WaitForExit(15_000))
            {
                try
                {
                    p.Kill(entireProcessTree: true);
                }
                catch
                {
                    // best effort
                }

                return false;
            }

            return p.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }
}
