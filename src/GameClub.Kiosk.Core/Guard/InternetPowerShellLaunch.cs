using System.Diagnostics;

namespace GameClub.Kiosk.Core.Guard;

public enum InternetPowerShellLaunchKind
{
    EncodedCommand,
    StdinBootstrap,
}

/// <summary>
/// Single source of truth for powershell.exe / pwsh launch.
/// In-budget scripts use -EncodedCommand of the wrapped script (no stdin).
/// Over-budget scripts use a tiny fixed -EncodedCommand bootstrap that reads
/// ASCII Base64(UTF-16LE(WrapScriptForEncoding(script))) from stdin, then
/// StandardInput is closed immediately. Zero temp files.
/// </summary>
public static class InternetPowerShellLaunch
{
    public const string StdinBootstrapScript =
        "$b=[Console]::In.ReadToEnd(); . ([ScriptBlock]::Create([Text.Encoding]::Unicode.GetString([Convert]::FromBase64String($b))))";

    public static InternetPowerShellLaunchKind ChooseKind(string script)
        => InternetPowerShellEncodedCommandBudget.FitsWindowsLimit(script)
            ? InternetPowerShellLaunchKind.EncodedCommand
            : InternetPowerShellLaunchKind.StdinBootstrap;

    public static InternetPowerShellLaunchPlan Plan(string script)
    {
        if (ChooseKind(script) == InternetPowerShellLaunchKind.EncodedCommand)
        {
            return new InternetPowerShellLaunchPlan(
                InternetPowerShellLaunchKind.EncodedCommand,
                BuildEncodedCommandArguments(script),
                stdinAsciiBase64Payload: null);
        }

        return new InternetPowerShellLaunchPlan(
            InternetPowerShellLaunchKind.StdinBootstrap,
            BuildEncodedCommandArguments(StdinBootstrapScript),
            stdinAsciiBase64Payload: InternetPowerShellEncodedCommandBudget.EncodeScript(script));
    }

    public static string BuildEncodedCommandArguments(string script)
        => InternetPowerShellEncodedCommandBudget.PowerShellPrefix
            + InternetPowerShellEncodedCommandBudget.EncodeScript(script);

    public static ProcessStartInfo CreateStartInfo(string fileName, string script)
    {
        var plan = Plan(script);
        return new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = plan.Arguments,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = plan.RedirectStandardInput,
            CreateNoWindow = true,
        };
    }

    /// <summary>
    /// Write the ASCII Base64 payload (if any) and close stdin immediately so
    /// [Console]::In.ReadToEnd() returns. Call after starting stdout/stderr drains.
    /// </summary>
    public static void WriteAndCloseStdin(Process proc, InternetPowerShellLaunchPlan plan)
    {
        if (!plan.RedirectStandardInput || plan.StdinAsciiBase64Payload is null)
        {
            return;
        }

        proc.StandardInput.Write(plan.StdinAsciiBase64Payload);
        proc.StandardInput.Flush();
        proc.StandardInput.Close();
    }
}

public sealed class InternetPowerShellLaunchPlan
{
    public InternetPowerShellLaunchPlan(
        InternetPowerShellLaunchKind kind,
        string arguments,
        string? stdinAsciiBase64Payload)
    {
        Kind = kind;
        Arguments = arguments;
        StdinAsciiBase64Payload = stdinAsciiBase64Payload;
    }

    public InternetPowerShellLaunchKind Kind { get; }
    public string Arguments { get; }
    public string? StdinAsciiBase64Payload { get; }
    public bool RedirectStandardInput => StdinAsciiBase64Payload != null;
}
