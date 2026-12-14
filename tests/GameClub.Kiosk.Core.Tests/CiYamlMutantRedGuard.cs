using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace GameClub.Kiosk.Core.Tests;

/// <summary>Parses real CI workflow filters and evaluates them via dotnet test --list-tests.</summary>
internal static class CiYamlMutantRedGuard
{
    private const string WorkflowRelativePath = ".github/workflows/ci.yml";

    internal static string UbuntuTestNet10Filter
        => ExtractDotnetFilterForStep("test net10");

    internal static string UbuntuPcInternetOffFilter
        => ExtractDotnetFilterForStep("pc internet off verification unit tests");

    internal static string WindowsSolutionExcludingIntegrationFilter
        => ExtractDotnetFilterForStep("test every target framework except server and windows kiosk integration");

    /// <summary>Every ci.yml dotnet test filter that can select GameClub.Kiosk.Core.Tests.</summary>
    internal static IReadOnlyList<string> AllCoreSelectingFilters
        => [UbuntuTestNet10Filter, UbuntuPcInternetOffFilter, WindowsSolutionExcludingIntegrationFilter];

    internal static IReadOnlyList<string> ListTestsForFilter(string filterExpression)
    {
        var repoRoot = FindRepoRoot();
        var csproj = Path.Combine(repoRoot, "tests/GameClub.Kiosk.Core.Tests/GameClub.Kiosk.Core.Tests.csproj");
        if (filterExpression.Contains("GameClub.slnx", StringComparison.Ordinal))
        {
            return ListTestsFromSolution(repoRoot, filterExpression);
        }

        return ListTestsFromProject(csproj, filterExpression, framework: "net10.0");
    }

    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(120);

    private static List<string> ListTestsFromSolution(string repoRoot, string filter)
    {
        var psi = new ProcessStartInfo("dotnet", $"test GameClub.slnx -c Release --list-tests --filter \"{filter}\"")
        {
            WorkingDirectory = repoRoot,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        var stdout = RunProcess(psi, DefaultTimeout);
        return ParseListTestsLines(stdout);
    }

    private static List<string> ListTestsFromProject(string csproj, string filter, string framework)
    {
        var psi = new ProcessStartInfo(
            "dotnet",
            $"test \"{csproj}\" -c Release -f {framework} --list-tests --filter \"{filter}\" --nologo")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        var stdout = RunProcess(psi, DefaultTimeout);
        return ParseListTestsLines(stdout);
    }

    internal static string RunProcess(ProcessStartInfo psi, TimeSpan timeout)
        => RunProcess(psi, timeout, readyFile: null, readyTimeout: TimeSpan.Zero);

    /// <summary>
    /// When <paramref name="readyFile"/> is set, the timeout clock and tree-kill start only after
    /// that file exists and contains at least one PID. Readiness is polled via
    /// <see cref="Process.WaitForExit(int)"/> (not Sleep/Delay as synchronisation).
    /// </summary>
    internal static string RunProcess(
        ProcessStartInfo psi,
        TimeSpan timeout,
        string? readyFile,
        TimeSpan readyTimeout)
    {
        psi.RedirectStandardOutput = true;
        psi.RedirectStandardError = true;
        psi.UseShellExecute = false;

        var commandDescription = string.IsNullOrWhiteSpace(psi.Arguments)
            ? psi.FileName
            : $"{psi.FileName} {psi.Arguments}";
        using var proc = Process.Start(psi)
            ?? throw new InvalidOperationException($"process start failed: {commandDescription}");
        var stdoutTask = Task.Run(() => proc.StandardOutput.ReadToEnd());
        var stderrTask = Task.Run(() => proc.StandardError.ReadToEnd());

        if (readyFile is not null)
        {
            WaitUntilReadyFileHasPids(proc, readyFile, readyTimeout, commandDescription, stderrTask);
        }

        var timeoutMs = (int)Math.Clamp(timeout.TotalMilliseconds, 1, int.MaxValue);
        if (!proc.WaitForExit(timeoutMs))
        {
            try
            {
                proc.Kill(entireProcessTree: true);
            }
            catch
            {
                // best effort
            }

            try
            {
                proc.WaitForExit(5_000);
            }
            catch
            {
                // best effort
            }

            Task.WhenAll(stdoutTask, stderrTask).Wait(5_000);
            var timedOutStderr = stderrTask.IsCompletedSuccessfully ? stderrTask.Result : string.Empty;
            throw new TimeoutException(
                $"Command timed out after {timeoutMs}ms: {commandDescription}. stderr: {timedOutStderr}");
        }

        Task.WaitAll(stdoutTask, stderrTask);
        var stdout = stdoutTask.Result;
        var stderr = stderrTask.Result;
        if (proc.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"Command failed with exit code {proc.ExitCode}: {commandDescription}. stdout: {stdout} stderr: {stderr}");
        }

        return stdout;
    }

    private static void WaitUntilReadyFileHasPids(
        Process proc,
        string readyFile,
        TimeSpan readyTimeout,
        string commandDescription,
        Task<string> stderrTask)
    {
        var readyMs = (int)Math.Clamp(readyTimeout.TotalMilliseconds, 1, int.MaxValue);
        var deadline = Environment.TickCount64 + readyMs;
        while (Environment.TickCount64 < deadline)
        {
            if (ReadyFileHasPid(readyFile))
            {
                return;
            }

            if (proc.WaitForExit(50))
            {
                Task.WhenAll(stderrTask).Wait(5_000);
                var stderr = stderrTask.IsCompletedSuccessfully ? stderrTask.Result : string.Empty;
                throw new InvalidOperationException(
                    $"Process exited before ready file contained PIDs ({readyFile}). " +
                    $"command: {commandDescription}. stderr: {stderr}");
            }
        }

        try
        {
            proc.Kill(entireProcessTree: true);
        }
        catch
        {
            // best effort
        }

        throw new InvalidOperationException(
            $"Ready file never contained PIDs within {readyMs}ms: {readyFile}. command: {commandDescription}");
    }

    private static bool ReadyFileHasPid(string readyFile)
    {
        if (!File.Exists(readyFile))
        {
            return false;
        }

        try
        {
            return File.ReadAllLines(readyFile)
                .Select(line => int.TryParse(line.Trim(), out var pid) ? pid : 0)
                .Any(pid => pid > 0);
        }
        catch (IOException)
        {
            return false;
        }
    }

    private static List<string> ParseListTestsLines(string stdout)
        => stdout
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(line => line.StartsWith("GameClub.Kiosk.Core.Tests.", StringComparison.Ordinal))
            .ToList();

    internal static string ExtractDotnetFilterForStep(string stepNameSubstring)
    {
        var yaml = File.ReadAllText(Path.Combine(FindRepoRoot(), WorkflowRelativePath));
        var lines = yaml.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            if (!lines[i].Contains($"name: {stepNameSubstring}", StringComparison.Ordinal))
            {
                continue;
            }

            for (var j = i; j < Math.Min(i + 12, lines.Length); j++)
            {
                var m = Regex.Match(lines[j], @"--filter\s+""([^""]+)""");
                if (m.Success)
                {
                    return m.Groups[1].Value;
                }
            }
        }

        throw new InvalidOperationException($"Could not find --filter for CI step: {stepNameSubstring}");
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, WorkflowRelativePath)))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new FileNotFoundException(WorkflowRelativePath);
    }
}
