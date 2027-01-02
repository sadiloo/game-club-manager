using Microsoft.Playwright;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class PanelSidebarOverlapE2eTests(GameClubWebApplicationFactory factory) : IAsyncLifetime
{
    private const string PanelOrigin = "http://panel.test";
    private const string AssertAllNavItemsReachableScript = """
        () => {
          const assertItemReachable = (item) => {
            const header = document.getElementById('appHeader');
            const footer = document.getElementById('navSidebarFooter');
            const menu = document.getElementById('navMenu');
            if (!header || !footer || !menu) return { ok: false, why: 'missing-chrome' };
            const ir = item.getBoundingClientRect();
            const vh = window.innerHeight, vw = window.innerWidth;
            if (ir.top < 0 || ir.left < 0 || ir.bottom > vh || ir.right > vw)
              return { ok: false, why: 'viewport', target: item.getAttribute('data-nav-target') };
            const mr = menu.getBoundingClientRect();
            if (ir.top < mr.top - 0.5 || ir.bottom > mr.bottom + 0.5)
              return { ok: false, why: 'menu-visible', target: item.getAttribute('data-nav-target') };
            const hr = header.getBoundingClientRect();
            const fr = footer.getBoundingClientRect();
            const intersects = (a, b) => a.left < b.right && a.right > b.left && a.top < b.bottom && a.bottom > b.top;
            if (intersects(ir, hr)) return { ok: false, why: 'header', target: item.getAttribute('data-nav-target') };
            if (intersects(ir, fr)) return { ok: false, why: 'footer', target: item.getAttribute('data-nav-target') };
            const hit = (x, y) => {
              const el = document.elementFromPoint(x, y);
              return el === item || item.contains(el);
            };
            const pts = [
              [ir.left + ir.width / 2, ir.top + ir.height / 2],
              [ir.left + ir.width / 2, ir.top + 2],
              [ir.left + ir.width / 2, ir.bottom - 2],
            ];
            for (const [x, y] of pts) {
              if (!hit(x, y)) return { ok: false, why: 'hit', target: item.getAttribute('data-nav-target'), x, y };
            }
            return { ok: true };
          };
          const items = [...document.querySelectorAll('#navMenu .nav-item')];
          for (const item of items) {
            item.scrollIntoView({ block: 'nearest' });
            const r = assertItemReachable(item);
            if (!r.ok) return r;
          }
          return { ok: true };
        }
        """;

    private const string AssertLastProbeItemReachableScript = """
        () => {
          const assertItemReachable = (item) => {
            const header = document.getElementById('appHeader');
            const footer = document.getElementById('navSidebarFooter');
            const menu = document.getElementById('navMenu');
            if (!header || !footer || !menu) return { ok: false, why: 'missing-chrome' };
            const ir = item.getBoundingClientRect();
            const vh = window.innerHeight, vw = window.innerWidth;
            if (ir.top < 0 || ir.left < 0 || ir.bottom > vh || ir.right > vw)
              return { ok: false, why: 'viewport', target: item.getAttribute('data-nav-target') };
            const mr = menu.getBoundingClientRect();
            if (ir.top < mr.top - 0.5 || ir.bottom > mr.bottom + 0.5)
              return { ok: false, why: 'menu-visible', target: item.getAttribute('data-nav-target') };
            const hr = header.getBoundingClientRect();
            const fr = footer.getBoundingClientRect();
            const intersects = (a, b) => a.left < b.right && a.right > b.left && a.top < b.bottom && a.bottom > b.top;
            if (intersects(ir, hr)) return { ok: false, why: 'header', target: item.getAttribute('data-nav-target') };
            if (intersects(ir, fr)) return { ok: false, why: 'footer', target: item.getAttribute('data-nav-target') };
            const hit = (x, y) => {
              const el = document.elementFromPoint(x, y);
              return el === item || item.contains(el);
            };
            const pts = [
              [ir.left + ir.width / 2, ir.top + ir.height / 2],
              [ir.left + ir.width / 2, ir.top + 2],
              [ir.left + ir.width / 2, ir.bottom - 2],
            ];
            for (const [x, y] of pts) {
              if (!hit(x, y)) return { ok: false, why: 'hit', target: item.getAttribute('data-nav-target'), x, y };
            }
            return { ok: true };
          };
          const probes = [...document.querySelectorAll('#navMenu .nav-item[data-sidebar-probe="1"]')];
          const item = probes[probes.length - 1];
          if (!item) return { ok: false, why: 'no-probe' };
          item.scrollIntoView({ block: 'nearest' });
          return assertItemReachable(item);
        }
        """;

    internal static readonly string[] ManagerRoutes =
        ["hall", "customers", "pending", "shift", "reports", "settings", "security"];

    internal static readonly string[] OperatorRoutes =
        ["hall", "customers", "pending", "shift", "reports"];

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

    private async Task<IPage> LoginManagerAsync(int width, int height)
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await page.SetViewportSizeAsync(width, height);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", "manager");
        await page.FillAsync("#pin", "1234");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#grid .tile");
        return page;
    }

    internal static async Task AssertAllNavItemsReachableAsync(IPage page)
    {
        var result = await page.EvaluateAsync<ReachResult?>(AssertAllNavItemsReachableScript);
        Assert.NotNull(result);
        Assert.True(result!.Ok, $"nav item reachability failed: {result.Why} {result.Target}");
    }

    private static async Task NavGoAsync(IPage page, string pageId) =>
        await page.EvaluateAsync("id => { if (typeof navGo === 'function') navGo(id); }", pageId);

    [Fact]
    public async Task desktop_all_manager_routes_nav_items_reachable_1280x960()
    {
        var page = await LoginManagerAsync(1280, 960);
        foreach (var route in ManagerRoutes)
        {
            await NavGoAsync(page, route);
            await page.WaitForFunctionAsync(
                $"() => document.getElementById('app').getAttribute('data-nav-active') === '{route}'");
            await AssertAllNavItemsReachableAsync(page);
        }
    }

    [Fact]
    public async Task desktop_operator_routes_nav_items_reachable_1280x960()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await page.SetViewportSizeAsync(1280, 960);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", "operator");
        await page.FillAsync("#pin", "1111");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#grid .tile");
        Assert.Equal(5, await page.Locator("#navMenu .nav-item").CountAsync());

        foreach (var route in OperatorRoutes)
        {
            await NavGoAsync(page, route);
            await AssertAllNavItemsReachableAsync(page);
        }
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1024, 768)]
    public async Task desktop_settings_route_all_items_reachable_short_viewports(int w, int h)
    {
        var page = await LoginManagerAsync(w, h);
        await NavGoAsync(page, "settings");
        await AssertAllNavItemsReachableAsync(page);
    }

    [Theory]
    [InlineData(1280, 960)]
    [InlineData(1280, 720)]
    [InlineData(1024, 768)]
    [InlineData(1024, 500)]
    public async Task desktop_forced_overflow_last_probe_item_reachable(int w, int h)
    {
        var page = await LoginManagerAsync(w, h);
        const int extraCount = 12;
        await page.EvaluateAsync(
            """
            (n) => {
              const menu = document.getElementById('navMenu');
              if (!menu) throw new Error('no menu');
              for (let i = 0; i < n; i++) {
                const btn = document.createElement('button');
                btn.type = 'button';
                btn.className = 'nav-item';
                btn.setAttribute('data-nav-target', 'overflow-probe-' + i);
                btn.setAttribute('data-sidebar-probe', '1');
                btn.textContent = 'probe ' + i;
                menu.appendChild(btn);
              }
            }
            """,
            extraCount);
        var last = page.Locator("#navMenu .nav-item[data-sidebar-probe='1']").Last;
        await last.ScrollIntoViewIfNeededAsync();
        var probe = await page.EvaluateAsync<ReachResult?>(AssertLastProbeItemReachableScript);
        Assert.NotNull(probe);
        Assert.True(probe!.Ok, $"last overflow probe failed: {probe.Why}");
        var menuMetrics = await page.EvaluateAsync<string>(
            "() => { const m = document.getElementById('navMenu'); return m.scrollHeight + '/' + m.clientHeight; }");
        Assert.Contains('/', menuMetrics);
        var parts = menuMetrics.Split('/');
        Assert.True(int.Parse(parts[0]) > int.Parse(parts[1]), "menu must scroll when probe items appended");
    }

    [Fact]
    public async Task desktop_two_line_title_all_nav_items_reachable()
    {
        var page = await LoginManagerAsync(1280, 960);
        var wrapped = await page.EvaluateAsync<bool>(
            """
            () => {
              const col = document.querySelector('.app-header-titles');
              const h1 = document.querySelector('#appHeader h1');
              if (!col || !h1) return false;
              col.style.maxWidth = '72px';
              if (typeof navGo === 'function') navGo('settings');
              return h1.getClientRects().length >= 2 || h1.clientHeight > 56;
            }
            """);
        Assert.True(wrapped, "h1 must wrap to two lines for AC-3");
        await AssertAllNavItemsReachableAsync(page);
    }

    [Fact]
    public async Task desktop_footer_and_logout_boxes_match_base_golden_at_1280x960()
    {
        var page = await LoginManagerAsync(1280, 960);
        const double footerTop = 800, footerBottom = 912;
        const double logoutTop = 858, logoutBottom = 902;
        var boxes = await page.EvaluateAsync<BoxReport>(
            """
            () => {
              const f = document.getElementById('navSidebarFooter').getBoundingClientRect();
              const l = document.getElementById('logoutBtn').getBoundingClientRect();
              return { footerTop: f.top, footerBottom: f.bottom, logoutTop: l.top, logoutBottom: l.bottom };
            }
            """);
        Assert.InRange(boxes.FooterTop, footerTop - 1, footerTop + 1);
        Assert.InRange(boxes.FooterBottom, footerBottom - 1, footerBottom + 1);
        Assert.InRange(boxes.LogoutTop, logoutTop - 1, logoutTop + 1);
        Assert.InRange(boxes.LogoutBottom, logoutBottom - 1, logoutBottom + 1);
        var logoutHit = await page.EvaluateAsync<bool>(
            """
            () => {
              const b = document.getElementById('logoutBtn');
              const r = b.getBoundingClientRect();
              const el = document.elementFromPoint(r.left + r.width / 2, r.top + r.height / 2);
              return b.contains(el) || el === b;
            }
            """);
        Assert.True(logoutHit);
    }

    [Theory]
    [InlineData(390, 844)]
    [InlineData(1023, 768)]
    public async Task tablet_mobile_header_and_logo_hittable_bottom_nav_hall(int w, int h)
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await page.SetViewportSizeAsync(w, h);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", "manager");
        await page.FillAsync("#pin", "1234");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#navBottomNav");
        var headerOk = await page.EvaluateAsync<bool>(
            """
            () => {
              const h = document.getElementById('appHeader');
              const m = document.getElementById('appHeaderMark');
              if (!h || !m) return false;
              const hr = h.getBoundingClientRect();
              const mr = m.getBoundingClientRect();
              if (hr.width < 10 || hr.height < 10) return false;
              const hitH = document.elementFromPoint(hr.left + hr.width / 2, hr.top + hr.height / 2);
              const hitM = document.elementFromPoint(mr.left + mr.width / 2, mr.top + mr.height / 2);
              return (h === hitH || h.contains(hitH)) && (m === hitM || m.contains(hitM));
            }
            """);
        Assert.True(headerOk);
        var hallHit = await page.EvaluateAsync<bool>(
            """
            () => {
              const tab = document.querySelector('#navBottomNav .nav-bottom-tab[data-nav-target="hall"]');
              if (!tab) return false;
              const r = tab.getBoundingClientRect();
              const el = document.elementFromPoint(r.left + r.width / 2, r.top + r.height / 2);
              return tab === el || tab.contains(el);
            }
            """);
        Assert.True(hallHit);
    }

    [Fact]
    public async Task desktop_sidebar_nav_exposed_in_accessibility_tree()
    {
        var page = await LoginManagerAsync(1280, 960);
        var exposed = await page.EvaluateAsync<bool>(
            """
            () => {
              const nav = document.getElementById('navMenu');
              const h1 = document.querySelector('#appHeader h1');
              const theme = document.querySelector('#navSidebarFooter .cp-theme-toggle');
              const logout = document.getElementById('logoutBtn');
              const hidden = el => !el || !!el.closest('[aria-hidden="true"]');
              if (hidden(nav) || hidden(h1) || hidden(theme) || hidden(logout)) return false;
              return nav.getAttribute('aria-label') === 'بخش‌های پنل';
            }
            """);
        Assert.True(exposed);
    }

    [Fact]
    public async Task desktop_main_scrolls_inside_app_main_scroll_sidebar_stays_put()
    {
        var page = await LoginManagerAsync(1280, 960);
        const int scrollPx = 800;
        const int probeHeight = 3000;
        var scrolled = await page.EvaluateAsync<int>(
            """
            (args) => {
              const scroller = document.getElementById('appMainScroll');
              const tall = document.createElement('div');
              tall.id = 'sidebarOverlapScrollProbe';
              tall.style.height = args.probeHeight + 'px';
              scroller.appendChild(tall);
              const max = scroller.scrollHeight - scroller.clientHeight;
              const target = Math.min(args.scrollPx, max);
              scroller.scrollTop = target;
              return scroller.scrollTop;
            }
            """,
            new { scrollPx, probeHeight });

        var report = await page.EvaluateAsync<ScrollReport>(
            """
            () => {
              const scroller = document.getElementById('appMainScroll');
              const header = document.getElementById('appHeader');
              const footer = document.getElementById('navSidebarFooter');
              const logout = document.getElementById('logoutBtn');
              const hall = document.querySelector('#navMenu .nav-item[data-nav-target="hall"]');
              return {
                windowScrollY: window.scrollY,
                scrollerTop: scroller ? scroller.scrollTop : -1,
                scrollerIsOnlyOverflow: (() => {
                  const se = document.scrollingElement;
                  return se && se.scrollHeight <= se.clientHeight + 1;
                })(),
                headerTop: header.getBoundingClientRect().top,
                footerTop: footer.getBoundingClientRect().top,
                footerBottom: footer.getBoundingClientRect().bottom,
                logoutTop: logout.getBoundingClientRect().top,
                scrollerId: scroller ? scroller.id : '',
              };
            }
            """);

        Assert.Equal("appMainScroll", report.ScrollerId);
        Assert.True(scrolled >= scrollPx - 2, $"expected scroller scroll >= {scrollPx}, got {scrolled}");
        Assert.True(report.ScrollerTop >= scrollPx - 2, $"expected scroller scroll >= {scrollPx}, got {report.ScrollerTop}");
        Assert.True(report.WindowScrollY < 2, "window must not scroll on desktop");
        Assert.InRange(report.HeaderTop, -1, 1);
        Assert.InRange(report.FooterTop, 799, 801);
        Assert.InRange(report.FooterBottom, 911, 913);
        Assert.InRange(report.LogoutTop, 857, 859);
        await AssertAllNavItemsReachableAsync(page);
    }

    [Fact]
    public async Task desktop_sidebar_does_not_scroll_away_when_window_scroll_is_attempted()
    {
        var page = await LoginManagerAsync(1280, 960);
        await page.EvaluateAsync(
            """
            () => {
              const scroller = document.getElementById('appMainScroll');
              scroller.appendChild(Object.assign(document.createElement('div'), { style: 'height:2000px' }));
              window.scrollTo(0, 800);
            }
            """);
        var probe = await page.EvaluateAsync<ScrollAwayProbe>(
            """
            () => {
              const app = document.getElementById('app');
              const menu = document.getElementById('navMenu');
              const scroller = document.getElementById('appMainScroll');
              const a = getComputedStyle(app);
              const m = getComputedStyle(menu);
              const s = getComputedStyle(scroller);
              return {
                windowScrollY: window.scrollY,
                headerTop: document.getElementById('appHeader').getBoundingClientRect().top,
                menuPositionStatic: m.position === 'static',
                menuAlignStretch: m.alignSelf === 'stretch',
                appHeightDvh: a.height,
                scrollerOverflowAuto: s.overflowY === 'auto',
              };
            }
            """);
        Assert.True(probe.MenuPositionStatic && probe.MenuAlignStretch && probe.ScrollerOverflowAuto);
        Assert.True(probe.WindowScrollY < 2, "incomplete r2 literal grid let the window scroll and header moved");
        Assert.InRange(probe.HeaderTop, -1, 1);
    }

    [Theory]
    [InlineData(1280, 960, "desktop-1280x960")]
    [InlineData(1280, 720, "desktop-1280x720")]
    [InlineData(1024, 768, "desktop-1024x768")]
    public async Task capture_visual_artifacts_for_ui_ux_review(int w, int h, string name)
    {
        var page = await LoginManagerAsync(w, h);
        await NavGoAsync(page, "settings");
        await AssertAllNavItemsReachableAsync(page);
        var artifactDir = Environment.GetEnvironmentVariable("CHECKPOINT_ARTIFACTS_DIR");
        if (string.IsNullOrWhiteSpace(artifactDir))
        {
            artifactDir = Path.Combine(AppContext.BaseDirectory, "artifacts");
        }

        Directory.CreateDirectory(artifactDir);
        await page.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = Path.Combine(artifactDir, $"panel-sidebar-overlap-{name}.png"),
            FullPage = false,
        });
    }

    private sealed class ReachResult
    {
        public bool Ok { get; set; }
        public string? Why { get; set; }
        public string? Target { get; set; }
    }

    private sealed class BoxReport
    {
        public double FooterTop { get; set; }
        public double FooterBottom { get; set; }
        public double LogoutTop { get; set; }
        public double LogoutBottom { get; set; }
    }

    private sealed class ScrollReport
    {
        public double WindowScrollY { get; set; }
        public double ScrollerTop { get; set; }
        public bool ScrollerIsOnlyOverflow { get; set; }
        public double HeaderTop { get; set; }
        public double FooterTop { get; set; }
        public double FooterBottom { get; set; }
        public double LogoutTop { get; set; }
        public string ScrollerId { get; set; } = "";
    }

    private sealed class ScrollAwayProbe
    {
        public double WindowScrollY { get; set; }
        public double HeaderTop { get; set; }
        public bool MenuPositionStatic { get; set; }
        public bool MenuAlignStretch { get; set; }
        public string AppHeightDvh { get; set; } = "";
        public bool ScrollerOverflowAuto { get; set; }
    }
}
