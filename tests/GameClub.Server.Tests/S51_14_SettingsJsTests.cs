namespace GameClub.Server.Tests;

public sealed class S51_14_SettingsJsTests
{
    [Fact]
    public async Task s51_14_settings_jsdom_selftest_ok()
    {
        var r = await NodeScriptRunner.RunScriptAsync(
            NodeScriptRunner.Script("s51-14-settings-selftest.mjs"),
            TimeSpan.FromSeconds(180));
        NodeScriptRunner.AssertOk(r, "s51-14-settings-selftest: ok", requireEmptyStderr: false);
    }
}
