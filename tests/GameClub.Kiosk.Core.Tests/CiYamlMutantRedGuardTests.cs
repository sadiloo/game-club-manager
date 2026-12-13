using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Xunit;
using Xunit.Abstractions;

namespace GameClub.Kiosk.Core.Tests;

[Trait("Category", "PcInternetFirewall")]
public sealed class CiYamlMutantRedGuardTests
{
    private readonly ITestOutputHelper _output;

    public CiYamlMutantRedGuardTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void ci_yaml_guard_run_process_times_out_kills_tree_and_includes_timeout_command_stderr()
    {
        var (scriptPath, pidFile) = WriteHangingScriptWithStderr("guard_timeout_stderr_marker");
        try
        {
            var psi = BuildScriptStartInfo(scriptPath);
            // Windows: 10s window (بن 2026-12-13) for cold runner start-up — not a sync device.
            // Linux: keep 500ms.
            var timeout = OperatingSystem.IsWindows()
                ? TimeSpan.FromSeconds(10)
                : TimeSpan.FromMilliseconds(500);
            var ex = Assert.Throws<TimeoutException>(() => CiYamlMutantRedGuard.RunProcess(psi, timeout));
            Assert.Contains(
                OperatingSystem.IsWindows() ? "10000ms" : "500ms",
                ex.Message,
                StringComparison.Ordinal);
            Assert.Contains(scriptPath, ex.Message, StringComparison.Ordinal);
            Assert.Contains("guard_timeout_stderr_marker", ex.Message, StringComparison.Ordinal);

            var pids = ReadRecordedPids(pidFile);
            Assert.NotEmpty(pids);
            AssertAllPidsExited(pids, TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(50));
        }
        finally
        {
            KillRecordedPidsBestEffort(pidFile);
            DeleteFileBestEffort(scriptPath);
            DeleteFileBestEffort(pidFile);
            DeleteFileBestEffort(pidFile + ".tmp");
        }
    }

    [Fact]
    public void ci_yaml_guard_run_process_non_zero_exit_throws_with_command_and_stderr()
    {
        const string markerPrefix = "gcm_nz_";
        const int exitOperandA = 17;
        const int exitOperandB = 20;
        var markerGuid = Guid.NewGuid().ToString("N");
        var fullMarker = markerPrefix + markerGuid;
        var expectedExitCode = exitOperandA + exitOperandB;
        var exitCodePhrase = "exit code " + expectedExitCode;

        _output.WriteLine($"K1R12_NZ_BODY_START N={expectedExitCode} marker={fullMarker}");

        var scriptPath = WriteNonZeroExitScript(markerPrefix, markerGuid, exitOperandA, exitOperandB);
        try
        {
            var scriptText = File.ReadAllText(scriptPath);
            Assert.True(
                !scriptText.Contains(fullMarker, StringComparison.Ordinal)
                && !scriptText.Contains(exitCodePhrase, StringComparison.Ordinal),
                "K1R12_NZ_PRECOND_SCRIPT script text must not contain contiguous marker or " + exitCodePhrase);

            var psi = BuildScriptStartInfo(scriptPath);
            Assert.True(
                !((psi.FileName ?? string.Empty) + " " + (psi.Arguments ?? string.Empty))
                    .Contains(fullMarker, StringComparison.Ordinal)
                && !((psi.FileName ?? string.Empty) + " " + (psi.Arguments ?? string.Empty))
                    .Contains(exitCodePhrase, StringComparison.Ordinal),
                "K1R12_NZ_PRECOND_SCRIPT psi FileName/Arguments must not contain contiguous marker or " + exitCodePhrase);

            var ex = Assert.Throws<InvalidOperationException>(
                () => CiYamlMutantRedGuard.RunProcess(psi, TimeSpan.FromSeconds(10)));
            _output.WriteLine("K1R12_NZ_RUNPROCESS_THREW " + ex.GetType().FullName);
            _output.WriteLine("K1R12_NZ_BEFORE_ASSERTS");

            Assert.True(
                ex.Message.Contains(exitCodePhrase, StringComparison.Ordinal),
                "K1R12_NZ_EXITCODE expected " + exitCodePhrase + " in: " + ex.Message);
            Assert.True(
                ex.Message.Contains(scriptPath, StringComparison.Ordinal),
                "K1R12_NZ_COMMAND expected script path in: " + ex.Message);
            Assert.True(
                ex.Message.Contains(fullMarker, StringComparison.Ordinal),
                "K1R12_NZ_STDERR expected marker in: " + ex.Message);
        }
        finally
        {
            DeleteFileBestEffort(scriptPath);
        }
    }

