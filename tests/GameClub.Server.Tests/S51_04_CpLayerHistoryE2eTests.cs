using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Playwright;

namespace GameClub.Server.Tests;

/// <summary>Chromium proof for S51-04 C1 layout + C9 history (B1–B3) + toast position.</summary>
[Collection("server")]
public sealed class S51_04_CpLayerHistoryE2eTests(GameClubWebApplicationFactory factory) : IAsyncLifetime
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

    private async Task<IPage> LoginAsync(int width)
    {
        var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/operator/auth/login", new { username = "operator", pin = "1111" });
        login.EnsureSuccessStatusCode();
        var page = await NewPanelPageAsync(client, width);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html");
        await page.FillAsync("#username", "operator");
        await page.FillAsync("#pin", "1111");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#grid .tile");
        return page;
    }

    private static async Task OpenConfirmAsync(IPage page, string title = "تاریخچه")
    {
        await page.EvaluateAsync(
            @"async (title) => {
                window.__cpHistPromise = cpConfirm({
                  title,
                  body: 'بدنه',
                  confirmLabel: 'تأیید',
                  cancelLabel: 'انصراف',
                  tone: 'danger',
                });
              }",
            title);
        await page.WaitForSelectorAsync(".cp-panel:not(.hidden)");
    }

    [Fact]
    public async Task e2e_s51_04_breakpoint_sheet_at_599_dialog_at_600()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page599 = await LoginAsync(599);
        await OpenConfirmAsync(page599, "bp599");
        var box599 = await page599.Locator(".cp-panel:not(.hidden)").BoundingBoxAsync();
        Assert.NotNull(box599);
        Assert.True(box599!.Y + box599.Height >= 780, "sheet bottom-anchored at 599");
        Assert.True(box599.Width >= 580, "sheet nearly full width");

        var page600 = await LoginAsync(600);
        await OpenConfirmAsync(page600, "bp600");
        var box600 = await page600.Locator(".cp-panel:not(.hidden)").BoundingBoxAsync();
        Assert.NotNull(box600);
        Assert.True(box600!.Width < 560, $"dialog width {box600.Width} < viewport");
        Assert.True(box600.X > 10, "dialog not flush left");
        Assert.True(box600.Y > 40, "dialog not bottom sheet");
    }

    [Fact]
    public async Task e2e_s51_04_history_back_close_and_forward_no_reopen()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await LoginAsync(390);
        await page.EvaluateAsync("() => history.pushState({marker:'pre'}, '', location.href)");
        var len0 = await page.EvaluateAsync<int>("() => history.length");
        await OpenConfirmAsync(page);
        var len1 = await page.EvaluateAsync<int>("() => history.length");
        Assert.Equal(len0 + 1, len1);

        await page.GoBackAsync();
        await page.WaitForFunctionAsync("() => !document.querySelector('.cp-panel:not(.hidden)')");
        var path = await page.EvaluateAsync<string>("() => location.pathname");
        Assert.Contains("/operator", path, StringComparison.Ordinal);
        // M-HIST-BACK-LEAVE: after single Back-close, history.state.marker === 'pre'
        var marker = await page.EvaluateAsync<string>("() => (history.state && history.state.marker) || ''");
        Assert.Equal("pre", marker);

        await page.GoForwardAsync();
        await page.WaitForTimeoutAsync(200);
        Assert.False(await page.IsVisibleAsync(".cp-panel:not(.hidden)"));
        path = await page.EvaluateAsync<string>("() => location.pathname");
        Assert.Contains("/operator", path, StringComparison.Ordinal);

        // Back should not be a dead no-op: leave to pre marker or stay clean
        await page.GoBackAsync();
        await page.WaitForTimeoutAsync(100);
        Assert.False(await page.IsVisibleAsync(".cp-panel:not(.hidden)"));
    }

    [Fact]
    public async Task e2e_s51_04_history_button_close_then_back_no_dead_entry()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await LoginAsync(390);
        // Two prior entries so cancel-drop + immediate Back can land on a distinct URL/hash
        await page.EvaluateAsync("() => history.pushState({marker:'base'}, '', location.pathname + '#base')");
        await page.EvaluateAsync("() => history.pushState({marker:'pre'}, '', location.pathname + '#pre')");
        var lenPre = await page.EvaluateAsync<int>("() => history.length");
        await OpenConfirmAsync(page);
        var lenOpen = await page.EvaluateAsync<int>("() => history.length");
        Assert.Equal(lenPre + 1, lenOpen);
        // M-HIST-FLAG-RACE: cancel + history.back() in the same turn (no 250 ms sleep)
        await page.EvaluateAsync(
            @"() => {
                document.querySelector('[data-cp=cancel]').click();
                history.back();
              }");
        await page.WaitForFunctionAsync("() => !document.querySelector('.cp-panel:not(.hidden)')");
        await page.WaitForFunctionAsync(
            "() => location.hash === '#base' || (history.state && history.state.marker === 'base')");
        Assert.False(await page.IsVisibleAsync(".cp-panel:not(.hidden)"));
        var path = await page.EvaluateAsync<string>("() => location.pathname");
        Assert.Contains("/operator", path, StringComparison.Ordinal);
        Assert.Equal("#base", await page.EvaluateAsync<string>("() => location.hash"));
        Assert.DoesNotContain("cpLayer", await page.EvaluateAsync<string>("() => JSON.stringify(history.state || {})") ?? "");
        Assert.True(lenOpen == lenPre + 1, $"open should push exactly one entry lenOpen={lenOpen} lenPre={lenPre}");
    }

    [Fact]
    public async Task e2e_s51_04_history_queue_handoff()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await LoginAsync(390);
        await page.EvaluateAsync("() => history.pushState({marker:'pre'}, '', location.href)");
        await page.EvaluateAsync(
            @"() => {
                window.__p1 = cpConfirm({ title: 'first', confirmLabel: 'a', cancelLabel: 'انصراف', tone: 'danger' });
                window.__p2 = cpAlert({ title: 'queued', tone: 'info', okLabel: 'بستن', body: 'q' });
              }");
        await page.WaitForSelectorAsync(".cp-panel:not(.hidden) .cp-title");
        Assert.Equal("first", await page.Locator(".cp-title").InnerTextAsync());
        await page.ClickAsync("[data-cp='cancel']");
        await page.WaitForFunctionAsync(
            "() => document.querySelector('.cp-title') && document.querySelector('.cp-title').textContent === 'queued'");
        Assert.True(await page.IsVisibleAsync(".cp-panel:not(.hidden)"));
        await page.GoBackAsync();
        await page.WaitForFunctionAsync("() => !document.querySelector('.cp-panel:not(.hidden)')");
        var path = await page.EvaluateAsync<string>("() => location.pathname");
        Assert.Contains("/operator", path, StringComparison.Ordinal);
    }

    [Fact]
    public async Task e2e_s51_04_history_busy_back_repushes()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await LoginAsync(390);
        await page.EvaluateAsync("() => history.pushState({marker:'pre'}, '', location.href)");
        await page.EvaluateAsync(
            @"() => {
                let rejectGate;
                window.__gate = new Promise((_, rej) => { rejectGate = rej; });
                window.__failBusy = () => rejectGate(new Error('خطای آزمایشی'));
                window.__busyP = cpConfirm({
                  title: 'busy',
                  confirmLabel: 'go',
                  cancelLabel: 'انصراف',
                  onConfirm: () => window.__gate,
                });
              }");
        await page.WaitForSelectorAsync(".cp-panel:not(.hidden)");
        await page.ClickAsync("[data-cp='primary']");
        await page.WaitForFunctionAsync(
            "() => document.querySelector('[data-cp=primary]')?.getAttribute('aria-busy') === 'true'");
        await page.GoBackAsync();
        await page.WaitForTimeoutAsync(200);
        Assert.True(await page.IsVisibleAsync(".cp-panel:not(.hidden)"), "busy Back keeps layer open");
        var path = await page.EvaluateAsync<string>("() => location.pathname");
        Assert.Contains("/operator", path, StringComparison.Ordinal);
        // M-HIST-BUSY-BACK: release with error (layer stays open), then Back closes as cancel
        await page.EvaluateAsync("() => window.__failBusy()");
        await page.WaitForFunctionAsync(
            "() => document.querySelector('[data-cp=server-error]') && document.querySelector('[data-cp=primary]')?.getAttribute('aria-busy') !== 'true'");
        Assert.True(await page.IsVisibleAsync(".cp-panel:not(.hidden)"), "layer open after error");
        await page.GoBackAsync();
        await page.WaitForFunctionAsync("() => !document.querySelector('.cp-panel:not(.hidden)')");
        path = await page.EvaluateAsync<string>("() => location.pathname");
        Assert.Contains("/operator", path, StringComparison.Ordinal);
        // Re-push during busy means this Back lands on the pre marker (deleting pushLayerHistory fails this)
        Assert.Equal("pre", await page.EvaluateAsync<string>("() => (history.state && history.state.marker) || ''"));
        var resolved = await page.EvaluateAsync<bool?>("() => window.__busyP");
        Assert.False(resolved, "Back after error closes as cancel (false)");
    }

    [Fact]
    public async Task e2e_s51_04_overflow_and_rtl_and_toast_phone()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await LoginAsync(390);
        var longName = new string('آ', 80) + "STATION";
        await page.EvaluateAsync(
            @"(name) => {
                window.__overflowP = cpConfirm({
                  title: 'خروج اجباری \u2068' + name + '\u2069؟',
                  body: 'جلسهٔ این ایستگاه همین حالا متوقف می‌شود.',
                  confirmLabel: 'خروج اجباری',
                  cancelLabel: 'انصراف',
                  tone: 'danger',
                });
              }",
            longName);
        await page.WaitForSelectorAsync(".cp-panel:not(.hidden)");
        var scrollWidth = await page.EvaluateAsync<int>("() => document.documentElement.scrollWidth");
        var inner = await page.EvaluateAsync<int>("() => window.innerWidth");
        Assert.True(scrollWidth <= inner + 1, $"overflow scrollWidth={scrollWidth} inner={inner}");

        // M-OVERFLOW-390: panel fits viewport
        var panelBox = await page.Locator(".cp-panel:not(.hidden)").BoundingBoxAsync();
        Assert.NotNull(panelBox);
        Assert.True(panelBox!.Width <= inner + 1, $"panel width {panelBox.Width} <= inner {inner}");
        Assert.True(panelBox.X >= -1, $"panel X {panelBox.X} >= -1");
        var titleBox = await page.Locator(".cp-title").BoundingBoxAsync();
        Assert.NotNull(titleBox);
        Assert.True(titleBox!.Width <= panelBox.Width + 1,
            $"M-OVERFLOW-390 title width {titleBox.Width} <= panel {panelBox.Width}");

        var closeBox = await page.Locator("[data-cp='close']").BoundingBoxAsync();
        Assert.NotNull(closeBox);
        // AC-2: title entirely to the right of × under RTL + row-reverse
        Assert.True(titleBox.X >= closeBox!.X + closeBox.Width - 1,
            $"AC-2 title left of close titleX={titleBox.X} closeR={closeBox.X + closeBox.Width}");
        Assert.True(titleBox.X + titleBox.Width > closeBox.X + closeBox.Width,
            $"AC-2 title right edge > close right edge titleR={titleBox.X + titleBox.Width} closeR={closeBox.X + closeBox.Width}");

        var primaryBox = await page.Locator("[data-cp='primary']").BoundingBoxAsync();
        var cancelBox = await page.Locator("[data-cp='cancel']").BoundingBoxAsync();
        Assert.NotNull(primaryBox);
        Assert.NotNull(cancelBox);
        // RTL phone: primary on inline-start (right) — right edge to the right of انصراف
        Assert.True(primaryBox!.X + primaryBox.Width > cancelBox!.X + cancelBox.Width - 2,
            $"RTL primary on start side primaryR={primaryBox.X + primaryBox.Width} cancelR={cancelBox.X + cancelBox.Width}");

        await page.ClickAsync("[data-cp='cancel']");
        await page.WaitForFunctionAsync("() => !document.querySelector('.cp-panel:not(.hidden)')");
        await page.EvaluateAsync("() => { cpToast({ tone: 'info', text: 'toast-test' }); }");
        await page.WaitForSelectorAsync(".cp-toast");
        var toastBox = await page.Locator(".cp-toast").BoundingBoxAsync();
        Assert.NotNull(toastBox);
        Assert.True(toastBox!.Y > 500, "toast near bottom");
        Assert.True(toastBox.X < 40, "phone toast left inset ~16");
    }

    [Fact]
    public async Task e2e_s51_04_history_during_drop_handoff()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await LoginAsync(390);
        await page.EvaluateAsync("() => history.pushState({marker:'pre'}, '', location.href)");
        await page.EvaluateAsync(
            @"() => {
                window.__firstP = cpConfirm({
                  title: 'first-drop',
                  confirmLabel: 'a',
                  cancelLabel: 'انصراف',
                  tone: 'danger',
                });
              }");
        await page.WaitForSelectorAsync(".cp-panel:not(.hidden) .cp-title");
        Assert.Equal("first-drop", await page.Locator(".cp-title").InnerTextAsync());

        // One evaluate turn: cancel + immediate cpAlert; ADJ-1 sync probe before return
        var probe = await page.EvaluateAsync<JsonElement>(
            @"() => {
                const cancel = document.querySelector('[data-cp=cancel]');
                cancel.click();
                window.__duringP = cpAlert({
                  title: 'during-drop',
                  tone: 'info',
                  okLabel: 'بستن',
                  body: 'q',
                });
                const panel = document.querySelector('.cp-panel:not(.hidden)');
                const title = document.querySelector('.cp-title');
                return {
                  panelVisible: !!panel,
                  titleText: title ? title.textContent : null,
                };
              }");
        Assert.False(probe.GetProperty("panelVisible").GetBoolean(),
            "ADJ-1 sync: no panel visible right after cpAlert (queued during pendingDrop)");
        Assert.NotEqual("during-drop", probe.GetProperty("titleText").GetString() ?? "");

        await page.WaitForFunctionAsync(
            "() => document.querySelector('.cp-title') && document.querySelector('.cp-title').textContent === 'during-drop'");
        Assert.True(await page.IsVisibleAsync(".cp-panel:not(.hidden)"));
        var ownsEntry = await page.EvaluateAsync<bool>(
            "() => !!(history.state && history.state.cpLayer)");
        Assert.True(ownsEntry, "AC-4 during-drop owns exactly one history entry while open");

        var firstResolved = await page.EvaluateAsync<bool?>("() => window.__firstP");
        Assert.False(firstResolved, "AC-4 first confirm resolves false");

        await page.GoBackAsync();
        await page.WaitForFunctionAsync("() => !document.querySelector('.cp-panel:not(.hidden)')");
        Assert.Equal("pre", await page.EvaluateAsync<string>("() => (history.state && history.state.marker) || ''"));
        var tokenLeft = await page.EvaluateAsync<string>("() => JSON.stringify(history.state || {})") ?? "";
        Assert.DoesNotContain("cpLayer", tokenLeft);
        var path = await page.EvaluateAsync<string>("() => location.pathname");
        Assert.Contains("/operator", path, StringComparison.Ordinal);
    }

    [Fact]
    public async Task e2e_s51_04_toast_desktop_bottom_right()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await LoginAsync(600);
        await page.EvaluateAsync("() => { cpToast({ tone: 'info', text: 'desktop-toast' }); }");
        await page.WaitForSelectorAsync(".cp-toast");
        var toastBox = await page.Locator(".cp-toast").BoundingBoxAsync();
        Assert.NotNull(toastBox);
        var inner = await page.EvaluateAsync<int>("() => window.innerWidth");
        Assert.True(toastBox!.Y > 500, "M-TOAST-POSITION desktop near bottom");
        Assert.True(toastBox.X + toastBox.Width > inner - 50, "M-TOAST-POSITION desktop right side");
        // Desktop host is right:32 width:360 — left edge well clear of phone full-bleed (~16)
        Assert.True(toastBox.X > 100, $"M-TOAST-POSITION desktop not phone-left X={toastBox.X}");
        Assert.True(toastBox.Width <= 380, $"M-TOAST-POSITION desktop capped width={toastBox.Width}");
    }

    [Fact]
    public async Task e2e_s51_04_history_dead_entry_all_close_paths_and_desktop()
    {
        await S3TestHelpers.ResetAsync(factory);
        async Task AssertNoDeadEntry(IPage page, string closeHow)
        {
            await page.EvaluateAsync(
                "() => history.pushState({marker:'pre'}, '', '/operator/?dead=' + Date.now())");
            if (closeHow == "success")
            {
                await page.EvaluateAsync(
                    @"() => {
                        window.__okP = cpConfirm({
                          title: 'ok',
                          confirmLabel: 'تأیید',
                          cancelLabel: 'انصراف',
                          onConfirm: async () => {},
                        });
                      }");
                await page.WaitForSelectorAsync(".cp-panel:not(.hidden)");
                await page.ClickAsync("[data-cp='primary']");
            }
            else
            {
                await OpenConfirmAsync(page, "dead-" + closeHow);
                if (closeHow == "esc")
                {
                    await page.Keyboard.PressAsync("Escape");
                }
                else if (closeHow == "scrim")
                {
                    await page.ClickAsync(".cp-scrim");
                    await page.ClickAsync("[data-cp='cancel']");
                }
                else if (closeHow == "close")
                {
                    await page.ClickAsync("[data-cp='close']");
                }
                else
                {
                    await page.ClickAsync("[data-cp='cancel']");
                }
            }

            await page.WaitForFunctionAsync("() => !document.querySelector('.cp-panel:not(.hidden)')");
            await page.WaitForTimeoutAsync(300);
            Assert.DoesNotContain(
                "cpLayer",
                await page.EvaluateAsync<string>("() => JSON.stringify(history.state || {})") ?? "");
            await page.EvaluateAsync("() => history.back()");
            await page.WaitForTimeoutAsync(200);
            Assert.False(await page.IsVisibleAsync(".cp-panel:not(.hidden)"));
            var path = await page.EvaluateAsync<string>("() => location.pathname");
            Assert.Contains("/operator", path, StringComparison.Ordinal);
        }

        var phone = await LoginAsync(390);
        await AssertNoDeadEntry(phone, "esc");
        await AssertNoDeadEntry(phone, "scrim");
        await AssertNoDeadEntry(phone, "close");
        await AssertNoDeadEntry(phone, "success");

        var desktop = await LoginAsync(600);
        await AssertNoDeadEntry(desktop, "cancel");
        await AssertNoDeadEntry(desktop, "close");
    }

    [Fact]
    public async Task e2e_s51_04_history_five_mixed_cycles()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await LoginAsync(390);
        await page.EvaluateAsync("() => history.pushState({marker:'pre'}, '', location.href)");
        var len0 = await page.EvaluateAsync<int>("() => history.length");
        var closes = new[] { "cancel", "esc", "scrim", "close", "back" };
        foreach (var how in closes)
        {
            await OpenConfirmAsync(page, "cycle-" + how);
            if (how == "esc")
            {
                await page.Keyboard.PressAsync("Escape");
            }
            else if (how == "scrim")
            {
                await page.ClickAsync(".cp-scrim");
                await page.ClickAsync("[data-cp='cancel']");
            }
            else if (how == "close")
            {
                await page.ClickAsync("[data-cp='close']");
            }
            else if (how == "back")
            {
                await page.GoBackAsync();
            }
            else
            {
                await page.ClickAsync("[data-cp='cancel']");
            }

            await page.WaitForFunctionAsync("() => !document.querySelector('.cp-panel:not(.hidden)')");
            await page.WaitForTimeoutAsync(200);
        }

        var lenEnd = await page.EvaluateAsync<int>("() => history.length");
        Assert.True(lenEnd <= len0 + 2, $"M-HIST-CYCLES no accumulate len0={len0} lenEnd={lenEnd}");
        await page.GoBackAsync();
        await page.WaitForTimeoutAsync(150);
        Assert.False(await page.IsVisibleAsync(".cp-panel:not(.hidden)"));
        var path = await page.EvaluateAsync<string>("() => location.pathname");
        Assert.Contains("/operator", path, StringComparison.Ordinal);
    }

    [Fact]
    public async Task e2e_s51_04_pairing_alert_history_back_and_close()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await LoginAsync(390);
        await page.EvaluateAsync("() => history.pushState({marker:'pre'}, '', location.href)");
        var len0 = await page.EvaluateAsync<int>("() => history.length");
        await page.EvaluateAsync(
            @"() => {
                window.__pairP = cpAlert({
                  title: 'کد جفت‌سازی',
                  body: 'این کد را روی ایستگاه \u2068ST-1\u2069 وارد کنید.',
                  codeText: '123456',
                  tone: 'info',
                  okLabel: 'بستن',
                });
              }");
        await page.WaitForSelectorAsync(".cp-panel:not(.hidden)");
        var len1 = await page.EvaluateAsync<int>("() => history.length");
        Assert.Equal(len0 + 1, len1);
        await page.GoBackAsync();
        await page.WaitForFunctionAsync("() => !document.querySelector('.cp-panel:not(.hidden)')");
        var path = await page.EvaluateAsync<string>("() => location.pathname");
        Assert.Contains("/operator", path, StringComparison.Ordinal);
        Assert.Equal("pre", await page.EvaluateAsync<string>("() => (history.state && history.state.marker) || ''"));

        // close × path — no dead entry
        await page.EvaluateAsync(
            @"() => {
                window.__pairP2 = cpAlert({
                  title: 'کد جفت‌سازی',
                  body: 'b',
                  codeText: '999',
                  tone: 'info',
                  okLabel: 'بستن',
                });
              }");
        await page.WaitForSelectorAsync(".cp-panel:not(.hidden)");
        await page.ClickAsync("[data-cp='close']");
        await page.WaitForFunctionAsync("() => !document.querySelector('.cp-panel:not(.hidden)')");
        await page.WaitForTimeoutAsync(250);
        Assert.DoesNotContain(
            "cpLayer",
            await page.EvaluateAsync<string>("() => JSON.stringify(history.state || {})") ?? "");
        await page.EvaluateAsync("() => history.back()");
        await page.WaitForTimeoutAsync(200);
        Assert.False(await page.IsVisibleAsync(".cp-panel:not(.hidden)"));
    }

    [Fact]
    public async Task e2e_s51_04_f4_uses_cp_layer_not_prompt()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterConsole(_api, op, "F4-A", 1);
        await S3TestHelpers.RegisterConsole(_api, op, "F4-B", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        await S3TestHelpers.StartSession(_api, "F4-A", 1);
        var page = await LoginAsync(600);
        var dialogSeen = false;
        page.Dialog += (_, _) => dialogSeen = true;
        await page.ClickAsync(".tile[data-station-id='F4-A']");
        await page.WaitForSelectorAsync("#transferBtn:not(.hidden)");
        await page.ClickAsync("#transferBtn");
        await page.WaitForSelectorAsync(".cp-panel:not(.hidden) .cp-title");
        Assert.False(dialogSeen);
        Assert.Equal("انتقال جلسه", await page.Locator(".cp-title").InnerTextAsync());
        Assert.False(await page.IsVisibleAsync("#ss14TransferConfirm"));
    }

    [Fact]
    public async Task e2e_s51_04_reload_does_not_reopen_layer()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await LoginAsync(390);
        await OpenConfirmAsync(page);
        Assert.True(await page.IsVisibleAsync(".cp-panel:not(.hidden)"));
        await page.ReloadAsync();
        // Cookie may require re-login after fulfill-routed reload; layer must not auto-open either way
        await page.WaitForSelectorAsync("#loginBtn, #grid .tile");
        if (await page.IsVisibleAsync("#loginBtn"))
        {
            await page.FillAsync("#username", "operator");
            await page.FillAsync("#pin", "1111");
            await page.ClickAsync("#loginBtn");
            await page.WaitForSelectorAsync("#grid .tile");
        }
        Assert.False(await page.Locator(".cp-panel:not(.hidden)").IsVisibleAsync());
    }
}
