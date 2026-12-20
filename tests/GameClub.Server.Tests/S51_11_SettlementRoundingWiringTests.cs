using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Operator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

/// <summary>S51-11 HTTP E1–E20 + C1–C13 coverage (settlement rounding wiring).</summary>
[Collection("server")]
public sealed class S51_11_SettlementRoundingWiringTests(GameClubWebApplicationFactory factory)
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

    private async Task<HttpClient> OpAsync() => await factory.CreateOperatorClientAsync();

    private async Task<HttpClient> MgrAsync() => await factory.CreateOperatorClientAsync("manager", "1234");

    private async Task PutRoundingAsync(
        HttpClient mgr,
        bool enabled = true,
        long step = 5_000,
        bool apply = true,
        long walletMin = 5_000,
        bool allowDebt = true)
    {
        var put = await mgr.PutAsync(
            "/api/operator/settings/rounding",
            RoundingJson(enabled, step, "Up", apply, walletMin, allowDebt));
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
            catalogItemId = CatalogSeed.CustomServiceId,
            customAmountToman = rawToman,
        })).EnsureSuccessStatusCode();
        (await op.PostAsync($"/api/operator/buffet-only/{openSaleId}/checkout", null)).EnsureSuccessStatusCode();
        var preview = await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId}/bill/preview",
            new { payments });
        preview.EnsureSuccessStatusCode();
        var body = await preview.Content.ReadFromJsonAsync<JsonElement>();
        return (openSaleId, body);
    }

    private async Task<(Guid SessionId, JsonElement Open)> OpenConsole91667Async(HttpClient op, string stationId)
    {
        await S3TestHelpers.RegisterConsole(_api, op, stationId, 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, stationId, 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 50);
        var open = await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null);
        open.EnsureSuccessStatusCode();
        return (sessionId, await open.Content.ReadFromJsonAsync<JsonElement>());
    }

    private async Task AssertInvoiceCollectibleAsync(long collectible, int expectedCount = 1)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(expectedCount, await db.Invoices.CountAsync());
        if (expectedCount > 0)
        {
            var inv = await db.Invoices.OrderByDescending(i => i.Number).FirstAsync();
            Assert.Equal(collectible, inv.CollectibleToman);
        }
    }

    private async Task AssertZeroInvoicesAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(0, await db.Invoices.CountAsync());
    }

    private async Task AssertWalletLedgerDeltaAsync(Guid customerId, long expectedRealDelta)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var spend = await db.WalletLedger
            .Where(e => e.CustomerId == customerId && e.Kind == WalletLedgerKind.InvoiceSpend)
            .ToListAsync();
        Assert.NotEmpty(spend);
        Assert.Equal(expectedRealDelta, spend.Sum(e => e.RealDeltaToman + e.GiftDeltaToman));
    }

    private async Task AssertPaymentLineAsync(long amountToman, PaymentMethod method)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var line = await db.PaymentLines.SingleAsync(p => p.Method == method);
        Assert.Equal(amountToman, line.AmountToman);
    }

    [Fact]
    public async Task e1_console_all_cash_91667_collect_95000_payment_line()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var mgr = await MgrAsync();
        await PutRoundingAsync(mgr);
        var (sessionId, open) = await OpenConsole91667Async(op, "PS5-E1");
        S3TestHelpers.AssertMoney(open, 91_667, 95_000);
        var preview = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/preview",
            new { payments = new[] { new { method = "Cash", amountToman = 95_000L } } });
        preview.EnsureSuccessStatusCode();
        var body = await preview.Content.ReadFromJsonAsync<JsonElement>();
        S3TestHelpers.AssertMoney(body, 91_667, 95_000);
        Assert.True(body.TryGetProperty("previewToken", out var token));
        Assert.False(string.IsNullOrWhiteSpace(token.GetString()));
        await S3TestHelpers.ConfirmCashAsync(op, sessionId, 95_000);
        await AssertInvoiceCollectibleAsync(95_000);
        await AssertPaymentLineAsync(95_000, PaymentMethod.Cash);
    }

    [Fact]
    public async Task e2_console_full_wallet_91667_exact_lane1_ac1()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var mgr = await MgrAsync();
        await PutRoundingAsync(mgr);
        var customerId = await CreateCustomerAsync(op, "09125110002");
        await TopUpAsync(op, customerId, 100_000);
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-E2", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PS5-E2", 1);
        (await op.PutAsJsonAsync($"/api/operator/sessions/{sessionId}/customer", new { customerId }))
            .EnsureSuccessStatusCode();
        factory.Clock.SetTehran(2026, 6, 3, 14, 50);
        (await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null)).EnsureSuccessStatusCode();
        var preview = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/preview",
            new { payments = new[] { new { method = "Wallet", amountToman = 91_667L } } });
        preview.EnsureSuccessStatusCode();
        var body = await preview.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(91_667, body.GetProperty("collectibleToman").GetInt64());
        Assert.Equal(0, body.GetProperty("roundingToman").GetInt64());
        (await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/confirm",
            new { payments = new[] { new { method = "Wallet", amountToman = 91_667L } } }))
            .EnsureSuccessStatusCode();
        await AssertInvoiceCollectibleAsync(91_667);
        await AssertWalletLedgerDeltaAsync(customerId, -91_667);
    }

    [Fact]
    public async Task e3_wallet_raw_4999_exact()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var mgr = await MgrAsync();
        await PutRoundingAsync(mgr);
        var customerId = await CreateCustomerAsync(op, "09125110003");
        await TopUpAsync(op, customerId, 10_000);
        var payments = new object[] { new { method = "Wallet", amountToman = 4_999L } };
        var (openSaleId, preview) = await BuffetPreviewAsync(op, 4_999, payments, customerId);
        var bill = preview.GetProperty("bill");
        Assert.Equal(4_999, bill.GetProperty("unroundedPayableToman").GetInt64());
        Assert.Equal(4_999, bill.GetProperty("collectibleToman").GetInt64());
        Assert.Equal(0, bill.GetProperty("roundingToman").GetInt64());
        (await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId}/confirm",
            new { payments })).EnsureSuccessStatusCode();
        await AssertInvoiceCollectibleAsync(4_999);
        await AssertWalletLedgerDeltaAsync(customerId, -4_999);
    }

    [Fact]
    public async Task e4_buffet_only_stays_exact_lane1_ac3()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var mgr = await MgrAsync();
        await PutRoundingAsync(mgr, step: 10_000, walletMin: 5_000);
        var customerId = await CreateCustomerAsync(op, "09125110004");
        await TopUpAsync(op, customerId, 20_000);
        var payments = new object[] { new { method = "Wallet", amountToman = 5_000L } };
        var (openSaleId, preview) = await BuffetPreviewAsync(op, 5_000, payments, customerId);
        var bill = preview.GetProperty("bill");
        Assert.Equal(5_000, bill.GetProperty("unroundedPayableToman").GetInt64());
        Assert.Equal(5_000, bill.GetProperty("collectibleToman").GetInt64());
        (await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId}/confirm",
            new { payments })).EnsureSuccessStatusCode();
        await AssertInvoiceCollectibleAsync(5_000);
        await AssertWalletLedgerDeltaAsync(customerId, -5_000);
    }

    [Fact]
    public async Task e5_wallet_min_10k_raw_6k_exact()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var mgr = await MgrAsync();
        await PutRoundingAsync(mgr, walletMin: 10_000);
        var customerId = await CreateCustomerAsync(op, "09125110005");
        await TopUpAsync(op, customerId, 20_000);
        var payments = new object[] { new { method = "Wallet", amountToman = 6_000L } };
        var (openSaleId, preview) = await BuffetPreviewAsync(op, 6_000, payments, customerId);
        Assert.Equal(6_000, preview.GetProperty("bill").GetProperty("collectibleToman").GetInt64());
        (await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId}/confirm",
            new { payments })).EnsureSuccessStatusCode();
        await AssertInvoiceCollectibleAsync(6_000);
    }

    [Fact]
    public async Task e6_apply_to_wallet_false_raw_49500_exact()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var mgr = await MgrAsync();
        await PutRoundingAsync(mgr, apply: false);
        var customerId = await CreateCustomerAsync(op, "09125110006");
        await TopUpAsync(op, customerId, 100_000);
        var payments = new object[] { new { method = "Wallet", amountToman = 49_500L } };
        var (openSaleId, preview) = await BuffetPreviewAsync(op, 49_500, payments, customerId);
        Assert.Equal(49_500, preview.GetProperty("bill").GetProperty("collectibleToman").GetInt64());
        Assert.Equal(0, preview.GetProperty("bill").GetProperty("roundingToman").GetInt64());
        (await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId}/confirm",
            new { payments })).EnsureSuccessStatusCode();
        await AssertInvoiceCollectibleAsync(49_500);
        await AssertWalletLedgerDeltaAsync(customerId, -49_500);
    }

    [Fact]
    public async Task e7_enabled_false_raw_91667_exact()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var mgr = await MgrAsync();
        await PutRoundingAsync(mgr, enabled: false);
        var (sessionId, open) = await OpenConsole91667Async(op, "PS5-E7");
        S3TestHelpers.AssertMoney(open, 91_667, 91_667);
        await S3TestHelpers.ConfirmCashAsync(op, sessionId, 91_667);
        await AssertInvoiceCollectibleAsync(91_667);
    }

    [Fact]
    public async Task e8_buffet_mixed_stays_exact_lane1_ac3()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var mgr = await MgrAsync();
        await PutRoundingAsync(mgr);
        var customerId = await CreateCustomerAsync(op, "09125110008");
        await TopUpAsync(op, customerId, 50_001);
        var payments = new object[]
        {
            new { method = "Wallet", amountToman = 50_001L },
            new { method = "Cash", amountToman = 99_849L },
        };
        var (openSaleId, preview) = await BuffetPreviewAsync(op, 149_850, payments, customerId);
        var bill = preview.GetProperty("bill");
        Assert.Equal(149_850, bill.GetProperty("unroundedPayableToman").GetInt64());
        Assert.Equal(149_850, bill.GetProperty("collectibleToman").GetInt64());
        Assert.Equal(0, bill.GetProperty("roundingToman").GetInt64());
        (await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId}/confirm",
            new { payments })).EnsureSuccessStatusCode();
        await AssertInvoiceCollectibleAsync(149_850);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(50_001, await db.PaymentLines.Where(p => p.Method == PaymentMethod.Wallet).Select(p => p.AmountToman).SingleAsync());
        Assert.Equal(99_849, await db.PaymentLines.Where(p => p.Method == PaymentMethod.Cash).Select(p => p.AmountToman).SingleAsync());
    }

    [Fact]
    public async Task e9_buffet_mixed_apply_wallet_false_stays_exact_lane1_ac3()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var mgr = await MgrAsync();
        await PutRoundingAsync(mgr, apply: false);
        var customerId = await CreateCustomerAsync(op, "09125110009");
        await TopUpAsync(op, customerId, 1_000);
        var payments = new object[]
        {
            new { method = "Wallet", amountToman = 1_000L },
            new { method = "Cash", amountToman = 11_000L },
        };
        var (openSaleId, preview) = await BuffetPreviewAsync(op, 12_000, payments, customerId);
        Assert.Equal(12_000, preview.GetProperty("bill").GetProperty("collectibleToman").GetInt64());
        (await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId}/confirm",
            new { payments })).EnsureSuccessStatusCode();
        await AssertInvoiceCollectibleAsync(12_000);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1_000, await db.PaymentLines.Where(p => p.Method == PaymentMethod.Wallet).Select(p => p.AmountToman).SingleAsync());
        Assert.Equal(11_000, await db.PaymentLines.Where(p => p.Method == PaymentMethod.Cash).Select(p => p.AmountToman).SingleAsync());
    }

    [Fact]
    public async Task e10_mixed_under_wallet_min_raw_3k_exact()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var mgr = await MgrAsync();
        await PutRoundingAsync(mgr);
        var customerId = await CreateCustomerAsync(op, "09125110010");
        await TopUpAsync(op, customerId, 1_000);
        var payments = new object[]
        {
            new { method = "Wallet", amountToman = 1_000L },
            new { method = "Cash", amountToman = 2_000L },
        };
        var (openSaleId, preview) = await BuffetPreviewAsync(op, 3_000, payments, customerId);
        Assert.Equal(3_000, preview.GetProperty("bill").GetProperty("collectibleToman").GetInt64());
        (await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId}/confirm",
            new { payments })).EnsureSuccessStatusCode();
        await AssertInvoiceCollectibleAsync(3_000);
    }

    [Fact]
    public async Task e11_mixed_under_wallet_min_raw_4k_exact()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var mgr = await MgrAsync();
        await PutRoundingAsync(mgr);
        var customerId = await CreateCustomerAsync(op, "09125110011");
        await TopUpAsync(op, customerId, 1_000);
        var payments = new object[]
        {
            new { method = "Wallet", amountToman = 1_000L },
            new { method = "Cash", amountToman = 3_000L },
        };
        var (openSaleId, preview) = await BuffetPreviewAsync(op, 4_000, payments, customerId);
        Assert.Equal(4_000, preview.GetProperty("bill").GetProperty("collectibleToman").GetInt64());
        (await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId}/confirm",
            new { payments })).EnsureSuccessStatusCode();
        await AssertInvoiceCollectibleAsync(4_000);
    }

    [Fact]
    public async Task e12_buffet_wallet_exact_no_po3_lane1_ac1_ac3()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var mgr = await MgrAsync();
        await PutRoundingAsync(mgr);
        var customerId = await CreateCustomerAsync(op, "09125110012");
        await TopUpAsync(op, customerId, 100_000);
        var payments = new object[] { new { method = "Wallet", amountToman = 49_500L } };
        var (openSaleId, preview) = await BuffetPreviewAsync(op, 49_500, payments, customerId);
        Assert.Equal(49_500, preview.GetProperty("bill").GetProperty("collectibleToman").GetInt64());
        (await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId}/confirm",
            new { payments })).EnsureSuccessStatusCode();
        await AssertInvoiceCollectibleAsync(49_500);
        await AssertPaymentLineAsync(49_500, PaymentMethod.Wallet);
        await AssertWalletLedgerDeltaAsync(customerId, -49_500);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var line = await db.PaymentLines.SingleAsync();
        Assert.Equal(49_500, line.WalletRealDrawnToman + line.WalletGiftDrawnToman);
    }

    [Fact]
    public async Task e13_buffet_wallet_under_exact_rejected_lane1()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var mgr = await MgrAsync();
        await PutRoundingAsync(mgr);
        var customerId = await CreateCustomerAsync(op, "09125110013");
        await TopUpAsync(op, customerId, 100_000);
        var payments = new object[] { new { method = "Wallet", amountToman = 49_499L } };
        var (openSaleId, preview) = await BuffetPreviewAsync(op, 49_500, payments, customerId);
        Assert.Equal(49_500, preview.GetProperty("bill").GetProperty("collectibleToman").GetInt64());
        var confirm = await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId}/confirm",
            new { payments });
        Assert.Equal(HttpStatusCode.BadRequest, confirm.StatusCode);
        var err = await confirm.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("payment_invalid", err.GetProperty("code").GetString());
        Assert.Equal(49_500, err.GetProperty("collectibleToman").GetInt64());
        Assert.Equal(0, err.GetProperty("roundingToman").GetInt64());
        await AssertZeroInvoicesAsync();
    }

    [Fact]
    public async Task e14_buffet_exact_wallet_and_cash_cover_lane1_ac3()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var mgr = await MgrAsync();
        await PutRoundingAsync(mgr);
        var customerId = await CreateCustomerAsync(op, "09125110014");
        await TopUpAsync(op, customerId, 49_700);
        var previewPayments = new object[] { new { method = "Wallet", amountToman = 49_500L } };
        var (openSaleId, preview) = await BuffetPreviewAsync(op, 49_500, previewPayments, customerId);
        var bill = preview.GetProperty("bill");
        Assert.Equal(49_500, bill.GetProperty("collectibleToman").GetInt64());
        Assert.Equal(0, bill.GetProperty("shortRemainderToman").GetInt64());
        var confirmPayments = new object[]
        {
            new { method = "Wallet", amountToman = 49_200L },
            new { method = "Cash", amountToman = 300L },
        };
        (await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId}/confirm",
            new { payments = confirmPayments })).EnsureSuccessStatusCode();
        await AssertInvoiceCollectibleAsync(49_500);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(49_200, await db.PaymentLines.Where(p => p.Method == PaymentMethod.Wallet).Select(p => p.AmountToman).SingleAsync());
        Assert.Equal(300, await db.PaymentLines.Where(p => p.Method == PaymentMethod.Cash).Select(p => p.AmountToman).SingleAsync());
    }

    [Fact]
    public async Task e15_buffet_exact_no_po3_debt_lane1_ac3()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var mgr = await MgrAsync();
        await PutRoundingAsync(mgr, allowDebt: true);
        (await mgr.PutAsJsonAsync("/api/operator/members/settings/debt-floor", new { floorToman = -50_000L }))
            .EnsureSuccessStatusCode();
        var customerId = await CreateCustomerAsync(op, "09125110015");
        await TopUpAsync(op, customerId, 49_700);
        var payments = new object[] { new { method = "Wallet", amountToman = 49_500L } };
        var (openSaleId, preview) = await BuffetPreviewAsync(op, 49_500, payments, customerId);
        Assert.Equal(0, preview.GetProperty("bill").GetProperty("shortRemainderToman").GetInt64());
        (await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId}/confirm",
            new { payments })).EnsureSuccessStatusCode();
        await AssertInvoiceCollectibleAsync(49_500);
        var wallet = await op.GetFromJsonAsync<JsonElement>($"/api/operator/members/customers/{customerId}/wallet");
        Assert.Equal(200, wallet.GetProperty("realToman").GetInt64() + wallet.GetProperty("giftToman").GetInt64());
    }

    [Fact]
    public async Task e16_short_remainder_debt_forbidden_400_zero_db()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var mgr = await MgrAsync();
        await PutRoundingAsync(mgr, allowDebt: false);
        (await mgr.PutAsJsonAsync("/api/operator/members/settings/debt-floor", new { floorToman = -50_000L }))
            .EnsureSuccessStatusCode();
        var customerId = await CreateCustomerAsync(op, "09125110016");
        await TopUpAsync(op, customerId, 49_700);
        var payments = new object[] { new { method = "Wallet", amountToman = 50_000L } };
        var (openSaleId, _) = await BuffetPreviewAsync(op, 49_500, payments, customerId);
        var confirm = await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId}/confirm",
            new { payments, settleShortRemainderAsDebt = true });
        Assert.Equal(HttpStatusCode.BadRequest, confirm.StatusCode);
        await AssertZeroInvoicesAsync();
    }

    /// <summary>M-18: session bill/confirm must forward settleShortRemainderAsDebt when AllowDebt=true.</summary>
    [Fact]
    public async Task m18_session_bill_confirm_exact_wallet_no_po3_lane1_ac1()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var mgr = await MgrAsync();
        await PutRoundingAsync(mgr, allowDebt: true);
        (await mgr.PutAsJsonAsync("/api/operator/members/settings/debt-floor", new { floorToman = -50_000L }))
            .EnsureSuccessStatusCode();
        var customerId = await CreateCustomerAsync(op, "09125110018");
        await TopUpAsync(op, customerId, 49_700);
        // 27 min @ 110_000/h → raw 49_500; BalanceOnly stays exact (no PO-3 lift).
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-M18", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PS5-M18", 1);
        (await op.PutAsJsonAsync($"/api/operator/sessions/{sessionId}/customer", new { customerId }))
            .EnsureSuccessStatusCode();
        factory.Clock.SetTehran(2026, 6, 3, 14, 27);
        (await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null)).EnsureSuccessStatusCode();
        // Empty-tender open uses CounterOnly display; BalanceOnly wallet preview stays exact (AC-1).
        var payments = new object[] { new { method = "Wallet", amountToman = 49_500L } };
        var preview = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/preview",
            new { payments });
        preview.EnsureSuccessStatusCode();
        var previewBody = await preview.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(49_500, previewBody.GetProperty("unroundedPayableToman").GetInt64());
        Assert.Equal(49_500, previewBody.GetProperty("collectibleToman").GetInt64());
        Assert.Equal(0, previewBody.GetProperty("roundingToman").GetInt64());
        var confirm = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/confirm",
            new { payments });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        await AssertInvoiceCollectibleAsync(49_500);
        var wallet = await op.GetFromJsonAsync<JsonElement>($"/api/operator/members/customers/{customerId}/wallet");
        Assert.Equal(200, wallet.GetProperty("realToman").GetInt64() + wallet.GetProperty("giftToman").GetInt64());
    }

    /// <summary>Q-02: session bill/confirm must reject settleShortRemainderAsDebt when AllowDebt=false (0 DB writes).</summary>
    [Fact]
    public async Task q02_session_bill_confirm_short_debt_forbidden_400_zero_db()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var mgr = await MgrAsync();
        await PutRoundingAsync(mgr, allowDebt: false);
        (await mgr.PutAsJsonAsync("/api/operator/members/settings/debt-floor", new { floorToman = -50_000L }))
            .EnsureSuccessStatusCode();
        var customerId = await CreateCustomerAsync(op, "09125110021");
        await TopUpAsync(op, customerId, 49_700);
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-Q02", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PS5-Q02", 1);
        (await op.PutAsJsonAsync($"/api/operator/sessions/{sessionId}/customer", new { customerId }))
            .EnsureSuccessStatusCode();
        factory.Clock.SetTehran(2026, 6, 3, 14, 27);
        (await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null)).EnsureSuccessStatusCode();
        var payments = new object[] { new { method = "Wallet", amountToman = 49_700L } };
        var confirm = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/confirm",
            new { payments, settleShortRemainderAsDebt = true });
        Assert.Equal(HttpStatusCode.BadRequest, confirm.StatusCode);
        await AssertZeroInvoicesAsync();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var session = await db.Sessions.Include(s => s.PendingBill).SingleAsync(s => s.Id == sessionId);
            Assert.Equal(SessionStatus.BillOpen, session.Status);
            Assert.NotNull(session.PendingBill);
        }

        var wallet = await op.GetFromJsonAsync<JsonElement>($"/api/operator/members/customers/{customerId}/wallet");
        Assert.Equal(49_700, wallet.GetProperty("realToman").GetInt64() + wallet.GetProperty("giftToman").GetInt64());
    }

    [Fact]
    public async Task e17_stale_preview_token_409_recompute_zero_db()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var mgr = await MgrAsync();
        await PutRoundingAsync(mgr);
        var (sessionId, _) = await OpenConsole91667Async(op, "PS5-E17");
        var preview = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/preview",
            new { payments = new[] { new { method = "Cash", amountToman = 95_000L } } });
        preview.EnsureSuccessStatusCode();
        var body = await preview.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(95_000, body.GetProperty("collectibleToman").GetInt64());
        var t1 = body.GetProperty("previewToken").GetString();
        Assert.False(string.IsNullOrWhiteSpace(t1));
        await PutRoundingAsync(mgr, enabled: false);
        var confirm = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/confirm",
            new
            {
                payments = new[] { new { method = "Cash", amountToman = 95_000L } },
                previewToken = t1,
            });
        Assert.Equal(HttpStatusCode.Conflict, confirm.StatusCode);
        var err = await confirm.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("stale_preview", err.GetProperty("code").GetString());
        Assert.Equal(91_667, err.GetProperty("collectibleToman").GetInt64());
        Assert.Equal(91_667, err.GetProperty("unroundedPayableToman").GetInt64());
        Assert.Equal(0, err.GetProperty("roundingToman").GetInt64());
        Assert.True(err.TryGetProperty("previewToken", out var t2));
        Assert.NotEqual(t1, t2.GetString());
        await AssertZeroInvoicesAsync();
    }

    [Fact]
    public async Task e18_mid_session_put_step_10k_collect_100000()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var mgr = await MgrAsync();
        await PutRoundingAsync(mgr);
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-E18", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PS5-E18", 1);
        await PutRoundingAsync(mgr, step: 10_000);
        factory.Clock.SetTehran(2026, 6, 3, 14, 50);
        var open = await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null);
        open.EnsureSuccessStatusCode();
        var body = await open.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(91_667, body.GetProperty("unroundedPayableToman").GetInt64());
        Assert.Equal(100_000, body.GetProperty("collectibleToman").GetInt64());
        // Q-03: GET bill must recompute from live rounding (Step=10_000), not a stale snapshot.
        var billGet = await op.GetFromJsonAsync<JsonElement>($"/api/operator/sessions/{sessionId}/bill");
        Assert.Equal(91_667, billGet.GetProperty("unroundedPayableToman").GetInt64());
        Assert.Equal(100_000, billGet.GetProperty("collectibleToman").GetInt64());
        Assert.Equal(8_333, billGet.GetProperty("roundingToman").GetInt64());
        await S3TestHelpers.ConfirmCashAsync(op, sessionId, 100_000);
        await AssertInvoiceCollectibleAsync(100_000);
    }

    [Fact]
    public async Task e19_pc_member_preview_collect_20k_matches_confirm()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var mgr = await MgrAsync();
        await PutRoundingAsync(mgr);
        (await mgr.PutAsJsonAsync(
            $"/api/operator/pc-rates/{PilotSeed.PcNormalGroupId}",
            new { onlineDay = 60_000L, onlineNight = 60_000L, offlineDay = 60_000L, offlineNight = 60_000L }))
            .EnsureSuccessStatusCode();
        // Disable grace so billed minutes map cleanly to 17_000 (60k * 17 / 60).
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var settings = await db.BranchMemberSettings.SingleAsync();
            settings.GraceMinuteEnabled = false;
            await db.SaveChangesAsync();
        }

        var customerId = await CreateCustomerAsync(op, "09125110019");
        await TopUpAsync(op, customerId, 100_000);
        await S3TestHelpers.RegisterPc(_api, "PC-E19", PilotSeed.PcNormalGroupId);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PC-E19", 1);
        (await op.PutAsJsonAsync($"/api/operator/sessions/{sessionId}/customer", new { customerId }))
            .EnsureSuccessStatusCode();
        factory.Clock.SetTehran(2026, 6, 3, 14, 17);
        await S3TestHelpers.CheckpointAsync(_api, sessionId, S3TestHelpers.T(2026, 6, 3, 14, 17));
        // PC bills via stop → awaiting payment (bill/open is console-only).
        var stop = await _api.PostAsync($"/api/sessions/{sessionId}/stop", null);
        stop.EnsureSuccessStatusCode();
        var billGet = await op.GetFromJsonAsync<JsonElement>($"/api/operator/sessions/{sessionId}/bill");
        Assert.Equal(17_000, billGet.GetProperty("unroundedPayableToman").GetInt64());
        // GET without tenders uses BalanceOnly empty mode → AC-1 exact (no round-up).
        Assert.Equal(17_000, billGet.GetProperty("collectibleToman").GetInt64());
        var cashPreview = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/preview",
            new { payments = new[] { new { method = "Cash", amountToman = 20_000L } } });
        cashPreview.EnsureSuccessStatusCode();
        var previewBody = await cashPreview.Content.ReadFromJsonAsync<JsonElement>();
        // CounterOnly cash preview still rounds when Enabled.
        Assert.Equal(20_000, previewBody.GetProperty("collectibleToman").GetInt64());
        await S3TestHelpers.ConfirmCashAsync(op, sessionId, 20_000);
        await AssertInvoiceCollectibleAsync(20_000);
    }

    [Fact]
    public async Task e20_buffet_preview_confirm_stale_409_and_omitted_token_ok()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var mgr = await MgrAsync();
        await PutRoundingAsync(mgr);
        var customerId = await CreateCustomerAsync(op, "09125110020");
        await TopUpAsync(op, customerId, 1_000);

        // Buffet-only stays exact (AC-3) even with Mixed tenders.
        var payments = new object[]
        {
            new { method = "Wallet", amountToman = 1_000L },
            new { method = "Cash", amountToman = 11_000L },
        };
        var (openSaleId, preview) = await BuffetPreviewAsync(op, 12_000, payments, customerId);
        var bill = preview.GetProperty("bill");
        Assert.Equal(12_000, bill.GetProperty("collectibleToman").GetInt64());
        var t1 = bill.GetProperty("previewToken").GetString();
        Assert.False(string.IsNullOrWhiteSpace(t1));
        (await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId}/confirm",
            new { payments, previewToken = t1 })).EnsureSuccessStatusCode();
        await AssertInvoiceCollectibleAsync(12_000);

        // Stale token → 409 (toggle Enabled still changes token via rounding settings)
        await TopUpAsync(op, customerId, 1_000);
        var (openSaleId2, preview2) = await BuffetPreviewAsync(op, 12_000, payments, customerId);
        var staleToken = preview2.GetProperty("bill").GetProperty("previewToken").GetString();
        await PutRoundingAsync(mgr, enabled: false);
        var stale = await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId2}/confirm",
            new { payments, previewToken = staleToken });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        var err = await stale.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("stale_preview", err.GetProperty("code").GetString());
        Assert.Equal(12_000, err.GetProperty("collectibleToman").GetInt64());
        Assert.Equal(12_000, err.GetProperty("unroundedPayableToman").GetInt64());
        Assert.Equal(0, err.GetProperty("roundingToman").GetInt64());
        Assert.True(err.TryGetProperty("previewToken", out var freshToken));
        Assert.False(string.IsNullOrWhiteSpace(freshToken.GetString()));
        Assert.NotEqual(staleToken, freshToken.GetString());
        await AssertInvoiceCollectibleAsync(12_000);
        using (var scopeStale = factory.Services.CreateScope())
        {
            var dbStale = scopeStale.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(1, await dbStale.Invoices.CountAsync());
            Assert.True(await dbStale.OpenSales.AnyAsync(s => s.Id == openSaleId2));
            Assert.True(await dbStale.PendingBills.AnyAsync(b => b.OpenSaleId == openSaleId2));
        }

        // Omitted token → 200 with live settings (Enabled=false → exact 12_000)
        await PutRoundingAsync(mgr, enabled: false);
        await TopUpAsync(op, customerId, 1_000);
        var paymentsExact = new object[]
        {
            new { method = "Wallet", amountToman = 1_000L },
            new { method = "Cash", amountToman = 11_000L },
        };
        var (openSaleId3, _) = await BuffetPreviewAsync(op, 12_000, paymentsExact, customerId);
        (await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId3}/confirm",
            new { payments = paymentsExact })).EnsureSuccessStatusCode();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(12_000, await db.Invoices.OrderByDescending(i => i.Number).Select(i => i.CollectibleToman).FirstAsync());
    }
}
