using GameClub.Billing;
using Microsoft.Playwright;
using System.Net.Http.Json;

namespace GameClub.Server.Tests;

/// <summary>Wave 2 plan §8 twenty overlay frames (wave2-frame-01..20).</summary>
[Collection("server")]
public sealed class VariantCWave2ExitMatrixTests(GameClubWebApplicationFactory factory) : IAsyncLifetime
{
    private const string PanelOrigin = "http://panel.test";

    private static string ScreenshotDir =>
        string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("OPERATOR_PANEL_SCREENSHOT_DIR"))
            ? Path.Combine(Path.GetTempPath(), "checkpoint-variant-c-wave2-screenshots")
            : Environment.GetEnvironmentVariable("OPERATOR_PANEL_SCREENSHOT_DIR")!;

    private IPlaywright? _playwright;
    private IBrowser? _browser;
    private OperatorPanelPlaywrightHelper? _panel;

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(ScreenshotDir);
        await BrowserInstallGate.EnsureChromiumAsync();
        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
        _panel = new OperatorPanelPlaywrightHelper(factory, _browser);
    }

    public async Task DisposeAsync()
    {
        if (_panel is not null) await _panel.DisposeAsync();
        if (_browser is not null) await _browser.DisposeAsync();
        _playwright?.Dispose();
    }

    [Fact]
    public async Task wave2_exit_matrix_twenty_frames_light_dark()
    {
        foreach (var path in Directory.EnumerateFiles(ScreenshotDir, "*.png"))
        {
            File.Delete(path);
        }

        await S3TestHelpers.ResetAsync(factory);
        var api = factory.CreateClientWithKey();
        var op = await factory.CreateOperatorClientAsync();
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "CON-1", name = "کنسول ۱", groupId = PilotSeed.ConsoleGroupId })).EnsureSuccessStatusCode();
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "CON-2", name = "کنسول ۲", groupId = PilotSeed.ConsoleGroupId })).EnsureSuccessStatusCode();
        await mgr.PutAsJsonAsync(
            $"/api/operator/console-table-rates/{PilotSeed.ConsoleGroupId}",
            new
            {
                cells = new[]
                {
                    new { playerCount = 1, mode = "Offline", isSpecialBand = false, hourlyToman = 50_000L },
                    new { playerCount = 2, mode = "Online", isSpecialBand = false, hourlyToman = 80_000L },
                },
            });
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(api, "CON-1", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 30);
        (await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null)).EnsureSuccessStatusCode();

        await CaptureAsync(1, "dark", 1440, 900, CaptureStartSessionOverlayAsync);
        await CaptureAsync(2, "light", 1440, 900, CaptureStartSessionOverlayAsync);
        await CaptureAsync(3, "dark", 1440, 900, CaptureCheckoutBillAsync);
        await CaptureAsync(4, "light", 1440, 900, CaptureCheckoutBillAsync);
        await CaptureAsync(5, "dark", 1440, 900, CaptureTransferDialogAsync);
        await CaptureAsync(6, "light", 1440, 900, CaptureTransferDialogAsync);
        await CaptureAsync(7, "dark", 768, 1024, CaptureTransferDialogAsync);
        await CaptureAsync(8, "dark", 390, 844, CaptureTransferDialogAsync);
        await CaptureAsync(9, "dark", 390, 844, CaptureBuffetPanelAsync);
        await CaptureAsync(10, "light", 390, 844, CaptureBuffetPanelAsync);
        await CaptureAsync(11, "light", 768, 1024, CaptureTransferDialogAsync);
        await CaptureAsync(12, "light", 390, 844, CaptureTransferDialogAsync);
        await CaptureAsync(13, "dark", 1440, 900, CaptureConsoleRatesTabAsync);
        await CaptureAsync(14, "light", 1440, 900, CaptureBuffetSettingsTabAsync);
        await CaptureAsync(15, "dark", 1440, 900, CaptureStationEditModalAsync);
        await CaptureAsync(16, "light", 1440, 900, CaptureAddUserModalAsync);
        await CaptureAsync(17, "dark", 390, 844, CaptureOq07ConfirmAsync);
        await CaptureAsync(18, "light", 390, 844, CaptureOq07ConfirmAsync);
        await CaptureAsync(19, "dark", 390, 844, CaptureOq07AlertAsync);
        await CaptureAsync(20, "light", 390, 844, CaptureOq07AlertAsync);

        Assert.Equal(20, Directory.EnumerateFiles(ScreenshotDir, "wave2-frame-*.png").Count());
    }

    private async Task CaptureAsync(int index, string theme, int w, int h, Func<IPage, Task> setup)
    {
        var page = await _panel!.NewPanelPageAsync();
        await page.SetViewportSizeAsync(w, h);
        await LoginManagerAsync(page);
        await ApplyThemeAsync(page, theme);
        await setup(page);
        await page.WaitForTimeoutAsync(300);
        await page.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = Path.Combine(ScreenshotDir, $"wave2-frame-{index:D2}.png"),
            FullPage = true,
        });
        await page.CloseAsync();
    }

    private async Task LoginManagerAsync(IPage page)
    {
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", "manager");
        await page.FillAsync("#pin", "1234");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#grid .tile");
    }

    private static async Task ApplyThemeAsync(IPage page, string theme)
    {
        await page.EvaluateAsync(
            @"t => {
              if (typeof window.cpApplyTheme === 'function') window.cpApplyTheme(t);
              else document.documentElement.setAttribute('data-theme', t);
            }",
            theme);
        await page.WaitForFunctionAsync(
            "(t) => document.documentElement.getAttribute('data-theme') === t",
            theme);
    }

    private static async Task CaptureStartSessionOverlayAsync(IPage page)
    {
        await OperatorPanelPlaywrightHelper.RefreshGridAsync(page);
        await page.ClickAsync(".tile[data-station-id='CON-2']");
        await page.WaitForSelectorAsync("#cpLayerRoot .cp-panel:not(.hidden)", new() { Timeout = 15000 });
    }

    private static async Task CaptureCheckoutBillAsync(IPage page)
    {
        await OperatorPanelPlaywrightHelper.RefreshGridAsync(page);
        await page.EvaluateAsync(
            @"async () => {
              await refreshGrid();
              const t = (lastGridTiles || []).find((x) => x.id === 'CON-1');
              if (t?.sessionId) await openBillScreen(t.sessionId);
            }");
        await page.WaitForSelectorAsync("#bill:not(.hidden)", new() { Timeout = 15000 });
    }

    private static async Task CaptureTransferDialogAsync(IPage page)
    {
        await page.EvaluateAsync("async () => { await refreshGrid(); const t = (lastGridTiles||[]).find(x => x.id === 'CON-1'); if (t) { selectedSessionId = t.sessionId; document.getElementById('sessionActions').classList.remove('hidden'); document.getElementById('transferBtn').click(); } }");
        await page.WaitForSelectorAsync("#cpLayerRoot .cp-panel:not(.hidden)", new() { Timeout = 15000 });
    }

    private static async Task CaptureBuffetPanelAsync(IPage page)
    {
        await page.EvaluateAsync("async () => { await refreshGrid(); const t = (lastGridTiles||[]).find(x => x.id === 'CON-1'); if (t) await openBuffetPanel(t); }");
        await page.WaitForSelectorAsync("#buffetPanel:not(.hidden)", new() { Timeout = 15000 });
    }

    private static async Task CaptureConsoleRatesTabAsync(IPage page)
    {
        await page.EvaluateAsync("() => { navGo('settings'); w2EnsureShell(); w2SelectTab('consoleRates'); }");
        await page.WaitForSelectorAsync("#w2RatesHost .w2-rate-matrix", new() { Timeout = 15000 });
    }

    private static async Task CaptureBuffetSettingsTabAsync(IPage page)
    {
        await page.EvaluateAsync("() => { navGo('settings'); w2EnsureShell(); w2SelectTab('buffet'); }");
        await page.WaitForSelectorAsync("#w2BuffetHost .w2-buffet-list", new() { Timeout = 15000 });
    }

    private static async Task CaptureStationEditModalAsync(IPage page)
    {
        await page.EvaluateAsync("() => { navGo('settings'); w2EnsureShell(); w2SelectTab('stations'); }");
        await page.WaitForTimeoutAsync(400);
        await page.EvaluateAsync(@"() => {
          if (typeof w2StationForm === 'function') w2StationForm({ id: 'CON-2', name: 'کنسول ۲', groupId: 'console' });
        }");
        await page.WaitForSelectorAsync("#cpLayerRoot .cp-panel:not(.hidden)", new() { Timeout = 15000 });
    }

    private static async Task CaptureAddUserModalAsync(IPage page)
    {
        await page.EvaluateAsync("() => { navGo('security'); }");
        await page.WaitForTimeoutAsync(400);
        await page.EvaluateAsync("() => { if (typeof w2UsersOpenForm === 'function') w2UsersOpenForm(null); }");
        await page.WaitForSelectorAsync("#cpLayerRoot .cp-panel:not(.hidden)", new() { Timeout = 15000 });
    }

    private static async Task CaptureOq07ConfirmAsync(IPage page)
    {
        await page.EvaluateAsync(@"() => {
          cpConfirm({
            title: 'قطع اینترنت \u2066PC-01\u2069؟',
            body: 'از همین لحظه نرخ می‌شود ۴۰٬۰۰۰ تومان در ساعت (آفلاین روز).',
            confirmLabel: 'قطع اینترنت',
            cancelLabel: 'انصراف',
            tone: 'danger'
          });
        }");
        await page.WaitForSelectorAsync(".cp-panel:not(.hidden)");
    }

    private static async Task CaptureOq07AlertAsync(IPage page)
    {
        await page.EvaluateAsync(@"() => {
          cpAlert({ title: 'اصلاح موجودی کیف\u200Cپول', body: 'اصلاحی ثبت نشده', confirmLabel: 'بستن' });
        }");
        await page.WaitForSelectorAsync(".cp-panel:not(.hidden)");
    }
}
