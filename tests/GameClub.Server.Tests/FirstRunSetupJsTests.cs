namespace GameClub.Server.Tests;

public sealed class FirstRunSetupJsTests
{
    [Fact]
    public async Task first_run_setup_jsdom_selftest_ok()
    {
        var r = await NodeScriptRunner.RunScriptAsync(
            NodeScriptRunner.Script("first-run-setup-selftest.mjs"),
            TimeSpan.FromSeconds(180));
        NodeScriptRunner.AssertOk(r, "first-run-setup-selftest: ok", requireEmptyStderr: false);
    }
}
