using Microsoft.Playwright;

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
        foreach (var path in Directory.EnumerateFiles(ScreenshotDir, "wave2-frame-*.png"))
        {
            File.Delete(path);
        }

        await S3TestHelpers.ResetAsync(factory);
        await CaptureAsync(1, "dark", 1440, 900, CaptureStartSessionOverlayAsync);
        await CaptureAsync(2, "light", 1440, 900, CaptureStartSessionOverlayAsync);
        await CaptureAsync(3, "dark", 1440, 900, CaptureCheckoutDrawerAsync);
        await CaptureAsync(4, "light", 1440, 900, CaptureCheckoutDrawerAsync);
        await CaptureAsync(5, "dark", 1440, 900, CaptureTransferDialogAsync);
        await CaptureAsync(6, "light", 1440, 900, CaptureTransferDialogAsync);
        await CaptureAsync(7, "dark", 768, 1024, CaptureTransferDialogAsync);
        await CaptureAsync(8, "dark", 390, 844, CaptureTransferSheetAsync);
        await CaptureAsync(9, "dark", 390, 844, CaptureBuffetDrawerAsync);
        await CaptureAsync(10, "light", 390, 844, CaptureBuffetDrawerAsync);
        await CaptureAsync(11, "light", 768, 1024, CaptureTransferDialogAsync);
        await CaptureAsync(12, "light", 390, 844, CaptureTransferSheetAsync);
        await CaptureAsync(13, "dark", 1440, 900, CaptureStationEditModalAsync);
        await CaptureAsync(14, "light", 1440, 900, CaptureStationEditModalAsync);
        await CaptureAsync(15, "dark", 1440, 900, CaptureAddUserModalAsync);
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
        await page.EvaluateAsync(@"() => {
          cpForm({
            title: 'شروع جلسه',
            confirmLabel: 'شروع جلسه',
            cancelLabel: 'انصراف',
            body: 'نمونه',
            fields: [
              { kind: 'radios', name: 'playerCount', label: 'تعداد دسته', items: [{ id: '1', title: '۱ دسته' }], value: '1' },
              { kind: 'radios', name: 'mode', label: 'حالت اتصال', items: [{ id: 'Offline', title: 'آفلاین' }], value: 'Offline' }
            ]
          });
        }");
        await page.WaitForSelectorAsync("#cpLayerRoot .cp-panel:not(.hidden)", new() { Timeout = 15000 });
    }

    private static async Task CaptureCheckoutDrawerAsync(IPage page)
    {
        await page.EvaluateAsync(@"() => {
          cpForm({ title: 'تسویه و پرداخت', body: 'نمونه', confirmLabel: 'ثبت پرداخت', cancelLabel: 'انصراف' });
        }");
        await page.WaitForSelectorAsync(".cp-panel:not(.hidden)");
    }

    private static async Task CaptureTransferDialogAsync(IPage page)
    {
        await page.EvaluateAsync(@"() => {
          cpForm({
            title: 'انتقال جلسه',
            confirmLabel: 'انتقال جلسه',
            cancelLabel: 'انصراف',
            fields: [{ kind: 'radios', name: 'targetStationId', items: [{ id: 'A', title: 'ایستگاه آزاد' }] }]
          });
        }");
        await page.WaitForSelectorAsync("#cpLayerRoot .cp-panel:not(.hidden)");
    }

    private static async Task CaptureTransferSheetAsync(IPage page) => await CaptureTransferDialogAsync(page);

    private static async Task CaptureBuffetDrawerAsync(IPage page)
    {
        await page.EvaluateAsync(@"() => {
          cpForm({ title: 'سفارش سریع بوفه', confirmLabel: 'افزودن', cancelLabel: 'انصراف', body: 'نمونه' });
        }");
        await page.WaitForSelectorAsync(".cp-panel:not(.hidden)");
    }

    private static async Task CaptureStationEditModalAsync(IPage page)
    {
        await page.EvaluateAsync(@"() => { navGo('settings'); if (typeof w2SelectTab === 'function') w2SelectTab('stations'); }");
        await page.WaitForTimeoutAsync(400);
        await page.EvaluateAsync(@"() => {
          if (typeof w2StationForm === 'function') w2StationForm({ id: 'demo', name: 'نمونه', groupId: 'console' });
        }");
        await page.WaitForSelectorAsync("#cpLayerRoot .cp-panel:not(.hidden)", new() { Timeout = 15000 });
    }

    private static async Task CaptureAddUserModalAsync(IPage page)
    {
        await page.EvaluateAsync(@"() => { navGo('security'); }");
        await page.WaitForTimeoutAsync(400);
        await page.EvaluateAsync(@"() => { if (typeof w2UsersOpenForm === 'function') w2UsersOpenForm(null); }");
        await page.WaitForSelectorAsync("#cpLayerRoot .cp-panel:not(.hidden)", new() { Timeout = 15000 });
    }

    private static async Task CaptureOq07ConfirmAsync(IPage page)
    {
        await page.EvaluateAsync(@"() => {
          cpConfirm({
            title: 'قطع اینترنت PC-01؟',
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
          cpAlert({ title: 'اصلاح‌های شارژ (موقت)', body: 'اصلاحی ثبت نشده', confirmLabel: 'بستن' });
        }");
        await page.WaitForSelectorAsync(".cp-panel:not(.hidden)");
    }
}
