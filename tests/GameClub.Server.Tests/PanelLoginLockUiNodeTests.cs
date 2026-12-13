namespace GameClub.Server.Tests;

public sealed class PanelLoginLockUiNodeTests
{
    [Fact]
    [Trait("PanelLoginLock", "R7UI")]
    public async Task panel_login_lock_ui_jsdom_selftest()
    {
        var r = await NodeScriptRunner.RunScriptAsync(
            NodeScriptRunner.Script("panel-login-lock-ui-selftest.mjs"),
            TimeSpan.FromSeconds(60));
        NodeScriptRunner.AssertOk(r, "panel-login-lock-ui-selftest: ok");
    }
}
