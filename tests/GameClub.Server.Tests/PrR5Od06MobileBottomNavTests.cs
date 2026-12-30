using Microsoft.Playwright;

namespace GameClub.Server.Tests;

[Collection("server")]
[Trait("Category", "PrR5")]
public sealed class PrR5Od06MobileBottomNavTests(GameClubWebApplicationFactory factory) : IAsyncLifetime
{
    private const string PanelOrigin = OperatorPanelPlaywrightHelper.PanelOrigin;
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

    private static async Task LoginOperatorAsync(IPage page, int w, int h, bool waitBottomNav = true)
    {
        await page.SetViewportSizeAsync(w, h);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", "operator");
        await page.FillAsync("#pin", "1111");
        await page.ClickAsync("#loginBtn");
        if (waitBottomNav)
            await page.WaitForSelectorAsync("#navBottomNav");
        else
            await page.WaitForSelectorAsync("#app:not(.hidden)");
    }

    [Theory]
    [InlineData(390)]
    [InlineData(768)]
    public async Task T011_bottom_nav_rtl_order_and_labels(int width)
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await LoginOperatorAsync(page, width, 844);
        var labels = await page.EvaluateAsync<string[]>(@"() => {
          return [...document.querySelectorAll('#navBottomNav .nav-bottom-tab')]
            .map(b => (b.textContent || '').trim());
        }");
        Assert.Equal(
            new[] { "سالن", "در انتظارها", "مشتریان", "شیفت و صندوق", "بیشتر" },
            labels);
        var decreasing = await page.EvaluateAsync<bool>(@"() => {
          const xs = [...document.querySelectorAll('#navBottomNav .nav-bottom-tab')]
            .map(b => b.getBoundingClientRect().left);
          for (let i = 1; i < xs.length; i++) if (xs[i] >= xs[i - 1]) return false;
          return true;
        }");
        Assert.True(decreasing);
    }

    [Fact]
    public async Task T012_shift_tab_label_verbatim()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await LoginOperatorAsync(page, 390, 844);
        var text = await page.InnerTextAsync("#navBottomNav .nav-bottom-tab[data-nav-target=\"shift\"]");
        Assert.Equal("شیفت و صندوق", text.Trim());
    }

    [Fact]
    public async Task T016_nav_aria_label_main()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await LoginOperatorAsync(page, 390, 844);
        Assert.Equal("ناوبری اصلی", await page.GetAttributeAsync("#navBottomNav", "aria-label"));
    }

    [Fact]
    public async Task T048_safe_area_custom_property_and_content_padding()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await LoginOperatorAsync(page, 390, 844);
        var baseline = await page.EvaluateAsync<string>(@"() => {
          const nav = document.getElementById('navBottomNav');
          const scroll = document.getElementById('appMainScroll');
          const pad0 = getComputedStyle(nav).paddingBottom;
          const h0 = nav.getBoundingClientRect().height;
          const content0 = scroll ? parseFloat(getComputedStyle(scroll).paddingBottom) : 0;
          return [pad0, Math.round(h0), content0].join('|');
        }");
        var parts = baseline.Split('|');
        Assert.Equal("0px", parts[0]);
        Assert.InRange(int.Parse(parts[1]), 63, 66);

        await page.EvaluateAsync(@"() => {
          document.documentElement.style.setProperty('--cp-safe-bottom', '34px');
        }");
        var after = await page.EvaluateAsync<string>(@"() => {
          const nav = document.getElementById('navBottomNav');
          const scroll = document.getElementById('appMainScroll');
          const pad = getComputedStyle(nav).paddingBottom;
          const h = Math.round(nav.getBoundingClientRect().height);
          const flush = Math.abs(nav.getBoundingClientRect().bottom - window.innerHeight) < 2;
          const tabsOk = [...document.querySelectorAll('#navBottomNav .nav-bottom-tab')].every(btn => {
            const b = btn.getBoundingClientRect().bottom;
            return b <= nav.getBoundingClientRect().bottom - 33;
          });
          const content = scroll ? parseFloat(getComputedStyle(scroll).paddingBottom) : 0;
          return [pad, h, flush ? 1 : 0, tabsOk ? 1 : 0, content].join('|');
        }");
        var a = after.Split('|');
        Assert.Equal("34px", a[0]);
        Assert.InRange(int.Parse(a[1]), 96, 100);
        Assert.Equal("1", a[2]);
        Assert.Equal("1", a[3]);
        Assert.True(double.Parse(a[4], System.Globalization.CultureInfo.InvariantCulture) >= double.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture) + 33);

        await page.EvaluateAsync(@"() => document.documentElement.style.removeProperty('--cp-safe-bottom')");
        Assert.Equal("0px", await page.EvaluateAsync<string>(
            @"() => getComputedStyle(document.getElementById('navBottomNav')).paddingBottom"));
    }

    [Fact]
    public async Task T065_nav_geometry_padding_gap_tab_height()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await LoginOperatorAsync(page, 390, 844);
        var probe = await page.EvaluateAsync<string>(@"() => {
          const ul = document.querySelector('#navBottomNav .nav-bottom-tabs');
          const pad = parseFloat(getComputedStyle(ul).paddingLeft);
          const gap = parseFloat(getComputedStyle(ul).gap) || 0;
          const tabH = document.querySelector('#navBottomNav .nav-bottom-tab')?.getBoundingClientRect().height ?? 0;
          return [pad, gap, tabH].join('|');
        }");
        var p = probe.Split('|');
        Assert.InRange(double.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture), 6, 10);
        Assert.InRange(double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture), 2, 6);
        Assert.InRange(double.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture), 46, 50);
    }

    [Fact]
    public async Task T069_more_sheet_dark_uses_surface_background()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await LoginOperatorAsync(page, 390, 844);
        await page.EvaluateAsync(@"() => window.cpApplyTheme('dark')");
        await page.ClickAsync("#navBottomNav .nav-bottom-tab[data-nav-target=\"more\"]");
        await page.WaitForSelectorAsync("#cpMoreSheet");
        var same = await page.EvaluateAsync<bool>(@"() => {
          const panel = document.getElementById('cpMoreSheet');
          const probe = document.createElement('div');
          probe.style.backgroundColor = 'var(--cp-surface)';
          document.body.appendChild(probe);
          const want = getComputedStyle(probe).backgroundColor;
          probe.remove();
          return getComputedStyle(panel).backgroundColor === want;
        }");
        Assert.True(same);
    }

    [Fact]
    public async Task T037_bottom_nav_visible_under_confirm_layer()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await LoginOperatorAsync(page, 390, 844);
        await page.ClickAsync("#navBottomNav .nav-bottom-tab[data-nav-target=\"more\"]");
        await page.WaitForSelectorAsync("#cpMoreSheet");
        Assert.Equal("flex", await page.EvaluateAsync<string>(
            @"() => getComputedStyle(document.getElementById('navBottomNav')).display"));
        Assert.True(await page.EvaluateAsync<bool>(@"() => document.getElementById('navBottomNav').inert === true"));
    }

    [Theory]
    [InlineData(390)]
    [InlineData(768)]
    public async Task FixR1_more_sheet_rows_geometry_padding_and_logout_colour(int width)
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await LoginOperatorAsync(page, width, 844);
        await page.ClickAsync("#navBottomNav .nav-bottom-tab[data-nav-target=\"more\"]");
        await page.WaitForSelectorAsync(".cp-more-dest-row");
        var probe = await page.EvaluateAsync<string>(@"() => {
          const dest = document.querySelector('.cp-more-dest-row');
          const logout = document.querySelector('.cp-more-logout-row');
          const wantErr = document.createElement('div');
          wantErr.style.color = 'var(--cp-error-fg)';
          document.body.appendChild(wantErr);
          const errFg = getComputedStyle(wantErr).color;
          wantErr.remove();
          const wantSurf2 = document.createElement('div');
          wantSurf2.style.backgroundColor = 'var(--cp-surface2)';
          document.body.appendChild(wantSurf2);
          const surf2 = getComputedStyle(wantSurf2).backgroundColor;
          wantSurf2.remove();
          const ds = dest ? getComputedStyle(dest) : null;
          const ls = logout ? getComputedStyle(logout) : null;
          const destH = dest ? dest.getBoundingClientRect().height : 0;
          const destPad = ds ? parseFloat(ds.paddingTop) : -1;
          const destBorder = ds ? ds.borderTopWidth : '';
          const destBg = ds ? ds.backgroundColor : '';
          const logoutColor = ls ? ls.color : '';
          return [destH, destPad, destBorder, destBg, surf2, logoutColor, errFg].join('|');
        }");
        var p = probe.Split('|');
        var destH = double.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture);
        Assert.True(destH is >= 43.5 and <= 44.5, $"FIX-R1-2: cp-more-dest-row height must be 44px, got {destH}");
        var destPad = double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture);
        Assert.True(destPad is >= 9.5 and <= 10.5, $"FIX-R1-2: cp-more-dest-row padding must be 10px, got {destPad}");
        Assert.True(p[2] == "0px", "FIX-R1-2: cp-more-dest-row must have no border, got " + p[2]);
        Assert.True(p[4] == p[3], "FIX-R1-2: cp-more-dest-row background must be var(--cp-surface2)");
        Assert.True(p[6] == p[5], "FIX-R1-2: cp-more-logout-row color must be var(--cp-error-fg)");
    }

    [Theory]
    [InlineData(390)]
    [InlineData(768)]
    public async Task FixR1_more_sheet_title_16px_bold(int width)
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await LoginOperatorAsync(page, width, 844);
        await page.ClickAsync("#navBottomNav .nav-bottom-tab[data-nav-target=\"more\"]");
        await page.WaitForSelectorAsync("#cpMoreSheet .cp-title");
        var title = await page.EvaluateAsync<string>(@"() => {
          const el = document.querySelector('#cpMoreSheet .cp-title');
          const cs = getComputedStyle(el);
          return [cs.fontSize, cs.fontWeight].join('|');
        }");
        var t = title.Split('|');
        Assert.True(t[0] == "16px", "FIX-R1-4: بیشتر sheet title must be 16px, got " + t[0]);
        Assert.True(t[1] is "700" or "bold", "FIX-R1-4: بیشتر title must be Bold (700), got " + t[1]);
    }

    [Fact]
    public async Task FixR1_more_sheet_close_hit_target_44px()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await LoginOperatorAsync(page, 390, 844);
        await page.ClickAsync("#navBottomNav .nav-bottom-tab[data-nav-target=\"more\"]");
        await page.WaitForSelectorAsync("#cpMoreSheet .cp-close");
        var size = await page.EvaluateAsync<string>(@"() => {
          const r = document.querySelector('#cpMoreSheet .cp-close').getBoundingClientRect();
          return [r.width, r.height].join('|');
        }");
        var s = size.Split('|');
        var cw = double.Parse(s[0], System.Globalization.CultureInfo.InvariantCulture);
        var ch = double.Parse(s[1], System.Globalization.CultureInfo.InvariantCulture);
        Assert.True(cw is >= 44 and <= 46, $"FIX-R1-5: more sheet close control width must be 44px, got {cw}");
        Assert.True(ch is >= 44 and <= 46, $"FIX-R1-5: more sheet close control height must be 44px, got {ch}");
    }

    [Theory]
    [InlineData(1280, "light")]
    [InlineData(1280, "dark")]
    public async Task FixR1_sidebar_pending_badge_uses_main_palette(int width, string theme)
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await LoginOperatorAsync(page, width, 900, waitBottomNav: false);
        if (theme == "dark") await page.EvaluateAsync(@"() => window.cpApplyTheme('dark')");
        // Read in the same browser task so a background list refresh cannot erase the fixture.
        var probe = await page.EvaluateAsync<string>(@"() => {
          const ul = document.getElementById('pendingC2cList') || document.getElementById('pendingWalletList');
          if (ul) {
            const li = document.createElement('li');
            ul.appendChild(li);
          }
          navPaintBadge();
          const el = document.getElementById('navPendingBadge');
          const cs = getComputedStyle(el);
          const aria = el.getAttribute('aria-label') || '';
          const wantBg = document.createElement('div');
          wantBg.style.backgroundColor = 'var(--cp-danger)';
          document.body.appendChild(wantBg);
          const wantFg = document.createElement('div');
          wantFg.style.color = 'var(--cp-surface)';
          document.body.appendChild(wantFg);
          const dangerBg = getComputedStyle(wantBg).backgroundColor;
          const surfFg = getComputedStyle(wantFg).color;
          wantBg.remove(); wantFg.remove();
          return [cs.backgroundColor, cs.color, dangerBg, surfFg, aria].join('|');
        }");
        var parts = probe.Split('|', 5);
        Assert.Equal(parts[2], parts[0]);
        Assert.Equal(parts[3], parts[1]);
        Assert.Contains("مورد در انتظار", parts[4]);
    }

    [Fact]
    public async Task FixR1_pending_tab_badge_does_not_overlap_label()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await LoginOperatorAsync(page, 390, 844);
        // Read in the same browser task so a background list refresh cannot erase the fixture.
        var ok = await page.EvaluateAsync<bool>(@"() => {
          const ul = document.getElementById('pendingWalletList');
          if (ul) {
            const li = document.createElement('li');
            ul.appendChild(li);
            const li2 = document.createElement('li');
            ul.appendChild(li2);
            const li3 = document.createElement('li');
            ul.appendChild(li3);
          }
          navPaintBadge();
          const tab = document.querySelector('#navBottomNav .nav-bottom-tab[data-nav-target=""pending""]');
          const badge = document.getElementById('navPendingBadgeBottom');
          if (!tab || !badge || badge.classList.contains('hidden')) return false;
          const tr = tab.getBoundingClientRect();
          const br = badge.getBoundingClientRect();
          const textBottom = tr.bottom - 4;
          return br.bottom <= textBottom && br.height <= 20;
        }");
        Assert.True(ok, "FIX-R1-6: pending badge must sit above the tab label without overlapping it");
    }

    [Theory]
    [InlineData(600)]
    [InlineData(1023)]
    public async Task FixR1_main_tabs_and_more_destination_navigate(int width)
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await LoginOperatorAsync(page, width, 900);
        await page.ClickAsync("#navBottomNav .nav-bottom-tab[data-nav-target=\"customers\"]");
        Assert.Equal("customers", await page.EvaluateAsync<string>(
            @"() => document.getElementById('app').getAttribute('data-nav-active')"));
        await page.ClickAsync("#navBottomNav .nav-bottom-tab[data-nav-target=\"more\"]");
        await page.WaitForSelectorAsync("#cpMoreSheet");
        await page.ClickAsync(".cp-more-dest-row[data-nav-target=\"reports\"]");
        await page.WaitForFunctionAsync(
            @"() => document.getElementById('app').getAttribute('data-nav-active') === 'reports'",
            null,
            new PageWaitForFunctionOptions { Timeout = 15000 });
        Assert.Equal("reports", await page.EvaluateAsync<string>(
            @"() => document.getElementById('app').getAttribute('data-nav-active')"));
    }

    [Fact]
    public async Task Capture_fix_r1_visual_screenshots()
    {
        if (Environment.GetEnvironmentVariable("PRR5_CAPTURE") != "1") return;
        await S3TestHelpers.ResetAsync(factory);
        const string outDir = "/opt/cursor/artifacts/pr-r5-fix-r1";
        Directory.CreateDirectory(outDir);
        var page = await _panel!.NewPanelPageAsync();
        foreach (var (w, name) in new[] { (390, "390"), (768, "768"), (1280, "1280") })
        {
            foreach (var theme in new[] { "light", "dark" })
            {
                var waitNav = w < 1024;
                await LoginOperatorAsync(page, w, 900, waitBottomNav: waitNav);
                await page.EvaluateAsync(@"() => window.cpApplyTheme('" + theme + @"')");
                await page.EvaluateAsync(@"() => {
                  const bottom = document.getElementById('navPendingBadgeBottom');
                  const side = document.getElementById('navPendingBadge');
                  if (bottom) { bottom.classList.remove('hidden'); bottom.textContent = '3'; }
                  if (side) { side.classList.remove('hidden'); side.textContent = '3'; }
                }");
                if (waitNav)
                {
                    await page.ScreenshotAsync(new PageScreenshotOptions
                    {
                        Path = $"{outDir}/{name}-{theme}-bottom-bar.png",
                        FullPage = false,
                    });
                    await page.ClickAsync("#navBottomNav .nav-bottom-tab[data-nav-target=\"more\"]");
                    await page.WaitForSelectorAsync("#cpMoreSheet");
                    await page.ScreenshotAsync(new PageScreenshotOptions
                    {
                        Path = $"{outDir}/{name}-{theme}-more-" + (w >= 600 ? "dialog" : "sheet") + ".png",
                        FullPage = false,
                    });
                }
                else
                {
                    await page.ScreenshotAsync(new PageScreenshotOptions
                    {
                        Path = $"{outDir}/{name}-{theme}-sidebar-badge.png",
                        FullPage = false,
                        Clip = new Clip { X = 0, Y = 0, Width = 280, Height = 520 },
                    });
                }
            }
        }
    }
}
