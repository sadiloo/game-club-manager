namespace GameClub.Server.Tests;

public sealed class S51_07_MemberSettingsFlowsJsTests
{
    [Fact]
    public async Task s51_07_member_settings_flows_jsdom_selftest_ok()
    {
        var r = await NodeScriptRunner.RunScriptAsync(
            NodeScriptRunner.Script("s51-07-member-settings-flows-selftest.mjs"),
            TimeSpan.FromSeconds(180));
        NodeScriptRunner.AssertOk(r, "s51-07-member-settings-flows-selftest: ok", requireEmptyStderr: false);
    }
}
