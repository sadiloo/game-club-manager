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
        => RunTimeoutKillAsserts(
            stderrMarker: "guard_timeout_stderr_marker",
            pidWriteDelaySeconds: 0);

    /// <summary>
    /// Permanent regression: pid write delayed &gt; old kill window. Harness must wait for the
    /// ready pid file before starting the timeout clock (CI 49195413239 kill-before-write).
    /// </summary>
    [Fact]
    public void ci_yaml_guard_run_process_times_out_after_delayed_pid_write_still_records_and_kills_pids()
        => RunTimeoutKillAsserts(
            stderrMarker: "guard_timeout_delayed_pid_stderr_marker",
            pidWriteDelaySeconds: 15);

    private void RunTimeoutKillAsserts(string stderrMarker, int pidWriteDelaySeconds)
    {
        var (scriptPath, pidFile) = WriteHangingScriptWithStderr(stderrMarker, pidWriteDelaySeconds);
        try
        {
            var psi = BuildScriptStartInfo(scriptPath);
            // Windows: 10s window (بن 2026-12-13) for cold runner start-up — not a sync device.
            // Linux: keep 500ms. Timeout clock starts only AFTER the pid/ready file exists.
            var timeout = OperatingSystem.IsWindows()
                ? TimeSpan.FromSeconds(10)
                : TimeSpan.FromMilliseconds(500);
            var readyTimeout = TimeSpan.FromSeconds(60);
            var ex = Assert.Throws<TimeoutException>(
                () => CiYamlMutantRedGuard.RunProcess(psi, timeout, pidFile, readyTimeout));
            Assert.Contains(
                OperatingSystem.IsWindows() ? "10000ms" : "500ms",
                ex.Message,
                StringComparison.Ordinal);
            Assert.Contains(scriptPath, ex.Message, StringComparison.Ordinal);
            Assert.Contains(stderrMarker, ex.Message, StringComparison.Ordinal);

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

    /// <summary>
    /// Evidence: without a readiness wait, a 15s delay before the pid write lets the timeout
    /// tree-kill fire first → Assert.NotEmpty(pids) would fail (CI 49195413239 root cause).
    /// </summary>
    [Fact]
    public void evidence_without_ready_wait_delayed_pid_write_yields_empty_pids_after_timeout_kill()
    {
        var (scriptPath, pidFile) = WriteHangingScriptWithStderr(
            "guard_timeout_evidence_no_ready_stderr",
            pidWriteDelaySeconds: 15);
        try
        {
            var psi = BuildScriptStartInfo(scriptPath);
            var timeout = OperatingSystem.IsWindows()
                ? TimeSpan.FromSeconds(10)
                : TimeSpan.FromMilliseconds(500);
            // Intentionally omit readyFile: timeout clock starts at process start (old behaviour).
            var ex = Assert.Throws<TimeoutException>(() => CiYamlMutantRedGuard.RunProcess(psi, timeout));
            Assert.Contains(scriptPath, ex.Message, StringComparison.Ordinal);
            Assert.Contains("guard_timeout_evidence_no_ready_stderr", ex.Message, StringComparison.Ordinal);

            var pids = ReadRecordedPidsImmediate(pidFile);
            Assert.True(
                pids.Length == 0,
                "K1R22_EVIDENCE expected empty pids when kill precedes delayed write; got ["
                + string.Join(',', pids) + "]");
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
        => BuildWindowsHangScriptText(stderrMarker, pidFile, pidWriteDelaySeconds: 0);

    /// <summary>
    /// Windows hang script: stderr marker first, start long-lived child, optionally delay, then
    /// atomic pid publish (temp + rename) BEFORE Wait-Process blocks.
    /// </summary>
    internal static string BuildWindowsHangScriptText(
        string stderrMarker,
        string pidFile,
        int pidWriteDelaySeconds)
    {
        var delay = pidWriteDelaySeconds > 0
            ? "Start-Sleep -Seconds " + pidWriteDelaySeconds + "; "
            : "";
        return
            "@echo off\r\n" +
            "echo " + stderrMarker + " 1>&2\r\n" +
            "powershell -NoProfile -Command \"" +
            "$c = Start-Process -FilePath 'ping' -ArgumentList '-n','31','127.0.0.1' -PassThru -WindowStyle Hidden; " +
            delay +
            "Set-Content -Path '" + pidFile + ".tmp' -Value @($PID, $c.Id); " +
            "Move-Item -Force '" + pidFile + ".tmp' '" + pidFile + "'; " +
            "Wait-Process -Id $c.Id\"\r\n";
    }

    /// <summary>Pure builder for the Linux hang script (marker first).</summary>
    internal static string BuildLinuxHangScriptText(string stderrMarker, string pidFile)
        => BuildLinuxHangScriptText(stderrMarker, pidFile, pidWriteDelaySeconds: 0);

    internal static string BuildLinuxHangScriptText(
        string stderrMarker,
        string pidFile,
        int pidWriteDelaySeconds)
    {
        var delay = pidWriteDelaySeconds > 0 ? $"sleep {pidWriteDelaySeconds}\n" : "";
        return
            "#!/bin/sh\n" +
            $"printf '%s\\n' '{stderrMarker}' >&2\n" +
            "sleep 30 &\n" +
            "child_pid=$!\n" +
            delay +
            $"printf '%s\\n%s\\n' \"$$\" \"$child_pid\" > \"{pidFile}.tmp\"\n" +
            $"mv \"{pidFile}.tmp\" \"{pidFile}\"\n" +
            "wait \"$child_pid\"\n";
    }

    private static (string ScriptPath, string PidFile) WriteHangingScriptWithStderr(
        string stderrMarker,
        int pidWriteDelaySeconds = 0)
    {
        var id = Guid.NewGuid().ToString("N");
        var pidFile = Path.Combine(Path.GetTempPath(), $"gcm-ciguard-pids-{id}.txt");
        if (OperatingSystem.IsWindows())
        {
            var path = Path.Combine(Path.GetTempPath(), $"gcm-ciguard-hang-{id}.cmd");
            File.WriteAllText(
                path,
                BuildWindowsHangScriptText(stderrMarker, pidFile, pidWriteDelaySeconds));
            return (path, pidFile);
        }
        else
        {
            var path = Path.Combine(Path.GetTempPath(), $"gcm-ciguard-hang-{id}.sh");
            File.WriteAllText(
                path,
                BuildLinuxHangScriptText(stderrMarker, pidFile, pidWriteDelaySeconds));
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
        // After a ready-gated RunProcess, the pid file must already exist; do not sleep-wait.
        return ReadRecordedPidsImmediate(pidFile);
    }

    private static int[] ReadRecordedPidsImmediate(string pidFile)
    {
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
