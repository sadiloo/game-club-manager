using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Playwright;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class S51_17_KioskPasswordsPanelE2eTests(GameClubWebApplicationFactory factory) : IAsyncLifetime
{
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
        var context = await _browser!.NewContextAsync();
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
                    message.Content = new StringContent("", System.Text.Encoding.UTF8, "application/json");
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

    private async Task<IPage> LoginAsAsync(HttpClient client, string username, string pin)
    {
        var page = await NewPanelPageAsync(client);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html");
        await page.FillAsync("#username", username);
        await page.FillAsync("#pin", pin);
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#app:not(.hidden)");
        return page;
    }

    private static async Task WaitUntilAsync(Func<Task<bool>> cond, TimeSpan timeout, string label)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (await cond())
            {
                return;
            }

            await Task.Delay(100);
        }

        Assert.Fail("condition not met: " + label);
    }

    [Fact]
    public async Task e2e_manager_creates_both_kiosk_passwords_and_reload_persists()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var page = await LoginAsAsync(manager, "manager", "1234");

        await WaitUntilAsync(
            async () => await page.Locator("#kioskPasswordsSection").CountAsync() > 0,
            TimeSpan.FromSeconds(15),
            "section mount");
        await WaitUntilAsync(
            async () => await page.Locator("[data-kioskpw-role='manager']").CountAsync() > 0,
            TimeSpan.FromSeconds(15),
            "cards");

        Assert.Equal(0, await page.Locator("text=رمز فعلی").CountAsync());

        await page.Locator("[data-kioskpw-role='manager'] [data-kioskpw-field='new']").FillAsync("KioskM1");
        await page.Locator("[data-kioskpw-role='manager'] [data-kioskpw-field='repeat']").FillAsync("KioskM1");
        await page.Locator("[data-kioskpw-role='manager'] [data-kioskpw-save]").ClickAsync();
        await WaitUntilAsync(
            async () => (await page.Locator("[data-kioskpw-role='manager'] [data-kioskpw-result]").InnerTextAsync())
                .Contains("ذخیره شد", StringComparison.Ordinal),
            TimeSpan.FromSeconds(10),
            "manager saved");

        await page.Locator("[data-kioskpw-role='operator'] [data-kioskpw-field='new']").FillAsync("KioskO2");
        await page.Locator("[data-kioskpw-role='operator'] [data-kioskpw-field='repeat']").FillAsync("KioskO2");
        await page.Locator("[data-kioskpw-role='operator'] [data-kioskpw-save]").ClickAsync();
        await WaitUntilAsync(
            async () => (await page.Locator("[data-kioskpw-role='operator'] [data-kioskpw-result]").InnerTextAsync())
                .Contains("ذخیره شد", StringComparison.Ordinal),
            TimeSpan.FromSeconds(10),
            "operator saved");

        Assert.Contains("ساخته شده", await page.Locator("[data-kioskpw-role='manager'] [data-kioskpw-badge]").InnerTextAsync());
        Assert.Contains("ساخته شده", await page.Locator("[data-kioskpw-role='operator'] [data-kioskpw-badge]").InnerTextAsync());

        await page.ReloadAsync();
        await page.FillAsync("#username", "manager");
        await page.FillAsync("#pin", "1234");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#app:not(.hidden)");
        await WaitUntilAsync(
            async () => await page.Locator("[data-kioskpw-role='manager'] [data-kioskpw-badge]").CountAsync() > 0,
            TimeSpan.FromSeconds(15),
            "reload badges");
        Assert.Contains("ساخته شده", await page.Locator("[data-kioskpw-role='manager'] [data-kioskpw-badge]").InnerTextAsync());
        Assert.Contains("عوض کردن رمز", await page.Locator("[data-kioskpw-role='manager'] [data-kioskpw-save]").InnerTextAsync());
    }

    [Fact]
    public async Task e2e_must_differ_and_operator_sees_nothing()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        (await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "SamePw1" }))
            .EnsureSuccessStatusCode();

        var page = await LoginAsAsync(manager, "manager", "1234");
        await WaitUntilAsync(
            async () => await page.Locator("[data-kioskpw-role='operator']").CountAsync() > 0,
            TimeSpan.FromSeconds(15),
            "cards");

        await page.Locator("[data-kioskpw-role='operator'] [data-kioskpw-field='new']").ClickAsync();
        await page.Locator("[data-kioskpw-role='operator'] [data-kioskpw-field='new']").FillAsync("SamePw1");
        await page.Locator("[data-kioskpw-role='operator'] [data-kioskpw-field='repeat']").FillAsync("SamePw1");
        Assert.Equal("SamePw1", await page.Locator("[data-kioskpw-role='operator'] [data-kioskpw-field='new']").InputValueAsync());
        var putFailed = false;
        page.Response += (_, res) =>
        {
            if (res.Request.Method == "PUT" && res.Url.Contains("kiosk-credentials", StringComparison.Ordinal))
            {
                putFailed = res.Status == 400;
            }
        };
        await page.Locator("[data-kioskpw-role='operator'] [data-kioskpw-save]").ClickAsync();
        await WaitUntilAsync(
            async () =>
            {
                var underNew = await page.Locator("[data-kioskpw-role='operator'] [data-kioskpw-err='new']").InnerTextAsync();
                var result = await page.Locator("[data-kioskpw-role='operator'] [data-kioskpw-result]").InnerTextAsync();
                return underNew.Contains("باید فرق داشته باشند", StringComparison.Ordinal)
                    || result.Contains("باید فرق داشته باشند", StringComparison.Ordinal);
            },
            TimeSpan.FromSeconds(15),
            "must differ under new");
        Assert.True(putFailed, "expected PUT 400 kiosk_passwords_must_differ");
        Assert.Contains(
            "باید فرق داشته باشند",
            await page.Locator("[data-kioskpw-role='operator'] [data-kioskpw-err='new']").InnerTextAsync());

        var opClient = await factory.CreateOperatorClientAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await opClient.GetAsync("/api/operator/kiosk-credentials")).StatusCode);

        var opPage = await LoginAsAsync(opClient, "operator", "1111");
        await Task.Delay(800);
        Assert.Equal(0, await opPage.Locator("#kioskPasswordsSection").CountAsync());
    }

    [Fact]
    public async Task e2e_owner_replace_without_confirm_or_current_password()
    {
        await S3TestHelpers.ResetAsync(factory);
        var owner = await factory.CreateOperatorClientAsync("owner", "5678");
        (await owner.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "OldMgr1" }))
            .EnsureSuccessStatusCode();
        (await owner.PutAsJsonAsync("/api/operator/kiosk-credentials/operator", new { newPassword = "OldOp12" }))
            .EnsureSuccessStatusCode();

        var confirms = 0;
        var page = await LoginAsAsync(owner, "owner", "5678");
        page.Dialog += (_, d) =>
        {
            confirms++;
            _ = d.DismissAsync();
        };

        await WaitUntilAsync(
            async () => await page.Locator("[data-kioskpw-role='manager']").CountAsync() > 0,
            TimeSpan.FromSeconds(15),
            "cards");
        Assert.Equal(2, await page.Locator("[data-kioskpw-role='manager'] input").CountAsync());

        await page.Locator("[data-kioskpw-role='manager'] [data-kioskpw-field='new']").FillAsync("NewMgr9");
        await page.Locator("[data-kioskpw-role='manager'] [data-kioskpw-field='repeat']").FillAsync("NewMgr9");
        await page.Locator("[data-kioskpw-role='manager'] [data-kioskpw-save]").ClickAsync();
        await WaitUntilAsync(
            async () => (await page.Locator("[data-kioskpw-role='manager'] [data-kioskpw-result]").InnerTextAsync())
                .Contains("ذخیره شد", StringComparison.Ordinal),
            TimeSpan.FromSeconds(10),
            "replaced");
        Assert.Equal(0, confirms);
    }
}
