using System;
using System.IO;
using System.Security;
#if !NETFRAMEWORK
using System.Runtime.Versioning;
#endif
using Microsoft.Win32;

namespace GameClub.Shell.Shell;

internal interface IAutostartStore
{
    string? GetRunValue();
    void SetRunValue(string value);
    void DeleteRunValue();
    bool IsOptedOut();
    void SetOptedOut(bool optedOut);
}

internal static class AutostartRegistry
{
    internal const string DefaultRunSubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    internal static IAutostartStore Store { get; set; } = CreateDefaultStore();

    public static bool IsEnabled
    {
        get { return Store.GetRunValue() is string; }
    }

    /// <summary>False when the read failed (unknown — treat checkbox as unchecked).</summary>
    internal static bool TryGetEnabledState(out bool isEnabled)
    {
        isEnabled = false;
        try
        {
            isEnabled = Store.GetRunValue() is string;
            return true;
        }
        catch (Exception ex) when (IsRegistryIoFault(ex))
        {
            LogReadFailed(ex);
            return false;
        }
    }

    internal static void TryEnsureDefaultOn()
    {
        TryEnsureDefaultOn(ResolveExePath());
    }

    internal static void TryEnsureDefaultOn(string exePath)
    {
        try
        {
            EnsureDefaultOn(exePath);
        }
        catch (Exception ex) when (IsRegistryIoFault(ex))
        {
            LogRegisterFailed(ex);
        }
    }

    /// <summary>False when the mutation failed (caller shows balloon and refreshes checkbox).</summary>
    internal static bool TrySetEnabled(bool enabled)
    {
        try
        {
            SetEnabled(enabled);
            return true;
        }
        catch (Exception ex) when (IsRegistryIoFault(ex))
        {
            LogRegisterFailed(ex);
            return false;
        }
    }

    public static void EnsureDefaultOn()
    {
        EnsureDefaultOn(ResolveExePath());
    }

    internal static void EnsureDefaultOn(string exePath)
    {
        var desired = Quote(exePath);
        var existing = Store.GetRunValue();
        if (existing is string)
        {
            if (!PathsEqual(existing, desired))
            {
                Store.SetRunValue(desired);
            }

            return;
        }

        if (Store.IsOptedOut())
        {
            return;
        }

        Store.SetRunValue(desired);
    }

    public static void SetEnabled(bool enabled)
    {
        if (enabled)
        {
            Store.SetOptedOut(false);
            Store.SetRunValue(Quote(ResolveExePath()));
        }
        else
        {
            Store.DeleteRunValue();
            Store.SetOptedOut(true);
        }
    }

    internal static void ResetStoreForTests()
    {
        RegistryAutostartStore.RunSubKeyPath = DefaultRunSubKeyPath;
        Store = CreateDefaultStore();
    }

    private static bool IsRegistryIoFault(Exception ex) =>
        ex is UnauthorizedAccessException or SecurityException or IOException;

    private static void LogRegisterFailed(Exception ex) =>
        ShellSeams.WriteShellLog(
            $"autostart-register-failed hive=HKCU key=Run value=CheckpointShell exception={ex.GetType().Name}");

    private static void LogReadFailed(Exception ex) =>
        ShellSeams.WriteShellLog(
            $"autostart-read-failed hive=HKCU key=Run value=CheckpointShell exception={ex.GetType().Name}");

    private static IAutostartStore CreateDefaultStore()
    {
#if NETFRAMEWORK
        return new RegistryAutostartStore();
#else
        if (OperatingSystem.IsWindows())
        {
            return new RegistryAutostartStore();
        }

        return new MemoryAutostartStore();
#endif
    }

    private static string ResolveExePath()
    {
        return System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName
               ?? System.Reflection.Assembly.GetExecutingAssembly().Location;
    }

    private static string Quote(string exePath)
    {
        return "\"" + exePath + "\"";
    }

    private static bool PathsEqual(string left, string right)
    {
        return string.Equals(Normalize(left), Normalize(right), StringComparison.OrdinalIgnoreCase);
    }

    private static string Normalize(string value)
    {
        var trimmed = value.Trim();
        if (trimmed.Length >= 2 && trimmed[0] == '"' && trimmed[trimmed.Length - 1] == '"')
        {
            trimmed = trimmed.Substring(1, trimmed.Length - 2);
        }

        return trimmed;
    }

#if !NETFRAMEWORK
    [SupportedOSPlatform("windows")]
#endif
    internal sealed class RegistryAutostartStore : IAutostartStore
    {
        private const string OptOutValueName = "CheckpointShellDisabled";

        internal static string RunSubKeyPath { get; set; } = DefaultRunSubKeyPath;

        public string? GetRunValue()
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunSubKeyPath, false);
            return key?.GetValue(ShellPaths.AutostartValueName) as string;
        }

        public void SetRunValue(string value)
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunSubKeyPath, true)
                            ?? Registry.CurrentUser.CreateSubKey(RunSubKeyPath);
            key.SetValue(ShellPaths.AutostartValueName, value);
        }

        public void DeleteRunValue()
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunSubKeyPath, true);
            key?.DeleteValue(ShellPaths.AutostartValueName, false);
        }

        public bool IsOptedOut()
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunSubKeyPath, false);
            var raw = key?.GetValue(OptOutValueName);
            return raw is int i && i != 0
                   || raw is string s && (s == "1" || s.Equals("true", StringComparison.OrdinalIgnoreCase));
        }

        public void SetOptedOut(bool optedOut)
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunSubKeyPath, true)
                            ?? Registry.CurrentUser.CreateSubKey(RunSubKeyPath);
            if (optedOut)
            {
                key.SetValue(OptOutValueName, 1, RegistryValueKind.DWord);
            }
            else
            {
                key.DeleteValue(OptOutValueName, false);
            }
        }
    }

    internal sealed class MemoryAutostartStore : IAutostartStore
    {
        private string? _runValue;
        private bool _optedOut;

        public string? GetRunValue() => _runValue;

        public void SetRunValue(string value) => _runValue = value;

        public void DeleteRunValue() => _runValue = null;

        public bool IsOptedOut() => _optedOut;

        public void SetOptedOut(bool optedOut) => _optedOut = optedOut;
    }
}
