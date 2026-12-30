namespace GameClub.Server.Tests;

public sealed class S51_05_FieldsJsTests
{
    [Fact]
    public async Task s51_05_fields_jsdom_selftest_ok()
    {
        var r = await NodeScriptRunner.RunScriptAsync(
            NodeScriptRunner.Script("s51-05-fields-selftest.mjs"),
            TimeSpan.FromSeconds(120));
        // normalizeLayerError may console.warn English samples on stderr
        NodeScriptRunner.AssertOk(r, "s51-05-fields-selftest: ok", requireEmptyStderr: false);
    }
}
