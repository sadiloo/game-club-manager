using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Operator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class S51_03_StrictMoneyFollowupHttpTests(GameClubWebApplicationFactory factory)
{
    private readonly HttpClient _api = factory.CreateClientWithKey();
    private const string Q1 = "مبلغ را درست وارد کنید.";
    private const string InvalidPolicy = "تنظیم تولد درست نیست. درصد و نوع بازه را بررسی کنید.";
    private const string InvalidCap = "سقف درصد درست نیست. عددی بین ۰ و ۱۰۰ وارد کنید.";
    private const string InvalidWindowDays = "تعداد روزهای بازه باید دست‌کم ۱ باشد.";

    private static async Task AssertInvalidMoneyAsync(HttpResponseMessage res, string marker)
    {
        Assert.True(res.StatusCode == HttpStatusCode.BadRequest, marker + " status");
        Assert.DoesNotContain("problem", res.Content.Headers.ContentType?.MediaType ?? "", StringComparison.OrdinalIgnoreCase);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.TryGetProperty("code", out _), marker + " missing code");
        Assert.True(body.TryGetProperty("error", out _), marker + " missing error");
        Assert.True(body.TryGetProperty("message", out _), marker + " missing message");
        Assert.Equal("invalid_money", body.GetProperty("code").GetString());
        Assert.Equal("invalid_money", body.GetProperty("error").GetString());
        Assert.Equal(Q1, body.GetProperty("message").GetString());
    }

    private static async Task AssertInvalidPolicyShapeAsync(HttpResponseMessage res, string marker)
    {
        Assert.True(res.StatusCode == HttpStatusCode.BadRequest, marker + " status");
        Assert.DoesNotContain("problem", res.Content.Headers.ContentType?.MediaType ?? "", StringComparison.OrdinalIgnoreCase);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("invalid_policy", body.GetProperty("code").GetString());
        Assert.Equal("invalid_policy", body.GetProperty("error").GetString());
        Assert.Equal(InvalidPolicy, body.GetProperty("message").GetString());
    }

    private static async Task<Guid> CreateCustomerAsync(HttpClient op, string mobile = "09123330000")
    {
        var res = await op.PostAsJsonAsync("/api/operator/customers", new { name = "S51fu", mobile });
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private async Task<(long Percent, string Kind, int Days, string Anchor)> ReadBirthdayAsync(HttpClient mgr)
    {
        var get = await mgr.GetFromJsonAsync<JsonElement>("/api/operator/members/settings/birthday");
        return (
            get.GetProperty("percent").GetInt64(),
            get.GetProperty("windowKind").GetString()!,
            get.GetProperty("windowDays").GetInt32(),
            get.GetProperty("anchor").GetString()!);
    }

    [Fact]
    public async Task Birthday_windowKind_null_returns_invalid_policy_not_problem_json()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("owner", "5678");
        var before = await ReadBirthdayAsync(mgr);
        var res = await mgr.PutAsync(
            "/api/operator/members/settings/birthday",
            new StringContent(
                """{"percent":10,"windowKind":null,"windowDays":1,"anchor":"on_and_after"}""",
                Encoding.UTF8,
                "application/json"));
        await AssertInvalidPolicyShapeAsync(res, "S51_03_F1_NULL_KIND");
        var after = await ReadBirthdayAsync(mgr);
        Assert.Equal(before, after);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = await db.BranchMemberSettings.AsNoTracking().SingleAsync();
        Assert.Equal(before.Percent, row.BirthdayPercent);
        Assert.Equal(before.Kind, row.BirthdayWindowKind);
        Assert.Equal(before.Days, row.BirthdayWindowDays);
        Assert.Equal(before.Anchor, row.BirthdayWindowAnchor);
    }

    [Fact]
    public async Task Birthday_windowKind_omitted_returns_invalid_policy_not_problem_json()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("owner", "5678");
        var before = await ReadBirthdayAsync(mgr);
        var res = await mgr.PutAsync(
            "/api/operator/members/settings/birthday",
            new StringContent(
                """{"percent":10,"windowDays":1,"anchor":"on_and_after"}""",
                Encoding.UTF8,
                "application/json"));
        await AssertInvalidPolicyShapeAsync(res, "S51_03_F1_OMIT_KIND");
        Assert.Equal(before, await ReadBirthdayAsync(mgr));
    }

    [Theory]
    [InlineData("")]
    [InlineData("nope")]
    [InlineData("EXACT_DAY")]
    [InlineData(" exact_day ")]
    public async Task Birthday_bad_windowKind_http_still_invalid_policy(string kind)
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("owner", "5678");
        var before = await ReadBirthdayAsync(mgr);
        var res = await mgr.PutAsJsonAsync(
            "/api/operator/members/settings/birthday",
            new { percent = 10, windowKind = kind, windowDays = 1, anchor = "on_and_after" });
        await AssertInvalidPolicyShapeAsync(res, "S51_03_AC3_BAD_" + kind);
        Assert.Equal(before, await ReadBirthdayAsync(mgr));
    }

    [Theory]
    [InlineData("exact_day")]
    [InlineData("birth_month")]
    [InlineData("day_window")]
    public async Task Birthday_valid_windowKind_http_stores(string kind)
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("owner", "5678");
        var res = await mgr.PutAsJsonAsync(
            "/api/operator/members/settings/birthday",
            new { percent = 12, windowKind = kind, windowDays = 1, anchor = "on_and_after" });
        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
        var after = await ReadBirthdayAsync(mgr);
        Assert.Equal(12, after.Percent);
        Assert.Equal(kind, after.Kind);
        Assert.Equal(1, after.Days);
    }

    [Fact]
    public async Task Birthday_non_manager_forbidden()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var res = await op.PutAsJsonAsync(
            "/api/operator/members/settings/birthday",
            new { percent = 10, windowKind = "birth_month", windowDays = 1, anchor = "on_and_after" });
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Theory]
    [InlineData("\"5000\"")]
    [InlineData("5000.5")]
    [InlineData("null")]
    public async Task TopUp_giftToman_bad_token_returns_invalid_money_wallet_unchanged(string giftJson)
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var customerId = await CreateCustomerAsync(op);
        var res = await op.PostAsync(
            $"/api/operator/members/customers/{customerId}/wallet/top-up",
            new StringContent(
                $$"""{"method":"Cash","amountToman":10000,"giftToman":{{giftJson}},"commandId":"{{Guid.NewGuid()}}"}""",
                Encoding.UTF8,
                "application/json"));
        await AssertInvalidMoneyAsync(res, "S51_03_AC6_GIFT_" + giftJson);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var member = await db.CustomerMembers.SingleOrDefaultAsync(m => m.CustomerId == customerId);
        Assert.Equal(0L, member?.RealToman ?? 0L);
        Assert.Equal(0L, member?.GiftToman ?? 0L);
        Assert.Equal(0, await db.WalletLedger.CountAsync(w => w.CustomerId == customerId));
    }

    [Theory]
    [InlineData("\"50\"", "invalid_cap", InvalidCap)]
    [InlineData("10.5", "invalid_cap", InvalidCap)]
    [InlineData("null", "invalid_cap", InvalidCap)]
    public async Task Birthday_percent_bad_token_returns_expected_code(string percentJson, string code, string message)
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("owner", "5678");
        var before = await ReadBirthdayAsync(mgr);
        var res = await mgr.PutAsync(
            "/api/operator/members/settings/birthday",
            new StringContent(
                $$"""{"percent":{{percentJson}},"windowKind":"birth_month","windowDays":1,"anchor":"on_and_after"}""",
                Encoding.UTF8,
                "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.DoesNotContain("problem", res.Content.Headers.ContentType?.MediaType ?? "", StringComparison.OrdinalIgnoreCase);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(code, body.GetProperty("code").GetString());
        Assert.Equal(message, body.GetProperty("message").GetString());
        Assert.Equal(before, await ReadBirthdayAsync(mgr));
    }

    [Theory]
    [InlineData("\"1\"", "invalid_window_days", InvalidWindowDays)]
    [InlineData("1.5", "invalid_window_days", InvalidWindowDays)]
    [InlineData("null", "invalid_window_days", InvalidWindowDays)]
    public async Task Birthday_windowDays_bad_token_returns_expected_code(string daysJson, string code, string message)
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("owner", "5678");
        var before = await ReadBirthdayAsync(mgr);
        var res = await mgr.PutAsync(
            "/api/operator/members/settings/birthday",
            new StringContent(
                $$"""{"percent":10,"windowKind":"day_window","windowDays":{{daysJson}},"anchor":"on_and_after"}""",
                Encoding.UTF8,
                "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.DoesNotContain("problem", res.Content.Headers.ContentType?.MediaType ?? "", StringComparison.OrdinalIgnoreCase);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(code, body.GetProperty("code").GetString());
        Assert.Equal(message, body.GetProperty("message").GetString());
        Assert.Equal(before, await ReadBirthdayAsync(mgr));
    }

    [Fact]
    public async Task Wallet_gift_string_giftToman_returns_invalid_money()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("owner", "5678");
        await mgr.PutAsJsonAsync("/api/operator/members/settings/operator-gift-cap", new { maxToman = 100_000L, maxPercent = 100 });
        var customerId = await CreateCustomerAsync(mgr, "09123330001");
        var res = await mgr.PostAsync(
            $"/api/operator/members/customers/{customerId}/wallet/gift",
            new StringContent("""{"giftToman":"5000"}""", Encoding.UTF8, "application/json"));
        await AssertInvalidMoneyAsync(res, "S51_03_AC8_WALLET_GIFT");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var member = await db.CustomerMembers.SingleOrDefaultAsync(m => m.CustomerId == customerId);
        Assert.Equal(0L, member?.GiftToman ?? 0L);
    }

    [Fact]
    public async Task Correction_string_newGiftToman_returns_invalid_money()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var customerId = await CreateCustomerAsync(op, "09123330002");
        (await op.PostAsJsonAsync(
            $"/api/operator/members/customers/{customerId}/wallet/top-up",
            new { method = "Cash", amountToman = 50_000L, giftToman = 0L, commandId = Guid.NewGuid() })).EnsureSuccessStatusCode();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var groupId = await db.WalletLedger.Where(w => w.CustomerId == customerId && w.TopUpGroupId != null)
            .Select(w => w.TopUpGroupId!.Value).FirstAsync();
        var beforeGift = (await db.CustomerMembers.SingleAsync(m => m.CustomerId == customerId)).GiftToman;
        var res = await op.PostAsync(
            $"/api/operator/members/wallet/top-ups/{groupId}/correct",
            new StringContent(
                $$"""{"newAmountToman":50000,"newGiftToman":"100","description":"fix","commandId":"{{Guid.NewGuid()}}"}""",
                Encoding.UTF8,
                "application/json"));
        await AssertInvalidMoneyAsync(res, "S51_03_AC8_CORR_GIFT");
        Assert.Equal(beforeGift, (await db.CustomerMembers.AsNoTracking().SingleAsync(m => m.CustomerId == customerId)).GiftToman);
    }

    [Fact]
    public async Task Opening_balance_string_realToman_returns_invalid_money()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("owner", "5678");
        var customerId = await CreateCustomerAsync(mgr, "09123330003");
        var res = await mgr.PostAsync(
            $"/api/operator/members/customers/{customerId}/opening-balance",
            new StringContent("""{"realToman":"10000"}""", Encoding.UTF8, "application/json"));
        await AssertInvalidMoneyAsync(res, "S51_03_AC8_OPEN_REAL");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(0L, (await db.CustomerMembers.SingleAsync(m => m.CustomerId == customerId)).RealToman);
    }

    [Fact]
    public async Task Opening_balance_string_giftToman_returns_invalid_money()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("owner", "5678");
        var customerId = await CreateCustomerAsync(mgr, "09123330004");
        var res = await mgr.PostAsync(
            $"/api/operator/members/customers/{customerId}/opening-balance",
            new StringContent("""{"giftToman":"5000"}""", Encoding.UTF8, "application/json"));
        await AssertInvalidMoneyAsync(res, "S51_03_AC8_OPEN_GIFT");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(0L, (await db.CustomerMembers.SingleAsync(m => m.CustomerId == customerId)).GiftToman);
    }

    [Fact]
    public async Task Debt_floor_string_floorToman_returns_invalid_money()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("owner", "5678");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var before = (await db.BranchMemberSettings.AsNoTracking().SingleAsync()).WalletDebtFloorToman;
        var res = await mgr.PutAsync(
            "/api/operator/members/settings/debt-floor",
            new StringContent("""{"floorToman":"-50000"}""", Encoding.UTF8, "application/json"));
        await AssertInvalidMoneyAsync(res, "S51_03_AC8_DEBT_FLOOR");
        Assert.Equal(before, (await db.BranchMemberSettings.AsNoTracking().SingleAsync()).WalletDebtFloorToman);
    }

    [Fact]
    public async Task Operator_gift_cap_string_maxToman_returns_invalid_money()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("owner", "5678");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var before = (await db.BranchMemberSettings.AsNoTracking().SingleAsync()).OperatorGiftMaxToman;
        var res = await mgr.PutAsync(
            "/api/operator/members/settings/operator-gift-cap",
            new StringContent("""{"maxToman":"100000","maxPercent":50}""", Encoding.UTF8, "application/json"));
        await AssertInvalidMoneyAsync(res, "S51_03_AC8_GIFT_CAP");
        Assert.Equal(before, (await db.BranchMemberSettings.AsNoTracking().SingleAsync()).OperatorGiftMaxToman);
    }

    [Fact]
    public async Task Session_sale_line_string_customAmountToman_returns_invalid_money()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-S51fu", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PS5-S51fu", 1);
        var res = await op.PostAsync(
            $"/api/operator/sessions/{sessionId}/sale/lines",
            new StringContent(
                $$"""{"catalogItemId":"{{CatalogSeed.CustomServiceId}}","customAmountToman":"5000"}""",
                Encoding.UTF8,
                "application/json"));
        await AssertInvalidMoneyAsync(res, "S51_03_AC8_SALE_LINE");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(0, await db.OpenSaleLines.CountAsync());
    }

    [Fact]
    public async Task Buffet_only_line_string_customAmountToman_returns_invalid_money()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var start = await op.PostAsync("/api/operator/buffet-only/start", null);
        start.EnsureSuccessStatusCode();
        var openSaleId = (await start.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("openSaleId").GetGuid();
        var res = await op.PostAsync(
            $"/api/operator/buffet-only/{openSaleId}/lines",
            new StringContent(
                $$"""{"catalogItemId":"{{CatalogSeed.CustomServiceId}}","customAmountToman":"5000"}""",
                Encoding.UTF8,
                "application/json"));
        await AssertInvalidMoneyAsync(res, "S51_03_AC8_BUFFET_LINE");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(0, await db.OpenSaleLines.CountAsync(l => l.OpenSaleId == openSaleId));
    }

    [Fact]
    public async Task Bill_preview_string_payment_amount_returns_invalid_money()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-S51prev", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PS5-S51prev", 1);
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);
        (await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null)).EnsureSuccessStatusCode();
        var res = await op.PostAsync(
            $"/api/operator/sessions/{sessionId}/bill/preview",
            new StringContent(
                """{"payments":[{"method":"Cash","amountToman":"100"}]}""",
                Encoding.UTF8,
                "application/json"));
        await AssertInvalidMoneyAsync(res, "S51_03_AC8_BILL_PREVIEW");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(0, await db.Invoices.CountAsync(i => i.SessionId == sessionId));
    }

    [Fact]
    public async Task Buffet_only_preview_string_payment_amount_returns_invalid_money()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var start = await op.PostAsync("/api/operator/buffet-only/start", null);
        start.EnsureSuccessStatusCode();
        var openSaleId = (await start.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("openSaleId").GetGuid();
        (await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId}/lines",
            new { catalogItemId = CatalogSeed.CustomServiceId, customAmountToman = 5_000L })).EnsureSuccessStatusCode();
        (await op.PostAsync($"/api/operator/buffet-only/{openSaleId}/checkout", null)).EnsureSuccessStatusCode();
        var res = await op.PostAsync(
            $"/api/operator/buffet-only/{openSaleId}/bill/preview",
            new StringContent(
                """{"payments":[{"method":"Cash","amountToman":"5000"}]}""",
                Encoding.UTF8,
                "application/json"));
        await AssertInvalidMoneyAsync(res, "S51_03_AC8_BUFFET_PREVIEW");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(0, await db.Invoices.CountAsync());
    }

    [Fact]
    public async Task Buffet_only_confirm_string_payment_amount_returns_invalid_money()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var start = await op.PostAsync("/api/operator/buffet-only/start", null);
        start.EnsureSuccessStatusCode();
        var openSaleId = (await start.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("openSaleId").GetGuid();
        (await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId}/lines",
            new { catalogItemId = CatalogSeed.CustomServiceId, customAmountToman = 5_000L })).EnsureSuccessStatusCode();
        (await op.PostAsync($"/api/operator/buffet-only/{openSaleId}/checkout", null)).EnsureSuccessStatusCode();
        var res = await op.PostAsync(
            $"/api/operator/buffet-only/{openSaleId}/confirm",
            new StringContent(
                """{"payments":[{"method":"Cash","amountToman":"5000"}]}""",
                Encoding.UTF8,
                "application/json"));
        await AssertInvalidMoneyAsync(res, "S51_03_AC8_BUFFET_CONFIRM");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(0, await db.Invoices.CountAsync());
    }

    [Fact]
    public async Task Shift_close_string_actualCashToman_returns_invalid_money()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("owner", "5678");
        await S3TestHelpers.EnableShiftsAsync(mgr);
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.OpenShiftAsync(op);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var res = await op.PostAsync(
            "/api/operator/shift/close",
            new StringContent(
                """{"workingDay":{"year":2026,"month":6,"day":3},"actualCashToman":"0","actualCardReaderToman":0}""",
                Encoding.UTF8,
                "application/json"));
        await AssertInvalidMoneyAsync(res, "S51_03_AC8_SHIFT_CASH");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(0, await db.CloseRecords.CountAsync());
    }

    [Fact]
    public async Task Shift_close_string_actualCardReaderToman_returns_invalid_money()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("owner", "5678");
        await S3TestHelpers.EnableShiftsAsync(mgr);
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.OpenShiftAsync(op);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var res = await op.PostAsync(
            "/api/operator/shift/close",
            new StringContent(
                """{"workingDay":{"year":2026,"month":6,"day":3},"actualCashToman":0,"actualCardReaderToman":"0"}""",
                Encoding.UTF8,
                "application/json"));
        await AssertInvalidMoneyAsync(res, "S51_03_AC8_SHIFT_CARD");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(0, await db.CloseRecords.CountAsync());
    }

    [Fact]
    public async Task Game_title_string_nightHourlyToman_returns_invalid_money()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("owner", "5678");
        var res = await mgr.PostAsync(
            "/api/operator/game-titles",
            new StringContent(
                """{"name":"S51Night","enabled":true,"rates":[{"mode":"Offline","playerCount":1,"hourlyToman":150000,"nightHourlyToman":"160000"}]}""",
                Encoding.UTF8,
                "application/json"));
        await AssertInvalidMoneyAsync(res, "S51_03_AC8_NIGHT_HOURLY");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(0, await db.GameTitles.CountAsync(t => t.Name == "S51Night"));
    }
}
