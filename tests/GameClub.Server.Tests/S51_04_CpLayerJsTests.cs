namespace GameClub.Server.Tests;

public sealed class S51_04_CpLayerJsTests
{
    [Fact]
    public async Task s51_04_cp_layer_jsdom_selftest_ok()
    {
        var r = await NodeScriptRunner.RunScriptAsync(
            NodeScriptRunner.Script("s51-04-cp-layer-selftest.mjs"),
            TimeSpan.FromSeconds(60));
        // normalizeLayerError may console.warn English samples on stderr
        NodeScriptRunner.AssertOk(r, "s51-04-cp-layer-selftest: ok", requireEmptyStderr: false);
    }

    [Fact]
    public async Task s51_04_flows_jsdom_selftest_ok()
    {
        var r = await NodeScriptRunner.RunScriptAsync(
            NodeScriptRunner.Script("s51-04-flows-selftest.mjs"),
            TimeSpan.FromSeconds(120));
        NodeScriptRunner.AssertOk(r, "s51-04-flows-selftest: ok", requireEmptyStderr: false);
    }
}
