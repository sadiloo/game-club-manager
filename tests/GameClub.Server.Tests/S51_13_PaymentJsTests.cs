namespace GameClub.Server.Tests;

public sealed class S51_13_PaymentJsTests
{
    [Fact]
    public async Task s51_13_payment_jsdom_selftest_ok()
    {
        var r = await NodeScriptRunner.RunScriptAsync(
            NodeScriptRunner.Script("s51-13-payment-selftest.mjs"),
            TimeSpan.FromSeconds(180));
        NodeScriptRunner.AssertOk(r, "s51-13-payment-selftest: ok", requireEmptyStderr: false);
    }
}
