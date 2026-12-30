namespace GameClub.Server.Tests;

public sealed class VoidRoleVisibilityJsTests
{
    [Fact]
    public async Task void_role_visibility_jsdom_selftest_ok()
    {
        var r = await NodeScriptRunner.RunScriptAsync(
            NodeScriptRunner.Script("void-role-visibility-selftest.mjs"),
            TimeSpan.FromSeconds(180));
        NodeScriptRunner.AssertOk(r, "void-role-visibility-selftest: ok", requireEmptyStderr: false);
    }
}
