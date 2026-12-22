namespace GameClub.Server.Tests;

public sealed class OperatorPollPreserveErrorsJsTests
{
    [Fact]
    public async Task operator_poll_preserve_errors_jsdom_selftest_ok()
    {
        var r = await NodeScriptRunner.RunScriptAsync(
            NodeScriptRunner.Script("operator-poll-preserve-errors-selftest.mjs"),
            TimeSpan.FromSeconds(180));
        NodeScriptRunner.AssertOk(r, "operator-poll-preserve-errors-selftest: ok", requireEmptyStderr: false);
    }
}
