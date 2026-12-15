using System;
using System.Text;

namespace GameClub.Kiosk.Core.Guard;

/// <summary>
/// Windows CreateProcess command-line limit for powershell.exe -EncodedCommand invocations.
/// FitsWindowsLimit is true exactly when MeasureFullCommandLineLength(script) + WindowsCommandLineSafetyMarginChars
/// is strictly less than WindowsMaxCommandLineChars (32767).
/// </summary>
public static class InternetPowerShellEncodedCommandBudget
{
    public const int WindowsMaxCommandLineChars = 32_767;

    /// <summary>
    /// Extra headroom below the CreateProcess 32,767 limit for quoting/argv variance and
    /// future wrapper drift. MUST stay at least 64 (net48 Process.Start quotes FileName).
    /// </summary>
    public const int WindowsCommandLineSafetyMarginChars = 64;

    public const string PowerShellPrefix = "-NoProfile -NonInteractive -EncodedCommand ";

    public static string WrapScriptForEncoding(string script)
        => "[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)\n"
            + "$ProgressPreference = 'SilentlyContinue'\n"
            + "$InformationPreference = 'SilentlyContinue'\n"
            + script;

    public static string EncodeScript(string script)
        => Convert.ToBase64String(Encoding.Unicode.GetBytes(WrapScriptForEncoding(script)));

    public static int MeasureFullCommandLineLength(string script)
        => "\"powershell.exe\"".Length + 1 + PowerShellPrefix.Length + EncodeScript(script).Length;

    public static bool FitsWindowsLimit(string script)
        => MeasureFullCommandLineLength(script) + WindowsCommandLineSafetyMarginChars
            < WindowsMaxCommandLineChars;
}
