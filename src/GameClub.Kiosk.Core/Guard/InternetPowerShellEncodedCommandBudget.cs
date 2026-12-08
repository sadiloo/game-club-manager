using System;
using System.Text;

namespace GameClub.Kiosk.Core.Guard;

/// <summary>Windows CreateProcess command-line limit for powershell.exe -EncodedCommand invocations.</summary>
public static class InternetPowerShellEncodedCommandBudget
{
    public const int WindowsMaxCommandLineChars = 32_767;

    public const string PowerShellPrefix = "-NoProfile -NonInteractive -EncodedCommand ";

    public static string WrapScriptForEncoding(string script)
        => "$ProgressPreference = 'SilentlyContinue'\n"
            + "$InformationPreference = 'SilentlyContinue'\n"
            + script;

    public static string EncodeScript(string script)
        => Convert.ToBase64String(Encoding.Unicode.GetBytes(WrapScriptForEncoding(script)));

    public static int MeasureFullCommandLineLength(string script)
        => "powershell.exe".Length + 1 + PowerShellPrefix.Length + EncodeScript(script).Length;

    public static bool FitsWindowsLimit(string script)
        => MeasureFullCommandLineLength(script) < WindowsMaxCommandLineChars;
}
