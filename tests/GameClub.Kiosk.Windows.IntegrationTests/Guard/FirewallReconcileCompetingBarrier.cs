#if NET48
#nullable disable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Xunit;

namespace GameClub.Kiosk.Windows.IntegrationTests.Guard;

/// <summary>
/// Test-owned competing firewall mutation that models Guard reconcile OFF apply:
/// remove/re-add <c>Checkpoint Internet Off</c> rules and set profiles to Block
/// (never NotConfigured). Engaged marker is written only after that state is verified.
/// Multiple worker processes hammer Block sets so the real tamper's
/// <c>Set-NetFirewallProfile … NotConfigured</c> hits a terminating error (PowerShell exit N).
/// </summary>
internal sealed class FirewallReconcileCompetingBarrier : IDisposable
{
    private const string GroupName = "Checkpoint Internet Off";
    private const int WorkerCount = 4;
    private readonly string _dir;
    private readonly string _engagedPath;
    private readonly string _stopPath;
    private readonly List<Process> _workers = new();
    private bool _disposed;

    private FirewallReconcileCompetingBarrier(string dir, string engagedPath, string stopPath, List<Process> workers)
    {
        _dir = dir;
        _engagedPath = engagedPath;
        _stopPath = stopPath;
        _workers.AddRange(workers);
    }

    internal int Pid => _workers.Count > 0 ? _workers[0].Id : -1;

    internal string WorkerPids => string.Join(",", _workers.Select(p => p.Id.ToString()));

    internal static FirewallReconcileCompetingBarrier Start()
    {
        var dir = Path.Combine(Path.GetTempPath(), "gcm-tamper-barrier-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var engagedPath = Path.Combine(dir, "engaged.marker");
        var stopPath = Path.Combine(dir, "stop.marker");
        var workers = new List<Process>();
        for (var i = 0; i < WorkerCount; i++)
        {
            // Worker 0 owns engaged-marker write after verified Block+rules; others only contend.
            var script = BuildBarrierScript(engagedPath, stopPath, writeEngaged: i == 0);
            var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -NonInteractive -EncodedCommand {encoded}",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = false,
                RedirectStandardError = false,
            };
            var process = Process.Start(psi)
                ?? throw new InvalidOperationException("TAMPER_SEAM_BARRIER: failed to start competing PowerShell.");
            workers.Add(process);
        }

        Console.WriteLine(
            $"TAMPER_SEAM barrier_start worker_count={workers.Count} "
            + $"pids={string.Join(",", workers.Select(p => p.Id.ToString()))} engaged={engagedPath}");
        return new FirewallReconcileCompetingBarrier(dir, engagedPath, stopPath, workers);
    }

    /// <summary>
    /// Waits until the barrier has verified Block profiles + a non-empty Off group and written
    /// the engaged marker. Hang-guard fails loudly; does not use sleep as the sync signal.
    /// </summary>
    internal void WaitUntilEngaged(TimeSpan budget)
    {
        var deadline = DateTime.UtcNow.Add(budget);
        while (DateTime.UtcNow < deadline)
        {
            ThrowIfBarrierExitedEarly("before_engaged");
            if (File.Exists(_engagedPath))
            {
                Console.WriteLine($"TAMPER_SEAM barrier_engaged pids={WorkerPids}");
                return;
            }

            Thread.Sleep(25);
        }

        Assert.Fail(
            $"TAMPER_SEAM_HANG_GUARD: barrier pids={WorkerPids} did not write engaged marker within "
            + $"{(int)budget.TotalSeconds}s (Block/Off-group verify never confirmed).");
    }

