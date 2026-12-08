using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Xunit;

namespace GameClub.Kiosk.Core.Tests;

[Trait("Category", "PcInternetFirewall")]
public sealed class CiYamlMutantRedGuardTests
{
    [Fact]
    public void ci_yaml_guard_run_process_times_out_kills_tree_and_includes_timeout_command_stderr()
    {
        var (scriptPath, pidFile) = WriteHangingScriptWithStderr("guard_timeout_stderr_marker");
        try
        {
            var psi = BuildScriptStartInfo(scriptPath);
            var timeout = TimeSpan.FromMilliseconds(500);
            var ex = Assert.Throws<TimeoutException>(() => CiYamlMutantRedGuard.RunProcess(psi, timeout));
            Assert.Contains("500ms", ex.Message, StringComparison.Ordinal);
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
        var psi = OperatingSystem.IsWindows()
            ? new ProcessStartInfo("cmd.exe", "/c \"echo guard_nonzero_stderr_marker 1>&2 & exit /b 42\"")
            : new ProcessStartInfo("/bin/sh", "-c \"echo 'guard_nonzero_stderr_marker' >&2; exit 42\"");
        psi.RedirectStandardOutput = true;
        psi.RedirectStandardError = true;
        psi.UseShellExecute = false;

        var ex = Assert.Throws<InvalidOperationException>(
            () => CiYamlMutantRedGuard.RunProcess(psi, TimeSpan.FromSeconds(10)));
        Assert.Contains("42", ex.Message, StringComparison.Ordinal);
        Assert.Contains(psi.FileName, ex.Message, StringComparison.Ordinal);
        Assert.Contains("guard_nonzero_stderr_marker", ex.Message, StringComparison.Ordinal);
    }

    private static (string ScriptPath, string PidFile) WriteHangingScriptWithStderr(string stderrMarker)
    {
        var id = Guid.NewGuid().ToString("N");
        var pidFile = Path.Combine(Path.GetTempPath(), $"gcm-ciguard-pids-{id}.txt");
        if (OperatingSystem.IsWindows())
        {
            var path = Path.Combine(Path.GetTempPath(), $"gcm-ciguard-hang-{id}.cmd");
            var psCmd =
                $"$c = Start-Process -FilePath 'powershell' -ArgumentList '-NoProfile','-Command','Start-Sleep -Seconds 30' -PassThru -WindowStyle Hidden; " +
                $"Set-Content -Path '{pidFile}.tmp' -Value @($PID, $c.Id); Move-Item -Force '{pidFile}.tmp' '{pidFile}'; " +
                $"[Console]::Error.WriteLine('{stderrMarker}'); Wait-Process -Id $c.Id";
            File.WriteAllText(path, $"@echo off\r\npowershell -NoProfile -Command \"{psCmd}\"\r\n");
            return (path, pidFile);
        }
        else
        {
            var path = Path.Combine(Path.GetTempPath(), $"gcm-ciguard-hang-{id}.sh");
            var script =
                "#!/bin/sh\n" +
                $"printf '%s\\n' '{stderrMarker}' >&2\n" +
                "sleep 30 &\n" +
                "child_pid=$!\n" +
                $"printf '%s\\n%s\\n' \"$$\" \"$child_pid\" > \"{pidFile}.tmp\"\n" +
                $"mv \"{pidFile}.tmp\" \"{pidFile}\"\n" +
                "wait \"$child_pid\"\n";
            File.WriteAllText(path, script);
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
