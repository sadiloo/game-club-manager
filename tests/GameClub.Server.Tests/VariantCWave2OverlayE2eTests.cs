using System.Net.Http.Json;
using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class VariantCWave2OverlayE2eTests(GameClubWebApplicationFactory factory) : IAsyncLifetime
{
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

    private async Task<IPage> LoginManagerAsync()
    {
        var page = await _panel!.NewPanelPageAsync();
        await page.GotoAsync($"{OperatorPanelPlaywrightHelper.PanelOrigin}/operator/index.html?nav=single");
        await page.FillAsync("#username", "manager");
        await page.FillAsync("#pin", "1234");
        await page.ClickAsync("#loginBtn");
        await page.WaitForSelectorAsync("#grid .tile");
        return page;
    }

    [Fact]
    public async Task e2e_start_session_radio_change_refreshes_start_quote()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "TBL-QA", name = "میز ۱", groupId = PilotSeed.TableGroupId })).EnsureSuccessStatusCode();
        await mgr.PutAsJsonAsync(
            $"/api/operator/console-table-rates/{PilotSeed.TableGroupId}",
            new
            {
                cells = new[]
                {
                    new { playerCount = 1, mode = "Offline", isSpecialBand = false, hourlyToman = 40_000L },
                    new { playerCount = 2, mode = "Online", isSpecialBand = false, hourlyToman = 80_000L },
                },
            });

        var page = await _panel!.LoginAsync();
        await OperatorPanelPlaywrightHelper.RefreshGridAsync(page);
        await page.ClickAsync(".tile[data-station-id='TBL-QA']");
        await page.WaitForSelectorAsync("#cpLayerRoot .cp-panel:not(.hidden)");
        await page.WaitForFunctionAsync(
            "() => { const el = document.querySelector('[data-start-quote]'); return el && el.textContent && el.textContent.includes('40'); }");
        await page.ClickAsync("#cpLayerRoot input[type=radio][value='2']");
        await page.ClickAsync("#cpLayerRoot input[type=radio][value='Online']");
        await page.WaitForFunctionAsync(
            "() => { const el = document.querySelector('[data-start-quote]'); return el && el.textContent && el.textContent.includes('80'); }");
    }

    [Fact]
    public async Task e2e_transfer_preview_error_disables_confirm()
    {
        await S3TestHelpers.ResetAsync(factory);
        var api = factory.CreateClientWithKey();
        var op = await factory.CreateOperatorClientAsync();
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "CON-S", name = "کنسول مبدأ", groupId = PilotSeed.ConsoleGroupId })).EnsureSuccessStatusCode();
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "CON-D", name = "کنسول مقصد", groupId = PilotSeed.ConsoleGroupId })).EnsureSuccessStatusCode();
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(api, "CON-S", 1);

        var page = await _panel!.LoginAsync();
        await page.RouteAsync("**/transfer-preview**", async route =>
        {
            await route.FulfillAsync(new()
            {
                Status = 409,
                ContentType = "application/json",
                Body = """{"code":"station_busy","message":"این ایستگاه الان نمی‌تواند جلسه بگیرد."}""",
            });
        });
        await OperatorPanelPlaywrightHelper.RefreshGridAsync(page);
        await page.ClickAsync(".tile[data-station-id='CON-S']");
        await page.WaitForSelectorAsync("#sessionActions:not(.hidden)");
        await page.ClickAsync("#transferBtn");
        await page.WaitForSelectorAsync("#cpLayerRoot .cp-panel:not(.hidden)");
        await page.WaitForTimeoutAsync(800);
        await page.WaitForFunctionAsync(
            "() => { const b = document.querySelector('#cpLayerRoot [data-cp=primary]'); return b && b.disabled; }");
    }

    [Fact]
    public async Task e2e_start_session_two_players_online_posts_body()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "PS5-UI", name = "پلی‌استیشن", groupId = "ps5" })).EnsureSuccessStatusCode();
        await mgr.PutAsJsonAsync(
            "/api/operator/console-table-rates/ps5",
            new
            {
                cells = new[]
                {
                    new { playerCount = (int?)null, mode = "Online", isSpecialBand = false, hourlyToman = 55_000L },
                },
            });

        var page = await _panel!.LoginAsync();
        await OperatorPanelPlaywrightHelper.RefreshGridAsync(page);
        await page.ClickAsync(".tile[data-station-id='PS5-UI']");
        await page.WaitForSelectorAsync("#cpLayerRoot .cp-panel:not(.hidden)");
        await page.ClickAsync("#cpLayerRoot input[type=radio][value='2']");
        await page.ClickAsync("#cpLayerRoot input[type=radio][value='Online']");
        await page.ClickAsync("#cpLayerRoot [data-cp='primary']");
        await OperatorPanelPlaywrightHelper.ConfirmConsoleGamePickerAsync(page);
        await OperatorPanelPlaywrightHelper.WaitForTileStatusAsync(page, "PS5-UI", "Playing");

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var session = await db.Sessions.SingleAsync(s => s.StationId == "PS5-UI");
        Assert.Equal(2, session.PlayerCount);
        Assert.Equal(PlayMode.Online, session.Mode);
    }

    [Fact]
    public async Task e2e_users_add_form_shows_pin_helper_m26()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await LoginManagerAsync();
        await page.EvaluateAsync("() => { navGo('security'); }");
        await page.WaitForTimeoutAsync(300);
        await page.EvaluateAsync("() => { void w2UsersOpenForm(null); }");
        await page.WaitForSelectorAsync("#cpLayerRoot .cp-panel:not(.hidden)");
        var helper = await page.Locator("#cpLayerRoot [data-cp-field='pin'] .cp-field-helper").TextContentAsync();
        Assert.Contains("۴ تا ۳۲ نویسه؛ حروف انگلیسی و عدد", helper ?? "");
    }

    [Fact]
    public async Task e2e_console_rates_save_reload_persists_bl2()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await LoginManagerAsync();
        await page.EvaluateAsync("() => { navGo('settings'); w2SelectTab('consoleRates'); }");
        await page.WaitForSelectorAsync("#w2RatesHost .w2-rate-matrix input", new() { Timeout = 15000 });
        var cell = page.Locator("#w2RatesHost .w2-rate-matrix input").First;
        await cell.FillAsync("88001");
        await page.ClickAsync("#w2RatesSaveBtn");
        await page.WaitForTimeoutAsync(500);
        await page.EvaluateAsync("() => { w2SelectTab('stations'); w2SelectTab('consoleRates'); }");
        await page.WaitForTimeoutAsync(400);
        var val = await page.Locator("#w2RatesHost .w2-rate-matrix input").First.InputValueAsync();
        Assert.Equal("88001", val);
    }

    [Fact]
    public async Task e2e_m58_double_click_start_sends_one_post()
    {
        await S3TestHelpers.ResetAsync(factory);
        var api = factory.CreateClientWithKey();
        _ = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        await S3TestHelpers.RegisterPc(api, "PC-M58", PilotSeed.PcNormalGroupId);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);

        var page = await _panel!.LoginAsync();
        var postCount = 0;
        page.Request += (_, request) =>
        {
            if (string.Equals(request.Method, "POST", StringComparison.OrdinalIgnoreCase)
                && request.Url.Contains("PC-M58/start", StringComparison.Ordinal))
            {
                Interlocked.Increment(ref postCount);
            }
        };
        await OperatorPanelPlaywrightHelper.RefreshGridAsync(page);
        await page.ClickAsync(".tile[data-station-id='PC-M58']");
        await page.WaitForSelectorAsync("#cpLayerRoot .cp-panel:not(.hidden)");
        await page.WaitForFunctionAsync(
            "() => { const b = document.querySelector('#cpLayerRoot [data-cp=primary]'); return b && !b.disabled; }");
        await page.EvaluateAsync(
            @"() => {
              const b = document.querySelector('#cpLayerRoot [data-cp=primary]');
              if (!b) throw new Error('no primary');
              b.click();
              b.click();
            }");
        for (var i = 0; i < 30 && postCount < 1; i++)
        {
            await page.WaitForTimeoutAsync(100);
        }

        Assert.Equal(1, postCount);
        await OperatorPanelPlaywrightHelper.WaitForTileStatusAsync(page, "PC-M58", "Playing");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.Sessions.CountAsync(s => s.StationId == "PC-M58"));
    }

    [Fact]
    public async Task e2e_m59_sheet_primary_above_bottom_nav_hittable()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "TBL-HIT", name = "میز لمس", groupId = PilotSeed.TableGroupId })).EnsureSuccessStatusCode();

        var page = await _panel!.LoginAsync();
        await page.SetViewportSizeAsync(390, 844);
        await OperatorPanelPlaywrightHelper.RefreshGridAsync(page);
        await page.ClickAsync(".tile[data-station-id='TBL-HIT']");
        await page.WaitForSelectorAsync("#cpLayerRoot .cp-panel:not(.hidden)");
        var primaryOk = await page.EvaluateAsync<bool>(
            @"() => {
              const btn = document.querySelector('#cpLayerRoot [data-cp=primary]');
              const nav = document.getElementById('navBottomNav');
              if (!btn || !nav) return false;
              const r = btn.getBoundingClientRect();
              const hit = document.elementFromPoint(r.left + r.width / 2, r.top + r.height / 2);
              return hit === btn || btn.contains(hit);
            }");
        var cancelOk = await page.EvaluateAsync<bool>(
            @"() => {
              const btn = document.querySelector('#cpLayerRoot [data-cp=cancel]');
              if (!btn) return false;
              const r = btn.getBoundingClientRect();
              const hit = document.elementFromPoint(r.left + r.width / 2, r.top + r.height / 2);
              return hit === btn || btn.contains(hit);
            }");
        Assert.True(primaryOk);
        Assert.True(cancelOk);
    }

    [Fact]
    public async Task e2e_buffet_food_chips_map_m41()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        await mgr.PutAsJsonAsync(
            "/api/operator/catalog/items/m41-food",
            new
            {
                categoryId = "food",
                name = "M41-Food",
                kind = "Stocked",
                unitPriceToman = 2000,
                stockQuantity = 3,
                lowStockWarningThreshold = 1,
            });
        await mgr.PutAsJsonAsync(
            "/api/operator/catalog/items/m41-drink",
            new
            {
                categoryId = "drinks",
                name = "M41-Drink",
                kind = "Stocked",
                unitPriceToman = 1000,
                stockQuantity = 5,
                lowStockWarningThreshold = 1,
            });
        var page = await LoginManagerAsync();
        await page.EvaluateAsync("() => { navGo('settings'); w2SelectTab('buffet'); }");
        await page.WaitForSelectorAsync("#w2BuffetHost .w2-buffet-row", new() { Timeout = 60_000 });
        await page.WaitForSelectorAsync("#w2BuffetHost .w2-filter-chips");
        var texts = await page.Locator("#w2BuffetHost .w2-filter-chip").AllTextContentsAsync();
        Assert.Contains("تنقلات", texts);
        await page.Locator("#w2BuffetHost .w2-filter-chip", new() { HasText = "تنقلات" }).ClickAsync();
        await page.WaitForTimeoutAsync(300);
        var categories = await page.EvaluateAsync<string[]>(
            @"() => Array.from(document.querySelectorAll('#w2BuffetHost .w2-buffet-row'))
              .map(r => r.getAttribute('data-w2-category'))");
        Assert.NotEmpty(categories);
        Assert.All(categories, c => Assert.Equal("food", c));
        var visible = await page.Locator("#w2BuffetHost .w2-buffet-row").AllTextContentsAsync();
        Assert.Contains(visible, t => t.Contains("M41-Food"));
        Assert.DoesNotContain(visible, t => t.Contains("M41-Drink"));
    }

    [Fact]
    public async Task e2e_m46_operator_settings_crud_tabs_hidden_m46()
    {
        await S3TestHelpers.ResetAsync(factory);
        var page = await _panel!.LoginAsync("operator", "1111");
        await OperatorPanelPlaywrightHelper.RefreshGridAsync(page);
        await page.EvaluateAsync("() => { navGo('settings'); }");
        await page.WaitForTimeoutAsync(300);
        var active = await page.EvaluateAsync<string>(
            "() => document.getElementById('app')?.getAttribute('data-nav-active') || ''");
        Assert.Equal("hall", active);
        var shellVisible = await page.Locator("#w2SettingsShell").IsVisibleAsync();
        Assert.False(shellVisible);
        var bottomSettings = await page.Locator("#navBottomNav [data-nav-target='settings']").CountAsync();
        if (bottomSettings > 0)
        {
            var shown = await page.Locator("#navBottomNav [data-nav-target='settings']").IsVisibleAsync();
            Assert.False(shown);
        }
    }

    [Fact]
    public async Task e2e_m11_transfer_target_change_updates_both_legs()
    {
        await S3TestHelpers.ResetAsync(factory);
        var api = factory.CreateClientWithKey();
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        await mgr.PutAsJsonAsync(
            $"/api/operator/console-table-rates/{PilotSeed.ConsoleGroupId}",
            new
            {
                cells = new[]
                {
                    new { playerCount = 1, mode = "Offline", isSpecialBand = false, hourlyToman = 50_000L },
                },
            });
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "CON-M11A", name = "A", groupId = PilotSeed.ConsoleGroupId })).EnsureSuccessStatusCode();
        await mgr.PutAsJsonAsync(
            "/api/operator/console-table-rates/ps5",
            new
            {
                cells = new[]
                {
                    new { playerCount = 1, mode = "Offline", isSpecialBand = false, hourlyToman = 82_000L },
                },
            });
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "PS5-M11B", name = "B", groupId = "ps5" })).EnsureSuccessStatusCode();
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "PS5-M11C", name = "C", groupId = "ps5" })).EnsureSuccessStatusCode();
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        _ = await S3TestHelpers.StartSession(api, "CON-M11A", 1);

        var page = await _panel!.LoginAsync();
        await page.RouteAsync("**/transfer-preview**", async route =>
        {
            var url = route.Request.Url;
            var targetHourly = url.Contains("PS5-M11C", StringComparison.Ordinal) ? 91_000 : 82_000;
            var json =
                $$"""
                {
                  "sourceLeg": { "groupId": "console", "groupDisplayName": "کنسول", "hourlyToman": 50000, "mode": "Offline", "playerCount": 1 },
                  "targetLeg": { "groupId": "ps5", "groupDisplayName": "PS5", "hourlyToman": {{targetHourly}}, "mode": "Offline", "playerCount": 1 },
                  "explanationText": "test"
                }
                """;
            await route.FulfillAsync(new() { Status = 200, ContentType = "application/json", Body = json });
        });
        await OperatorPanelPlaywrightHelper.RefreshGridAsync(page);
        await page.ClickAsync(".tile[data-station-id='CON-M11A']");
        await page.WaitForSelectorAsync("#sessionActions:not(.hidden)");
        await page.ClickAsync("#transferBtn");
        await page.WaitForSelectorAsync("[data-transfer-preview]");
        await page.WaitForFunctionAsync(
            "() => (document.querySelector('[data-transfer-preview]')?.textContent || '').includes('82000')",
            null,
            new() { Timeout = 30_000 });
        var firstPreview = await page.Locator("[data-transfer-preview]").TextContentAsync();
        var radios = page.Locator("#cpLayerRoot input[type=radio][name='targetStationId']");
        Assert.True(await radios.CountAsync() >= 2);
        await radios.Nth(1).ClickAsync();
        await page.WaitForFunctionAsync(
            "() => (document.querySelector('[data-transfer-preview]')?.textContent || '').includes('91000')",
            null,
            new() { Timeout = 15_000 });
        var preview = await page.Locator("[data-transfer-preview]").TextContentAsync();
        Assert.Contains("50000", preview ?? "");
        Assert.Contains("91000", preview ?? "");
        Assert.NotEqual(firstPreview, preview);
    }

    [Fact]
    public async Task e2e_buffet_zero_stock_shows_out_of_stock_m56()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        await mgr.PutAsJsonAsync(
            "/api/operator/catalog/items/zero-ui",
            new
            {
                categoryId = "drinks",
                name = "خالی UI",
                kind = "Stocked",
                unitPriceToman = 1000,
                stockQuantity = 0,
                lowStockWarningThreshold = 1,
            });
        var page = await LoginManagerAsync();
        await page.EvaluateAsync("() => { navGo('settings'); w2SelectTab('buffet'); }");
        await page.WaitForSelectorAsync("#w2BuffetHost .w2-buffet-row", new() { Timeout = 15000 });
        var pill = page.Locator("#w2BuffetHost .w2-buffet-row", new() { HasText = "خالی UI" }).Locator(".w2-stock-pill");
        await pill.WaitForAsync();
        Assert.Equal("ناموجود", (await pill.TextContentAsync())?.Trim());
    }
}
