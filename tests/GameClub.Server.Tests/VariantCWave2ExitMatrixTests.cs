using Microsoft.Playwright;

namespace GameClub.Server.Tests;

/// <summary>Wave 2 plan §8 twenty overlay frames + CRUD settings samples.</summary>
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
    public async Task wave2_overlay_exit_matrix_light_dark()
    {
        foreach (var path in Directory.EnumerateFiles(ScreenshotDir, "wave2-*.png"))
        {
            File.Delete(path);
        }

        foreach (var theme in new[] { "light", "dark" })
        {
            await CaptureSettingsTabsAsync(theme, 1440, $"wave2-settings-stations-{theme}-1440.png");
            await CaptureSettingsTabsAsync(theme, 390, $"wave2-settings-stations-{theme}-390.png");
            await CaptureConfirmAlertAsync(theme, $"wave2-oq07-confirm-{theme}-390.png");
            await CaptureAlertAsync(theme, $"wave2-oq07-alert-{theme}-390.png");
        }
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

    private async Task CaptureSettingsTabsAsync(string theme, int width, string fileName)
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await page.SetViewportSizeAsync(width, 900);
        await LoginManagerAsync(page);
        await ApplyThemeAsync(page, theme);
        await page.EvaluateAsync("() => window.navGo('settings')");
        await page.EvaluateAsync("() => { if (typeof w2SelectTab === 'function') w2SelectTab('stations'); }");
        await page.WaitForTimeoutAsync(300);
        await page.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = Path.Combine(ScreenshotDir, fileName),
            FullPage = true,
        });
        await page.CloseAsync();
    }

    private async Task CaptureAlertAsync(string theme, string fileName)
    {
        var page = await _panel!.NewPanelPageAsync();
        await page.SetViewportSizeAsync(390, 844);
        await LoginManagerAsync(page);
        await ApplyThemeAsync(page, theme);
        await page.EvaluateAsync(@"() => {
          cpAlert({ title: 'اصلاح‌های شارژ (موقت)', body: 'اصلاحی ثبت نشده', confirmLabel: 'بستن' });
        }");
        await page.WaitForSelectorAsync(".cp-panel:not(.hidden)");
        await page.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = Path.Combine(ScreenshotDir, fileName),
            FullPage = true,
        });
        await page.CloseAsync();
    }

    private async Task CaptureConfirmAlertAsync(string theme, string fileName)
    {
        var page = await _panel!.NewPanelPageAsync();
        await page.SetViewportSizeAsync(390, 844);
        await LoginManagerAsync(page);
        await ApplyThemeAsync(page, theme);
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
        await page.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = Path.Combine(ScreenshotDir, fileName),
            FullPage = true,
        });
        await page.CloseAsync();
    }
}
