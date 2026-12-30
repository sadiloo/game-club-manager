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
    public async Task mobile_bottom_nav_hall_tab_hittable_at_390()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.NewPanelPageAsync();
        await page.SetViewportSizeAsync(390, 844);
        await page.GotoAsync($"{PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", "manager");
        await page.FillAsync("#pin", "1234");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#app:not(.hidden)");
        await page.WaitForSelectorAsync("#navBottomNav");
        var topbarHidden = await page.EvaluateAsync<bool>(
            @"() => {
              const top = document.getElementById('navTopbar');
              if (!top) return true;
              return getComputedStyle(top).display === 'none' || top.classList.contains('hidden');
            }");
        Assert.True(topbarHidden);
        await page.WaitForFunctionAsync(@"() => {
          const tab = document.querySelector('#navBottomNav .nav-bottom-tab[data-nav-target=""hall""]');
          if (!tab) return false;
          const r = tab.getBoundingClientRect();
          return r.width >= 44 && r.height >= 44;
        }");
        var hittable = await page.EvaluateAsync<bool>(
            @"() => {
              const tab = document.querySelector('#navBottomNav .nav-bottom-tab[data-nav-target=""hall""]');
              if (!tab) return false;
              const r = tab.getBoundingClientRect();
              const hit = document.elementFromPoint(r.left + r.width / 2, r.top + r.height / 2);
              return hit === tab || tab.contains(hit);
            }");
        Assert.True(hittable);
    }
}
