using System.Net.Http.Json;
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
        await page.EvaluateAsync("() => history.pushState({marker:'pre'}, '', location.href)");
        var lenPre = await page.EvaluateAsync<int>("() => history.length");
        await OpenConfirmAsync(page);
        var lenOpen = await page.EvaluateAsync<int>("() => history.length");
        Assert.Equal(lenPre + 1, lenOpen);
        await page.ClickAsync("[data-cp='cancel']");
        await page.WaitForFunctionAsync("() => !document.querySelector('.cp-panel:not(.hidden)')");
        // Drop uses history.back(); length may not shrink — wait until state has no active cpLayer token
        await page.WaitForTimeoutAsync(250);
        Assert.DoesNotContain(
            "cpLayer",
            await page.EvaluateAsync<string>("() => JSON.stringify(history.state || {})") ?? "");
        Assert.True(lenOpen == lenPre + 1, $"open should push exactly one entry lenOpen={lenOpen} lenPre={lenPre}");
        // Race: Back immediately after button close (B1) — should leave cleanly, not no-op
        await page.EvaluateAsync("() => history.back()");
        await page.WaitForTimeoutAsync(300);
        Assert.False(await page.IsVisibleAsync(".cp-panel:not(.hidden)"));
        var path = await page.EvaluateAsync<string>("() => location.pathname");
        Assert.Contains("/operator", path, StringComparison.Ordinal);
        Assert.DoesNotContain("cpLayer", await page.EvaluateAsync<string>("() => JSON.stringify(history.state || {})") ?? "");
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
        await page.EvaluateAsync(
            @"() => {
                let release;
                window.__gate = new Promise(r => release = r);
                window.__releaseBusy = () => release();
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
        Assert.True(await page.IsVisibleAsync(".cp-panel:not(.hidden)"));
        var path = await page.EvaluateAsync<string>("() => location.pathname");
        Assert.Contains("/operator", path, StringComparison.Ordinal);
        await page.EvaluateAsync("() => window.__releaseBusy()");
        await page.WaitForFunctionAsync("() => !document.querySelector('.cp-panel:not(.hidden)')");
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
        Assert.Equal("پرش ایستگاه", await page.Locator(".cp-title").InnerTextAsync());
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