    private static string WriteNonZeroExitScript(
        string markerPrefix,
        string markerGuid,
        int exitOperandA,
        int exitOperandB)
    {
        var id = Guid.NewGuid().ToString("N");
        if (OperatingSystem.IsWindows())
        {
            // Windows/cmd branch: compiles under net10.0; runtime PENDING CI / NOT RUN locally.
            var path = Path.Combine(Path.GetTempPath(), $"gcm-ciguard-nz-{id}.cmd");
            var script =
                "@echo off\r\n" +
                "set \"PREFIX=" + markerPrefix + "\"\r\n" +
                "set \"GUID=" + markerGuid + "\"\r\n" +
                "echo %PREFIX%%GUID% 1>&2\r\n" +
                "set /a CODE=" + exitOperandA + "+" + exitOperandB + "\r\n" +
                "exit /b %CODE%\r\n";
            File.WriteAllText(path, script);
            return path;
        }
        else
        {
            var path = Path.Combine(Path.GetTempPath(), $"gcm-ciguard-nz-{id}.sh");
            var script =
                "#!/bin/sh\n" +
                "PREFIX='" + markerPrefix + "'\n" +
                "GUID='" + markerGuid + "'\n" +
                "printf '%s%s\\n' \"$PREFIX\" \"$GUID\" >&2\n" +
                "A=" + exitOperandA + "\n" +
                "B=" + exitOperandB + "\n" +
                "exit $((A+B))\n";
            File.WriteAllText(path, script);
            var chmod = Process.Start(new ProcessStartInfo("chmod", $"+x \"{path}\"")
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
            });
            chmod?.WaitForExit(10_000);
            return path;
        }
    }

    /// <summary>Pure builder for the Windows hang script (marker first from cmd.exe).</summary>
    internal static string BuildWindowsHangScriptText(string stderrMarker, string pidFile)
    {
        // Marker is the FIRST statement (cmd echo), before any powershell launch.
        // PID file: start ping synchronously via powershell -PassThru after the marker;
        // ping's PID does not depend on a nested Start-Sleep powershell startup race for the marker.
        return
            "@echo off\r\n" +
            "echo " + stderrMarker + " 1>&2\r\n" +
            "powershell -NoProfile -Command \"" +
            "$c = Start-Process -FilePath 'ping' -ArgumentList '-n','31','127.0.0.1' -PassThru -WindowStyle Hidden; " +
            "Set-Content -Path '" + pidFile + ".tmp' -Value @($c.Id); " +
            "Move-Item -Force '" + pidFile + ".tmp' '" + pidFile + "'; " +
            "Wait-Process -Id $c.Id\"\r\n";
    }

    /// <summary>Pure builder for the Linux hang script (marker first).</summary>
    internal static string BuildLinuxHangScriptText(string stderrMarker, string pidFile)
        => "#!/bin/sh\n" +
           $"printf '%s\\n' '{stderrMarker}' >&2\n" +
           "sleep 30 &\n" +
           "child_pid=$!\n" +
           $"printf '%s\\n%s\\n' \"$$\" \"$child_pid\" > \"{pidFile}.tmp\"\n" +
           $"mv \"{pidFile}.tmp\" \"{pidFile}\"\n" +
           "wait \"$child_pid\"\n";

    private static (string ScriptPath, string PidFile) WriteHangingScriptWithStderr(string stderrMarker)
    {
        var id = Guid.NewGuid().ToString("N");
        var pidFile = Path.Combine(Path.GetTempPath(), $"gcm-ciguard-pids-{id}.txt");
        if (OperatingSystem.IsWindows())
        {
            var path = Path.Combine(Path.GetTempPath(), $"gcm-ciguard-hang-{id}.cmd");
            File.WriteAllText(path, BuildWindowsHangScriptText(stderrMarker, pidFile));
            return (path, pidFile);
        }
        else
        {
            var path = Path.Combine(Path.GetTempPath(), $"gcm-ciguard-hang-{id}.sh");
            File.WriteAllText(path, BuildLinuxHangScriptText(stderrMarker, pidFile));
            var chmod = Process.Start(new ProcessStartInfo("chmod", $"+x \"{path}\"")
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
            });
            chmod?.WaitForExit(10_000);
            return (path, pidFile);
        }
    }

    private static ProcessStartInfo BuildScriptStartInfo(string scriptPath)
        => new(scriptPath)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

    private static int[] ReadRecordedPids(string pidFile)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed < TimeSpan.FromSeconds(2) && !File.Exists(pidFile))
        {
            Thread.Sleep(25);
        }

        if (!File.Exists(pidFile))
        {
            return Array.Empty<int>();
        }

        return File.ReadAllLines(pidFile)
            .Select(line => int.TryParse(line.Trim(), out var pid) ? pid : 0)
            .Where(pid => pid > 0)
            .Distinct()
            .ToArray();
    }

    private static void AssertAllPidsExited(int[] pids, TimeSpan deadline, TimeSpan interval)
    {
        var sw = Stopwatch.StartNew();
        var timeline = new StringBuilder();
        while (true)
        {
            var alive = pids.Where(IsProcessAlive).ToArray();
            timeline.Append($"t={sw.ElapsedMilliseconds}ms alive=[{string.Join(',', alive)}]; ");
            if (alive.Length == 0)
            {
                return;
            }

            if (sw.Elapsed >= deadline)
            {
                Assert.Fail(
                    $"Expected all child PIDs [{string.Join(',', pids)}] to exit within {deadline.TotalMilliseconds:0}ms, " +
                    $"but [{string.Join(',', alive)}] remained alive. Timeline: {timeline}");
            }

            Thread.Sleep(interval);
        }
    }

    private static bool IsProcessAlive(int pid)
    {
        if (OperatingSystem.IsLinux())
        {
            var statPath = $"/proc/{pid}/stat";
            try
            {
                var stat = File.ReadAllText(statPath);
                var closeParen = stat.LastIndexOf(')');
                if (closeParen >= 0 && closeParen + 2 < stat.Length)
                {
                    var state = stat[closeParen + 2];
                    return state is not ('Z' or 'X' or 'x');
                }

                return true;
            }
            catch (FileNotFoundException)
            {
                return false;
            }
            catch (DirectoryNotFoundException)
            {
                return false;
            }
            catch
            {
                return false;
            }
        }

        try
        {
            using var p = Process.GetProcessById(pid);
            return !p.HasExited;
        }
        catch
        {
            return false;
        }
    }

    private static void KillRecordedPidsBestEffort(string pidFile)
    {
        if (!File.Exists(pidFile))
        {
            return;
        }

        foreach (var line in File.ReadAllLines(pidFile))
        {
            if (!int.TryParse(line.Trim(), out var pid) || pid <= 0)
            {
                continue;
            }

            try
            {
                if (!IsProcessAlive(pid))
                {
                    continue;
                }

                using var p = Process.GetProcessById(pid);
                p.Kill(entireProcessTree: true);
            }
            catch
            {
                // best effort
            }
        }
    }

    private static void DeleteFileBestEffort(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // best effort
        }
    }
}
