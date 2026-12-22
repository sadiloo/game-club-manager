using System.Net.Http.Json;
using GameClub.Server.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameClub.Server.Tests;

/// <summary>
/// Playwright E2E for Issue #27 — computed visibility + request counts (OC-4 = A, ADJ-1..ADJ-5).
/// Pre-login AC-1 is proven in jsdom (button's own computed style); Playwright pre-login
/// isVisible is false on base too because #app is hidden (ADJ-1).
/// </summary>
[Collection("server")]
public sealed class VoidRoleVisibilityE2eTests(GameClubWebApplicationFactory factory) : IAsyncLifetime
{
    private const string PanelOrigin = "http://panel.test";
    private readonly HttpClient _api = factory.CreateClientWithKey();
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

    private static async Task WaitUntilAsync(Func<Task<bool>> cond, TimeSpan timeout, string label)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (await cond())
            {
                return;
            }

            await Task.Delay(50);
        }

        Assert.Fail("condition not met: " + label);
    }

    private async Task<(IPage Page, List<string> Errors, List<string> AllRequests, List<string> VoidPosts)> LoginTrackedAsync(
        HttpClient client,
        string username,
        string pin,
        int? pollMs = null)
    {
        var page = await NewPanelPageAsync(client);
        var errors = new List<string>();
        var allRequests = new List<string>();
        var voidPosts = new List<string>();
        page.PageError += (_, msg) => errors.Add("pageerror:" + msg);
        page.Console += (_, msg) =>
        {
            if (msg.Type == "error")
            {
                errors.Add("console:" + msg.Text);
            }
        };
        page.Request += (_, req) =>
        {
            var line = req.Method + " " + req.Url;
            allRequests.Add(line);
            if (req.Method == "POST" && req.Url.Contains("/void", StringComparison.Ordinal))
            {
                voidPosts.Add(line);
            }
        };

        await page.GotoAsync($"{PanelOrigin}/operator/index.html");
        if (pollMs is int ms)
        {
            await page.EvaluateAsync($"window.__operatorPollIntervalMs = {ms};");
        }

        await page.FillAsync("#username", username);
        await page.FillAsync("#pin", pin);
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#app:not(.hidden)");
        return (page, errors, allRequests, voidPosts);
    }

    private static async Task AssertBtnHiddenAsync(IPage page, string label)
    {
        var display = await page.EvalOnSelectorAsync<string>(
            "#voidInvoiceBtn",
            "el => getComputedStyle(el).display");
        var hasHidden = await page.EvalOnSelectorAsync<bool>(
            "#voidInvoiceBtn",
            "el => el.classList.contains('hidden')");
        Assert.True(hasHidden, label + ": expected class hidden");
        Assert.Equal("none", display);
        Assert.False(await page.Locator("#voidInvoiceBtn").IsVisibleAsync(), label + ": Playwright IsVisible must be false");
    }

    private static async Task AssertBtnVisibleAsync(IPage page, string label)
    {
        var display = await page.EvalOnSelectorAsync<string>(
            "#voidInvoiceBtn",
            "el => getComputedStyle(el).display");
        var hasHidden = await page.EvalOnSelectorAsync<bool>(
            "#voidInvoiceBtn",
            "el => el.classList.contains('hidden')");
        Assert.False(hasHidden, label + ": expected no hidden class");
        Assert.NotEqual("none", display);
        Assert.True(await page.Locator("#voidInvoiceBtn").IsVisibleAsync(), label + ": Playwright IsVisible must be true");
    }

    /// <summary>
    /// ADJ-4: ignore pre-existing SignalR/WebSocket/EventSource noise that also fires on base
    /// (hub cannot upgrade through the HttpClient fulfill route). Fail on any other console/pageerror.
    /// </summary>
    private static void AssertNoNewConsoleErrors(IReadOnlyList<string> errors, string label)
    {
        static bool IsKnownHubNoise(string e) =>
            e.Contains("WebSocket", StringComparison.OrdinalIgnoreCase)
            || e.Contains("EventSource", StringComparison.OrdinalIgnoreCase)
            || e.Contains("/hubs/operator", StringComparison.OrdinalIgnoreCase)
            || e.Contains("Failed to start the connection", StringComparison.OrdinalIgnoreCase)
            || e.Contains("Failed to complete negotiation", StringComparison.OrdinalIgnoreCase);

        var unexpected = errors.Where(e => !IsKnownHubNoise(e)).ToList();
        Assert.True(
            unexpected.Count == 0,
            label + ": unexpected console/pageerror: " + string.Join(" | ", unexpected));
    }

    [Fact]
    public async Task e2e_operator_void_hidden_non_actionable_zero_void_posts()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");

        await S3TestHelpers.RegisterConsole(_api, manager, "PS5-V", 1);
        factory.Clock.SetTehran(2026, 6, 2, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PS5-V", 1);
        factory.Clock.SetTehran(2026, 6, 2, 15, 0);
        (await manager.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null)).EnsureSuccessStatusCode();
        await S3TestHelpers.ConfirmCashAsync(manager, sessionId, 110_000);
        using (var scope = factory.Services.CreateScope())
        {
            var number = await scope.ServiceProvider.GetRequiredService<AppDbContext>()
                .Invoices.Select(i => i.Number).SingleAsync();

            var (page, errors, allRequests, voidPosts) = await LoginTrackedAsync(op, "operator", "1111", pollMs: 200);

            await AssertBtnHiddenAsync(page, "AC-2 E2E Operator after login");
            Assert.Equal("باطل (مدیر)", await page.Locator("#voidInvoiceBtn").InnerTextAsync());

            // ADJ-2: never force:true — hidden control is not actionable.
            try
            {
                await page.Locator("#voidInvoiceBtn").ClickAsync(new LocatorClickOptions { Timeout = 1500 });
                Assert.Fail("AC-3 E2E: click on hidden void must not succeed");
            }
            catch (TimeoutException)
            {
                // expected — not actionable
            }
            catch (PlaywrightException)
            {
                // expected — not actionable
            }

            Assert.Equal(0, await page.Locator(".cp-panel:not(.hidden)").CountAsync());
            Assert.Empty(voidPosts);

            var reqBeforeLoad = allRequests.Count;
            await page.FillAsync("#invoiceNumber", number.ToString());
            await page.ClickAsync("#loadInvoiceBtn");
            await WaitUntilAsync(
                async () => (await page.Locator("#invoiceDetail").InnerTextAsync()).Length > 0,
                TimeSpan.FromSeconds(10),
                "invoice detail loaded");
            await AssertBtnHiddenAsync(page, "AC-2 E2E Operator after loadInvoice");
            Assert.Empty(voidPosts);
            Assert.DoesNotContain(
                allRequests.Skip(reqBeforeLoad),
                r => r.Contains("/void", StringComparison.Ordinal));

            // ADJ-5: wait for shortened poll tick, then re-assert hidden.
            var reqBeforePoll = allRequests.Count;
            await WaitUntilAsync(
                async () =>
                {
                    await Task.Yield();
                    return allRequests.Count > reqBeforePoll;
                },
                TimeSpan.FromSeconds(5),
                "poll fired (request count grew)");
            await AssertBtnHiddenAsync(page, "AC-2 E2E Operator after poll");
            Assert.Empty(voidPosts);
            AssertNoNewConsoleErrors(errors, "AC-14 E2E Operator");
        }
    }

    [Fact]
    public async Task e2e_manager_and_owner_void_visible_reload_hides()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var (mgrPage, mgrErrors, _, mgrVoids) = await LoginTrackedAsync(manager, "manager", "1234");
        await AssertBtnVisibleAsync(mgrPage, "AC-4 E2E Manager");
        Assert.Equal("باطل (مدیر)", await mgrPage.Locator("#voidInvoiceBtn").InnerTextAsync());
        Assert.Empty(mgrVoids);
        AssertNoNewConsoleErrors(mgrErrors, "AC-14 E2E Manager");

        // AC-6 / AC-7: reload → login screen → void own computed style is none + hidden class.
        await mgrPage.ReloadAsync();
        await mgrPage.WaitForSelectorAsync("#login:not(.hidden)");
        var displayAfterReload = await mgrPage.EvalOnSelectorAsync<string>(
            "#voidInvoiceBtn",
            "el => getComputedStyle(el).display");
        var hasHiddenAfterReload = await mgrPage.EvalOnSelectorAsync<bool>(
            "#voidInvoiceBtn",
            "el => el.classList.contains('hidden')");
        Assert.True(hasHiddenAfterReload, "AC-7 E2E reload: class hidden");
        Assert.Equal("none", displayAfterReload);
        await mgrPage.CloseAsync();

        // Re-login as Operator → hidden (AC-6).
        var op = await factory.CreateOperatorClientAsync();
        var (opPage, opErrors, _, opVoids) = await LoginTrackedAsync(op, "operator", "1111");
        await AssertBtnHiddenAsync(opPage, "AC-6 E2E Operator after Manager session");
        Assert.Empty(opVoids);
        AssertNoNewConsoleErrors(opErrors, "AC-14 E2E Operator after Manager");
        await opPage.CloseAsync();

        var owner = await factory.CreateOperatorClientAsync("owner", "5678");
        var (ownPage, ownErrors, _, _) = await LoginTrackedAsync(owner, "owner", "5678");
        await AssertBtnVisibleAsync(ownPage, "AC-5 E2E Owner");
        Assert.Equal("باطل (مدیر)", await ownPage.Locator("#voidInvoiceBtn").InnerTextAsync());
        AssertNoNewConsoleErrors(ownErrors, "AC-14 E2E Owner");
    }
}
