namespace GameClub.Server.Tests;

public sealed class S51_16_UsersJsTests
{
    [Fact]
    public async Task s51_16_users_jsdom_selftest_ok()
    {
        var r = await NodeScriptRunner.RunScriptAsync(
            NodeScriptRunner.Script("s51-16-users-selftest.mjs"),
            TimeSpan.FromSeconds(180));
        NodeScriptRunner.AssertOk(r, "s51-16-users-selftest: ok", requireEmptyStderr: false);
    }
}
