namespace GameClub.Server.Tests;

public sealed class S51_07_CpLayerJsTests
{
    [Fact]
    public async Task s51_07_cp_layer_jsdom_selftest_ok()
    {
        var r = await NodeScriptRunner.RunScriptAsync(
            NodeScriptRunner.Script("s51-07-cp-layer-selftest.mjs"),
            TimeSpan.FromSeconds(120));
        NodeScriptRunner.AssertOk(r, "s51-07-cp-layer-selftest: ok", requireEmptyStderr: false);
    }
}
