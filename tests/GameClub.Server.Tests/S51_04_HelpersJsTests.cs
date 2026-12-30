namespace GameClub.Server.Tests;

public sealed class S51_04_HelpersJsTests
{
    [Fact]
    public async Task s51_04_helpers_jsdom_selftest_ok()
    {
        var r = await NodeScriptRunner.RunScriptAsync(
            NodeScriptRunner.Script("s51-04-helpers-selftest.mjs"),
            TimeSpan.FromSeconds(60));
        NodeScriptRunner.AssertOk(r, "s51-04-helpers-selftest: ok");
    }
}
