using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Kiosk;
using GameClub.Server.Operator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static GameClub.Server.Operator.CatalogSeed;

namespace GameClub.Server.Tests;

/// <summary>
/// S51-12/15 HTTP killers for M-15..M-20 (DB-backed; gated on ubuntu net10 CI).
/// </summary>
[Collection("server")]
public sealed class S51_12_OverTenderWriteOffHttpTests(GameClubWebApplicationFactory factory)
{
    private readonly HttpClient _api = factory.CreateClientWithKey();

    private static StringContent RoundingJson(
        bool enabled = true,
        long step = 5_000,
        string direction = "Up",
        bool apply = true,
        long walletMin = 5_000,
        bool allowDebt = true)
        => new(
            $$"""
            {"enabled":{{(enabled ? "true" : "false")}},"stepToman":{{step}},"direction":"{{direction}}","applyToWallet":{{(apply ? "true" : "false")}},"walletMinBillToman":{{walletMin}},"allowWalletShortBalanceDebt":{{(allowDebt ? "true" : "false")}}}
            """,
            Encoding.UTF8,
            "application/json");

    private async Task PutRoundingAsync(HttpClient mgr)
    {
        var put = await mgr.PutAsync("/api/operator/settings/rounding", RoundingJson());
        put.EnsureSuccessStatusCode();
    }

    private static async Task<Guid> CreateCustomerAsync(HttpClient op, string mobile)
    {
        var response = await op.PostAsJsonAsync("/api/operator/customers", new { name = "عضو", mobile });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task TopUpAsync(HttpClient op, Guid customerId, long amountToman)
    {
        var r = await op.PostAsJsonAsync(
            $"/api/operator/members/customers/{customerId}/wallet/top-up",
            new { method = "Cash", amountToman, commandId = Guid.NewGuid() });
        r.EnsureSuccessStatusCode();
    }

    private async Task<(Guid OpenSaleId, JsonElement Preview)> BuffetPreviewAsync(
        HttpClient op,
        long rawToman,
        object[] payments,
        Guid? customerId = null)
    {
        var start = await op.PostAsync("/api/operator/buffet-only/start", null);
        start.EnsureSuccessStatusCode();
        var openSaleId = (await start.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("openSaleId").GetGuid();
        if (customerId is Guid cid)
        {
            (await op.PutAsJsonAsync($"/api/operator/buffet-only/{openSaleId}/customer", new { customerId = cid }))
                .EnsureSuccessStatusCode();
        }

        (await op.PostAsJsonAsync($"/api/operator/buffet-only/{openSaleId}/lines", new
        {
            catalogItemId = CustomServiceId,
            customAmountToman = rawToman,
        })).EnsureSuccessStatusCode();
        (await op.PostAsync($"/api/operator/buffet-only/{openSaleId}/checkout", null)).EnsureSuccessStatusCode();
        var preview = await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId}/bill/preview",
            new { payments });
        preview.EnsureSuccessStatusCode();
        return (openSaleId, await preview.Content.ReadFromJsonAsync<JsonElement>());
    }

