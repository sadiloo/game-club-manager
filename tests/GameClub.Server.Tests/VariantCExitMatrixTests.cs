using System.Net;
using Microsoft.Playwright;
using Npgsql;

namespace GameClub.Server.Tests;

/// <summary>Plan §8 exit-matrix screenshots (OPERATOR_PANEL_SCREENSHOT_DIR).</summary>
[Collection("server")]
public sealed class VariantCExitMatrixTests(GameClubWebApplicationFactory factory) : IAsyncLifetime
{
    private const string PanelOrigin = "http://panel.test";

    private static string ScreenshotDir =>
        string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("OPERATOR_PANEL_SCREENSHOT_DIR"))
            ? Path.Combine(Path.GetTempPath(), "checkpoint-variant-c-wave1-screenshots")
            : Environment.GetEnvironmentVariable("OPERATOR_PANEL_SCREENSHOT_DIR")!;

    private static readonly (int W, int H, string Tag)[] Viewports =
    [
        (1440, 900, "1440"),
        (768, 1024, "768"),
        (390, 844, "390"),
        (320, 800, "320"),
        (740, 360, "740x360"),
        (667, 375, "667x375"),
    ];

    private static readonly string[] InternalPages =
        ["hall", "customers", "pending", "shift", "reports", "settings", "security"];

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
    public async Task exit_matrix_full_screenshots_light_dark()
    {
        foreach (var path in Directory.EnumerateFiles(ScreenshotDir, "*.png"))
        {
            File.Delete(path);
        }

        foreach (var theme in new[] { "light", "dark" })
        {
            await CaptureLoginScreenshotsAsync(theme);
            await CaptureFirstRunScreenshotsAsync(theme);
            await CaptureInternalPagesAsync(theme);
            await CaptureOverlayBreakpointScreenshotsAsync(theme);
        }
    }

    [Fact]
    public async Task exit_matrix_dark_lockup_via_theme_toggle_button()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await page.SetViewportSizeAsync(390, 844);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", "operator");
        await page.FillAsync("#pin", "1111");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#appHeaderThemeToggle");
        await page.ClickAsync("#appHeaderThemeToggle");
        await page.WaitForFunctionAsync(@"() => document.documentElement.getAttribute('data-theme') === 'dark'");
        var src = await page.GetAttributeAsync("#appHeaderMark", "src") ?? "";
        Assert.Contains("checkpoint-mark-dark.svg", src, StringComparison.Ordinal);
        var legible = await page.EvaluateAsync<bool>(@"() => {
          const h1 = document.querySelector('#appHeader h1');
          if (!h1) return false;
          const c = getComputedStyle(h1).color;
          return c && c !== 'rgba(0, 0, 0, 0)';
        }");
        Assert.True(legible);
    }

    private async Task CaptureLoginScreenshotsAsync(string theme)
    {
        foreach (var (w, h, tag) in Viewports)
        {
            var page = await _panel!.NewPanelPageAsync();
            await page.SetViewportSizeAsync(w, h);
            await page.GotoAsync($"{PanelOrigin}/operator/index.html");
            await ApplyThemeAsync(page, theme);
            await page.ScreenshotAsync(new PageScreenshotOptions
            {
                Path = Path.Combine(ScreenshotDir, $"login-{theme}-{tag}.png"),
                FullPage = true,
            });
            await page.CloseAsync();
        }
    }

    private async Task CaptureFirstRunScreenshotsAsync(string theme)
    {
        await using var loopHost = await ZeroUserPanelHost.StartAsync(IPAddress.Loopback);
        await using var loopPanel = new OperatorPanelPlaywrightHelper(loopHost.Factory, _browser!);
        var setupPage = await loopPanel.NewPanelPageAsync();
        await setupPage.SetViewportSizeAsync(768, 1024);
        await setupPage.GotoAsync($"{PanelOrigin}/operator/index.html");
        await ApplyThemeAsync(setupPage, theme);
        await setupPage.WaitForSelectorAsync("#firstRunSetup:not(.hidden)");
        await setupPage.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = Path.Combine(ScreenshotDir, $"firstRunSetup-{theme}-768.png"),
            FullPage = true,
        });
        await setupPage.CloseAsync();

        await using var lanHost = await ZeroUserPanelHost.StartAsync(IPAddress.Parse("203.0.113.10"));
        await using var lanPanel = new OperatorPanelPlaywrightHelper(lanHost.Factory, _browser!);
        var lanPage = await lanPanel.NewPanelPageAsync();
        await lanPage.SetViewportSizeAsync(390, 844);
        await lanPage.GotoAsync($"{PanelOrigin}/operator/index.html");
        await ApplyThemeAsync(lanPage, theme);
        await lanPage.WaitForSelectorAsync("#firstRunLanOnly:not(.hidden)");
        await lanPage.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = Path.Combine(ScreenshotDir, $"firstRunLanOnly-{theme}-390.png"),
            FullPage = true,
        });
        await lanPage.CloseAsync();
    }

    private async Task CaptureInternalPagesAsync(string theme)
    {
        await S3TestHelpers.ResetAsync(factory);
        foreach (var (w, h, tag) in Viewports)
        {
            var page = await _panel!.NewPanelPageAsync();
            await page.SetViewportSizeAsync(w, h);
            await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
            await ApplyThemeAsync(page, theme);
            await page.FillAsync("#username", "manager");
            await page.FillAsync("#pin", "1234");
            await page.ClickAsync("#loginBtn");
            await page.WaitForSelectorAsync("#grid .tile");
            foreach (var pageId in InternalPages)
            {
                await page.EvaluateAsync("id => window.navGo(id)", pageId);
                await page.WaitForTimeoutAsync(150);
                await page.ScreenshotAsync(new PageScreenshotOptions
                {
                    Path = Path.Combine(ScreenshotDir, $"{pageId}-{theme}-{tag}.png"),
                    FullPage = true,
                });
            }

            await page.CloseAsync();
        }
    }

    private async Task CaptureOverlayBreakpointScreenshotsAsync(string theme)
    {
        foreach (var (width, expectSheet) in new[] { (599, true), (600, false) })
        {
            await S3TestHelpers.ResetAsync(factory);
            var page = await _panel!.NewPanelPageAsync();
            await page.SetViewportSizeAsync(width, 800);
            await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
            await ApplyThemeAsync(page, theme);
            await page.FillAsync("#username", "operator");
            await page.FillAsync("#pin", "1111");
            await page.ClickAsync("#loginBtn");
            await page.WaitForSelectorAsync("#grid .tile");
            await page.EvaluateAsync(@"() => {
              cpConfirm({
                title: 'قطع اینترنت ایستگاه ۱؟',
                body: 'از همین لحظه نرخ می‌شود ۸۰٬۰۰۰ تومان در ساعت (آنلاین روز).',
                confirmLabel: 'قطع اینترنت',
                cancelLabel: 'انصراف',
                tone: 'danger'
              });
            }");
            await page.WaitForSelectorAsync(".cp-panel:not(.hidden)");
            await page.ScreenshotAsync(new PageScreenshotOptions
            {
                Path = Path.Combine(ScreenshotDir, $"overlay-confirm-{theme}-{width}-{(expectSheet ? "sheet" : "dialog")}.png"),
                FullPage = true,
            });
            await page.CloseAsync();
        }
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
        if (theme == "dark")
        {
            await page.WaitForFunctionAsync(@"() => {
              const el = document.getElementById('loginBrandLockup') || document.getElementById('appHeaderMark');
              return el && (el.getAttribute('src') || '').includes('dark.svg');
            }");
        }
    }

    private sealed class ZeroUserPanelHost : IAsyncDisposable
    {
        public GameClubWebApplicationFactory Factory { get; }

        private ZeroUserPanelHost(GameClubWebApplicationFactory factory) => Factory = factory;

        public static async Task<ZeroUserPanelHost> StartAsync(IPAddress remoteIp)
        {
            var hostFactory = new GameClubWebApplicationFactory { SimulatedRemoteIpAddress = remoteIp };
            using var boot = hostFactory.CreateClient();
            await using var conn = new NpgsqlConnection(hostFactory.ConnectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand("TRUNCATE operator_users RESTART IDENTITY CASCADE", conn);
            await cmd.ExecuteNonQueryAsync();
            return new ZeroUserPanelHost(hostFactory);
        }

        public async ValueTask DisposeAsync() => await Factory.DisposeAsync();
    }
}
