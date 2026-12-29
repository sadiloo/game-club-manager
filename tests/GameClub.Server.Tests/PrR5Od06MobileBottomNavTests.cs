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

    private static async Task LoginOperatorAsync(IPage page, int w, int h)
    {
        await page.SetViewportSizeAsync(w, h);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", "operator");
        await page.FillAsync("#pin", "1111");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#navBottomNav");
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
        await page.EvaluateAsync(@"() => cpConfirm({ title: 'تأیید', body: 'test', cancelLabel: 'انصراف', confirmLabel: 'تأیید' })");
        await page.WaitForSelectorAsync("#cpLayerRoot .cp-scrim:not(.hidden)");
        Assert.Equal("flex", await page.EvaluateAsync<string>(
            @"() => getComputedStyle(document.getElementById('navBottomNav')).display"));
        Assert.True(await page.EvaluateAsync<bool>(@"() => document.getElementById('navBottomNav').inert === true"));
    }
}