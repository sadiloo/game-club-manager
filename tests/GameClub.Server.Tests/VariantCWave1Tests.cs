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
    }

    [Fact]
    public async Task W1_T02_malik_403_from_api_renders_without_malik_in_error()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await page.SetViewportSizeAsync(390, 844);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", "operator");
        await page.FillAsync("#pin", "1111");
        var shiftBootstrap = page.WaitForResponseAsync(
            r => r.Request.Method is "GET" && r.Url.Contains("/api/operator/shift/state", StringComparison.Ordinal),
            new() { Timeout = 60_000 });
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#grid .tile");
        await page.WaitForFunctionAsync(@"() => {
          const has = id => !!document.querySelector(id + ' .pending-empty')?.textContent?.trim();
          return has('#manualSettleList') && has('#pendingC2cList') && has('#pendingWalletList');
        }");
        await shiftBootstrap;
        await page.RouteAsync("**/api/operator/users", async route =>
        {
            if (route.Request.Method is "GET")
            {
                await route.FulfillAsync(new()
                {
                    Status = 403,
                    ContentType = "application/json",
                    Body = """{"code":"forbidden","message":"فقط مدیر یا مالک می‌تواند این کار را انجام دهد."}""",
                });
                return;
            }

            await route.ContinueAsync();
        });
        await page.EvaluateAsync(@"async () => {
          try { await api('/api/operator/users'); } catch (_) {}
        }");
        await page.WaitForFunctionAsync(@"() => {
          const el = document.getElementById('error');
          return el && String(el.textContent || '').trim().length > 0;
        }");
        var err = await page.InnerTextAsync("#error");
        Assert.DoesNotContain("مالک", err, StringComparison.Ordinal);
        Assert.Contains("مدیر", err, StringComparison.Ordinal);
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

        var page = await _panel!.NewPanelPageAsync();
        await page.GotoAsync($"{PanelOrigin}/operator/index.html");
        var fontsOk = await page.EvaluateAsync<bool>(@"async () => {
          const normFamily = f => String(f || '').replace(/['""]/g, '').trim().toLowerCase();
          const specs = [
            { spec: '400 16px Vazirmatn', weight: '400' },
            { spec: '500 16px Vazirmatn', weight: '500' },
            { spec: '700 16px Vazirmatn', weight: '700' },
            { spec: '900 16px Vazirmatn', weight: '900' },
          ];
          for (const { spec, weight } of specs) {
            const loaded = await document.fonts.load(spec);
            if (!loaded || loaded.length === 0) return false;
            const inSet = [...document.fonts].some(ff =>
              normFamily(ff.family) === 'vazirmatn'
              && ff.status === 'loaded'
              && String(ff.weight) === weight);
            if (!inSet) return false;
          }
          return true;
        }");
        Assert.True(fontsOk);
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
        await page.WaitForSelectorAsync(".cp-more-logout-row[data-action='logout']");
        await page.ClickAsync(".cp-more-logout-row[data-action='logout']");
        await page.WaitForSelectorAsync("#login:not(.hidden)");
        Assert.True(await page.Locator("#app").IsHiddenAsync());
    }

    [Fact]
    public async Task W1_T12_focus_visible_uses_outline_not_box_shadow_on_buttons()
    {
        var page = await _panel!.NewPanelPageAsync();
        await page.GotoAsync($"{PanelOrigin}/operator/index.html");
        await page.FocusAsync("#loginBtn");
        var probe = await page.EvaluateAsync<string>(@"() => {
          const b = document.getElementById('loginBtn');
          b.focus();
          const s = getComputedStyle(b);
          return [s.outlineWidth, s.outlineStyle, s.boxShadow].join('|');
        }");
        var parts = probe.Split('|');
        Assert.Contains("2px", parts[0], StringComparison.Ordinal);
        Assert.Contains("solid", parts[1], StringComparison.Ordinal);
        Assert.True(string.IsNullOrWhiteSpace(parts[2]) || parts[2] == "none", "focus ring must not rely on box-shadow");
    }

    [Fact]
    public async Task W1_T05b_dark_theme_tokens_on_login_surfaces()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", "manager");
        await page.FillAsync("#pin", "1234");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#grid .tile");
        await page.EvaluateAsync(@"() => window.cpApplyTheme('dark')");
        await page.WaitForFunctionAsync(@"() => document.documentElement.getAttribute('data-theme') === 'dark'");
        var panelBg = await page.EvaluateAsync<string>(
            @"() => getComputedStyle(document.querySelector('section.panel')).backgroundColor");
        Assert.Equal("rgb(18, 24, 28)", panelBg);
        var lockup = await page.GetAttributeAsync("#appHeaderMark", "src") ?? "";
        Assert.Contains("checkpoint-mark-dark.svg", lockup, StringComparison.Ordinal);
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
    [InlineData(360, 640)]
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
        var tabProbe = await page.EvaluateAsync<string>(@"() => {
          const w = window.innerWidth;
          return [...document.querySelectorAll('#navBottomNav .nav-bottom-tab')].map(btn => {
            const r = btn.getBoundingClientRect();
            const cx = r.left + r.width / 2;
            const cy = r.top + r.height / 2;
            const hit = document.elementFromPoint(cx, cy);
            const hittable = !!(hit && (hit === btn || btn.contains(hit)));
            return [r.x, r.x + r.width, w, hittable ? 1 : 0].join(':');
          }).join('|');
        }");
        foreach (var chunk in tabProbe.Split('|', StringSplitOptions.RemoveEmptyEntries))
        {
            var p = chunk.Split(':');
            Assert.Equal(4, p.Length);
            var x = double.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture);
            var right = double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture);
            Assert.True(x >= -0.5 && right <= w + 0.5, $"tab out of viewport: {chunk}");
            Assert.Equal("1", p[3]);
        }

        await page.ClickAsync("#navBottomNav .nav-bottom-tab[data-nav-target=\"pending\"]");
        Assert.Equal("pending", await page.GetAttributeAsync("#app", "data-nav-active"));

        if (w <= 360)
        {
            var pad = await page.EvaluateAsync<double>(@"() => {
              const sc = document.getElementById('appMainScroll');
              return sc ? parseFloat(getComputedStyle(sc).paddingBottom) : 0;
            }");
            Assert.InRange(pad, 100, 125);
        }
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

    [Fact]
    public async Task W1_T03b_pending_lists_render_empty_placeholders_after_login()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", "operator");
        await page.FillAsync("#pin", "1111");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#app:not(.hidden)");
        await page.EvaluateAsync(@"async () => {
          await refreshManualSettle();
          await refreshPendingC2c();
          await refreshPendingWalletTopups();
        }");
        await page.WaitForFunctionAsync(@"() => !!document.querySelector('#pendingWalletList .pending-empty')?.textContent?.trim()");
        var manual = await page.EvaluateAsync<string>(
            @"() => document.querySelector('#manualSettleList .pending-empty')?.textContent || ''");
        var c2c = await page.EvaluateAsync<string>(
            @"() => document.querySelector('#pendingC2cList .pending-empty')?.textContent || ''");
        var wallet = await page.EvaluateAsync<string>(
            @"() => document.querySelector('#pendingWalletList .pending-empty')?.textContent || ''");
        Assert.Contains("صف تسویه", manual, StringComparison.Ordinal);
        Assert.Contains("کارت‌به‌کارت", c2c, StringComparison.Ordinal);
        Assert.Contains("کیف پول", wallet, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(320, 568)]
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
        var walletCopy = await page.InnerTextAsync("#pendingWalletList .pending-empty");
        Assert.Contains("شارژ کیف پول در انتظاری وجود ندارد", walletCopy, StringComparison.Ordinal);
        var clearance = await page.EvaluateAsync<double>(@"() => {
          const li = document.querySelector('#pendingWalletList .pending-empty');
          const nav = document.getElementById('navBottomNav');
          const sc = document.getElementById('appMainScroll');
          if (!li || !nav || !sc) return -999;
          sc.scrollTop = sc.scrollHeight;
          return nav.getBoundingClientRect().top - li.getBoundingClientRect().bottom;
        }");
        Assert.True(clearance >= 2, $"wallet empty clearance {clearance}px at {w}x{h}");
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
    public async Task W1_T14_hamburger_and_topbar_hidden()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await page.SetViewportSizeAsync(390, 844);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", "operator");
        await page.FillAsync("#pin", "1111");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#navBottomNav");
        Assert.True(await page.EvaluateAsync<bool>(@"() => {
          const btn = document.getElementById('navMenuBtn');
          const bar = document.getElementById('navTopbar');
          const hidden = el => !el || getComputedStyle(el).display === 'none';
          return hidden(btn) && hidden(bar);
        }"));
    }

    [Fact]
    public async Task W1_T16_operator_more_sheet_omits_manager_only_rows()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await page.SetViewportSizeAsync(390, 844);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", "operator");
        await page.FillAsync("#pin", "1111");
        await page.ClickAsync("#loginBtn");
        await page.ClickAsync("#navBottomNav .nav-bottom-tab[data-nav-target=\"more\"]");
        await page.WaitForSelectorAsync("#cpMoreSheet .cp-more-dest-row");
        var body = await page.InnerTextAsync("#cpMoreSheet");
        Assert.Contains("گزارش", body, StringComparison.Ordinal);
        Assert.DoesNotContain("نرخ‌ها و تنظیمات", body, StringComparison.Ordinal);
        Assert.DoesNotContain("کاربران و امنیت", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task W1_T17_pending_badge_bottom_visible_when_count_positive()
    {
        await S3TestHelpers.ResetAsync(factory);
        var apiClient = factory.CreateClientWithKey();
        await S3TestHelpers.RegisterPc(apiClient, "PC-BADGE", PilotSeed.PcNormalGroupId);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(apiClient, "PC-BADGE", 1);
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);
        await S3TestHelpers.CheckpointAsync(apiClient, sessionId, S3TestHelpers.T(2026, 6, 3, 15, 0));
        await S3TestHelpers.CheckpointAsync(apiClient, sessionId, S3TestHelpers.T(2026, 6, 3, 14, 30));
        var page = await _panel!.NewPanelPageAsync();
        await page.SetViewportSizeAsync(390, 844);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", "operator");
        await page.FillAsync("#pin", "1111");
        await page.ClickAsync("#loginBtn");
        await page.EvaluateAsync(@"() => navGo('pending')");
        await OperatorPanelPlaywrightHelper.RefreshManualSettleAsync(page);
        await page.WaitForFunctionAsync(
            @"() => !!document.querySelector('#manualSettleList li:not(.pending-empty)')");
        await page.WaitForFunctionAsync(@"() => {
          const b = document.getElementById('navPendingBadgeBottom');
          return b && !b.classList.contains('hidden') && (b.textContent || '').trim().length > 0;
        }");
    }

    [Fact]
    public async Task W1_T30_owner_more_sheet_includes_manager_nav_rows()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await page.SetViewportSizeAsync(390, 844);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", "owner");
        await page.FillAsync("#pin", "5678");
        await page.ClickAsync("#loginBtn");
        await page.ClickAsync("#navBottomNav .nav-bottom-tab[data-nav-target=\"more\"]");
        await page.WaitForSelectorAsync("#cpMoreSheet .cp-more-dest-row");
        var body = await page.InnerTextAsync("#cpMoreSheet");
        Assert.Contains("نرخ‌ها و تنظیمات", body, StringComparison.Ordinal);
        Assert.Contains("کاربران و امنیت", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task W1_T31_no_demo_button_in_rendered_dom()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", "manager");
        await page.FillAsync("#pin", "1234");
        await page.ClickAsync("#loginBtn");
        Assert.True(await page.EvaluateAsync<bool>(@"() => {
          const t = document.body.innerText || '';
          if (/دموی|demo/i.test(t)) return false;
          return !document.querySelector('#navDemoBtn, [data-demo], button.demo');
        }"));
    }

    [Fact]
    public async Task W1_T32_close_session_selected_row_uses_accent_outline()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        await S3TestHelpers.EnableShiftsAsync(mgr, true);
        await S3TestHelpers.OpenShiftAsync(mgr);
        var apiClient = factory.CreateClientWithKey();
        await S3TestHelpers.RegisterPc(apiClient, "PC-CLOSE", PilotSeed.PcNormalGroupId);
        await S3TestHelpers.StartSession(apiClient, "PC-CLOSE");
        var page = await _panel!.NewPanelPageAsync();
        await page.SetViewportSizeAsync(390, 844);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", "manager");
        await page.FillAsync("#pin", "1234");
        await page.ClickAsync("#loginBtn");
        await page.ClickAsync("#navBottomNav .nav-bottom-tab[data-nav-target=\"shift\"]");
        await page.WaitForSelectorAsync("#closePreviewBtn", new() { State = WaitForSelectorState.Visible });
        await page.ClickAsync("#closePreviewBtn");
        await page.WaitForSelectorAsync("#closeSessionList button[data-action='settle']");
        await page.ClickAsync("#closeSessionList button[data-action='settle']");
        await page.WaitForSelectorAsync("#closeSessionList .cp-close-session-selected");
        Assert.True(await page.EvaluateAsync<bool>(@"() => {
          const row = document.querySelector('.cp-close-session-selected');
          if (!row) return false;
          const probe = document.createElement('span');
          probe.style.color = getComputedStyle(document.documentElement).getPropertyValue('--cp-accent').trim();
          document.body.appendChild(probe);
          const accentRgb = getComputedStyle(probe).color;
          probe.remove();
          const outline = getComputedStyle(row).outlineColor;
          const w = getComputedStyle(row).outlineWidth;
          const s = getComputedStyle(row).outlineStyle;
          return accentRgb === outline && w === '2px' && s === 'solid';
        }"));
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