    internal void ThrowIfBarrierExitedEarly(string phase)
    {
        foreach (var proc in _workers)
        {
            try
            {
                if (!proc.HasExited)
                {
                    continue;
                }

                var code = SafeExitCode(proc);
                Assert.Fail(
                    $"TAMPER_SEAM_BARRIER_EXITED_EARLY phase={phase} pid={proc.Id} exitCode={code}: "
                    + "competing barrier died before tamper finished; cannot treat as valid RED/GREEN.");
            }
            catch (InvalidOperationException)
            {
                Assert.Fail(
                    $"TAMPER_SEAM_BARRIER_EXITED_EARLY phase={phase} pid={proc.Id}: process handle invalid before tamper finished.");
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            File.WriteAllText(_stopPath, "stop");
        }
        catch
        {
            /* best-effort */
        }

        foreach (var proc in _workers)
        {
            try
            {
                if (!proc.HasExited)
                {
                    try
                    {
                        using var killer = Process.Start(new ProcessStartInfo("taskkill", $"/T /F /PID {proc.Id}")
                        {
                            UseShellExecute = false,
                            CreateNoWindow = true,
                        });
                        killer?.WaitForExit(10_000);
                    }
                    catch
                    {
                        try
                        {
                            proc.Kill();
                        }
                        catch
                        {
                            /* best-effort */
                        }
                    }

                    proc.WaitForExit(15_000);
                }

                Console.WriteLine($"TAMPER_SEAM barrier_stop pid={proc.Id} exited={proc.HasExited}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"TAMPER_SEAM barrier_dispose_error pid={proc.Id} ex={ex.GetType().Name}: {ex.Message}");
            }
            finally
            {
                proc.Dispose();
            }
        }

        _workers.Clear();
        TryDeleteDir();
    }

    private void TryDeleteDir()
    {
        try
        {
            if (Directory.Exists(_dir))
            {
                Directory.Delete(_dir, recursive: true);
            }
        }
        catch
        {
            /* best-effort */
        }
    }

    private static string SafeExitCode(Process proc)
    {
        try
        {
            return proc.ExitCode.ToString();
        }
        catch
        {
            return "n/a";
        }
    }

    private static string BuildBarrierScript(string engagedPath, string stopPath, bool writeEngaged)
    {
        // Models Guard reconcile OFF apply: remove/re-add Off group rules + Block profiles.
        // Tight multi-worker contention (no sleep) so tamper Set-NetFirewallProfile NotConfigured
        // hits a terminating error → PowerShell exit N (ADJ-2 / OC-2 = A).
        var engagedLit = engagedPath.Replace("'", "''");
        var stopLit = stopPath.Replace("'", "''");
        var writeEngagedLit = writeEngaged ? "$true" : "$false";
        return $@"
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$group = '{GroupName}'
$engaged = '{engagedLit}'
$stop = '{stopLit}'
$writeEngaged = {writeEngagedLit}
$engagedWritten = $false
while (-not (Test-Path -LiteralPath $stop)) {{
  try {{
    if (-not $engagedWritten) {{
      Get-NetFirewallRule -Group $group -ErrorAction SilentlyContinue | Remove-NetFirewallRule -ErrorAction SilentlyContinue
      New-NetFirewallRule -DisplayName ""$group - Barrier"" -Group $group -Direction Outbound -Action Allow -Enabled True -Protocol TCP -RemoteAddress 127.0.0.1 -RemotePort 9 -ErrorAction Stop | Out-Null
      Set-NetFirewallProfile -Name Domain,Private,Public -Enabled True -DefaultOutboundAction Block -AllowLocalFirewallRules False -ErrorAction Stop
      if ($writeEngaged) {{
        $profiles = @(Get-NetFirewallProfile -Name Domain,Private,Public -ErrorAction Stop)
        $allBlock = ($profiles | Where-Object {{ $_.DefaultOutboundAction -ne 'Block' }}).Count -eq 0
        $ruleCount = @(Get-NetFirewallRule -Group $group -ErrorAction SilentlyContinue).Count
        if ($allBlock -and $ruleCount -gt 0) {{
          Set-Content -LiteralPath $engaged -Value 'engaged' -Encoding ASCII
          $engagedWritten = $true
        }}
      }} elseif (Test-Path -LiteralPath $engaged) {{
        $engagedWritten = $true
      }}
    }} else {{
      # Hold mode: only re-assert Block (no remove) so Off-group stays non-empty while contending.
      Set-NetFirewallProfile -Name Domain,Private,Public -Enabled True -DefaultOutboundAction Block -AllowLocalFirewallRules False -ErrorAction Stop
    }}
  }} catch {{
    Write-Verbose 'keep competing; next iteration'
  }}
}}
";
    }
}
#endif
