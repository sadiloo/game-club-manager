using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GameClub.Server.Operator;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class PanelLoginLockUiE2eTests(GameClubWebApplicationFactory factory) : IAsyncLifetime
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

    private async Task LockIpAsync(string ip)
    {
        var prev = factory.SimulatedRemoteIpAddress;
        factory.SimulatedRemoteIpAddress = IPAddress.Parse(ip);
        var client = factory.CreateClient();
        for (var i = 0; i < PanelLoginLockPolicy.ClientIpWrongLimit; i++)
        {
            await client.PostAsJsonAsync(
                "/api/operator/auth/login",
                new { username = $"e2e-ip-{i}-{Guid.NewGuid():N}"[..16], pin = WrongPin });
        }

        factory.SimulatedRemoteIpAddress = prev;
    }

    private bool IsIpLocked(string ip)
    {
        using var scope = factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<LoginAttemptTracker>()
            .GetClientIpState(IPAddress.Parse(ip), factory.Clock.UtcNow).IsLocked;
    }

    private static async Task WaitUntilAsync(Func<Task<bool>> cond, TimeSpan timeout)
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

        Assert.Fail("condition not met before deadline");
    }

    [Fact]
    [Trait("PanelLoginLock", "R7UIE2E")]
    public async Task e2e_manager_sees_locked_ip_unlocks_and_ip_can_login_again()
    {
        await S3TestHelpers.ResetAsync(factory);
        const string lockedIp = "203.0.113.140";
        await LockIpAsync(lockedIp);
        Assert.True(IsIpLocked(lockedIp));

        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.80");
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var probeUserRes = await manager.PostAsJsonAsync(
            "/api/operator/users",
            new { username = $"e2e-u-{Guid.NewGuid():N}"[..16], pin = GoodPin, role = "Operator" });
        probeUserRes.EnsureSuccessStatusCode();
        var probeUser = (await probeUserRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("username").GetString()
            ?? throw new InvalidOperationException("username missing");

        var panelCalls = new List<string>();
        // RED (unfixed): wait until client-ips GET is held, release it, THEN arm the
        // Request listener — the GET completes with no observer (forced miss of assert :199).
        var page = await NewPanelPageAsync(manager);
        await PanelLoginLockRequestRaceGate.InstallHoldAsync(page);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html");
        await page.FillAsync("#username", "manager");
        await page.FillAsync("#pin", "1234");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#app:not(.hidden)");
        await PanelLoginLockRequestRaceGate.WaitUntilFirstGetHeldAsync(TimeSpan.FromSeconds(15));
        await PanelLoginLockRequestRaceGate.ReleaseHeldClientIpsGetsAsync();
        // Do not MarkListenerArmed: keep late GETs held so a 30s poll cannot satisfy :199.
        page.Request += (_, req) =>
        {
            if (req.Url.Contains("panel-login-lock", StringComparison.Ordinal))
            {
                panelCalls.Add($"{req.Method} {req.Url}");
            }
        };

        await WaitUntilAsync(
            async () => await page.Locator("#pllIpLocksSection").CountAsync() > 0,
            TimeSpan.FromSeconds(10));
        await WaitUntilAsync(
            async () => await page.Locator($"[data-pll-client-ip='{lockedIp}']").CountAsync() > 0,
            TimeSpan.FromSeconds(10));

        Assert.Contains("قفل‌های IP", await page.Locator("#pllIpLocksTitle").InnerTextAsync());
        Assert.Contains("پایان قفل", await page.InnerTextAsync("#pllLocksContent"));

        string? unlockBody = null;
        page.Request += (_, req) =>
        {
            if (req.Method == "POST" && req.Url.Contains("client-ips/unlock", StringComparison.Ordinal))
            {
                unlockBody = req.PostData;
            }
        };

        await page.Locator($"[data-pll-unlock='{lockedIp}']").ClickAsync();
        await WaitUntilAsync(
            async () => (await page.Locator($"[data-pll-client-ip='{lockedIp}']").CountAsync()) == 0
                || (await page.Locator("#pllLocksContent").InnerTextAsync()).Contains("قفل این دستگاه باز شد.", StringComparison.Ordinal),
            TimeSpan.FromSeconds(10));
        await WaitUntilAsync(() => Task.FromResult(!IsIpLocked(lockedIp)), TimeSpan.FromSeconds(10));

        Assert.False(string.IsNullOrWhiteSpace(unlockBody));
        using (var doc = JsonDocument.Parse(unlockBody!))
        {
            Assert.Equal(lockedIp, doc.RootElement.GetProperty("clientIp").GetString());
        }

        factory.SimulatedRemoteIpAddress = IPAddress.Parse(lockedIp);
        var loginAgain = await factory.CreateClient().PostAsJsonAsync(
            "/api/operator/auth/login",
            new { username = probeUser, pin = GoodPin });
        Assert.Equal(HttpStatusCode.OK, loginAgain.StatusCode);
        Assert.Contains(panelCalls, c => c.Contains("GET", StringComparison.Ordinal) && c.Contains("client-ips", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("PanelLoginLock", "R7UIE2E")]
    public async Task e2e_owner_sees_section_operator_does_not_and_makes_no_panel_login_lock_calls()
    {
        await S3TestHelpers.ResetAsync(factory);
        await LockIpAsync("203.0.113.141");

        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.81");
        var ownerClient = await factory.CreateOperatorClientAsync("owner", "5678");
        var ownerPage = await LoginAsAsync(ownerClient, "owner", "5678");
        await WaitUntilAsync(
            async () => await ownerPage.Locator("#pllIpLocksSection").CountAsync() > 0,
            TimeSpan.FromSeconds(10));
        Assert.Equal(1, await ownerPage.Locator("#pllIpSettingsSection").CountAsync());

        var opCalls = new List<string>();
        var opClient = await factory.CreateOperatorClientAsync();
        var opPage = await NewPanelPageAsync(opClient);
        opPage.Request += (_, req) =>
        {
            if (req.Url.Contains("panel-login-lock", StringComparison.Ordinal))
            {
                opCalls.Add(req.Url);
            }
        };
        await opPage.GotoAsync($"{PanelOrigin}/operator/index.html");
        await opPage.FillAsync("#username", "operator");
        await opPage.FillAsync("#pin", "1111");
        await opPage.ClickAsync("#loginBtn");
        await opPage.WaitForSelectorAsync("#app:not(.hidden)");
        await Task.Delay(300);
        Assert.Equal(0, await opPage.Locator("#pllIpLocksSection").CountAsync());
        Assert.Equal(0, await opPage.Locator("#pllIpSettingsSection").CountAsync());
        Assert.Empty(opCalls);
    }

    [Fact]
    [Trait("PanelLoginLock", "R7UIE2E")]
    public async Task e2e_ip_settings_defaults_and_valid_save_persist()
    {
        await S3TestHelpers.ResetAsync(factory);
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.82");
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var page = await LoginAsAsync(manager, "manager", "1234");
        await WaitUntilAsync(
            async () => await page.Locator("#pllWrongLimit").CountAsync() > 0,
            TimeSpan.FromSeconds(10));
        await WaitUntilAsync(
            async () => (await page.InputValueAsync("#pllWrongLimit")) == "20",
            TimeSpan.FromSeconds(10));
        Assert.Equal("15", await page.InputValueAsync("#pllFailureWindowMinutes"));
        Assert.Equal("15", await page.InputValueAsync("#pllLockMinutes"));

        await page.FillAsync("#pllWrongLimit", "25");
        await page.FillAsync("#pllFailureWindowMinutes", "12");
        await page.FillAsync("#pllLockMinutes", "18");
        await page.ClickAsync("#pllSettingsSaveBtn");
        await WaitUntilAsync(
            async () => (await page.Locator("#pllSettingsSaved").InnerTextAsync())
                .Contains("تنظیم قفل IP ذخیره شد.", StringComparison.Ordinal),
            TimeSpan.FromSeconds(10));

        var get = await manager.GetAsync("/api/operator/panel-login-lock/ip-settings");
        get.EnsureSuccessStatusCode();
        var body = await get.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(25, body.GetProperty("wrongLimit").GetInt32());
        Assert.Equal(12, body.GetProperty("failureWindowMinutes").GetInt32());
        Assert.Equal(18, body.GetProperty("lockMinutes").GetInt32());

        await page.FillAsync("#pllWrongLimit", "0");
        await page.ClickAsync("#pllSettingsSaveBtn");
        await WaitUntilAsync(
            async () => (await page.Locator("#pllWrongLimitErr").InnerTextAsync())
                .Contains("عدد باید از", StringComparison.Ordinal),
            TimeSpan.FromSeconds(10));
        var get2 = await manager.GetAsync("/api/operator/panel-login-lock/ip-settings");
        var body2 = await get2.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(25, body2.GetProperty("wrongLimit").GetInt32());
    }
}
