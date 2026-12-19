namespace GameClub.Server.Tests;

public sealed class S51_06_BillFlowsJsTests
{
    [Fact]
    public async Task s51_06_bill_flows_jsdom_selftest_ok()
    {
        var r = await NodeScriptRunner.RunScriptAsync(
            NodeScriptRunner.Script("s51-06-bill-flows-selftest.mjs"),
            TimeSpan.FromSeconds(180));
        NodeScriptRunner.AssertOk(r, "s51-06-bill-flows-selftest: ok", requireEmptyStderr: false);
    }
}