    private async Task AssertZeroInvoicesAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(0, await db.Invoices.CountAsync());
    }

    [Fact]
    public async Task e10b_q2_overshoot_get_bill_stays_15500()
    {
        var (sessionId, op) = await CreateOvershootWithBuffetAsync();
        var bill = await op.GetFromJsonAsync<JsonElement>($"/api/operator/sessions/{sessionId}/bill");
        Assert.Equal(15_500, bill.GetProperty("collectibleToman").GetInt64());
        Assert.True(bill.GetProperty("writeOffToman").GetInt64() >= 1_500);
    }

    /// <summary>M-15/M-16 overshoot all-cash: AC-4 ApplyToWallet=false → O16 exact (no 15.5k→20k round).</summary>
    [Fact]
    public async Task e10_e11_m15_m16_overshoot_all_cash_preview_confirm_rounds_20000_change_5000()
    {
        var (sessionId, op) = await CreateOvershootWithBuffetAsync();
        var payments = new { payments = new[] { new { method = "Cash", amountToman = 25_000L } } };
        var preview = await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/bill/preview", payments);
        preview.EnsureSuccessStatusCode();
        var body = await preview.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(15_500, body.GetProperty("collectibleToman").GetInt64());
        Assert.Equal(9_500, body.GetProperty("changeToman").GetInt64());

        var confirm = await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/bill/confirm", payments);
        confirm.EnsureSuccessStatusCode();
        var confirmBody = await confirm.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(15_500, confirmBody.GetProperty("collectibleToman").GetInt64());
        Assert.Equal(9_500, confirmBody.GetProperty("changeToman").GetInt64());
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var inv = await db.Invoices.Include(i => i.PaymentLines).OrderByDescending(i => i.Number).FirstAsync();
        Assert.Equal(15_500, inv.CollectibleToman);
        Assert.Equal(15_500, inv.PaymentLines.Single(l => l.Method == PaymentMethod.Cash).AmountToman);
    }

    [Fact]
    public async Task e12_m10_overshoot_mixed_wallet_cash_preview_exact_15500()
    {
        var (sessionId, op) = await CreateOvershootWithBuffetAsync();
        var preview = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/preview",
            new
            {
                payments = new object[]
                {
                    new { method = "Wallet", amountToman = 500L },
                    new { method = "Cash", amountToman = 15_000L },
                },
            });
        preview.EnsureSuccessStatusCode();
        var body = await preview.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(15_500, body.GetProperty("collectibleToman").GetInt64());
        Assert.Equal(0, body.GetProperty("changeToman").GetInt64());
    }

    /// <summary>M-15/M-16 walk-in session: Cash 20_000 on 15_000 → change 5_000, cash line 15_000.</summary>
    [Fact]
    public async Task e1_m15_m16_walkin_session_cash_over_change_5000_effective_cash_15000()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-S51-12", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PS5-S51-12", 1);
        // Real 15_000 service line (no PendingBills mutation); 0 elapsed time so live preview = 15_000.
        (await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/sale/lines",
            new { catalogItemId = CustomServiceId, customAmountToman = 15_000L }))
            .EnsureSuccessStatusCode();
        (await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null)).EnsureSuccessStatusCode();

        var payments = new { payments = new[] { new { method = "Cash", amountToman = 20_000L } } };
        var preview = await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/bill/preview", payments);
        preview.EnsureSuccessStatusCode();
        var previewBody = await preview.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(15_000, previewBody.GetProperty("collectibleToman").GetInt64());
        Assert.Equal(5_000, previewBody.GetProperty("changeToman").GetInt64());

        var confirm = await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/bill/confirm", payments);
        confirm.EnsureSuccessStatusCode();
        var confirmBody = await confirm.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(5_000, confirmBody.GetProperty("changeToman").GetInt64());
        Assert.Equal(15_000, confirmBody.GetProperty("collectibleToman").GetInt64());
        await using var dbScope = factory.Services.CreateAsyncScope();
        var inv = await dbScope.ServiceProvider.GetRequiredService<AppDbContext>().Invoices
            .Include(i => i.PaymentLines).OrderByDescending(i => i.Number).FirstAsync();
        Assert.Equal(15_000, inv.CollectibleToman);
        Assert.Equal(15_000, inv.PaymentLines.Single(l => l.Method == PaymentMethod.Cash).AmountToman);
    }

    /// <summary>M-15/M-16 member mixed buffet: AC-3 exact 49_500; W49_000 + C5_000 → change 4_500, cash line 500.</summary>
    [Fact]
    public async Task e2_m15_m16_member_mixed_wallet_cash_over_change_4000_cash_line_1000()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        await PutRoundingAsync(mgr);
        var customerId = await CreateCustomerAsync(op, "09125121516");
        await TopUpAsync(op, customerId, 49_000);
        var payments = new object[]
        {
            new { method = "Wallet", amountToman = 49_000L },
            new { method = "Cash", amountToman = 5_000L },
        };
        var (openSaleId, preview) = await BuffetPreviewAsync(op, 49_500, payments, customerId);
        var bill = preview.GetProperty("bill");
        Assert.Equal(49_500, bill.GetProperty("collectibleToman").GetInt64());
        Assert.Equal(4_500, bill.GetProperty("changeToman").GetInt64());

        var confirm = await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId}/confirm",
            new { payments });
        confirm.EnsureSuccessStatusCode();
        var confirmBody = await confirm.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(49_500, confirmBody.GetProperty("collectibleToman").GetInt64());
        Assert.Equal(4_500, confirmBody.GetProperty("changeToman").GetInt64());
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var inv = await db.Invoices.Include(i => i.PaymentLines).OrderByDescending(i => i.Number).FirstAsync();
        Assert.Equal(49_500, inv.CollectibleToman);
        Assert.Equal(49_000, inv.PaymentLines.Single(l => l.Method == PaymentMethod.Wallet).AmountToman);
        Assert.Equal(500, inv.PaymentLines.Single(l => l.Method == PaymentMethod.Cash).AmountToman);
    }

    /// <summary>M-17: non-cash over + Q1 → 400 payment_invalid + Extras + 0 invoices.</summary>
    [Fact]
    public async Task e3_e7_e15b_m17_noncash_over_and_q1_400_extras_zero_db()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        await PutRoundingAsync(mgr);

        // Walk-in CardReader over-tender on 15_000 buffet (already on P_DEF step → rounding 0).
        {
            var payments = new object[] { new { method = "CardReader", amountToman = 20_000L } };
            var (openSaleId, _) = await BuffetPreviewAsync(op, 15_000, payments);
            var confirm = await op.PostAsJsonAsync(
                $"/api/operator/buffet-only/{openSaleId}/confirm",
                new { payments });
            Assert.Equal(HttpStatusCode.BadRequest, confirm.StatusCode);
            var err = await confirm.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("payment_invalid", err.GetProperty("code").GetString());
            Assert.Equal(15_000, err.GetProperty("collectibleToman").GetInt64());
            Assert.Equal(0, err.GetProperty("roundingToman").GetInt64());
            Assert.Equal(15_000, err.GetProperty("unroundedPayableToman").GetInt64());
            await AssertZeroInvoicesAsync();
        }

        // Member W49_000 + CardReader 5_000 on exact buffet 49_500 (AC-3: no wallet/buffet rounding).
        {
            var customerId = await CreateCustomerAsync(op, "09125121701");
            await TopUpAsync(op, customerId, 49_000);
            var payments = new object[]
            {
                new { method = "Wallet", amountToman = 49_000L },
                new { method = "CardReader", amountToman = 5_000L },
            };
            var (openSaleId, _) = await BuffetPreviewAsync(op, 49_500, payments, customerId);
            var confirm = await op.PostAsJsonAsync(
                $"/api/operator/buffet-only/{openSaleId}/confirm",
                new { payments });
            Assert.Equal(HttpStatusCode.BadRequest, confirm.StatusCode);
            var err = await confirm.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("payment_invalid", err.GetProperty("code").GetString());
            Assert.Equal(49_500, err.GetProperty("collectibleToman").GetInt64());
            Assert.Equal(0, err.GetProperty("roundingToman").GetInt64());
            Assert.Equal(49_500, err.GetProperty("unroundedPayableToman").GetInt64());
            await AssertZeroInvoicesAsync();
        }

        // Q1: non-cash covers 100% + extra Cash > 0 (AC-3 exact buffet extras).
        {
            var customerId = await CreateCustomerAsync(op, "09125121702");
            await TopUpAsync(op, customerId, 50_000);
            var payments = new object[]
            {
                new { method = "Wallet", amountToman = 50_000L },
                new { method = "Cash", amountToman = 5_000L },
            };
            var (openSaleId, _) = await BuffetPreviewAsync(op, 49_500, payments, customerId);
            var confirm = await op.PostAsJsonAsync(
                $"/api/operator/buffet-only/{openSaleId}/confirm",
                new { payments });
            Assert.Equal(HttpStatusCode.BadRequest, confirm.StatusCode);
            var err = await confirm.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("payment_invalid", err.GetProperty("code").GetString());
            Assert.Equal(49_500, err.GetProperty("collectibleToman").GetInt64());
            Assert.Equal(0, err.GetProperty("roundingToman").GetInt64());
            Assert.Equal(49_500, err.GetProperty("unroundedPayableToman").GetInt64());
            await AssertZeroInvoicesAsync();
        }
    }

    /// <summary>M-18: buffet-only preview+confirm changeToman + persisted effective cash.</summary>
    [Fact]
    public async Task e18_m18_buffet_only_cash_over_change_5000_cash_line_15000()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var payments = new object[] { new { method = "Cash", amountToman = 20_000L } };
        var (openSaleId, preview) = await BuffetPreviewAsync(op, 15_000, payments);
        var bill = preview.GetProperty("bill");
        Assert.Equal(15_000, bill.GetProperty("collectibleToman").GetInt64());
        Assert.Equal(5_000, bill.GetProperty("changeToman").GetInt64());

        var confirm = await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId}/confirm",
            new { payments });
        confirm.EnsureSuccessStatusCode();
        var confirmBody = await confirm.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(5_000, confirmBody.GetProperty("changeToman").GetInt64());
        Assert.Equal(15_000, confirmBody.GetProperty("collectibleToman").GetInt64());
        await using var scope = factory.Services.CreateAsyncScope();
        var inv = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Invoices
            .Include(i => i.PaymentLines).OrderByDescending(i => i.Number).FirstAsync();
        Assert.Equal(15_000, inv.PaymentLines.Single(l => l.Method == PaymentMethod.Cash).AmountToman);
    }

    /// <summary>M-19 E8: AC-1/AC-3 — no PO-3 wallet lift; buffet wallet-only stays exact 12_345.</summary>
    [Fact]
    public async Task e8_m19_o33_wallet_only_lift_receipt_and_ledger_15000_change_0()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        await PutRoundingAsync(mgr);
        var customerId = await CreateCustomerAsync(op, "09125121908");
        await TopUpAsync(op, customerId, 20_000);
        // Raw 12_345 stays exact; wallet tender must match (PO-3 lift removed).
        var payments = new object[] { new { method = "Wallet", amountToman = 12_345L } };
        var (openSaleId, preview) = await BuffetPreviewAsync(op, 12_345, payments, customerId);
        Assert.Equal(12_345, preview.GetProperty("bill").GetProperty("collectibleToman").GetInt64());

        var confirm = await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId}/confirm",
            new { payments });
        confirm.EnsureSuccessStatusCode();
        var confirmBody = await confirm.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(12_345, confirmBody.GetProperty("collectibleToman").GetInt64());
        Assert.Equal(0, confirmBody.GetProperty("changeToman").GetInt64());
        var number = confirmBody.GetProperty("number").GetInt64();

        var inv = await op.GetFromJsonAsync<JsonElement>($"/api/operator/invoices/{number}");
        Assert.Equal(12_345, inv.GetProperty("collectibleToman").GetInt64());
        Assert.Equal(12_345, inv.GetProperty("payments")[0].GetProperty("amountToman").GetInt64());

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var spend = await db.WalletLedger
            .Where(e => e.CustomerId == customerId && e.Kind == WalletLedgerKind.InvoiceSpend)
            .ToListAsync();
        Assert.Equal(-12_345, spend.Sum(e => e.RealDeltaToman + e.GiftDeltaToman));
    }

    /// <summary>M-19 E9: wallet lift + Cash present → 400 (PO-3 only when Cash absent).</summary>
    [Fact]
    public async Task e9_m19_wallet_lift_with_cash_rejected_400()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        await PutRoundingAsync(mgr);
        var customerId = await CreateCustomerAsync(op, "09125121909");
        await TopUpAsync(op, customerId, 20_000);
        var payments = new object[]
        {
            new { method = "Wallet", amountToman = 14_000L },
            new { method = "Cash", amountToman = 1L },
        };
        var (openSaleId, _) = await BuffetPreviewAsync(op, 12_345, payments, customerId);
        var confirm = await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId}/confirm",
            new { payments });
        Assert.Equal(HttpStatusCode.BadRequest, confirm.StatusCode);
        var err = await confirm.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("payment_invalid", err.GetProperty("code").GetString());
        await AssertZeroInvoicesAsync();
    }

    /// <summary>M-20: O17 HTTP surface — bill/preview/confirm/invoice/report agree on covered-gross discount.</summary>
    [Fact]
    public async Task e16_m20_o17_overshoot_discount_agrees_across_bill_preview_confirm_invoice_report()
    {
        await S3TestHelpers.ResetAsync(factory);
        await S3TestHelpers.RegisterPc(_api, "PC-O17", PilotSeed.PcNormalGroupId);
        await using (var setup = factory.Services.CreateAsyncScope())
        {
            var db = setup.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"""UPDATE rate_lines SET "HourlyToman" = 120000 WHERE "GroupId" = {PilotSeed.PcNormalGroupId}""");
            var settings = await db.BranchMemberSettings.SingleAsync();
            settings.ApplyDiscountsToPc = true;
            settings.GraceMinuteEnabled = true; // login needs estimate minutes; disable after login
            settings.PcOvershootWriteOffEnabled = true;
            settings.PcOvershootWriteOffCapToman = 1_000_000_000;
            settings.LevelLadderJson = MemberSettingsMapper.SerializeLadder(LevelLadder.Default);
            await db.SaveChangesAsync();

            var customer = new CustomerEntity
            {
                Id = Guid.NewGuid(),
                Name = "O17",
                Mobile = "09125122020",
                CreatedAtUtc = DateTime.UtcNow,
            };
            db.Customers.Add(customer);
            // Eligible balance for login (50k → ~25 min @ 2k/min); play 50 min → overshoot.
            // LifetimePlayMinutes = 6_000 (= 100h) → Silver 10% without opening-balance POST.
            db.CustomerMembers.Add(new CustomerMemberEntity
            {
                CustomerId = customer.Id,
                RealToman = 50_000,
                BasisRealToman = 50_000,
                LifetimePlayMinutes = 6_000,
            });
            await db.SaveChangesAsync();
            await setup.ServiceProvider.GetRequiredService<KioskCustomerAuthService>()
                .SetCredentialAsync(customer.Id, "o17m20", "pass", default);
        }

        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");

        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var opPair = await factory.CreateOperatorClientAsync();
        var codeBody = await opPair.PostAsync("/api/operator/stations/PC-O17/pairing-code", null);
        codeBody.EnsureSuccessStatusCode();
        var code = JsonDocument.Parse(await codeBody.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString();
        var pair = await factory.CreateClient().PostAsJsonAsync("/api/kiosk/pair", new { code });
        pair.EnsureSuccessStatusCode();
        var pairDoc = JsonDocument.Parse(await pair.Content.ReadAsStringAsync());
        var deviceId = pairDoc.RootElement.GetProperty("deviceId").GetGuid();
        var deviceKey = pairDoc.RootElement.GetProperty("deviceKey").GetString()!;
        var kiosk = factory.CreateClient();
        kiosk.DefaultRequestHeaders.Add(KioskDeviceAuthMiddleware.DeviceIdHeader, deviceId.ToString());
        kiosk.DefaultRequestHeaders.Add(KioskDeviceAuthMiddleware.DeviceKeyHeader, deviceKey);
        (await kiosk.PostAsJsonAsync(
            "/api/kiosk/auth/login",
            new { loginName = "o17m20", password = "pass", stationId = "PC-O17" }))
            .EnsureSuccessStatusCode();

        await using (var graceScope = factory.Services.CreateAsyncScope())
        {
            var dbGrace = graceScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var settings = await dbGrace.BranchMemberSettings.SingleAsync();
            settings.GraceMinuteEnabled = false;
            settings.PcOvershootWriteOffEnabled = true;
            settings.PcOvershootWriteOffCapToman = 1_000_000_000;
            await dbGrace.SaveChangesAsync();
        }

        Guid sessionId;
        await using (var lookup = factory.Services.CreateAsyncScope())
        {
            sessionId = await lookup.ServiceProvider.GetRequiredService<AppDbContext>().Sessions.Select(s => s.Id).SingleAsync();
            var coordinator = lookup.ServiceProvider.GetRequiredService<KioskCheckpointCoordinator>();
            for (var minute = 1; minute <= 50; minute++)
            {
                factory.Clock.SetTehran(2026, 6, 3, 14, minute);
                await coordinator.OnHeartbeatAsync(deviceId, sessionId, minute * 60_000L, default);
            }
        }

        var op = await factory.CreateOperatorClientAsync();
        await op.PostAsync($"/api/operator/sessions/{sessionId}/force-logout", null);

        var bill = await op.GetFromJsonAsync<JsonElement>($"/api/operator/sessions/{sessionId}/bill");
        // BA-2 Option A + high cap: write-off full natural overshoot 50k; discount 10% of collectible gross 50k.
        Assert.Equal(5_000, bill.GetProperty("levelDiscountToman").GetInt64());
        Assert.Equal(50_000, bill.GetProperty("writeOffToman").GetInt64());
        Assert.Equal(45_000, bill.GetProperty("unroundedPayableToman").GetInt64());

        var preview = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/preview",
            new { payments = new[] { new { method = "Wallet", amountToman = 45_000L } } });
        preview.EnsureSuccessStatusCode();
        var previewBody = await preview.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(5_000, previewBody.GetProperty("levelDiscountToman").GetInt64());
        Assert.Equal(50_000, previewBody.GetProperty("writeOffToman").GetInt64());
        Assert.Equal(45_000, previewBody.GetProperty("unroundedPayableToman").GetInt64());

        var confirm = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/confirm",
            new { payments = new[] { new { method = "Wallet", amountToman = 45_000L } } });
        confirm.EnsureSuccessStatusCode();
        var number = (await confirm.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("number").GetInt64();

        var inv = await op.GetFromJsonAsync<JsonElement>($"/api/operator/invoices/{number}");
        Assert.Equal(5_000, inv.GetProperty("levelDiscountToman").GetInt64());
        Assert.Equal(50_000, inv.GetProperty("writeOffToman").GetInt64());
        Assert.Equal(45_000, inv.GetProperty("unroundedPayableToman").GetInt64());

        // Daily income aggregates closed shifts (same pattern as B2BurntAfterGraceServerTests).
        (await op.PostAsJsonAsync("/api/operator/shift/close", new
        {
            workingDay = new { year = 2026, month = 6, day = 3 },
            actualCashToman = 0L,
            actualCardReaderToman = 0L,
        })).EnsureSuccessStatusCode();

        var daily = await mgr.GetFromJsonAsync<JsonElement>(
            "/api/operator/reports/income/daily?year=2026&month=6&day=3");
        Assert.Equal(50_000, daily.GetProperty("writeOffTotalToman").GetInt64());
        Assert.Equal(50_000, daily.GetProperty("writeOffs")[0].GetProperty("writeOffToman").GetInt64());
        Assert.Equal(number, daily.GetProperty("writeOffs")[0].GetProperty("invoiceNumber").GetInt64());
    }

    private async Task<(Guid SessionId, HttpClient Op)> CreateOvershootWithBuffetAsync()
    {
        await S3TestHelpers.ResetAsync(factory);
        await S3TestHelpers.RegisterPc(factory.CreateClientWithKey(), "PC-1", PilotSeed.PcNormalGroupId);
        await using (var setup = factory.Services.CreateAsyncScope())
        {
            var db0 = setup.ServiceProvider.GetRequiredService<AppDbContext>();
            await db0.Database.ExecuteSqlInterpolatedAsync(
                $"""UPDATE rate_lines SET "HourlyToman" = 120000 WHERE "GroupId" = {PilotSeed.PcNormalGroupId} AND "PlayerCount" = 1""");
            var customer = new CustomerEntity { Id = Guid.NewGuid(), Name = "Over", Mobile = "09126666662", CreatedAtUtc = DateTime.UtcNow };
            db0.Customers.Add(customer);
            // Seed 500: with default GraceMinuteEnabled=true, Estimate allows login (free grace minute).
            // Match KioskFixR4: disable grace AFTER login so settlement write-off is deterministic.
            db0.CustomerMembers.Add(new CustomerMemberEntity { CustomerId = customer.Id, RealToman = 500 });
            await db0.SaveChangesAsync();
            await setup.ServiceProvider.GetRequiredService<KioskCustomerAuthService>()
                .SetCredentialAsync(customer.Id, "over12", "pass", default);
        }

        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var opPair = await factory.CreateOperatorClientAsync();
        var codeBody = await opPair.PostAsync("/api/operator/stations/PC-1/pairing-code", null);
        codeBody.EnsureSuccessStatusCode();
        var code = JsonDocument.Parse(await codeBody.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString();
        var pair = await factory.CreateClient().PostAsJsonAsync("/api/kiosk/pair", new { code });
        pair.EnsureSuccessStatusCode();
        var pairDoc = JsonDocument.Parse(await pair.Content.ReadAsStringAsync());
        var deviceId = pairDoc.RootElement.GetProperty("deviceId").GetGuid();
        var deviceKey = pairDoc.RootElement.GetProperty("deviceKey").GetString()!;
        var kiosk = factory.CreateClient();
        kiosk.DefaultRequestHeaders.Add(KioskDeviceAuthMiddleware.DeviceIdHeader, deviceId.ToString());
        kiosk.DefaultRequestHeaders.Add(KioskDeviceAuthMiddleware.DeviceKeyHeader, deviceKey);
        (await kiosk.PostAsJsonAsync("/api/kiosk/auth/login", new { loginName = "over12", password = "pass", stationId = "PC-1" }))
            .EnsureSuccessStatusCode();

        await using (var graceScope = factory.Services.CreateAsyncScope())
        {
            var dbGrace = graceScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var settings = await dbGrace.BranchMemberSettings.SingleAsync();
            settings.GraceMinuteEnabled = false;
            settings.PcOvershootWriteOffEnabled = true;
            settings.PcOvershootWriteOffCapToman = 1_000_000_000;
            await dbGrace.SaveChangesAsync();
        }

        Guid sessionId;
        await using (var lookup = factory.Services.CreateAsyncScope())
        {
            sessionId = await lookup.ServiceProvider.GetRequiredService<AppDbContext>().Sessions.Select(s => s.Id).SingleAsync();
            var coordinator = lookup.ServiceProvider.GetRequiredService<KioskCheckpointCoordinator>();
            factory.Clock.SetTehran(2026, 6, 3, 14, 1);
            await coordinator.OnHeartbeatAsync(deviceId, sessionId, 60_000, default);
            factory.Clock.SetTehran(2026, 6, 3, 14, 2);
            await coordinator.OnHeartbeatAsync(deviceId, sessionId, 120_000, default);
        }

        var op = await factory.CreateOperatorClientAsync();
        await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/sale/lines", new { catalogItemId = SodaId });
        await op.PostAsync($"/api/operator/sessions/{sessionId}/force-logout", null);
        return (sessionId, op);
    }
}
