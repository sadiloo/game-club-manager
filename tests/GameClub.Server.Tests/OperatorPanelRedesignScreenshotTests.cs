using System.Net;
using Microsoft.Playwright;
using Npgsql;

namespace GameClub.Server.Tests;

/// <summary>AC-14 visual evidence — files written under operator-panel-redesign/screenshots (not committed).</summary>
[Collection("server")]
public sealed class OperatorPanelRedesignScreenshotTests(GameClubWebApplicationFactory factory) : IAsyncLifetime
{
    private const string PanelOrigin = "http://panel.test";
    private static readonly string ScreenshotDir = "/cursor/stores/bot/operator-panel-redesign/screenshots";
    private static readonly (int W, int H, string Tag)[] Viewports =
    [
        (1440, 900, "1440"),
        (390, 844, "390"),
    ];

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
    public async Task capture_redesign_screenshots_at_required_viewports()
    {
        try
        {
            foreach (var (w, h, tag) in Viewports)
            {
                await CaptureLoginAsync(w, h, tag);
                await CaptureFirstRunSetupAsync(w, h, tag);
                await S3TestHelpers.ResetAsync(factory);
                await CaptureManagerPagesAsync(w, h, tag);
                await CaptureOperatorAsync(w, h, tag);
            }
        }
        finally
        {
            await S3TestHelpers.ResetAsync(factory);
            factory.SimulatedRemoteIpAddress = null;
        }
    }

    private async Task CaptureFirstRunSetupAsync(int w, int h, string tag)
    {
        factory.SimulatedRemoteIpAddress = IPAddress.Loopback;
        await using var conn = new NpgsqlConnection(factory.ConnectionString);
        await conn.OpenAsync();
        await new NpgsqlCommand("TRUNCATE operator_users RESTART IDENTITY CASCADE", conn).ExecuteNonQueryAsync();
        var page = await _panel!.NewPanelPageAsync();
        await page.SetViewportSizeAsync(w, h);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.WaitForSelectorAsync("#firstRunSetup:not(.hidden)");
        await page.Locator("#firstRunSetup").ScreenshotAsync(new LocatorScreenshotOptions
        {
            Path = Path.Combine(ScreenshotDir, $"firstRunSetup-{tag}.png"),
        });
        await page.CloseAsync();
    }

    private async Task CaptureLoginAsync(int w, int h, string tag)
    {
        var page = await _panel!.NewPanelPageAsync();
        await page.SetViewportSizeAsync(w, h);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.WaitForSelectorAsync("#login:not(.hidden)");
        await page.Locator("#login").ScreenshotAsync(new LocatorScreenshotOptions
        {
            Path = Path.Combine(ScreenshotDir, $"login-{tag}.png"),
        });
        await page.CloseAsync();
    }

    private async Task CaptureManagerPagesAsync(int w, int h, string tag)
    {
        var page = await _panel!.NewPanelPageAsync();
        await page.SetViewportSizeAsync(w, h);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", "manager");
        await page.FillAsync("#pin", "1234");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#app:not(.hidden)");
        var pages = new[]
        {
            ("hall", "سالن"),
            ("customers", "مشتریان"),
            ("pending", "در انتظارها"),
            ("shift", "شیفت و صندوق"),
            ("reports", "گزارش‌ها و فاکتورها"),
            ("settings", "نرخ‌ها و تنظیمات"),
            ("security", "کاربران و امنیت"),
        };
        foreach (var (id, _) in pages)
        {
            await page.EvaluateAsync(
                "(id) => window.navGo && window.navGo(id)",
                id);
            await page.WaitForTimeoutAsync(200);
            await page.ScreenshotAsync(new PageScreenshotOptions
            {
                Path = Path.Combine(ScreenshotDir, $"manager-{id}-{tag}.png"),
                FullPage = true,
            });
        }

        await page.CloseAsync();
    }

    private async Task CaptureOperatorAsync(int w, int h, string tag)
    {
        var page = await _panel!.NewPanelPageAsync();
        await page.SetViewportSizeAsync(w, h);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", "operator");
        await page.FillAsync("#pin", "1111");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#app:not(.hidden)");
        await page.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = Path.Combine(ScreenshotDir, $"operator-hall-{tag}.png"),
            FullPage = true,
        });
        await page.CloseAsync();
    }
}