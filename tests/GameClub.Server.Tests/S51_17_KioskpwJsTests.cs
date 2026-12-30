namespace GameClub.Server.Tests;

public sealed class S51_17_KioskpwJsTests
{
    [Fact]
    public async Task s51_17_kioskpw_jsdom_selftest_ok()
    {
        var r = await NodeScriptRunner.RunScriptAsync(
            NodeScriptRunner.Script("s51-17-kioskpw-selftest.mjs"),
            TimeSpan.FromSeconds(180));
        NodeScriptRunner.AssertOk(r, "s51-17-kioskpw-selftest: ok", requireEmptyStderr: false);
    }
}
