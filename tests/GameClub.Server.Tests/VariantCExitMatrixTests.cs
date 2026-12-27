using Microsoft.Playwright;

namespace GameClub.Server.Tests;

/// <summary>Plan §8 exit-matrix screenshots (OPERATOR_PANEL_SCREENSHOT_DIR).</summary>
[Collection("server")]
public sealed class VariantCExitMatrixTests(GameClubWebApplicationFactory factory) : IAsyncLifetime
{
    private const string PanelOrigin = "http://panel.test";
    private static readonly string ScreenshotDir =
        Environment.GetEnvironmentVariable("OPERATOR_PANEL_SCREENSHOT_DIR")
        ?? "/cursor/stores/bot/briefs/variant-c-mvp-wave1/screenshots";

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
    public async Task exit_matrix_login_and_hall_screenshots_light_dark()
    {
        foreach (var theme in new[] { "light", "dark" })
        {
            foreach (var (w, h, tag) in new[] { (1440, 900, "1440"), (390, 844, "390") })
            {
                var page = await _panel!.NewPanelPageAsync();
                await page.SetViewportSizeAsync(w, h);
                await page.GotoAsync($"{PanelOrigin}/operator/index.html");
                await page.EvaluateAsync(
                    "(t) => { document.documentElement.setAttribute('data-theme', t); localStorage.setItem('checkpoint.theme', t); }",
                    theme);
                await page.ScreenshotAsync(new PageScreenshotOptions
                {
                    Path = Path.Combine(ScreenshotDir, $"login-{theme}-{tag}.png"),
                    FullPage = true,
                });
                await page.CloseAsync();
            }

            await S3TestHelpers.ResetAsync(factory);
            var hall = await _panel!.NewPanelPageAsync();
            await hall.SetViewportSizeAsync(390, 844);
            await hall.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
            await hall.EvaluateAsync(
                "(t) => { document.documentElement.setAttribute('data-theme', t); localStorage.setItem('checkpoint.theme', t); }",
                theme);
            await hall.FillAsync("#username", "operator");
            await hall.FillAsync("#pin", "1111");
            await hall.ClickAsync("#loginBtn");
            await hall.WaitForSelectorAsync("#grid .tile");
            await hall.ScreenshotAsync(new PageScreenshotOptions
            {
                Path = Path.Combine(ScreenshotDir, $"hall-{theme}-390.png"),
                FullPage = true,
            });
            await hall.CloseAsync();
        }
    }
}
