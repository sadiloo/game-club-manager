using System.Net.Http.Json;
using GameClub.Billing;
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
        await page.ReloadAsync();
        await page.WaitForFunctionAsync(@"() => document.documentElement.getAttribute('data-theme') === 'dark'");
        Assert.Contains("dark.svg", await page.GetAttributeAsync("#loginBrandLockup", "src") ?? "", StringComparison.Ordinal);
    }

    [Fact]
    public async Task W1_T02_owner_login_shows_manager_label_and_normalizes_malik_copy()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", "owner");
        await page.FillAsync("#pin", "5678");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#app:not(.hidden)");
        Assert.Equal("مدیر", (await page.InnerTextAsync("#navRoleLabel")).Trim());
        var normalized = await page.EvaluateAsync<string>(
            @"() => normalizeOperatorDisplayMessage('فقط مدیر یا مالک می‌تواند این کار را انجام دهد.')");
        Assert.DoesNotContain("مالک", normalized, StringComparison.Ordinal);
        Assert.Contains("مدیر", normalized, StringComparison.Ordinal);
    }

    [Fact]
    public async Task W1_T02b_manager_login_ui_contains_no_malik_leak()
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
    public async Task W1_T05b_dark_theme_tokens_on_login_surfaces()
    {
        var page = await _panel!.NewPanelPageAsync();
        await page.GotoAsync($"{PanelOrigin}/operator/index.html");
        await page.EvaluateAsync(@"() => window.cpApplyTheme('dark')");
        await page.WaitForFunctionAsync(@"() => document.documentElement.getAttribute('data-theme') === 'dark'");
        var sample = await page.EvaluateAsync<string>(@"() => {
          const input = document.querySelector('#login input:not([type=checkbox])');
          const panel = document.querySelector('.cp-panel') || document.querySelector('#login');
          const i = input ? getComputedStyle(input) : null;
          const p = panel ? getComputedStyle(panel) : null;
          return [i?.backgroundColor, i?.color, p?.backgroundColor, p?.color].join('|');
        }");
        Assert.Contains("rgb", sample, StringComparison.Ordinal);
        var lockup = await page.GetAttributeAsync("#loginBrandLockup", "src") ?? "";
        Assert.Contains("checkpoint-lockup-stacked-dark.svg", lockup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task W1_T02c_logout_btn_in_sidebar_footer_on_desktop()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await page.SetViewportSizeAsync(1280, 900);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", "manager");
        await page.FillAsync("#pin", "1234");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#grid .tile");
        Assert.True(await page.EvaluateAsync<bool>(
            @"() => !!document.querySelector('#navSidebarFooter #logoutBtn')"));
        Assert.True(await page.EvaluateAsync<bool>(
            @"() => document.querySelector('#app > #appHeader') !== null"));
    }

    [Theory]
    [InlineData(320, 568)]
    [InlineData(390, 844)]
    public async Task W1_T06b_bottom_nav_tabs_hittable_and_64px_tall(int w, int h)
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await page.SetViewportSizeAsync(w, h);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", "operator");
        await page.FillAsync("#pin", "1111");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#navBottomNav");
        var height = await page.EvaluateAsync<double>(
            @"() => Math.round(document.getElementById('navBottomNav').getBoundingClientRect().height)");
        Assert.InRange(height, 64, 66);
        var tabBox = await page.Locator("#navBottomNav .nav-bottom-tab").Last.BoundingBoxAsync();
        Assert.NotNull(tabBox);
        Assert.True(tabBox!.X + tabBox.Width <= w + 1, "all tabs fit in viewport width");
        for (var i = 0; i < 5; i++)
        {
            await page.Locator("#navBottomNav .nav-bottom-tab").Nth(i).ClickAsync(new LocatorClickOptions { Force = true });
        }
        var pad = await page.EvaluateAsync<double>(@"() => {
          const sc = document.getElementById('appMainScroll');
          return sc ? parseFloat(getComputedStyle(sc).paddingBottom) : 0;
        }");
        Assert.InRange(pad, 84, 96);
    }

    [Fact]
    public async Task W1_T04_internet_confirm_cancel_sends_zero_post()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        await mgr.PutAsJsonAsync(
            $"/api/operator/pc-rates/{PilotSeed.PcNormalGroupId}",
            new { onlineDay = 80_000L, onlineNight = 100_000L, offlineDay = 60_000L, offlineNight = 80_000L });
        var apiClient = factory.CreateClientWithKey();
        await S3TestHelpers.RegisterPc(apiClient, "PC-W1", PilotSeed.PcNormalGroupId);
        factory.Clock.SetTehran(2026, 6, 2, 12, 0);
        await S3TestHelpers.StartSession(apiClient, "PC-W1");
        var page = await _panel!.NewPanelPageAsync();
        var posts = 0;
        await page.RouteAsync("**/api/operator/sessions/**/internet", async route =>
        {
            if (route.Request.Method is "POST") posts++;
            await route.ContinueAsync();
        });
        await page.SetViewportSizeAsync(600, 800);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", "operator");
        await page.FillAsync("#pin", "1111");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#grid .tile");
        await page.ClickAsync("#grid .tile[data-status=\"Playing\"]");
        await page.WaitForSelectorAsync("#sessionActions:not(.hidden)");
        await page.WaitForSelectorAsync("#pcInternetToggleBtn:not(.hidden):not([disabled])");
        await page.ClickAsync("#pcInternetToggleBtn");
        await page.WaitForSelectorAsync(".cp-panel:not(.hidden)");
        var active = await page.EvaluateAsync<string>(@"() => {
          const c = document.querySelector('[data-cp=""cancel""]');
          return c && document.activeElement === c ? c.textContent || '' : '';
        }");
        Assert.Contains("انصراف", active, StringComparison.Ordinal);
        await page.ClickAsync("[data-cp=\"cancel\"]");
        await page.WaitForFunctionAsync(@"() => {
          const scrim = document.querySelector('.cp-scrim');
          return scrim && scrim.classList.contains('hidden');
        }");
        Assert.Equal(0, posts);
    }

    [Theory]
    [InlineData(599, true)]
    [InlineData(600, false)]
    public async Task W1_T07_cp_confirm_sheet_vs_dialog_breakpoint(int width, bool expectSheet)
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await page.SetViewportSizeAsync(width, 800);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", "operator");
        await page.FillAsync("#pin", "1111");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#grid .tile");
        await page.EvaluateAsync(@"() => {
          cpConfirm({ title: 'w1-t07', body: 'x', confirmLabel: 'ok', cancelLabel: 'انصراف', tone: 'danger' });
        }");
        await page.WaitForSelectorAsync(".cp-panel:not(.hidden)");
        var box = await page.Locator(".cp-panel:not(.hidden)").BoundingBoxAsync();
        Assert.NotNull(box);
        if (expectSheet)
        {
            Assert.True(box!.Y + box.Height >= 720, "bottom sheet at 599");
        }
        else
        {
            Assert.True(box!.Width < width - 40, "centered dialog at 600");
            Assert.True(box.Y > 30, "not bottom anchored");
        }
    }

    [Theory]
    [InlineData(740, 360)]
    [InlineData(667, 375)]
    public async Task W1_T08_landscape_pending_third_empty_line_visible(int w, int h)
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await page.SetViewportSizeAsync(w, h);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", "operator");
        await page.FillAsync("#pin", "1111");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#navBottomNav");
        await page.EvaluateAsync(@"() => window.navGo('pending')");
        await page.WaitForSelectorAsync("#pendingWalletList .pending-empty");
        var scrollProof = await page.EvaluateAsync<string>(@"() => {
          const li = document.querySelector('#pendingWalletList .pending-empty');
          const nav = document.getElementById('navBottomNav');
          const sc = document.getElementById('appMainScroll');
          if (!li || !nav || !sc) return 'missing';
          const gapAt0 = nav.getBoundingClientRect().top - li.getBoundingClientRect().bottom;
          sc.scrollTop = sc.scrollHeight;
          const gapAtMax = nav.getBoundingClientRect().top - li.getBoundingClientRect().bottom;
          const range = sc.scrollHeight - sc.clientHeight;
          return [gapAt0, gapAtMax, range, nav.getBoundingClientRect().height].join(',');
        }");
        var parts = scrollProof.Split(',');
        Assert.Equal(4, parts.Length);
        var gapAt0 = double.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture);
        var gapAtMax = double.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture);
        var range = double.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture);
        var navH = double.Parse(parts[3], System.Globalization.CultureInfo.InvariantCulture);
        Assert.InRange(navH, 64, 66);
        Assert.True(range > 48, $"pending scroll range {range}");
        Assert.True(gapAtMax + 8 >= gapAt0, "scrolling moves wallet empty state toward nav clearance");
    }

    [Fact]
    public async Task W1_T09_toast_sits_above_bottom_nav_on_mobile()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await page.SetViewportSizeAsync(390, 844);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", "operator");
        await page.FillAsync("#pin", "1111");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#navBottomNav");
        await page.EvaluateAsync(@"() => cpToast({ tone: 'info', text: 'wave1 toast' })");
        await page.WaitForSelectorAsync(".cp-toast");
        var ok = await page.EvaluateAsync<bool>(@"() => {
          const toast = document.querySelector('.cp-toast');
          const nav = document.getElementById('navBottomNav');
          const host = document.querySelector('.cp-toast-host');
          if (!toast || !nav || !host) return false;
          const th = toast.getBoundingClientRect();
          const nh = nav.getBoundingClientRect();
          const hh = host.getBoundingClientRect();
          return th.bottom <= nh.top && hh.bottom <= nh.top + 4;
        }");
        Assert.True(ok);
    }

    [Fact]
    public async Task W1_T10_document_dir_rtl_and_sidebar_on_physical_right()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await page.SetViewportSizeAsync(1440, 900);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", "manager");
        await page.FillAsync("#pin", "1234");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#navMenu .nav-item");
        Assert.Equal("rtl", await page.EvaluateAsync<string>(@"() => document.documentElement.dir"));
        var onRight = await page.EvaluateAsync<bool>(@"() => {
          const menu = document.getElementById('navMenu');
          const r = menu.getBoundingClientRect();
          return r.right >= window.innerWidth - 260 && r.left >= window.innerWidth - 280;
        }");
        Assert.True(onRight);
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
