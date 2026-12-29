using Microsoft.Playwright;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class ChangeMyPasswordPlaywrightTests(GameClubWebApplicationFactory factory) : IAsyncLifetime
{
    private const string Skip064Geometry = "064 panel-sidebar-overlap not merged to main; T-UI-8/10/11 required after merge.";

    private IPlaywright? _playwright;
    private IBrowser? _browser;
    private OperatorPanelPlaywrightHelper? _panel;

    public async Task InitializeAsync()
    {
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
        await page.GetByLabel("رمز فعلی").FillAsync("0000");
        await page.GetByLabel("رمز جدید", new() { Exact = true }).FillAsync("8590");
        await page.GetByLabel("تکرار رمز جدید").FillAsync("8590");
        await page.ClickAsync("button[data-cp=\"primary\"]");
        await page.WaitForSelectorAsync(".cp-field-error, .cp-server-error");
        var err = await page.Locator(".cp-field-error, .cp-server-error").First.TextContentAsync();
        Assert.Contains("رمز فعلی درست نیست", err ?? "");
    }

    [Fact]
    public async Task T_UI_6_mobile_hides_change_password_entry()
    {
        var page = await _panel!.LoginAsync("manager", "1234");
        await page.SetViewportSizeAsync(390, 844);
        Assert.Equal(0, await page.Locator("#changeMyPasswordBtn").CountAsync());
    }

    [Fact]
    public async Task T_UI_7_operator_card_logout_only()
    {
        var page = await _panel!.LoginAsync();
        await page.SetViewportSizeAsync(1280, 960);
        await page.WaitForSelectorAsync("#logoutBtn");
        Assert.Equal(0, await page.Locator("#changeMyPasswordBtn").CountAsync());
    }

    [Fact(Skip = Skip064Geometry)]
    public Task T_UI_8_bl3_reachability_after_064() => Task.CompletedTask;

    [Fact]
    public async Task T_UI_9_dialog_title_code_points()
    {
        var page = await _panel!.LoginAsync("manager", "1234");
        await page.SetViewportSizeAsync(1280, 960);
        await page.ClickAsync("#changeMyPasswordBtn");
        var title = await page.Locator(".cp-title").TextContentAsync();
        Assert.Equal("تغییر رمز من", title?.Trim());
    }

    [Fact(Skip = Skip064Geometry)]
    public Task T_UI_10_app_main_scroll_stable_under_scroll() => Task.CompletedTask;

    [Fact(Skip = Skip064Geometry)]
    public Task T_UI_11_mobile_footer_hidden_card_not_exposed() => Task.CompletedTask;
}
