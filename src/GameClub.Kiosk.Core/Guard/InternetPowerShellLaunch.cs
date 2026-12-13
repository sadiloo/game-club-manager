using System;
using System.IO;
using System.Text;

namespace GameClub.Kiosk.Core.Guard;

public enum InternetPowerShellLaunchKind
{
    EncodedCommand,
    StdinBootstrap,
    TempScriptFile,
}

/// <summary>
/// Single source of truth for powershell.exe launch: -EncodedCommand when
/// <see cref="InternetPowerShellEncodedCommandBudget.FitsWindowsLimit"/>, otherwise a
/// Guard-scoped temp .ps1 via -File (UTF-8 BOM). Used by Guard's InternetPowerShellRunner
/// and the Core.Tests DriftCapture host.
/// </summary>
public static class InternetPowerShellLaunch
{
    public const string StdinBootstrapScript =
        "$b=[Console]::In.ReadToEnd(); . ([ScriptBlock]::Create([Text.Encoding]::Unicode.GetString([Convert]::FromBase64String($b))))";

    public static InternetPowerShellLaunchKind ChooseKind(string script)
        => InternetPowerShellEncodedCommandBudget.FitsWindowsLimit(script)
            ? InternetPowerShellLaunchKind.EncodedCommand
            : InternetPowerShellLaunchKind.StdinBootstrap;

    // RED stub (r16): always direct EncodedCommand — over-budget tests must fail until GREEN.
    public static InternetPowerShellLaunchPlan Plan(string script)
        => new(
            InternetPowerShellLaunchKind.EncodedCommand,
            BuildEncodedCommandArguments(script),
            stdinAsciiBase64Payload: null);

    public static string BuildEncodedCommandArguments(string script)
        => InternetPowerShellEncodedCommandBudget.PowerShellPrefix
            + InternetPowerShellEncodedCommandBudget.EncodeScript(script);

    public static string BuildTempFileArguments(string scriptPath)
        => "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + scriptPath + "\"";

    /// <summary>
    /// Guard-only temp directory under the process temp root (service-local; not a shared
    /// world-writable script drop). Unique .ps1 names are written here.
    /// </summary>
    public static string GuardTempScriptDirectory()
    {
        var dir = Path.Combine(Path.GetTempPath(), "GameClub.Kiosk.Guard", "ps");
        Directory.CreateDirectory(dir);
        return dir;
    }

    public static string WriteTempScriptUtf8Bom(string script, string? directory = null)
    {
        var dir = directory ?? GuardTempScriptDirectory();
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "gcm-" + Guid.NewGuid().ToString("N") + ".ps1");
        var body = InternetPowerShellEncodedCommandBudget.WrapScriptForEncoding(script);
        File.WriteAllText(path, body, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        return path;
    }

    public static void TryDeleteTempScript(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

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

    public static T WithTempScriptUtf8Bom<T>(string script, Func<string, T> usePath)
    {
        var path = WriteTempScriptUtf8Bom(script);
        try
        {
            return usePath(path);
        }
        finally
        {
            TryDeleteTempScript(path);
        }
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
