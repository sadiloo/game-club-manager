using System;
using System.Collections.Generic;
using System.IO;
using GameClub.Shell.Shell;
using Xunit;

namespace GameClub.Shell.Tests;

[Collection(nameof(AutostartRegistryTestCollection))]
public sealed class AutostartRegistryMatrixTests
{
    public static IEnumerable<object[]> FaultKinds() =>
        new[]
        {
            new object[] { nameof(System.UnauthorizedAccessException) },
            new object[] { nameof(System.Security.SecurityException) },
            new object[] { nameof(System.IO.IOException) },
        };

    [Theory]
    [MemberData(nameof(FaultKinds))]
    public void try_get_enabled_state_survives_fault_on_get(string kind)
    {
        var logs = new List<string>();
        ShellSeams.ShellLogWrite = logs.Add;
        AutostartRegistry.Store = new ThrowingAutostartStore(onGet: ExFactory(kind));
        try
        {
            Assert.False(AutostartRegistry.TryGetEnabledState(out var enabled));
            Assert.False(enabled);
            Assert.Contains(logs, l => l.Contains("autostart-read-failed") && l.Contains(kind));
        }
        finally
        {
            AutostartRegistry.ResetStoreForTests();
            ShellSeams.ShellLogWrite = null;
        }
    }

    [Theory]
    [MemberData(nameof(FaultKinds))]
    public void try_set_enabled_survives_fault_on_set(string kind)
    {
        var logs = new List<string>();
        ShellSeams.ShellLogWrite = logs.Add;
        AutostartRegistry.Store = new ThrowingAutostartStore(onSet: ExFactory(kind));
        try
        {
            Assert.False(AutostartRegistry.TrySetEnabled(true));
            Assert.Contains(logs, l => l.Contains("autostart-register-failed") && l.Contains(kind));
        }
        finally
        {
            AutostartRegistry.ResetStoreForTests();
            ShellSeams.ShellLogWrite = null;
        }
    }

    [Theory]
    [MemberData(nameof(FaultKinds))]
    public void try_set_enabled_survives_fault_on_delete_when_disabling(string kind)
    {
        var logs = new List<string>();
        ShellSeams.ShellLogWrite = logs.Add;
        AutostartRegistry.Store = new ThrowingAutostartStore(
            onDelete: ExFactory(kind),
            onSetOptedOut: ExFactory(kind));
        try
        {
            Assert.False(AutostartRegistry.TrySetEnabled(false));
            Assert.Contains(logs, l => l.Contains("autostart-register-failed") && l.Contains(kind));
        }
        finally
        {
            AutostartRegistry.ResetStoreForTests();
            ShellSeams.ShellLogWrite = null;
        }
    }

    [Theory]
    [MemberData(nameof(FaultKinds))]
    public void try_ensure_default_on_survives_is_opted_out_fault_when_run_null(string kind)
    {
        var logs = new List<string>();
        ShellSeams.ShellLogWrite = logs.Add;
        AutostartRegistry.Store = new ThrowingAutostartStore(onIsOptedOut: ExFactory(kind));
        try
        {
            AutostartRegistry.TryEnsureDefaultOn(@"C:\Checkpoint\Shell\GameClub.Shell.exe");
            Assert.Contains(logs, l => l.Contains("autostart-register-failed") && l.Contains(kind));
        }
        finally
        {
            AutostartRegistry.ResetStoreForTests();
            ShellSeams.ShellLogWrite = null;
        }
    }

    [Fact]
    public void shell_log_file_receives_autostart_register_failed_when_seam_unset()
    {
        var root = Path.Combine(Path.GetTempPath(), "gcm-shell-log-" + Guid.NewGuid().ToString("N"));
        Environment.SetEnvironmentVariable("CHECKPOINT_SHELL_DATA", root);
        ShellSeams.ShellLogWrite = null;
        AutostartRegistry.Store = new ThrowingAutostartStore(onSet: ThrowingAutostartStore.Uae);
        try
        {
            AutostartRegistry.TryEnsureDefaultOn(@"C:\Checkpoint\Shell\GameClub.Shell.exe");
            var logPath = Path.Combine(
                ShellPaths.ShellLogsDir,
                $"shell-{DateTime.Now:yyyyMMdd}.log");
            Assert.True(File.Exists(logPath));
            var text = File.ReadAllText(logPath);
            Assert.Contains("autostart-register-failed", text);
            Assert.Contains("UnauthorizedAccessException", text);
        }
        finally
        {
            Environment.SetEnvironmentVariable("CHECKPOINT_SHELL_DATA", null);
            AutostartRegistry.ResetStoreForTests();
            try
            {
                Directory.Delete(root, true);
            }
            catch
            {
            }
        }
    }

    private static Func<Exception> ExFactory(string kind) =>
        kind switch
        {
            nameof(System.Security.SecurityException) => ThrowingAutostartStore.Sec,
            nameof(System.IO.IOException) => ThrowingAutostartStore.Io,
            _ => ThrowingAutostartStore.Uae,
        };
}
