namespace GameClub.Server.Tests;

public sealed class WalletRoundingWriteOffCapJsTests
{
    [Fact]
    public async Task wallet_rounding_writeoff_cap_selftest_ok()
    {
        var r = await NodeScriptRunner.RunScriptAsync(
            NodeScriptRunner.Script("wallet-rounding-writeoff-cap-selftest.mjs"),
            TimeSpan.FromMinutes(2));
        NodeScriptRunner.AssertOk(r, "wallet-rounding-writeoff-cap-selftest: ok", requireEmptyStderr: false);
    }
}
