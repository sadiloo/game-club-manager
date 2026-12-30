namespace GameClub.Server.Tests;

public sealed class BackupSettingsJsTests
{
    [Fact]
    public async Task backup_settings_jsdom_selftest_ok()
    {
        var r = await NodeScriptRunner.RunScriptAsync(
            NodeScriptRunner.Script("backup-settings-selftest.mjs"),
            TimeSpan.FromSeconds(180));
        NodeScriptRunner.AssertOk(r, "backup-settings-selftest: ok", requireEmptyStderr: false);
    }
}
