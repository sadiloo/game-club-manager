using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Playwright;

namespace GameClub.Server.Tests;

/// <summary>Chromium proof for S51-05 C9: F3 pick→form single-entry history (U5/U6), busy+Back, layout.</summary>
[Collection("server")]
public sealed class S51_05_WalletFormsHistoryE2eTests(GameClubWebApplicationFactory factory) : IAsyncLifetime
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

    private async Task<IPage> NewPanelPageAsync(HttpClient client, int width)
    {
        var context = await _browser!.NewContextAsync(new BrowserNewContextOptions
        {
            ViewportSize = new ViewportSize { Width = width, Height = 800 },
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

    private async Task<IPage> SetupCorrectablePageAsync(int width, string station)
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await LoginClientAsync("manager", "1234");
        var op = await LoginClientAsync("operator", "1111");
        await S3TestHelpers.EnableShiftsAsync(mgr, true);
        await S3TestHelpers.OpenShiftAsync(op, 0);
        (await mgr.PutAsJsonAsync("/api/operator/members/settings/operator-gift-cap",
            new { maxToman = 500_000L, maxPercent = 100 })).EnsureSuccessStatusCode();
        await S3TestHelpers.RegisterConsole(_api, op, station, 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, station, 1);
        var tag = Guid.NewGuid().ToString("N")[..7];
        var created = await op.PostAsJsonAsync("/api/operator/customers", new
        {
            name = "s5105-hist",
            mobile = "0914" + tag,
            linkSessionId = sessionId,
        });
        created.EnsureSuccessStatusCode();
        var customerId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        (await op.PostAsJsonAsync($"/api/operator/members/customers/{customerId}/wallet/top-up",
            new { method = "Cash", amountToman = 100_000L, giftToman = 0L, commandId = Guid.NewGuid() }))
            .EnsureSuccessStatusCode();

        var page = await NewPanelPageAsync(op, width);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html");
        await page.FillAsync("#username", "operator");
        await page.FillAsync("#pin", "1111");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#grid .tile");
        await page.EvaluateAsync("() => refreshGrid()");
        await page.ClickAsync($".tile[data-station-id='{station}']");
        await page.WaitForSelectorAsync("#walletCorrectBtn:not([disabled])");
        return page;
    }

    private async Task<HttpClient> LoginClientAsync(string username, string pin)
    {
        var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/operator/auth/login", new { username, pin });
        login.EnsureSuccessStatusCode();
        return client;
    }

    private static async Task PushPreMarkerAsync(IPage page)
    {
        await page.EvaluateAsync(
            "() => history.pushState({marker:'pre'}, '', '/operator/index.html?dead=' + Date.now())");
    }

    private static async Task OpenPickAsync(IPage page)
    {
        await page.ClickAsync("#walletCorrectBtn");
        await page.WaitForSelectorAsync(".cp-panel:not(.hidden) .cp-pick-row");
    }

    private static async Task OpenStep2Async(IPage page)
    {
        await OpenPickAsync(page);
        await page.ClickAsync(".cp-panel .cp-pick-row");
        await page.WaitForSelectorAsync(".cp-panel:not(.hidden) [data-cp='back']");
    }

    private static Task<bool> PanelVisibleAsync(IPage page) =>
        page.EvaluateAsync<bool>("() => !!document.querySelector('.cp-panel:not(.hidden)')");

    private static Task WaitClosedAsync(IPage page) =>
        page.WaitForFunctionAsync("() => !document.querySelector('.cp-panel:not(.hidden)')");

    private static async Task AssertOnOperatorAsync(IPage page)
    {
        var path = await page.EvaluateAsync<string>("() => location.pathname");
        Assert.Contains("/operator", path, StringComparison.Ordinal);
    }

    private static async Task AssertStateHasNoLayerAsync(IPage page)
    {
        Assert.DoesNotContain(
            "cpLayer",
            await page.EvaluateAsync<string>("() => JSON.stringify(history.state || {})") ?? "");
    }

    /// <summary>After close the current entry must be the pre-open marker; one Back must leave it (no dead entry).</summary>
    private static async Task AssertNoDeadEntryAsync(IPage page, string how)
    {
        await WaitClosedAsync(page);
        await page.WaitForTimeoutAsync(300);
        await AssertStateHasNoLayerAsync(page);
        Assert.Equal("pre", await page.EvaluateAsync<string>("() => (history.state && history.state.marker) || ''"));
        Assert.True(
            await page.EvaluateAsync<bool>("() => location.search.includes('dead=')"),
            $"{how}: current entry is the pre-open marker");
        await page.EvaluateAsync("() => history.back()");
        await page.WaitForFunctionAsync("() => !location.search.includes('dead=')", null, new() { Timeout = 3000 });
        Assert.False(await PanelVisibleAsync(page));
        await AssertOnOperatorAsync(page);
    }

    private static async Task CloseByAsync(IPage page, string how)
    {
        switch (how)
        {
            case "esc":
                await page.Keyboard.PressAsync("Escape");
                break;
            case "scrim":
                await page.Locator(".cp-scrim").ClickAsync(new() { Position = new Position { X = 5, Y = 5 } });
                break;
            case "close":
                await page.ClickAsync("[data-cp='close']");
                break;
            default:
                await page.ClickAsync("[data-cp='cancel']");
                break;
        }
    }

    [Fact]
    public async Task e2e_s51_05_f3_step1_open_pushes_one_entry_and_browser_back_closes()
    {
        var page = await SetupCorrectablePageAsync(390, "S5105-A");
        await page.EvaluateAsync("() => history.pushState({marker:'pre'}, '', location.href)");
        var len0 = await page.EvaluateAsync<int>("() => history.length");
        await OpenPickAsync(page);
        Assert.Equal(len0 + 1, await page.EvaluateAsync<int>("() => history.length"));
        await page.GoBackAsync();
        await WaitClosedAsync(page);
        await AssertOnOperatorAsync(page);
        Assert.Equal("pre", await page.EvaluateAsync<string>("() => (history.state && history.state.marker) || ''"));
    }

    [Fact]
    public async Task e2e_s51_05_f3_step2_inlayer_back_returns_to_pick_without_history_change()
    {
        var page = await SetupCorrectablePageAsync(390, "S5105-B");
        await PushPreMarkerAsync(page);
        await OpenPickAsync(page);
        var lenPick = await page.EvaluateAsync<int>("() => history.length");
        await page.ClickAsync(".cp-panel .cp-pick-row");
        await page.WaitForSelectorAsync(".cp-panel:not(.hidden) [data-cp='back']");
        // M-HIST-SECOND-PUSH
        Assert.Equal(lenPick, await page.EvaluateAsync<int>("() => history.length"));
        Assert.Equal("برگشت", await page.GetAttributeAsync("[data-cp='back']", "aria-label"));
        // FU-2: install once per page before in-layer Back (ADJ-4: orig.apply(history, arguments))
        await page.EvaluateAsync("""
            () => {
              if (window.__cpHistCountersInstalled) return;
              window.__cpHistCountersInstalled = true;
              window.__cpPop = 0;
              window.__cpPush = 0;
              window.addEventListener('popstate', () => { window.__cpPop++; });
              const orig = history.pushState;
              history.pushState = function () {
                window.__cpPush++;
                return orig.apply(history, arguments);
              };
            }
            """);
        await page.ClickAsync("[data-cp='back']");
        await page.WaitForSelectorAsync(".cp-panel:not(.hidden) .cp-pick-row");
        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.__cpPop"));
        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.__cpPush"));
        Assert.False(await page.Locator("[data-cp='back']").IsVisibleAsync());
        Assert.Equal(lenPick, await page.EvaluateAsync<int>("() => history.length"));
        await AssertOnOperatorAsync(page);
        Assert.Contains("dead=", await page.EvaluateAsync<string>("() => location.search"), StringComparison.Ordinal);
        // still exactly one layer entry: cancel leaves zero dead entries
        await page.ClickAsync("[data-cp='cancel']");
        await AssertNoDeadEntryAsync(page, "back-then-cancel");
    }

    [Fact]
    public async Task e2e_s51_05_f3_step2_browser_back_returns_to_pick_and_stays_on_operator()
    {
        var page = await SetupCorrectablePageAsync(390, "S5105-C");
        await PushPreMarkerAsync(page);
        await OpenStep2Async(page);
        var lenStep2 = await page.EvaluateAsync<int>("() => history.length");
        await page.GoBackAsync();
        await page.WaitForSelectorAsync(".cp-panel:not(.hidden) .cp-pick-row");
        // M-HIST-BACK-LEAVE / U5: still on /operator/, layer on pick, single entry re-pushed
        await AssertOnOperatorAsync(page);
        Assert.Contains("dead=", await page.EvaluateAsync<string>("() => location.search"), StringComparison.Ordinal);
        Assert.False(await page.Locator("[data-cp='back']").IsVisibleAsync());
        Assert.Equal(lenStep2, await page.EvaluateAsync<int>("() => history.length"));
        Assert.Contains("cpLayer", await page.EvaluateAsync<string>("() => JSON.stringify(history.state || {})") ?? "");
        // second browser Back (Step 1) closes as cancel and lands on the pre marker
        await page.GoBackAsync();
        await WaitClosedAsync(page);
        await page.WaitForTimeoutAsync(200);
        await AssertOnOperatorAsync(page);
        Assert.Equal("pre", await page.EvaluateAsync<string>("() => (history.state && history.state.marker) || ''"));
        await AssertNoDeadEntryAsync(page, "browser-back-twice");
    }

    [Theory]
    [InlineData(390)]
    [InlineData(600)]
    public async Task e2e_s51_05_f3_exit_paths_from_step1_and_step2_leave_zero_dead_entries(int width)
    {
        var page = await SetupCorrectablePageAsync(width, "S5105-D" + width);
        foreach (var step in new[] { 1, 2 })
        {
            foreach (var how in new[] { "esc", "scrim", "close", "cancel" })
            {
                await PushPreMarkerAsync(page);
                if (step == 1)
                {
                    await OpenPickAsync(page);
                }
                else
                {
                    await OpenStep2Async(page);
                }

                await CloseByAsync(page, how);
                await AssertNoDeadEntryAsync(page, $"step{step}-{how}-{width}");
                Assert.Empty(await page.Locator("[data-cp='primary']").AllAsync());
            }
        }
    }

    [Theory]
    [InlineData(390)]
    [InlineData(600)]
    public async Task e2e_s51_05_f3_success_from_step2_leaves_zero_dead_entries(int width)
    {
        var page = await SetupCorrectablePageAsync(width, "S5105-E" + width);
        await PushPreMarkerAsync(page);
        await OpenStep2Async(page);
        await page.FillAsync(".cp-panel [data-cp-field='newAmountToman'] input", "90000");
        await page.FillAsync(".cp-panel [data-cp-field='description'] textarea", "s51-05 e2e");
        var correct = page.WaitForResponseAsync(r =>
            r.Request.Method == "POST" && r.Url.Contains("/correct", StringComparison.Ordinal));
        await page.ClickAsync(".cp-panel [data-cp='primary']");
        var res = await correct;
        Assert.True(res.Ok, await res.TextAsync());
        await page.WaitForSelectorAsync(".cp-toast");
        Assert.Equal("اصلاح ثبت شد.", await page.Locator(".cp-toast").InnerTextAsync());
        await AssertNoDeadEntryAsync(page, "success-" + width);
    }

    [Fact]
    public async Task e2e_s51_05_f3_step2_busy_back_does_not_close_and_leaves_no_dead_entry()
    {
        var page = await SetupCorrectablePageAsync(390, "S5105-F");
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var arrived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await page.RouteAsync(
            url => url.Contains("/wallet/top-ups/", StringComparison.Ordinal)
                && url.Contains("/correct", StringComparison.Ordinal),
            async route =>
            {
                arrived.TrySetResult();
                await gate.Task;
                await route.FallbackAsync();
            });
        await PushPreMarkerAsync(page);
        await OpenStep2Async(page);
        await page.FillAsync(".cp-panel [data-cp-field='newAmountToman'] input", "90000");
        await page.FillAsync(".cp-panel [data-cp-field='description'] textarea", "busy back");
        await page.ClickAsync(".cp-panel [data-cp='primary']");
        await arrived.Task;
        Assert.True(await page.Locator("[data-cp='back']").IsDisabledAsync(), "Back disabled while busy");
        Assert.True(await page.Locator("[data-cp='cancel']").IsDisabledAsync());
        Assert.True(await page.Locator("[data-cp='close']").IsDisabledAsync());

        await page.GoBackAsync();
        await page.WaitForTimeoutAsync(300);
        // M-BUSY-BACK-CLOSE
        Assert.True(await PanelVisibleAsync(page), "busy Back keeps layer open");
        Assert.True(await page.Locator("[data-cp='back']").IsVisibleAsync(), "still Step 2");
        Assert.Equal(0, await page.Locator(".cp-pick-row").CountAsync());
        await AssertOnOperatorAsync(page);
        Assert.Contains("dead=", await page.EvaluateAsync<string>("() => location.search"), StringComparison.Ordinal);

        var correct = page.WaitForResponseAsync(r =>
            r.Request.Method == "POST" && r.Url.Contains("/correct", StringComparison.Ordinal));
        gate.SetResult();
        var res = await correct;
        Assert.True(res.Ok, await res.TextAsync());
        await AssertNoDeadEntryAsync(page, "busy-back-then-success");
    }

    [Fact]
    public async Task e2e_s51_05_f3_layout_390_no_overflow_and_600_dialog()
    {
        var phone = await SetupCorrectablePageAsync(390, "S5105-G");
        await OpenPickAsync(phone);
        await AssertNoHorizontalOverflowAsync(phone);
        var sheet = await phone.Locator(".cp-panel:not(.hidden)").BoundingBoxAsync();
        Assert.NotNull(sheet);
        Assert.True(sheet!.Y + sheet.Height >= 780, "bottom sheet at 390");
        await phone.ClickAsync(".cp-panel .cp-pick-row");
        await phone.WaitForSelectorAsync("[data-cp='back']");
        await phone.FillAsync(".cp-panel [data-cp-field='description'] textarea", new string('آ', 200));
        await phone.FillAsync(".cp-panel [data-cp-field='newAmountToman'] input", "999999999999999");
        await AssertNoHorizontalOverflowAsync(phone);

        var desk = await SetupCorrectablePageAsync(600, "S5105-H");
        await OpenStep2Async(desk);
        var dialog = await desk.Locator(".cp-panel:not(.hidden)").BoundingBoxAsync();
        Assert.NotNull(dialog);
        Assert.True(dialog!.Width < 560 && dialog.X > 10 && dialog.Y > 40, "dialog at >=600");
        await AssertNoHorizontalOverflowAsync(desk);
    }

    private static async Task AssertNoHorizontalOverflowAsync(IPage page)
    {
        var scrollWidth = await page.EvaluateAsync<int>("() => document.documentElement.scrollWidth");
        var inner = await page.EvaluateAsync<int>("() => window.innerWidth");
        Assert.True(scrollWidth <= inner + 1, $"overflow scrollWidth={scrollWidth} inner={inner}");
        var panel = await page.Locator(".cp-panel:not(.hidden)").BoundingBoxAsync();
        Assert.NotNull(panel);
        Assert.True(panel!.X >= -1 && panel.X + panel.Width <= inner + 1, "panel inside viewport");
        var panelOverflow = await page.EvaluateAsync<bool>(
            "() => { const p = document.querySelector('.cp-panel:not(.hidden)'); return p.scrollWidth > p.clientWidth + 1; }");
        Assert.False(panelOverflow, "panel has no inner horizontal overflow");
    }
}
