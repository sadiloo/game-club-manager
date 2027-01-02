using GameClub.Shell.Shell;
using Xunit;

namespace GameClub.Shell.Tests;

[Collection(nameof(AutostartRegistryTestCollection))]
public sealed class AutostartRegistryTests
{
    [Fact]
    public void ensure_default_on_updates_stale_server_path_to_shell_path()
    {
        var store = new AutostartRegistry.MemoryAutostartStore();
        AutostartRegistry.Store = store;
        try
        {
            store.SetRunValue("\"C:\\Checkpoint\\Server\\GameClub.Shell.exe\"");
            AutostartRegistry.EnsureDefaultOn(@"C:\Checkpoint\Shell\GameClub.Shell.exe");
            Assert.Equal("\"C:\\Checkpoint\\Shell\\GameClub.Shell.exe\"", store.GetRunValue());
            Assert.True(AutostartRegistry.IsEnabled);
        }
        finally
        {
            AutostartRegistry.ResetStoreForTests();
        }
    }

    [Fact]
    public void ensure_default_on_does_not_reenable_after_user_opt_out()
    {
        var store = new AutostartRegistry.MemoryAutostartStore();
        AutostartRegistry.Store = store;
        try
        {
            store.SetRunValue("\"C:\\Checkpoint\\Shell\\GameClub.Shell.exe\"");
            AutostartRegistry.SetEnabled(false);
            Assert.False(AutostartRegistry.IsEnabled);
            Assert.True(store.IsOptedOut());

            AutostartRegistry.EnsureDefaultOn(@"C:\Checkpoint\Shell\GameClub.Shell.exe");

            Assert.Null(store.GetRunValue());
            Assert.False(AutostartRegistry.IsEnabled);
            Assert.True(store.IsOptedOut());
        }
        finally
        {
            AutostartRegistry.ResetStoreForTests();
        }
    }
}
