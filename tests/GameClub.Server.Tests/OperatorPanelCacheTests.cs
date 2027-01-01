namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class OperatorPanelCacheTests(GameClubWebApplicationFactory factory)
{
    [Theory]
    [InlineData("/operator/")]
    [InlineData("/operator/index.html")]
    [InlineData("/operator/app.js")]
    [InlineData("/operator/cp-layer.js")]
    [InlineData("/operator/tokens.css")]
    public async Task PanelAssetsAreNotCachedAcrossUpgrades(string path)
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync(path);
        response.EnsureSuccessStatusCode();
        Assert.True(response.Headers.CacheControl?.NoStore);
    }
}
