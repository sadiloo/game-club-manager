using System;

namespace GameClub.Shell.Shell;

/// <summary>Minimal ShellSeams surface for linked AutostartRegistry on net10 unit tests.</summary>
internal static class ShellSeams
{
    public static Action<string>? ShellLogWrite { get; set; }

    internal static void WriteShellLog(string message)
    {
        var write = ShellLogWrite ?? ShellFileLog.Write;
        write(message);
    }
}
