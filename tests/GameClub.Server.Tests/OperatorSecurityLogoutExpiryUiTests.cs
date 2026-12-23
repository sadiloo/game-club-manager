namespace GameClub.Server.Tests;

public sealed class OperatorSecurityLogoutExpiryUiTests
{
    [Fact]
    public async Task operator_security_logout_expiry_jsdom_selftest_ok()
    {
        var r = await NodeScriptRunner.RunScriptAsync(
            NodeScriptRunner.Script("operator-security-logout-expiry-selftest.mjs"),
            TimeSpan.FromSeconds(90));
        NodeScriptRunner.AssertOk(r, "operator-security-logout-expiry-selftest: ok", requireEmptyStderr: false);
    }
}
