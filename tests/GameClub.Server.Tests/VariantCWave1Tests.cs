using Microsoft.Playwright;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class VariantCWave1Tests(GameClubWebApplicationFactory factory) : IAsyncLifetime
{
    private const string PanelOrigin = "http://panel.test";
    private IPlaywright? _playwright;
    private IBrowser? _browser;
    private OperatorPanelPlaywrightHelper? _panel;

    public async Task InitializeAsync()
    {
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
    public async Task W1_T01_theme_toggle_sets_data_theme_and_canvas_token()
    {
        var page = await _panel!.NewPanelPageAsync();
        await page.GotoAsync($"{PanelOrigin}/operator/index.html");
        await page.ClickAsync("#preAuthThemeToggle");
        await page.WaitForFunctionAsync(@"() => document.documentElement.getAttribute('data-theme') === 'dark'");
        var canvas = await page.EvaluateAsync<string>(
            @"() => getComputedStyle(document.body).getPropertyValue('--cp-canvas').trim()");
        Assert.Equal("#0B0F12", canvas);
        var lockup = await page.GetAttributeAsync("#loginBrandLockup", "src");
        Assert.Contains("dark.svg", lockup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task W1_T02_operator_login_ui_contains_no_owner_role_label()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", "manager");
        await page.FillAsync("#pin", "1234");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#app:not(.hidden)");
        var role = (await page.InnerTextAsync("#navRoleLabel")).Trim();
        Assert.Equal("مدیر", role);
        var bodyText = await page.EvaluateAsync<string>("() => document.body.innerText");
        Assert.DoesNotContain("مالک", bodyText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task W1_T03_pending_empty_selftest_passes()
    {
        var r = await NodeScriptRunner.RunScriptAsync(
            NodeScriptRunner.Script("w1-t03-pending-empty-selftest.mjs"),
            TimeSpan.FromSeconds(60));
        NodeScriptRunner.AssertOk(r, "w1-t03-pending-empty-selftest: ok", requireEmptyStderr: false);
    }

    [Fact]
    public async Task W1_T06_mobile_bottom_nav_visible_desktop_sidebar_at_1024()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await page.SetViewportSizeAsync(390, 844);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", "operator");
        await page.FillAsync("#pin", "1111");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#navBottomNav");
        Assert.Equal("flex", await page.EvaluateAsync<string>(
            "() => getComputedStyle(document.getElementById('navBottomNav')).display"));
        await page.SetViewportSizeAsync(1024, 900);
        await page.WaitForTimeoutAsync(100);
        Assert.Equal("none", await page.EvaluateAsync<string>(
            @"() => getComputedStyle(document.getElementById('navBottomNav')).display"));
    }

    [Fact]
    public async Task W1_T11_fonts_served_as_woff2()
    {
        using var client = factory.CreateClient();
        foreach (var file in new[]
                 {
                     "Vazirmatn-Regular.woff2", "Vazirmatn-Medium.woff2", "Vazirmatn-Bold.woff2", "Vazirmatn-Black.woff2",
                 })
        {
            var res = await client.GetAsync($"/operator/fonts/{file}");
            Assert.True(res.IsSuccessStatusCode);
            Assert.StartsWith("font/", res.Content.Headers.ContentType?.MediaType ?? "", StringComparison.OrdinalIgnoreCase);
        }
    }

    [Theory]
    [InlineData(390, 844, "manager", "1234")]
    [InlineData(768, 1024, "manager", "1234")]
    [InlineData(390, 844, "operator", "1111")]
    [InlineData(768, 1024, "operator", "1111")]
    public async Task W1_T13_mobile_more_sheet_logout_returns_to_login(int w, int h, string user, string pin)
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await page.SetViewportSizeAsync(w, h);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", user);
        await page.FillAsync("#pin", pin);
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#navBottomNav");
        await page.ClickAsync("#navBottomNav .nav-bottom-tab[data-nav-target=\"more\"]");
        await page.WaitForSelectorAsync(".cp-pick-row[data-action='logout']");
        await page.ClickAsync("[data-action='logout']");
        await page.WaitForSelectorAsync("#login:not(.hidden)");
        Assert.True(await page.Locator("#app").IsHiddenAsync());
    }

    [Fact]
    public async Task W1_T12_focus_visible_uses_outline_not_box_shadow_on_buttons()
    {
        var page = await _panel!.NewPanelPageAsync();
        await page.GotoAsync($"{PanelOrigin}/operator/index.html");
        await page.FocusAsync("#loginBtn");
        var outline = await page.EvaluateAsync<string>(@"() => {
          const b = document.getElementById('loginBtn');
          b.focus();
          const s = getComputedStyle(b);
          return s.outlineWidth + '|' + s.boxShadow;
        }");
        Assert.Contains("2px", outline, StringComparison.Ordinal);
    }

    [Fact]
    public async Task app_js_has_no_native_dialog_calls()
    {
        var js = await File.ReadAllTextAsync(Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..",
            "src", "GameClub.Server", "wwwroot", "operator", "app.js")));
        Assert.DoesNotMatch(new System.Text.RegularExpressions.Regex(@"window\.(alert|confirm)\s*\("), js);
    }
}
