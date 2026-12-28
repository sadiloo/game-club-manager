using System.Net;
using System.Net.Http.Json;
using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameClub.Server.Tests;

/// <summary>
/// Issue #28: real Chromium coverage of S3-01..S3-15 against the live operator panel.
/// </summary>
[Collection("server")]
public sealed class S3OperatorPanelBrowserE2eTests(GameClubWebApplicationFactory factory) : IAsyncLifetime
{
    private readonly HttpClient _api = factory.CreateClientWithKey();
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
    public async Task s3_01_grid_shows_playing_amount_and_free_pc_without_amount()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-1", 1);
        await S3TestHelpers.RegisterPc(_api, "PC-FREE", PilotSeed.PcNormalGroupId);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        await S3TestHelpers.StartSession(_api, "PS5-1", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 30);

        var page = await _panel!.LoginAsync();
        await OperatorPanelPlaywrightHelper.RefreshGridAsync(page);
        await OperatorPanelPlaywrightHelper.WaitForTileStatusAsync(page, "PS5-1", "Playing");

        var ps5 = await page.Locator(".tile[data-station-id='PS5-1']").TextContentAsync();
        Assert.Contains("در حال بازی", ps5);
        Assert.Contains("55000", ps5);
        var pcStatus = await page.GetAttributeAsync(".tile[data-station-id='PC-FREE']", "data-status");
        Assert.Equal("Free", pcStatus);
        var pcText = OperatorPanelPlaywrightHelper.Normalize(await OperatorPanelPlaywrightHelper.TileTextAsync(page, "PC-FREE"));
        Assert.Contains("آزاد", pcText);
        Assert.DoesNotContain("55000", pcText);
        Assert.DoesNotContain("80000", pcText);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(SessionStatus.Open, (await db.Sessions.SingleAsync()).Status);
        var live = await op.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/operator/grid");
        Assert.Equal(55_000, live.EnumerateArray().First(e => e.GetProperty("id").GetString() == "PS5-1").GetProperty("amountToman").GetInt64());
    }

    [Fact]
    public async Task s3_02_one_tap_console_start_uses_defaults_and_audits_operator()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-1", 2);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);

        var page = await _panel!.LoginAsync();
        await page.ClickAsync(".tile[data-station-id='PS5-1']");
        await page.WaitForSelectorAsync("#cpLayerRoot .cp-panel:not(.hidden)");
        await page.ClickAsync("#cpLayerRoot [data-cp='primary']");
        await OperatorPanelPlaywrightHelper.ConfirmConsoleGamePickerAsync(page);
        await OperatorPanelPlaywrightHelper.WaitForTileStatusAsync(page, "PS5-1", "Playing");

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var session = await db.Sessions.SingleAsync();
        Assert.Equal(SessionStatus.Open, session.Status);
        Assert.Equal(2, session.PlayerCount);
        Assert.Equal(S3TestHelpers.T(2026, 6, 3, 14, 0).UtcDateTime, session.StartedAtUtc, TimeSpan.FromSeconds(1));
        var startAudit = await db.AuditLog.SingleAsync(a => a.Action == "session.start");
        Assert.NotNull(startAudit.ActorUserId);
    }

    [Fact]
    public async Task s3_03_console_pause_resume_open_bill_and_cash_confirm_110000()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-1", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        await S3TestHelpers.StartSession(_api, "PS5-1", 1);

        var page = await _panel!.LoginAsync();
        await OperatorPanelPlaywrightHelper.RefreshGridAsync(page);
        await page.ClickAsync(".tile[data-station-id='PS5-1']");
        await page.WaitForSelectorAsync("#sessionActions:not(.hidden)");
        factory.Clock.SetTehran(2026, 6, 3, 14, 30);
        await page.ClickAsync("#pauseBtn");
        await OperatorPanelPlaywrightHelper.WaitForTileStatusAsync(page, "PS5-1", "Paused");
        var pausedText = await OperatorPanelPlaywrightHelper.TileTextAsync(page, "PS5-1");
        Assert.Contains("متوقف", pausedText);
        Assert.Contains("55000", pausedText);

        await page.ClickAsync(".tile[data-station-id='PS5-1']");
        await page.WaitForSelectorAsync("#resumeBtn:not(.hidden)");
        factory.Clock.SetTehran(2026, 6, 3, 14, 50);
        await page.ClickAsync("#resumeBtn");
        await OperatorPanelPlaywrightHelper.WaitForTileStatusAsync(page, "PS5-1", "Playing");
        factory.Clock.SetTehran(2026, 6, 3, 15, 20);
        await OperatorPanelPlaywrightHelper.OpenConsoleBillAsync(page, "PS5-1");
        await OperatorPanelPlaywrightHelper.WaitForBillDetailContainsAsync(page, "110000");
        await OperatorPanelPlaywrightHelper.AddCashLineAsync(page, "110000");
        await OperatorPanelPlaywrightHelper.ConfirmBillAsync(page);
        await OperatorPanelPlaywrightHelper.WaitForTileStatusAsync(page, "PS5-1", "Free");

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(110_000, (await db.Invoices.SingleAsync()).CollectibleToman);
        Assert.Equal(SessionStatus.Closed, (await db.Sessions.SingleAsync()).Status);
    }

    [Fact]
    public async Task s3_04_playing_pc_hides_pause_and_pause_api_returns_409()
    {
        await S3TestHelpers.ResetAsync(factory);
        await S3TestHelpers.RegisterPc(_api, "PC-1", PilotSeed.PcNormalGroupId);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PC-1", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 30);

        var page = await _panel!.LoginAsync();
        await OperatorPanelPlaywrightHelper.RefreshGridAsync(page);
        await OperatorPanelPlaywrightHelper.WaitForTileStatusAsync(page, "PC-1", "Playing");
        var amountAt1430 = ParseTileAmount(await OperatorPanelPlaywrightHelper.TileTextAsync(page, "PC-1"));
        await page.ClickAsync(".tile[data-station-id='PC-1']");
        await page.WaitForSelectorAsync("#sessionActions:not(.hidden)");
        Assert.True(await page.Locator("#pauseBtn").EvaluateAsync<bool>("el => el.classList.contains('hidden')"));
        Assert.True(await page.Locator("#openBillBtn").EvaluateAsync<bool>("el => el.classList.contains('hidden')"));

        var op = await factory.CreateOperatorClientAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await op.PostAsync($"/api/operator/sessions/{sessionId}/pause", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _api.PostAsync($"/api/sessions/{sessionId}/pause", null)).StatusCode);

        factory.Clock.SetTehran(2026, 6, 3, 14, 40);
        await OperatorPanelPlaywrightHelper.RefreshGridAsync(page);
        await page.WaitForFunctionAsync(
            @"([stationId, previous]) => {
                const tile = document.querySelector(`.tile[data-station-id='${stationId}']`);
                if (!tile) return false;
                const digits = (tile.textContent || '').match(/[0-9]+/g);
                if (!digits || digits.length === 0) return false;
                return Number(digits[digits.length - 1]) > previous;
            }",
            new object[] { "PC-1", amountAt1430 });

        using var scope = factory.Services.CreateScope();
        Assert.Equal(SessionStatus.Open, (await scope.ServiceProvider.GetRequiredService<AppDbContext>().Sessions.SingleAsync()).Status);
    }

    [Fact]
    public async Task s3_05_frozen_bill_confirm_later_still_bills_450000()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-1", 2);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        await S3TestHelpers.StartSession(_api, "PS5-1", 2);
        factory.Clock.SetTehran(2026, 6, 3, 17, 36);

        var page = await _panel!.LoginAsync();
        await OperatorPanelPlaywrightHelper.RefreshGridAsync(page);
        await OperatorPanelPlaywrightHelper.OpenConsoleBillAsync(page, "PS5-1");
        await OperatorPanelPlaywrightHelper.WaitForBillDetailContainsAsync(page, "450000");
        factory.Clock.SetTehran(2026, 6, 3, 17, 40);
        await OperatorPanelPlaywrightHelper.AddCashLineAsync(page, "450000");
        await OperatorPanelPlaywrightHelper.ConfirmBillAsync(page);
        await OperatorPanelPlaywrightHelper.WaitForTileStatusAsync(page, "PS5-1", "Free");
        Assert.True(await page.Locator("#bill").EvaluateAsync<bool>("el => el.classList.contains('hidden')"));

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var invoice = await db.Invoices.SingleAsync();
        Assert.Equal(450_000, invoice.CollectibleToman);
        Assert.Equal(S3TestHelpers.T(2026, 6, 3, 17, 36).UtcDateTime, invoice.BilledToUtc, TimeSpan.FromSeconds(1));
        Assert.Equal(SessionStatus.Closed, (await db.Sessions.SingleAsync()).Status);
    }

    [Fact]
    public async Task s3_06_cancel_bill_keeps_playing_and_reopen_is_165000()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-1", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        await S3TestHelpers.StartSession(_api, "PS5-1", 1);
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);

        var page = await _panel!.LoginAsync();
        await OperatorPanelPlaywrightHelper.RefreshGridAsync(page);
        await OperatorPanelPlaywrightHelper.OpenConsoleBillAsync(page, "PS5-1");
        await OperatorPanelPlaywrightHelper.WaitForBillDetailContainsAsync(page, "110000");
        await OperatorPanelPlaywrightHelper.CancelBillAsync(page);
        await OperatorPanelPlaywrightHelper.RefreshGridAsync(page);
        await OperatorPanelPlaywrightHelper.WaitForTileStatusAsync(page, "PS5-1", "Playing");

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(SessionStatus.Open, (await db.Sessions.SingleAsync()).Status);
            Assert.Equal(1, await db.AuditLog.CountAsync(a => a.Action == "bill.cancel"));
        }

        factory.Clock.SetTehran(2026, 6, 3, 15, 30);
        await OperatorPanelPlaywrightHelper.OpenConsoleBillAsync(page, "PS5-1");
        await OperatorPanelPlaywrightHelper.WaitForBillDetailContainsAsync(page, "165000");
    }

    [Fact]
    public async Task s3_07_rounding_shows_91667_plus_3333_collect_95000()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-1", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        await S3TestHelpers.StartSession(_api, "PS5-1", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 50);

        var page = await _panel!.LoginAsync();
        await OperatorPanelPlaywrightHelper.RefreshGridAsync(page);
        await OperatorPanelPlaywrightHelper.OpenConsoleBillAsync(page, "PS5-1");
        await OperatorPanelPlaywrightHelper.WaitForBillDetailContainsAsync(page, "91667");
        var detail = OperatorPanelPlaywrightHelper.Normalize(await page.TextContentAsync("#billDetail"));
        Assert.Contains("جمع91667+رند3333=95000", detail);
        await OperatorPanelPlaywrightHelper.AddCashLineAsync(page, "95000");
        await OperatorPanelPlaywrightHelper.ConfirmBillAsync(page);

        using var scope = factory.Services.CreateScope();
        var invoice = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Invoices.SingleAsync();
        Assert.Equal(91_667, invoice.UnroundedPayableToman);
        Assert.Equal(95_000, invoice.CollectibleToman);
    }

    [Fact]
    public async Task s3_08_double_surcharge_collects_460000_with_two_audit_rows()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-1", 2);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        await S3TestHelpers.StartSession(_api, "PS5-1", 2);
        factory.Clock.SetTehran(2026, 6, 3, 17, 36);

        var page = await _panel!.LoginAsync();
        await OperatorPanelPlaywrightHelper.RefreshGridAsync(page);
        await OperatorPanelPlaywrightHelper.OpenConsoleBillAsync(page, "PS5-1");
        await OperatorPanelPlaywrightHelper.WaitForBillDetailContainsAsync(page, "450000");
        await page.ClickAsync("#surchargeBtn");
        await OperatorPanelPlaywrightHelper.WaitForBillDetailContainsAsync(page, "455000");
        await page.ClickAsync("#surchargeBtn");
        await OperatorPanelPlaywrightHelper.WaitForBillDetailContainsAsync(page, "460000");
        await OperatorPanelPlaywrightHelper.AddCashLineAsync(page, "460000");
        await OperatorPanelPlaywrightHelper.ConfirmBillAsync(page);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var invoice = await db.Invoices.SingleAsync();
        Assert.Equal(10_000, invoice.SurchargeToman);
        Assert.Equal(460_000, invoice.CollectibleToman);
        Assert.Equal(2, await db.AuditLog.CountAsync(a => a.Action == "bill.surcharge"));
    }

    [Fact]
    public async Task s3_09_split_cash_and_card_reader_280000()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-1", 3);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        await S3TestHelpers.StartSession(_api, "PS5-1", 3);
        factory.Clock.SetTehran(2026, 6, 3, 15, 45);

        var page = await _panel!.LoginAsync();
        await OperatorPanelPlaywrightHelper.RefreshGridAsync(page);
        await OperatorPanelPlaywrightHelper.OpenConsoleBillAsync(page, "PS5-1");
        await OperatorPanelPlaywrightHelper.WaitForBillDetailContainsAsync(page, "280000");
        await OperatorPanelPlaywrightHelper.AddCashLineAsync(page, "200000");
        await OperatorPanelPlaywrightHelper.AddCardLineAsync(page, "80000");
        await OperatorPanelPlaywrightHelper.ConfirmBillAsync(page);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var lines = await db.PaymentLines.OrderBy(p => p.Id).ToListAsync();
        Assert.Equal(2, lines.Count);
        Assert.Contains(lines, l => l.Method == PaymentMethod.Cash && l.AmountToman == 200_000);
        Assert.Contains(lines, l => l.Method == PaymentMethod.CardReader && l.AmountToman == 80_000);
        Assert.Equal(280_000, (await db.Invoices.SingleAsync()).CollectibleToman);
    }

    [Fact]
    public async Task s3_10_card_to_card_stays_pending_until_list_confirm()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        await manager.PutAsJsonAsync("/api/operator/destination-cards/card-a", new { label = "card A" });
        await S3TestHelpers.RegisterPc(_api, "PC-1", PilotSeed.PcNormalGroupId);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PC-1", 1);
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);
        await S3TestHelpers.CheckpointAsync(_api, sessionId, S3TestHelpers.T(2026, 6, 3, 15, 0));
        (await _api.PostAsync($"/api/sessions/{sessionId}/stop", null)).EnsureSuccessStatusCode();

        var page = await _panel!.LoginAsync();
        await OperatorPanelPlaywrightHelper.RefreshGridAsync(page);
        await OperatorPanelPlaywrightHelper.WaitForTileStatusAsync(page, "PC-1", "Waiting for payment");
        await page.ClickAsync(".tile[data-station-id='PC-1']");
        await page.WaitForSelectorAsync("#bill:not(.hidden)");
        await OperatorPanelPlaywrightHelper.WaitForBillDetailContainsAsync(page, "80000");
        await OperatorPanelPlaywrightHelper.AddC2cLineAsync(page, "80000", "card-a", "1234");
        await OperatorPanelPlaywrightHelper.ConfirmBillAsync(page);
        await OperatorPanelPlaywrightHelper.WaitForTileStatusAsync(page, "PC-1", "Free");
        await page.WaitForSelectorAsync("#pendingC2cList li:not(.pending-empty)");

        using (var scope = factory.Services.CreateScope())
        {
            var line = await scope.ServiceProvider.GetRequiredService<AppDbContext>().PaymentLines.SingleAsync();
            Assert.Equal(PaymentConfirmationStatus.Pending, line.ConfirmationStatus);
            Assert.Equal("1234", line.Reference);
            Assert.Equal("card-a", line.DestinationCardId);
        }

        await page.Locator("#pendingC2cList button", new() { HasText = "تأیید" }).ClickAsync();
        await page.WaitForFunctionAsync("() => !document.querySelector('#pendingC2cList li:not(.pending-empty)')");

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(PaymentConfirmationStatus.Confirmed, (await db.PaymentLines.SingleAsync()).ConfirmationStatus);
            Assert.Contains(await db.AuditLog.Select(a => a.Action).ToListAsync(), a => a == "payment.card_to_card_confirmed");
        }
    }

    [Fact]
    public async Task s3_11_pc_logout_normal_80000_and_vip_130000()
    {
        await S3TestHelpers.ResetAsync(factory);
        await S3TestHelpers.RegisterPc(_api, "PC-V", PilotSeed.PcVipGroupId);
        await S3TestHelpers.RegisterPc(_api, "PC-N", PilotSeed.PcNormalGroupId);
        factory.Clock.SetTehran(2026, 6, 3, 2, 0);
        var vipId = await S3TestHelpers.StartSession(_api, "PC-V", 1);
        factory.Clock.SetTehran(2026, 6, 3, 3, 0);
        await S3TestHelpers.CheckpointAsync(_api, vipId, S3TestHelpers.T(2026, 6, 3, 3, 0));
        (await _api.PostAsync($"/api/sessions/{vipId}/stop", null)).EnsureSuccessStatusCode();

        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var normalId = await S3TestHelpers.StartSession(_api, "PC-N", 1);
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);
        await S3TestHelpers.CheckpointAsync(_api, normalId, S3TestHelpers.T(2026, 6, 3, 15, 0));
        (await _api.PostAsync($"/api/sessions/{normalId}/stop", null)).EnsureSuccessStatusCode();

        var page = await _panel!.LoginAsync();
        await OperatorPanelPlaywrightHelper.RefreshGridAsync(page);
        await OperatorPanelPlaywrightHelper.WaitForTileStatusAsync(page, "PC-N", "Waiting for payment");
        Assert.Contains("80000", await OperatorPanelPlaywrightHelper.TileTextAsync(page, "PC-N"));
        await page.ClickAsync(".tile[data-station-id='PC-N']");
        await page.WaitForSelectorAsync("#bill:not(.hidden)");
        await OperatorPanelPlaywrightHelper.WaitForBillDetailContainsAsync(page, "80000");
        await OperatorPanelPlaywrightHelper.AddCashLineAsync(page, "80000");
        await OperatorPanelPlaywrightHelper.ConfirmBillAsync(page);
        await OperatorPanelPlaywrightHelper.WaitForTileStatusAsync(page, "PC-N", "Free");

        await OperatorPanelPlaywrightHelper.WaitForTileStatusAsync(page, "PC-V", "Waiting for payment");
        Assert.Contains("130000", await OperatorPanelPlaywrightHelper.TileTextAsync(page, "PC-V"));
        await page.ClickAsync(".tile[data-station-id='PC-V']");
        await page.WaitForSelectorAsync("#bill:not(.hidden)");
        await OperatorPanelPlaywrightHelper.WaitForBillDetailContainsAsync(page, "130000");
        await OperatorPanelPlaywrightHelper.AddCashLineAsync(page, "130000");
        await OperatorPanelPlaywrightHelper.ConfirmBillAsync(page);
        await OperatorPanelPlaywrightHelper.WaitForTileStatusAsync(page, "PC-V", "Free");

        using var scope = factory.Services.CreateScope();
        var invoices = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Invoices.ToListAsync();
        Assert.Contains(invoices, i => i.CollectibleToman == 80_000);
        Assert.Contains(invoices, i => i.CollectibleToman == 130_000);
    }

    [Fact]
    public async Task s3_12_dead_pc_auto_close_waiting_bill_80000()
    {
        await S3TestHelpers.ResetAsync(factory);
        await S3TestHelpers.RegisterPc(_api, "PC-D", PilotSeed.PcNormalGroupId);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PC-D", 1);
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);
        await S3TestHelpers.CheckpointAsync(_api, sessionId, S3TestHelpers.T(2026, 6, 3, 15, 0));
        factory.Clock.SetTehran(2026, 6, 3, 15, 10);
        (await _api.PostAsync("/api/internal/dead-pc-sweep", null)).EnsureSuccessStatusCode();

        using (var scope = factory.Services.CreateScope())
        {
            var pending = await scope.ServiceProvider.GetRequiredService<AppDbContext>().PendingBills.SingleAsync();
            Assert.Equal(80_000, pending.CollectibleToman);
            Assert.Equal("auto-close", pending.StopReason);
        }

        var page = await _panel!.LoginAsync();
        await OperatorPanelPlaywrightHelper.RefreshGridAsync(page);
        await OperatorPanelPlaywrightHelper.WaitForTileStatusAsync(page, "PC-D", "Waiting for payment");
        Assert.Contains("80000", await OperatorPanelPlaywrightHelper.TileTextAsync(page, "PC-D"));
        await page.ClickAsync(".tile[data-station-id='PC-D']");
        await page.WaitForSelectorAsync("#bill:not(.hidden)");
        await OperatorPanelPlaywrightHelper.WaitForBillDetailContainsAsync(page, "80000");
        await OperatorPanelPlaywrightHelper.AddCashLineAsync(page, "80000");
        await OperatorPanelPlaywrightHelper.ConfirmBillAsync(page);
        await OperatorPanelPlaywrightHelper.WaitForTileStatusAsync(page, "PC-D", "Free");
    }

    [Fact]
    public async Task s3_13a_manual_settle_option_a_opens_80000_bill()
    {
        var sessionId = await SeedManualSettleAsync("PC-MS1");
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);
        var page = await _panel!.LoginAsync();
        await OperatorPanelPlaywrightHelper.RefreshManualSettleAsync(page);
        await page.WaitForSelectorAsync("#manualSettleList li:not(.pending-empty)");
        await page.GetByRole(AriaRole.Button, new() { Name = "صورتحساب تا چک‌پوینت" }).ClickAsync();
        await page.WaitForSelectorAsync("#bill:not(.hidden)");
        await OperatorPanelPlaywrightHelper.WaitForBillDetailContainsAsync(page, "80000");

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(80_000, (await db.PendingBills.SingleAsync(b => b.SessionId == sessionId)).CollectibleToman);
        Assert.Contains(await db.AuditLog.Select(a => a.Action).ToListAsync(), a => a == "session.manual_settle_resolve");
    }

    [Fact]
    public async Task s3_13b_manual_settle_option_b_end_1530_opens_120000_bill()
    {
        var sessionId = await SeedManualSettleAsync("PC-MS2");
        factory.Clock.SetTehran(2026, 6, 3, 15, 30);
        var page = await _panel!.LoginAsync();
        await OperatorPanelPlaywrightHelper.RefreshManualSettleAsync(page);
        await page.WaitForSelectorAsync("#manualSettleList input[type=datetime-local]");
        await page.FillAsync("#manualSettleList input[type=datetime-local]", "2026-06-03T15:30");
        await page.GetByRole(AriaRole.Button, new() { Name = "صورتحساب تا زمان پایان دلخواه" }).ClickAsync();
        await page.WaitForSelectorAsync("#bill:not(.hidden)");
        await OperatorPanelPlaywrightHelper.WaitForBillDetailContainsAsync(page, "120000");

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(120_000, (await db.PendingBills.SingleAsync(b => b.SessionId == sessionId)).CollectibleToman);
        Assert.Contains(await db.AuditLog.Select(a => a.Action).ToListAsync(), a => a == "session.manual_settle_resolve");
    }

    [Fact]
    public async Task s3_13c_manual_settle_future_end_is_rejected_without_opening_bill()
    {
        var sessionId = await SeedManualSettleAsync("PC-MS3");
        factory.Clock.SetTehran(2026, 6, 3, 15, 10);
        var page = await _panel!.LoginAsync();
        await OperatorPanelPlaywrightHelper.RefreshManualSettleAsync(page);
        await page.WaitForSelectorAsync("#manualSettleList input[type=datetime-local]");
        await page.FillAsync("#manualSettleList input[type=datetime-local]", "2026-06-03T15:30");
        await page.GetByRole(AriaRole.Button, new() { Name = "صورتحساب تا زمان پایان دلخواه" }).ClickAsync();
        await page.WaitForFunctionAsync("() => (document.getElementById('error')?.textContent || '').length > 0");
        Assert.True(await page.Locator("#bill").EvaluateAsync<bool>("el => el.classList.contains('hidden')"));
        Assert.True(await page.Locator("#manualSettleList li:not(.pending-empty)").CountAsync() >= 1);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await db.Invoices.AnyAsync());
        Assert.Equal(SessionStatus.ManualSettle, (await db.Sessions.SingleAsync(s => s.Id == sessionId)).Status);
    }

    [Fact]
    public async Task s3_14_operator_invoice_is_read_only_and_void_button_hidden()
    {
        var number = await SeedYesterdayInvoiceAsync();
        factory.Clock.SetTehran(2026, 6, 3, 12, 0);
        var page = await _panel!.LoginAsync();
        await page.FillAsync("#invoiceNumber", number.ToString());
        await page.ClickAsync("#loadInvoiceBtn");
        await page.WaitForFunctionAsync("() => (document.getElementById('invoiceDetail')?.textContent || '').length > 0");
        var detail = await page.TextContentAsync("#invoiceDetail");
        Assert.Contains("110000", detail);
        Assert.True(await page.Locator("#voidInvoiceBtn").EvaluateAsync<bool>("el => el.classList.contains('hidden')"));

        var op = await factory.CreateOperatorClientAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await op.PostAsJsonAsync($"/api/operator/invoices/{number}/void", new { reason = "x" })).StatusCode);

        using var scope = factory.Services.CreateScope();
        Assert.NotEqual("void", (await scope.ServiceProvider.GetRequiredService<AppDbContext>().Invoices.SingleAsync()).Status);
    }

    [Fact]
    public async Task s3_14_manager_void_rejects_empty_reason_then_voids_with_reason()
    {
        var number = await SeedYesterdayInvoiceAsync();
        factory.Clock.SetTehran(2026, 6, 3, 12, 0);
        var page = await _panel!.LoginAsync("manager", "1234");
        await page.FillAsync("#invoiceNumber", number.ToString());
        await page.ClickAsync("#loadInvoiceBtn");
        await page.WaitForFunctionAsync("() => (document.getElementById('invoiceDetail')?.textContent || '').length > 0");
        Assert.False(await page.Locator("#voidInvoiceBtn").EvaluateAsync<bool>("el => el.classList.contains('hidden')"));

        await page.ClickAsync("#voidInvoiceBtn");
        await page.WaitForSelectorAsync(".cp-panel:not(.hidden)");
        await page.ClickAsync(".cp-panel [data-cp='primary']");
        await page.WaitForFunctionAsync(
            "() => (document.querySelector('.cp-panel:not(.hidden) .cp-field-error')?.textContent || '').includes('دلیل باطل را وارد کنید.')");
        Assert.True(await page.Locator(".cp-panel:not(.hidden)").CountAsync() > 0);

        using (var scope = factory.Services.CreateScope())
        {
            Assert.NotEqual("void", (await scope.ServiceProvider.GetRequiredService<AppDbContext>().Invoices.SingleAsync()).Status);
        }

        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        Assert.Equal(HttpStatusCode.BadRequest, (await manager.PostAsJsonAsync($"/api/operator/invoices/{number}/void", new { reason = "" })).StatusCode);

        await page.FillAsync(".cp-panel [data-cp-field='reason'] textarea", "ثبت اشتباه");
        await page.ClickAsync(".cp-panel [data-cp='primary']");
        await page.WaitForFunctionAsync("() => (document.getElementById('invoiceDetail')?.textContent || '') === 'باطل شد.'");

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var invoice = await db.Invoices.SingleAsync();
            Assert.Equal("void", invoice.Status);
            Assert.Equal("ثبت اشتباه", invoice.VoidReason);
            var audit = await db.AuditLog.SingleAsync(a => a.Action == "invoice.void");
            Assert.Contains("before", audit.DetailsJson, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("after", audit.DetailsJson, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task s3_15_no_account_play_confirms_without_customer_prompt()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-1", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        await S3TestHelpers.StartSession(_api, "PS5-1", 1);
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);

        var page = await _panel!.LoginAsync();
        await OperatorPanelPlaywrightHelper.RefreshGridAsync(page);
        await OperatorPanelPlaywrightHelper.OpenConsoleBillAsync(page, "PS5-1");
        await OperatorPanelPlaywrightHelper.WaitForBillDetailContainsAsync(page, "110000");
        await OperatorPanelPlaywrightHelper.AddCashLineAsync(page, "110000");
        await OperatorPanelPlaywrightHelper.ConfirmBillAsync(page);
        await OperatorPanelPlaywrightHelper.WaitForTileStatusAsync(page, "PS5-1", "Free");

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var invoice = await db.Invoices.SingleAsync();
        Assert.Equal(110_000, invoice.CollectibleToman);
        Assert.Null(invoice.CustomerId);
        Assert.Null((await db.Sessions.SingleAsync()).CustomerId);
    }

    private async Task<Guid> SeedManualSettleAsync(string stationId)
    {
        await S3TestHelpers.ResetAsync(factory);
        await S3TestHelpers.RegisterPc(_api, stationId, PilotSeed.PcNormalGroupId);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, stationId, 1);
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);
        await S3TestHelpers.CheckpointAsync(_api, sessionId, S3TestHelpers.T(2026, 6, 3, 15, 0));
        await S3TestHelpers.CheckpointAsync(_api, sessionId, S3TestHelpers.T(2026, 6, 3, 14, 30));
        return sessionId;
    }

    private async Task<long> SeedYesterdayInvoiceAsync()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-1", 1);
        factory.Clock.SetTehran(2026, 6, 2, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PS5-1", 1);
        factory.Clock.SetTehran(2026, 6, 2, 15, 0);
        (await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null)).EnsureSuccessStatusCode();
        await S3TestHelpers.ConfirmCashAsync(op, sessionId, 110_000);
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Invoices.Select(i => i.Number).SingleAsync();
    }

    private static long ParseTileAmount(string tileText)
    {
        var matches = System.Text.RegularExpressions.Regex.Matches(tileText, "[0-9]+");
        Assert.True(matches.Count > 0);
        return long.Parse(matches[^1].Value);
    }
}
