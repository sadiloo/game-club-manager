using Microsoft.Playwright;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class ChangeMyPasswordPlaywrightTests(GameClubWebApplicationFactory factory) : IAsyncLifetime
{
    private IPlaywright? _playwright;
    private IBrowser? _browser;
    private OperatorPanelPlaywrightHelper? _panel;

    public async Task InitializeAsync()
    {
        await S3TestHelpers.ResetAsync(factory);
        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync();
        _panel = new OperatorPanelPlaywrightHelper(factory, _browser);
    }

    public async Task DisposeAsync()
    {
        if (_panel is not null)
        {
            await _panel.DisposeAsync();
        }

        if (_browser is not null)
        {
            await _browser.DisposeAsync();
        }

        _playwright?.Dispose();
    }

    [Fact]
    public async Task T_UI_1_manager_desktop_shows_change_password_button()
    {
        var page = await _panel!.LoginAsync("manager", "1234");
        await page.SetViewportSizeAsync(1280, 960);
        await page.WaitForSelectorAsync("#changeMyPasswordBtn");
        var label = await page.GetAttributeAsync("#changeMyPasswordBtn", "aria-label");
        Assert.Equal("تغییر رمز من", label);
    }

    [Fact]
    public async Task T_UI_2_operator_has_no_change_password_button()
    {
        var page = await _panel!.LoginAsync();
        await page.SetViewportSizeAsync(1280, 960);
        Assert.Equal(0, await page.Locator("#changeMyPasswordBtn").CountAsync());
    }

    [Fact]
    public async Task T_UI_3_operator_has_no_change_password_accessible_name()
    {
        var page = await _panel!.LoginAsync();
        await page.SetViewportSizeAsync(1280, 960);
        Assert.Equal(0, await page.GetByRole(AriaRole.Button, new() { Name = "تغییر رمز من" }).CountAsync());
    }

    [Fact]
    public async Task T_UI_5_form_wrong_current_shows_field_error()
    {
        var page = await _panel!.LoginAsync("manager", "1234");
        await page.SetViewportSizeAsync(1280, 960);
        await page.ClickAsync("#changeMyPasswordBtn");
        await page.GetByLabel("رمز فعلی", new() { Exact = true }).FillAsync("0000");
        await page.GetByLabel("رمز جدید", new() { Exact = true }).FillAsync("8590");
        await page.GetByLabel("تکرار رمز جدید", new() { Exact = true }).FillAsync("8590");
        await page.GetByRole(AriaRole.Button, new() { Name = "ذخیرهٔ رمز جدید", Exact = true }).ClickAsync();
        await page.WaitForSelectorAsync(".cp-panel .cp-field-error");
        Assert.Equal(0, await page.Locator(".cp-server-error").CountAsync());
        Assert.Equal("", await page.GetByLabel("رمز فعلی", new() { Exact = true }).InputValueAsync());
        var err = await page.Locator(".cp-panel .cp-field-error").First.TextContentAsync();
        Assert.Contains("رمز فعلی درست نیست", err ?? "");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task T_UI_6_mobile_more_sheet_respects_role(bool manager)
    {
        var page = manager ? await _panel!.LoginAsync("manager", "1234") : await _panel!.LoginAsync();
        await page.SetViewportSizeAsync(390, 844);
        Assert.True(await page.Locator("#changeMyPasswordBtn").IsHiddenAsync());
        await page.ClickAsync("#navBottomNav [data-nav-target=more]");
        await page.WaitForSelectorAsync(".cp-more-theme-row");
        Assert.Equal(manager ? 1 : 0, await page.Locator("#changeMyPasswordMobileBtn").CountAsync());
        if (!manager) return;
        Assert.Equal(1, await page.Locator("#changeMyPasswordMobileBtn + .cp-more-theme-row").CountAsync());
        await page.ClickAsync("#changeMyPasswordMobileBtn");
        await page.GetByLabel("رمز فعلی", new() { Exact = true }).WaitForAsync();
    }

    [Fact]
    public async Task T_UI_7_operator_card_logout_only()
    {
        var page = await _panel!.LoginAsync();
        await page.SetViewportSizeAsync(1280, 960);
        await page.WaitForSelectorAsync("#logoutBtn");
        Assert.Equal(0, await page.Locator("#changeMyPasswordBtn").CountAsync());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task T_UI_8_bl3_reachability_after_064(bool manager)
    {
        var page = manager ? await _panel!.LoginAsync("manager", "1234") : await _panel!.LoginAsync();
        var routes = manager ? PanelSidebarOverlapE2eTests.ManagerRoutes : PanelSidebarOverlapE2eTests.OperatorRoutes;
        foreach (var (w,h) in new[] { (1280,960), (1280,720), (1024,768), (1024,480) })
        {
            await page.SetViewportSizeAsync(w, h);
            foreach (var route in routes)
            {
                await page.EvaluateAsync("id => { navGo(id); }", route);
                await page.WaitForFunctionAsync("id => document.querySelector('#app').dataset.navActive === id", route);
                var items = page.Locator("#navMenu .nav-item");
                Assert.Equal(routes.Length, await items.CountAsync());
                Assert.Equal(routes.Last(), await items.Last.GetAttributeAsync("data-nav-target"));
                await PanelSidebarOverlapE2eTests.AssertAllNavItemsReachableAsync(page);
                var footer = (await page.Locator("#navSidebarFooter").BoundingBoxAsync())!;
                var card = (await page.Locator("#navSidebarUser").BoundingBoxAsync())!;
                Assert.InRange(footer.Y + footer.Height, h - 49, h - 47);
                Assert.InRange(card.Width, 215, 217);
                Assert.InRange(card.Height, 47, 49);
                Assert.InRange(card.X, footer.X, footer.X + footer.Width - card.Width);
                Assert.InRange(card.Y, footer.Y, footer.Y + footer.Height - card.Height);
                await page.Locator("#logoutBtn").ClickAsync(new() { Trial = true });
                if (manager) await page.Locator("#changeMyPasswordBtn").ClickAsync(new() { Trial = true });
            }
        }
        await page.EvaluateAsync("""
            () => {
              const menu = document.querySelector('#navMenu');
              for (let i=0; i<24; i++) {
                const b = document.createElement('button');
                b.className = 'nav-item';
                b.textContent = 'probe ' + i;
                menu.appendChild(b);
              }
            }
            """);
        Assert.True(await page.Locator("#navMenu").EvaluateAsync<bool>("m => m.scrollHeight > m.clientHeight"));
        await PanelSidebarOverlapE2eTests.AssertAllNavItemsReachableAsync(page);
        await page.ClickAsync("#logoutBtn");
        await page.WaitForSelectorAsync("#loginBtn");
    }

    [Fact]
    public async Task T_UI_9_dialog_title_code_points()
    {
        var page = await _panel!.LoginAsync("manager", "1234");
        await page.SetViewportSizeAsync(1280, 960);
        await page.ClickAsync("#changeMyPasswordBtn");
        var title = await page.Locator(".cp-title").TextContentAsync();
        Assert.Equal("تغییر رمز من", title?.Trim());
        await page.GetByLabel("رمز فعلی", new() { Exact = true }).FillAsync("1234");
        await page.GetByLabel("رمز جدید", new() { Exact = true }).FillAsync("8590");
        await page.GetByLabel("تکرار رمز جدید", new() { Exact = true }).FillAsync("8590");
        await page.GetByRole(AriaRole.Button, new() { Name = "ذخیرهٔ رمز جدید", Exact = true }).ClickAsync();
        Assert.Equal("رمز تغییر کرد. نشست‌های دیگر بسته شدند.",
            await page.Locator(".cp-toast-success").TextContentAsync());
        await page.Locator(".cp-panel").WaitForAsync(new() { State = WaitForSelectorState.Hidden });
        // The panel does not auto-login on reload. Verify the current browser cookie directly.
        Assert.Equal(200, await page.EvaluateAsync<int>("async () => (await fetch('/api/operator/grid')).status"));
        Assert.True(await page.Locator("#changeMyPasswordBtn").IsVisibleAsync());
    }

    [Fact]
    public async Task T_UI_10_app_main_scroll_stable_under_scroll()
    {
        var page = await _panel!.LoginAsync("manager", "1234");
        await page.SetViewportSizeAsync(1280, 960);
        // 064 AC-5, M-8: only the main scroll container should move.
        const string boxes = """
            () => ['#appHeader','#navSidebarFooter','#navSidebarUser','#logoutBtn'].flatMap(id => {
              const {x,y,width,height} = document.querySelector(id).getBoundingClientRect();
              return [x,y,width,height];
            })
            """;
        var before = await page.EvaluateAsync<double[]>(boxes);
        await page.Locator("#appMainScroll").EvaluateAsync("""
            m => {
              const tall = document.createElement('div');
              tall.style.minHeight = '3200px';
              m.appendChild(tall);
              m.scrollTop = 900;
            }
            """);
        Assert.True(await page.Locator("#appMainScroll").EvaluateAsync<bool>("m => m.scrollTop >= 800"));
        var after = await page.EvaluateAsync<double[]>(boxes);
        for (int i = 0; i < before.Length; i++)
            Assert.InRange(Math.Abs(before[i] - after[i]), 0, 1);
        await PanelSidebarOverlapE2eTests.AssertAllNavItemsReachableAsync(page);
    }

    [Fact]
    public async Task T_UI_12_empty_submit_shows_locked_field_empty_messages()
    {
        var page = await _panel!.LoginAsync("manager", "1234");
        await page.SetViewportSizeAsync(1280, 960);
        await page.ClickAsync("#changeMyPasswordBtn");
        await page.GetByRole(AriaRole.Button, new() { Name = "ذخیرهٔ رمز جدید", Exact = true }).ClickAsync();
        var errors = await page.Locator(".cp-panel .cp-field-error").AllTextContentsAsync();
        Assert.Contains(errors, e => e.Contains("رمز فعلی را وارد کنید."));
        Assert.Contains(errors, e => e.Contains("رمز جدید را وارد کنید."));
        Assert.Contains(errors, e => e.Contains("رمز جدید را دوباره وارد کنید."));
        Assert.Equal(0, await page.Locator(".cp-server-error").CountAsync());
    }

    [Fact]
    public async Task T_UI_13_wrong_current_shows_only_field_error_and_clears_current_pin()
    {
        var page = await _panel!.LoginAsync("manager", "1234");
        await page.SetViewportSizeAsync(1280, 960);
        await page.ClickAsync("#changeMyPasswordBtn");
        await page.GetByLabel("رمز فعلی", new() { Exact = true }).FillAsync("0000");
        await page.GetByLabel("رمز جدید", new() { Exact = true }).FillAsync("8590");
        await page.GetByLabel("تکرار رمز جدید", new() { Exact = true }).FillAsync("8590");
        await page.GetByRole(AriaRole.Button, new() { Name = "ذخیرهٔ رمز جدید", Exact = true }).ClickAsync();
        await page.WaitForSelectorAsync(".cp-panel .cp-field-error");
        Assert.Equal(0, await page.Locator(".cp-server-error").CountAsync());
        Assert.Equal("", await page.GetByLabel("رمز فعلی", new() { Exact = true }).InputValueAsync());
    }

    [Fact]
    public async Task T_UI_14_client_blocks_short_new_pin_without_post()
    {
        var page = await _panel!.LoginAsync("manager", "1234");
        await page.SetViewportSizeAsync(1280, 960);
        var posts = 0;
        await page.RouteAsync("**/api/operator/auth/change-password", async route =>
        {
            posts++;
            await route.ContinueAsync();
        });
        await page.ClickAsync("#changeMyPasswordBtn");
        await page.GetByLabel("رمز فعلی", new() { Exact = true }).FillAsync("1234");
        await page.GetByLabel("رمز جدید", new() { Exact = true }).FillAsync("Ab1");
        await page.GetByLabel("تکرار رمز جدید", new() { Exact = true }).FillAsync("Ab1");
        await page.GetByRole(AriaRole.Button, new() { Name = "ذخیرهٔ رمز جدید", Exact = true }).ClickAsync();
        await page.WaitForSelectorAsync(".cp-panel .cp-field-error");
        var err = await page.Locator(".cp-panel .cp-field-error").First.TextContentAsync();
        Assert.Contains("۴ نویسه", err ?? "");
        Assert.Equal(0, posts);
    }

    [Fact]
    public async Task T_UI_15_escape_with_data_shows_discard_confirm()
    {
        var page = await _panel!.LoginAsync("manager", "1234");
        await page.SetViewportSizeAsync(1280, 960);
        await page.ClickAsync("#changeMyPasswordBtn");
        await page.GetByLabel("رمز فعلی", new() { Exact = true }).FillAsync("1234");
        await page.Keyboard.PressAsync("Escape");
        await page.WaitForSelectorAsync(".cp-title");
        Assert.Equal("تغییرات ذخیره نشده است", (await page.Locator(".cp-title").TextContentAsync())?.Trim());
        await page.GetByRole(AriaRole.Button, new() { Name = "ادامهٔ ویرایش", Exact = true }).ClickAsync();
        Assert.Equal("1234", await page.GetByLabel("رمز فعلی", new() { Exact = true }).InputValueAsync());
    }

    [Fact]
    public async Task T_UI_16_submit_busy_shows_saving_label_and_spinner()
    {
        var page = await _panel!.LoginAsync("manager", "1234");
        await page.SetViewportSizeAsync(1280, 960);
        await page.RouteAsync("**/api/operator/auth/change-password", async route =>
        {
            await Task.Delay(400);
            await route.ContinueAsync();
        });
        await page.ClickAsync("#changeMyPasswordBtn");
        await page.GetByLabel("رمز فعلی", new() { Exact = true }).FillAsync("1234");
        await page.GetByLabel("رمز جدید", new() { Exact = true }).FillAsync("8590");
        await page.GetByLabel("تکرار رمز جدید", new() { Exact = true }).FillAsync("8590");
        await page.GetByRole(AriaRole.Button, new() { Name = "ذخیرهٔ رمز جدید", Exact = true }).ClickAsync();
        var primary = page.Locator("button[data-cp=\"primary\"]");
        await primary.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.Contains("در حال ذخیره", await primary.TextContentAsync() ?? "");
        Assert.Equal(1, await primary.Locator(".cp-btn-spinner").CountAsync());
    }

    [Fact]
    public async Task T_UI_17_sidebar_key_button_has_svg_without_mask_clip()
    {
        var page = await _panel!.LoginAsync("manager", "1234");
        await page.SetViewportSizeAsync(1280, 960);
        Assert.Equal(1, await page.Locator("#changeMyPasswordBtn svg").CountAsync());
        var mask = await page.Locator("#changeMyPasswordBtn").EvaluateAsync<string>(
            "el => getComputedStyle(el).maskImage + '|' + getComputedStyle(el).webkitMaskImage");
        Assert.DoesNotContain("url(", mask);
    }

    [Fact]
    public async Task T_UI_18_form_includes_account_line_and_password_toggles()
    {
        var page = await _panel!.LoginAsync("manager", "1234");
        await page.SetViewportSizeAsync(1280, 960);
        await page.ClickAsync("#changeMyPasswordBtn");
        Assert.Contains("حساب شما:", await page.Locator(".change-pin-account").TextContentAsync() ?? "");
        Assert.Equal(1, await page.GetByRole(AriaRole.Button, new() { Name = "نمایش رمز فعلی" }).CountAsync());
        Assert.Equal(1, await page.GetByRole(AriaRole.Button, new() { Name = "نمایش رمز جدید" }).CountAsync());
        Assert.Equal(1, await page.GetByRole(AriaRole.Button, new() { Name = "نمایش تکرار رمز جدید" }).CountAsync());
        Assert.Equal("current-password",
            await page.GetByLabel("رمز فعلی", new() { Exact = true }).GetAttributeAsync("autocomplete"));
    }

    [Theory]
    [InlineData(390,844)]
    [InlineData(768,1024)]
    [InlineData(1023,768)]
    public async Task T_UI_11_mobile_footer_hidden_card_not_exposed(int w, int h)
    {
        var page = await _panel!.LoginAsync("manager", "1234");
        await page.SetViewportSizeAsync(w, h);
        Assert.True(await page.Locator("#navSidebarFooter").IsHiddenAsync());
        Assert.True(await page.Locator("#navSidebarUser").IsHiddenAsync());
        Assert.Equal(0, await page.GetByRole(AriaRole.Button, new() { Name = "تغییر رمز من" }).CountAsync());
        await page.Locator("#appHeaderMark").ClickAsync(new() { Trial = true });
    }
}
