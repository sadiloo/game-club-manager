namespace GameClub.Server.Tests;

public sealed class Ux019aVoidModalJsTests
{
    [Fact]
    public async Task TC_V12_ux019a_void_modal_jsdom_selftest_ok()
    {
        var r = await NodeScriptRunner.RunScriptAsync(
            NodeScriptRunner.Script("ux019a-void-modal-selftest.mjs"),
            TimeSpan.FromMinutes(2));
        NodeScriptRunner.AssertOk(r, "ux019a-void-modal-selftest: ok", requireEmptyStderr: false);
    }
}
