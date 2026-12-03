using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using GameClub.Kiosk.Core.Guard;

namespace GameClub.Kiosk.Core.Tests;

internal sealed record PesterRunResult(int ExitCode, string Stdout, string Stderr, int? ExecutedCount);

internal static class DriftCapturePesterHost
{
    internal const string ProductScriptEnv = "DRIFT_CAPTURE_PRODUCT_SCRIPT";

    internal static string WriteProductCaptureScript()
    {
        var dir = Path.Combine(Path.GetTempPath(), "gcm-drift-capture-pester");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "DriftCaptureRules.product.ps1");
        File.WriteAllText(path, InternetFirewallMergedOffScriptBuilder.BuildDriftCaptureRulesScript(), Encoding.UTF8);
        return path;
    }

    internal static string? ResolvePowerShell()
    {
        foreach (var candidate in new[]
                 {
                     Environment.GetEnvironmentVariable("DRIFT_PWSH_PATH"),
                     "/home/ubuntu/pwsh711/pwsh",
                     "pwsh",
                     "powershell",
                     "powershell.exe",
                 })
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                continue;
            }

            if (candidate.Contains('/') && !File.Exists(candidate))
            {
                continue;
            }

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
                    continue;
                }

                p.WaitForExit(15_000);
                if (p.ExitCode == 0)
                {
                    return candidate;
                }
            }
            catch
            {
                // next
            }
        }

        return null;
    }

    internal static PesterRunResult RunPesterFile(string psExe, string pesterPath, string productScriptPath)
    {
        var block = $@"
$ErrorActionPreference = 'Stop'
$env:DRIFT_CAPTURE_PRODUCT_SCRIPT = '{productScriptPath.Replace("'", "''")}'
if (-not (Get-Module -ListAvailable Pester)) {{
  Install-Module Pester -Force -Scope CurrentUser -MinimumVersion 5.0.0
}}
Import-Module Pester -MinimumVersion 5.0.0
$preserved = Get-Module Pester -ListAvailable | Sort-Object Version -Descending | Select-Object -First 1
Import-Module $preserved.Path -Force
$result = Invoke-Pester -Path '{pesterPath.Replace("'", "''")}' -PassThru
Write-Output ""PESTER_EXECUTED_COUNT=$($result.TotalCount)""
if ($result.FailedCount -gt 0) {{ exit 1 }}
exit 0
";
        return RunEncoded(psExe, block);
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

    internal static PesterRunResult RunEncoded(string psExe, string script)
    {
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes("$ProgressPreference='SilentlyContinue'; " + script));
        var psi = new ProcessStartInfo(psExe, $"-NoProfile -NonInteractive -EncodedCommand {encoded}")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        using var proc = Process.Start(psi) ?? throw new InvalidOperationException("powershell start failed");
        var stdout = proc.StandardOutput.ReadToEnd();
        var stderr = proc.StandardError.ReadToEnd();
        proc.WaitForExit(180_000);
        int? executed = null;
        var m = Regex.Match(stdout, @"PESTER_EXECUTED_COUNT=(\d+)", RegexOptions.Multiline);
        if (m.Success)
        {
            executed = int.Parse(m.Groups[1].Value);
        }

        return new PesterRunResult(proc.ExitCode, stdout, stderr, executed);
    }
}