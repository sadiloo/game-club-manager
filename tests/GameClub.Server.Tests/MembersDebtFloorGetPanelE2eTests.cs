using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Playwright;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class MembersDebtFloorGetPanelE2eTests(GameClubWebApplicationFactory factory) : IAsyncLifetime
{
    private const string Path = "/api/operator/members/settings/debt-floor";
    private const string PanelOrigin = "http://panel.test";
    private IPlaywright? _playwright;
    private IBrowser? _browser;

    public async Task InitializeAsync()
    {
        await BrowserInstallGate.EnsureChromiumAsync();
        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
    }

    public async Task DisposeAsync()
    {
        if (_browser is not null)
        {
            await _browser.DisposeAsync();
        }

        _playwright?.Dispose();
    }

    private async Task<IPage> NewPanelPageAsync(HttpClient client)
    {
        var context = await _browser!.NewContextAsync(new BrowserNewContextOptions
        {
            ViewportSize = new ViewportSize { Width = 1280, Height = 900 },
        });
        var page = await context.NewPageAsync();
        await page.RouteAsync("**/*", async route =>
        {
            var request = route.Request;
            var pathAndQuery = request.Url.StartsWith(PanelOrigin, StringComparison.OrdinalIgnoreCase)
                ? request.Url[PanelOrigin.Length..]
                : request.Url;
            using var message = new HttpRequestMessage(new HttpMethod(request.Method), pathAndQuery);
            if (request.Headers.TryGetValue("cookie", out var cookie))
            {
                message.Headers.TryAddWithoutValidation("Cookie", cookie);
            }

            var postBytes = request.PostDataBuffer;
            if (request.Method is "POST" or "PUT" or "PATCH")
            {
                if (postBytes is { Length: > 0 })
                {
                    var mediaType = request.Headers.TryGetValue("content-type", out var contentType)
                        ? contentType.Split(';')[0]
                        : "application/json";
                    message.Content = new ByteArrayContent(postBytes);
                    message.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(mediaType);
                }
                else
                {
                    message.Content = new StringContent("", Encoding.UTF8, "application/json");
                }
            }

            var response = await client.SendAsync(message);
            var body = await response.Content.ReadAsByteArrayAsync();
            var headers = response.Headers
                .Concat(response.Content.Headers)
                .GroupBy(h => h.Key, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => string.Join(", ", g.SelectMany(x => x.Value)), StringComparer.OrdinalIgnoreCase);
            await route.FulfillAsync(new()
            {
                Status = (int)response.StatusCode,
                BodyBytes = body,
                Headers = headers,
            });
        });
        return page;
    }

    private async Task<IPage> LoginManagerAsync(HttpClient client)
    {
        var page = await NewPanelPageAsync(client);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html");
        await page.FillAsync("#username", "manager");
        await page.FillAsync("#pin", "1234");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#app:not(.hidden)");
        return page;
    }

    [Fact]
    public async Task manager_debt_floor_dialog_prefills_from_get()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        (await mgr.PutAsJsonAsync(Path, new { floorToman = -75_000L })).EnsureSuccessStatusCode();
        var stored = await mgr.GetFromJsonAsync<JsonElement>(Path);
        Assert.Equal(-75_000L, stored.GetProperty("floorToman").GetInt64());

        var page = await LoginManagerAsync(mgr);
        await page.WaitForSelectorAsync("#managerPanel:not(.hidden)");
        await page.ClickAsync("#mgrFloorBtn");
        await page.WaitForSelectorAsync(".cp-panel:not(.hidden)");
        Assert.Equal("سقف نسیه", await page.Locator(".cp-title").InnerTextAsync());
        Assert.Equal("75000", await page.Locator(".cp-panel input").InputValueAsync());
    }
}