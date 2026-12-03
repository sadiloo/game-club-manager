using System;
using System.Diagnostics;
using System.IO;
using Xunit;

namespace GameClub.Kiosk.Core.Tests;

[Trait("Category", "PcInternetFirewall")]
public sealed class InternetFirewallDriftCapturePesterGateTests
{
    private static readonly string PesterScriptPath = Path.Combine(
        AppContext.BaseDirectory,
        "pester",
        "InternetFirewallDriftCapture.Behavior.Tests.ps1");

    [Fact]
    public void drift_capture_pester_fail_closed_runs_when_powershell_available()
    {
        var ps = FindPowerShell();
        if (ps is null)
        {
            return;
        }

        if (!File.Exists(PesterScriptPath))
        {
            throw new FileNotFoundException("Pester drift capture script missing", PesterScriptPath);
        }

        var block = $@"
$ErrorActionPreference = 'Stop'
if (-not (Get-Module -ListAvailable Pester)) {{ exit 2 }}
Invoke-Pester -Path '{PesterScriptPath.Replace("'", "''")}' -PassThru | ForEach-Object {{
  if ($_.FailedCount -gt 0) {{ exit 1 }}
  exit 0
}}
";
        var exit = RunEncoded(ps, block);
        Assert.True(exit == 0 || exit == 2, $"Pester exit {exit} (2 = module missing)");
        if (exit == 2)
        {
            return;
        }

        Assert.Equal(0, exit);
    }

    private static string? FindPowerShell()
    {
        foreach (var name in new[] { "pwsh", "powershell", "powershell.exe" })
        {
            try
            {
                var psi = new ProcessStartInfo(name, "-NoProfile -Command \"$PSVersionTable.PSVersion\"")
                {
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };
                using var p = Process.Start(psi);
                if (p is null)
                {
                    continue;
                }

                p.WaitForExit(10_000);
                if (p.ExitCode == 0)
                {
                    return name;
                }
            }
            catch
            {
                // try next
            }
        }

        return null;
    }

    private static int RunEncoded(string exe, string script)
    {
        var encoded = Convert.ToBase64String(
            System.Text.Encoding.Unicode.GetBytes("$ProgressPreference='SilentlyContinue'; " + script));
        var psi = new ProcessStartInfo(exe, $"-NoProfile -NonInteractive -EncodedCommand {encoded}")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        using var proc = Process.Start(psi) ?? throw new InvalidOperationException("powershell start failed");
        proc.WaitForExit(120_000);
        return proc.ExitCode;
    }
}