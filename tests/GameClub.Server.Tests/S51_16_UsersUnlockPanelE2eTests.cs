using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GameClub.Server.Data;
using GameClub.Server.Operator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class S51_16_UsersUnlockPanelE2eTests(GameClubWebApplicationFactory factory) : IAsyncLifetime
{
    private const string PanelOrigin = "http://panel.test";
    private const string WrongPin = "0000";
    private const string GoodPin = "2468";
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

    private static async Task LockUserAsync(HttpClient client, string username)
    {
        for (var i = 0; i < 4; i++)
        {
            await client.PostAsJsonAsync("/api/operator/auth/login", new { username, pin = WrongPin });
        }

        await client.PostAsJsonAsync("/api/operator/auth/login", new { username, pin = WrongPin });
    }

    private async Task<Guid> FindUserIdAsync(string username)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.OperatorUsers.Where(u => u.Username == username).Select(u => u.Id).SingleAsync();
    }

    [Fact]
    public async Task e2e_manager_sees_locked_user_unlocks_and_reload_confirms()
    {
        await S3TestHelpers.ResetAsync(factory);
        // Align test clock with wall time so lockedUntilUtc remains > Date.now() in the browser.
        factory.Clock.SetUtc(DateTimeOffset.UtcNow);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = $"u16-{Guid.NewGuid():N}"[..14];
        (await manager.PostAsJsonAsync("/api/operator/users", new { username, pin = GoodPin, role = "Operator" }))
            .EnsureSuccessStatusCode();
        var userId = await FindUserIdAsync(username);
        await LockUserAsync(factory.CreateClient(), username);

        var page = await LoginAsAsync(manager, "manager", "1234");
        await WaitUntilAsync(
            async () => await page.Locator("#usersAdminSection").CountAsync() > 0,
            TimeSpan.FromSeconds(15),
            "users section");
        Assert.Equal("کاربران", await page.Locator("#usersAdminTitle").InnerTextAsync());

        var idKey = userId.ToString().ToLowerInvariant();
        await WaitUntilAsync(
            async () => await page.Locator($"[data-users-id='{idKey}']").CountAsync() > 0,
            TimeSpan.FromSeconds(15),
            "locked row");
        Assert.Contains("قفل‌شده", await page.Locator($"[data-users-badge='{idKey}']").InnerTextAsync());
        Assert.True(await page.Locator($"[data-users-unlock='{idKey}']").CountAsync() > 0);
        Assert.Equal("باز کردن قفل", await page.Locator($"[data-users-unlock='{idKey}']").InnerTextAsync());

        await page.Locator($"[data-users-unlock='{idKey}']").ClickAsync();
        await WaitUntilAsync(
            async () => await page.Locator($"[data-users-unlock='{idKey}']").CountAsync() == 0
                && (await page.Locator($"[data-users-badge='{idKey}']").InnerTextAsync()).Contains("فعال", StringComparison.Ordinal),
            TimeSpan.FromSeconds(15),
            "unlocked ui");

        await page.ReloadAsync();
        await page.FillAsync("#username", "manager");
        await page.FillAsync("#pin", "1234");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#app:not(.hidden)");
        await WaitUntilAsync(
            async () => await page.Locator($"[data-users-id='{idKey}']").CountAsync() > 0,
            TimeSpan.FromSeconds(15),
            "reload row");
        Assert.Contains("فعال", await page.Locator($"[data-users-badge='{idKey}']").InnerTextAsync());
        Assert.Equal(0, await page.Locator($"[data-users-unlock='{idKey}']").CountAsync());
    }

    [Fact]
    public async Task e2e_self_row_has_no_unlock_and_operator_sees_nothing()
    {
        await S3TestHelpers.ResetAsync(factory);
        factory.Clock.SetUtc(DateTimeOffset.UtcNow);
        var bootstrap = await factory.CreateOperatorClientAsync("manager", "1234");
        var mgrUser = $"self16-{Guid.NewGuid():N}"[..12];
        (await bootstrap.PostAsJsonAsync("/api/operator/users", new { username = mgrUser, pin = GoodPin, role = "Manager" }))
            .EnsureSuccessStatusCode();
        var managerId = await FindUserIdAsync(mgrUser);

        // Log in while unlocked, then lock the account out-of-band so the self-row shows locked without unlock.
        var manager = await factory.CreateOperatorClientAsync(mgrUser, GoodPin);
        var page = await LoginAsAsync(manager, mgrUser, GoodPin);
        await WaitUntilAsync(
            async () => await page.Locator("#usersAdminSection").CountAsync() > 0,
            TimeSpan.FromSeconds(15),
            "section");
        await LockUserAsync(factory.CreateClient(), mgrUser);
        await page.Locator("#usersRefreshBtn").ClickAsync();
        var selfKey = managerId.ToString().ToLowerInvariant();
        await WaitUntilAsync(
            async () =>
                await page.Locator($"[data-users-id='{selfKey}']").CountAsync() > 0
                && (await page.Locator($"[data-users-badge='{selfKey}']").InnerTextAsync()).Contains("قفل‌شده", StringComparison.Ordinal),
            TimeSpan.FromSeconds(15),
            "self locked row");
        Assert.Equal(0, await page.Locator($"[data-users-unlock='{selfKey}']").CountAsync());

        var usersGets = 0;
        var opClient = await factory.CreateOperatorClientAsync();
        var opPage = await NewPanelPageAsync(opClient);
        opPage.Request += (_, req) =>
        {
            if (req.Method == "GET" && req.Url.Contains("/api/operator/users", StringComparison.Ordinal)
                && !req.Url.Contains("unlock", StringComparison.Ordinal))
            {
                usersGets++;
            }
        };
        await opPage.GotoAsync($"{PanelOrigin}/operator/index.html");
        await opPage.FillAsync("#username", "operator");
        await opPage.FillAsync("#pin", "1111");
        await opPage.ClickAsync("#loginBtn");
        await opPage.WaitForSelectorAsync("#app:not(.hidden)");
        await Task.Delay(800);
        Assert.Equal(0, await opPage.Locator("#usersAdminSection").CountAsync());
        Assert.Equal(0, usersGets);
    }
}
