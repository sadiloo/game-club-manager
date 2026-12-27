using Microsoft.Playwright;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class OperatorPanelNavRedesignTests(GameClubWebApplicationFactory factory) : IAsyncLifetime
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
    public async Task playwright_sets_navigator_webdriver_for_all_pages_mode()
    {
        var page = await _panel!.LoginAsync();
        Assert.True(await page.EvaluateAsync<bool>("() => !!navigator.webdriver"));
    }

    [Fact]
    public async Task hidden_class_uses_display_none_important()
    {
        var page = await _panel!.NewPanelPageAsync();
        await page.GotoAsync($"{PanelOrigin}/operator/index.html");
        var important = await page.EvaluateAsync<bool>(
            @"() => {
              const el = document.createElement('p');
              el.id = 'navHiddenProbe';
              el.className = 'hidden';
              el.style.display = 'flex';
              document.body.appendChild(el);
              const d = getComputedStyle(el).display;
              el.remove();
              return d === 'none';
            }");
        Assert.True(important);
    }

    [Fact]
    public async Task nav_single_query_hides_shift_panel_on_hall_page()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", "manager");
        await page.FillAsync("#pin", "1234");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#app:not(.hidden)");
        await page.WaitForFunctionAsync(
            @"() => document.getElementById('app').getAttribute('data-nav-mode') === 'single'");
        var shiftDisplay = await page.EvaluateAsync<string>(
            "() => getComputedStyle(document.getElementById('shiftPanel')).display");
        Assert.Equal("none", shiftDisplay);
    }

    [Fact]
    public async Task mobile_drawer_first_nav_item_hittable_below_topbar()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await page.SetViewportSizeAsync(390, 844);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", "manager");
        await page.FillAsync("#pin", "1234");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#app:not(.hidden)");
        await page.ClickAsync("#navMenuBtn");
        await page.WaitForSelectorAsync("#navMenu.nav-drawer-open");
        await page.WaitForFunctionAsync(
            @"() => {
              const menu = document.getElementById('navMenu');
              const first = menu && menu.querySelector('.nav-item[data-nav-target=""hall""]');
              if (!menu || !first) return false;
              const tf = getComputedStyle(menu).transform;
              if (tf && tf !== 'none') {
                const m = new DOMMatrixReadOnly(tf);
                if (Math.abs(m.e) > 1) return false;
              }
              const r = first.getBoundingClientRect();
              const w = window.innerWidth;
              return r.width > 0 && r.height > 0 && r.left >= 0 && r.right <= w;
            }");
        var hittable = await page.EvaluateAsync<bool>(
            @"() => {
              const first = document.querySelector('#navMenu .nav-item[data-nav-target=""hall""]');
              if (!first) return false;
              const r = first.getBoundingClientRect();
              const x = r.left + r.width / 2;
              const y = r.top + r.height / 2;
              const hit = document.elementFromPoint(x, y);
              if (!hit) return false;
              const topbar = document.getElementById('navTopbar');
              if (topbar && topbar.contains(hit)) return false;
              return first === hit || first.contains(hit);
            }");
        Assert.True(hittable);
    }
}
