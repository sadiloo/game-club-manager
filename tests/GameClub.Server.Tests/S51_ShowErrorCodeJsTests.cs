namespace GameClub.Server.Tests;

public sealed class S51_ShowErrorCodeJsTests
{
    [Fact]
    public async Task s51_show_error_code_jsdom_selftest()
    {
        var r = await NodeScriptRunner.RunScriptAsync(
            NodeScriptRunner.Script("s51-show-error-code-selftest.mjs"),
            TimeSpan.FromSeconds(60));
        NodeScriptRunner.AssertOk(r, "s51-show-error-code-selftest: ok");
    }
}
