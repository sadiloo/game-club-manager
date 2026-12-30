namespace GameClub.Server.Tests;

public sealed class S51_05_WalletFlowsJsTests
{
    [Fact]
    public async Task s51_05_wallet_flows_jsdom_selftest_ok()
    {
        var r = await NodeScriptRunner.RunScriptAsync(
            NodeScriptRunner.Script("s51-05-wallet-flows-selftest.mjs"),
            TimeSpan.FromSeconds(180));
        NodeScriptRunner.AssertOk(r, "s51-05-wallet-flows-selftest: ok", requireEmptyStderr: false);
    }
}
