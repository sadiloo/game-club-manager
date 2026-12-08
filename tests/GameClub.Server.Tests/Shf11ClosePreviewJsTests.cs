namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class Shf11ClosePreviewJsTests
{
    [Fact]
    public async Task shf11_close_preview_jsdom_selftest()
    {
        var r = await NodeScriptRunner.RunScriptAsync(
            NodeScriptRunner.Script("shf11-close-preview-selftest.mjs"),
            TimeSpan.FromSeconds(60),
            Environment.CurrentDirectory);
        NodeScriptRunner.AssertOk(r, "ok");
    }
}