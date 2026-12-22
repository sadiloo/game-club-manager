#if NET48
#nullable disable
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using Xunit;

namespace GameClub.Kiosk.Windows.IntegrationTests.Guard;

/// <summary>
/// Test-owned competing firewall mutation that models Guard reconcile OFF apply:
/// remove/re-add <c>Checkpoint Internet Off</c> rules and set profiles to Block
/// (never NotConfigured). Engaged marker is written only after that state is verified.
/// </summary>
internal sealed class FirewallReconcileCompetingBarrier : IDisposable
{
    private const string GroupName = "Checkpoint Internet Off";
    private readonly string _dir;
    private readonly string _engagedPath;
    private readonly string _stopPath;
    private Process _process;
    private bool _disposed;

    private FirewallReconcileCompetingBarrier(string dir, string engagedPath, string stopPath, Process process)
    {
        _dir = dir;
        _engagedPath = engagedPath;
        _stopPath = stopPath;
        _process = process;
    }

    internal int Pid => _process?.Id ?? -1;

    internal static FirewallReconcileCompetingBarrier Start()
    {
        var dir = Path.Combine(Path.GetTempPath(), "gcm-tamper-barrier-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var engagedPath = Path.Combine(dir, "engaged.marker");
        var stopPath = Path.Combine(dir, "stop.marker");
        var script = BuildBarrierScript(engagedPath, stopPath);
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
        Console.WriteLine($"TAMPER_SEAM barrier_start pid={process.Id} engaged={engagedPath}");
        return new FirewallReconcileCompetingBarrier(dir, engagedPath, stopPath, process);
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
                Console.WriteLine($"TAMPER_SEAM barrier_engaged pid={Pid}");
                return;
            }

            Thread.Sleep(25);
        }

        Assert.Fail(
            $"TAMPER_SEAM_HANG_GUARD: barrier pid={Pid} did not write engaged marker within "
            + $"{(int)budget.TotalSeconds}s (Block/Off-group verify never confirmed).");
    }

    internal void ThrowIfBarrierExitedEarly(string phase)
    {
        if (_process is null)
        {
            return;
        }

        try
        {
            if (!_process.HasExited)
            {
                return;
            }

            var code = SafeExitCode(_process);
            Assert.Fail(
                $"TAMPER_SEAM_BARRIER_EXITED_EARLY phase={phase} pid={Pid} exitCode={code}: "
                + "competing barrier died before tamper finished; cannot treat as valid RED/GREEN.");
        }
        catch (InvalidOperationException)
        {
            Assert.Fail(
                $"TAMPER_SEAM_BARRIER_EXITED_EARLY phase={phase} pid={Pid}: process handle invalid before tamper finished.");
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

        var proc = _process;
        _process = null;
        if (proc is null)
        {
            TryDeleteDir();
            return;
        }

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
            Console.WriteLine($"TAMPER_SEAM barrier_dispose_error ex={ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            proc.Dispose();
            TryDeleteDir();
        }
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

    private static string BuildBarrierScript(string engagedPath, string stopPath)
    {
        // Models Guard reconcile OFF apply: remove/re-add Off group rules + Block profiles.
        // Engaged marker is written only after verified Block + non-empty group.
        // Loop re-applies until stop marker; Start-Sleep here is barrier cadence only (not test sync).
        var engagedLit = engagedPath.Replace("'", "''");
        var stopLit = stopPath.Replace("'", "''");
        return $@"
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$group = '{GroupName}'
$engaged = '{engagedLit}'
$stop = '{stopLit}'
$engagedWritten = $false
while (-not (Test-Path -LiteralPath $stop)) {{
  try {{
    Get-NetFirewallRule -Group $group -ErrorAction SilentlyContinue | Remove-NetFirewallRule -ErrorAction SilentlyContinue
    New-NetFirewallRule -DisplayName ""$group - Barrier"" -Group $group -Direction Outbound -Action Allow -Enabled True -Protocol TCP -RemoteAddress 127.0.0.1 -RemotePort 9 -ErrorAction Stop | Out-Null
    foreach ($prof in @('Domain','Private','Public')) {{
      Set-NetFirewallProfile -Name $prof -Enabled True -DefaultOutboundAction Block -AllowLocalFirewallRules False -ErrorAction Stop
    }}
    $profiles = @(Get-NetFirewallProfile -Name Domain,Private,Public -ErrorAction Stop)
    $allBlock = ($profiles | Where-Object {{ $_.DefaultOutboundAction -ne 'Block' }}).Count -eq 0
    $ruleCount = @(Get-NetFirewallRule -Group $group -ErrorAction SilentlyContinue).Count
    if ($allBlock -and $ruleCount -gt 0 -and -not $engagedWritten) {{
      Set-Content -LiteralPath $engaged -Value 'engaged' -Encoding ASCII
      $engagedWritten = $true
    }}
  }} catch {{
    Write-Verbose 'keep competing; next iteration'
  }}
  Start-Sleep -Milliseconds 50
}}
";
    }
}
#endif
