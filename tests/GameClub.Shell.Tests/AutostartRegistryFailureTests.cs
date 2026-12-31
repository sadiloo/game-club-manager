using System.Collections.Generic;
using GameClub.Shell.Shell;
using Xunit;

namespace GameClub.Shell.Tests;

[Collection(nameof(AutostartRegistryTestCollection))]
public sealed class AutostartRegistryFailureTests
{
    [Fact]
    public void try_ensure_default_on_logs_register_failed_when_set_throws()
    {
        var logs = new List<string>();
        ShellSeams.ShellLogWrite = logs.Add;
        AutostartRegistry.Store = new ThrowingAutostartStore(onSet: ThrowingAutostartStore.Uae);
        try
        {
            AutostartRegistry.TryEnsureDefaultOn(@"C:\Checkpoint\Shell\GameClub.Shell.exe");
            Assert.Contains(logs, l => l.Contains("autostart-register-failed") && l.Contains("UnauthorizedAccessException"));
        }
        finally
        {
            AutostartRegistry.ResetStoreForTests();
            ShellSeams.ShellLogWrite = null;
        }
    }

    [Fact]
    public void try_get_enabled_state_logs_read_failed_and_returns_false()
    {
        var logs = new List<string>();
        ShellSeams.ShellLogWrite = logs.Add;
        AutostartRegistry.Store = new ThrowingAutostartStore(onGet: ThrowingAutostartStore.Uae);
        try
        {
            var ok = AutostartRegistry.TryGetEnabledState(out var enabled);
            Assert.False(ok);
            Assert.False(enabled);
            Assert.Contains(logs, l => l.Contains("autostart-read-failed"));
        }
        finally
        {
            AutostartRegistry.ResetStoreForTests();
            ShellSeams.ShellLogWrite = null;
        }
    }

    [Theory]
    [InlineData("SecurityException")]
    [InlineData("IOException")]
    public void try_set_enabled_logs_register_failed_for_fault_types(string kind)
    {
        var logs = new List<string>();
        ShellSeams.ShellLogWrite = logs.Add;
        var ex = kind switch
        {
            "SecurityException" => ThrowingAutostartStore.Sec(),
            "IOException" => ThrowingAutostartStore.Io(),
            _ => ThrowingAutostartStore.Uae(),
        };
        AutostartRegistry.Store = new ThrowingAutostartStore(onSet: () => ex);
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

    [Fact]
    public void try_ensure_default_on_hits_is_opted_out_when_get_run_null()
    {
        var logs = new List<string>();
        ShellSeams.ShellLogWrite = logs.Add;
        AutostartRegistry.Store = new ThrowingAutostartStore(onIsOptedOut: ThrowingAutostartStore.Sec);
        try
        {
            AutostartRegistry.TryEnsureDefaultOn(@"C:\X\GameClub.Shell.exe");
            Assert.Contains(logs, l => l.Contains("autostart-register-failed") && l.Contains("SecurityException"));
        }
        finally
        {
            AutostartRegistry.ResetStoreForTests();
            ShellSeams.ShellLogWrite = null;
        }
    }
}
