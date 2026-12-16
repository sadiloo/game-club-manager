namespace GameClub.Server.Tests;

public sealed class S51_02_OperatorErrorsJsTests
{
    [Fact]
    public async Task s51_02_operator_errors_jsdom_selftest_ok()
    {
        var r = await NodeScriptRunner.RunScriptAsync(
            NodeScriptRunner.Script("s51-02-operator-errors-selftest.mjs"),
            TimeSpan.FromSeconds(60));
        NodeScriptRunner.AssertOk(r, "s51-02-operator-errors-selftest: ok");
    }
}
