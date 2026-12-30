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
public sealed class S51_03_StrictMoneyHttpTests(GameClubWebApplicationFactory factory)
{
    private readonly HttpClient _api = factory.CreateClientWithKey();
    private const string Q1 = "مبلغ را درست وارد کنید.";

    private static async Task AssertInvalidMoneyAsync(HttpResponseMessage res, string marker)
    {
        Assert.True(res.StatusCode == HttpStatusCode.BadRequest, marker + " status");
        Assert.DoesNotContain("problem", res.Content.Headers.ContentType?.MediaType ?? "", StringComparison.OrdinalIgnoreCase);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.TryGetProperty("code", out _), marker + " missing code");
        Assert.True(body.TryGetProperty("error", out _), marker + " missing error");
        Assert.True(body.TryGetProperty("message", out _), marker + " missing message");
        Assert.Equal("invalid_money", body.GetProperty("code").GetString());
        Assert.Equal(Q1, body.GetProperty("message").GetString());
    }

    [Fact]
    public async Task TopUp_json_string_amount_returns_400_shape_invalid_money()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var customerId = await CreateCustomerAsync(op);
        var res = await op.PostAsync(
            $"/api/operator/members/customers/{customerId}/wallet/top-up",
            new StringContent(
                """{"method":"Cash","amountToman":"100","commandId":"11111111-1111-1111-1111-111111111111"}""",
                Encoding.UTF8,
                "application/json"));
        await AssertInvalidMoneyAsync(res, "S51_03_HTTP_TOPUP_STRING");
    }

    [Fact]
    public async Task TopUp_omitted_giftToman_defaults_to_zero()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var customerId = await CreateCustomerAsync(op);
        var res = await op.PostAsJsonAsync(
            $"/api/operator/members/customers/{customerId}/wallet/top-up",
            new { method = "Cash", amountToman = 10_000L, commandId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var member = await db.CustomerMembers.SingleAsync(m => m.CustomerId == customerId);
        Assert.Equal(10_000L, member.RealToman);
        Assert.Equal(0L, member.GiftToman);
    }

    [Fact]
    public async Task Correction_json_string_newAmount_returns_400()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var customerId = await CreateCustomerAsync(op);
        var top = await op.PostAsJsonAsync(
            $"/api/operator/members/customers/{customerId}/wallet/top-up",
            new { method = "Cash", amountToman = 50_000L, giftToman = 0L, commandId = Guid.NewGuid() });
        top.EnsureSuccessStatusCode();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var groupId = await db.WalletLedger.Where(w => w.CustomerId == customerId && w.TopUpGroupId != null)
            .Select(w => w.TopUpGroupId!.Value).FirstAsync();
        var res = await op.PostAsync(
            $"/api/operator/members/wallet/top-ups/{groupId}/correct",
            new StringContent(
                $$"""{"newAmountToman":"100","newGiftToman":0,"description":"fix","commandId":"{{Guid.NewGuid()}}"}""",
                Encoding.UTF8,
                "application/json"));
        await AssertInvalidMoneyAsync(res, "S51_03_HTTP_CORRECTION_STRING");
    }

    [Fact]
    public async Task PcRates_string_rate_returns_invalid_money()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var res = await mgr.PutAsync(
            $"/api/operator/pc-rates/{PilotSeed.PcNormalGroupId}",
            new StringContent(
                """{"onlineDay":"80000","onlineNight":100000,"offlineDay":60000,"offlineNight":80000}""",
                Encoding.UTF8,
                "application/json"));
        await AssertInvalidMoneyAsync(res, "S51_03_HTTP_PC_STRING");
    }

    [Fact]
    public async Task GameTitle_playerCount_string_returns_invalid_money()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("owner", "5678");
        var res = await mgr.PostAsync(
            "/api/operator/game-titles",
            new StringContent(
                """{"name":"PC","enabled":true,"rates":[{"mode":"Offline","playerCount":"1","hourlyToman":150000}]}""",
                Encoding.UTF8,
                "application/json"));
        await AssertInvalidMoneyAsync(res, "S51_03_HTTP_PLAYERCOUNT_STRING");
    }

    [Fact]
    public async Task Birthday_http_bad_percent_invalid_cap()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("owner", "5678");
        var res = await mgr.PutAsJsonAsync(
            "/api/operator/members/settings/birthday",
            new { percent = 101, windowKind = "birth_month", windowDays = 1, anchor = "on_and_after" });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("invalid_cap", body.GetProperty("code").GetString());
        Assert.Equal("سقف درصد درست نیست. عددی بین ۰ و ۱۰۰ وارد کنید.", body.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Bill_confirm_string_payment_amount_returns_invalid_money()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-S51", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PS5-S51", 1);
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);
        (await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null)).EnsureSuccessStatusCode();
        var res = await op.PostAsync(
            $"/api/operator/sessions/{sessionId}/bill/confirm",
            new StringContent(
                """{"payments":[{"method":"Cash","amountToman":"100"}]}""",
                Encoding.UTF8,
                "application/json"));
        await AssertInvalidMoneyAsync(res, "S51_03_HTTP_BILL_PAYMENT_STRING");
    }

    [Fact]
    public async Task Prepaid_string_amount_returns_invalid_money()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-S51p", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PS5-S51p", 1);
        var res = await op.PostAsync(
            $"/api/operator/sessions/{sessionId}/prepaid/amount",
            new StringContent(
                """{"amountToman":"100000"}""",
                Encoding.UTF8,
                "application/json"));
        await AssertInvalidMoneyAsync(res, "S51_03_HTTP_PREPAID_STRING");
    }

    [Fact]
    public async Task Shift_open_string_float_returns_invalid_money()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync("owner", "5678");
        await op.PutAsJsonAsync("/api/operator/shift/settings", new { shiftsEnabled = true, multiOperatorEnabled = false });
        var res = await op.PostAsync(
            "/api/operator/shift/open",
            new StringContent(
                """{"openingFloatToman":"1000"}""",
                Encoding.UTF8,
                "application/json"));
        await AssertInvalidMoneyAsync(res, "S51_03_HTTP_SHIFT_OPEN_STRING");
    }

    [Fact]
    public async Task Catalog_string_unitPrice_returns_invalid_money()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("owner", "5678");
        var res = await mgr.PutAsync(
            "/api/operator/catalog/items/s51-item",
            new StringContent(
                $$"""{"categoryId":"{{CatalogSeed.FoodCategoryId}}","name":"S51","kind":"Buffet","unitPriceToman":"5000"}""",
                Encoding.UTF8,
                "application/json"));
        await AssertInvalidMoneyAsync(res, "S51_03_HTTP_CATALOG_STRING");
    }

    [Fact]
    public async Task Opening_balance_negative_still_ok_http()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("owner", "5678");
        var customerId = await CreateCustomerAsync(mgr);
        var res = await mgr.PostAsJsonAsync(
            $"/api/operator/members/customers/{customerId}/opening-balance",
            new { realToman = -10_000L });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var member = await db.CustomerMembers.SingleAsync(m => m.CustomerId == customerId);
        Assert.Equal(-10_000L, member.RealToman);
    }

    private static async Task<Guid> CreateCustomerAsync(HttpClient op)
    {
        var res = await op.PostAsJsonAsync("/api/operator/customers", new { name = "S51", mobile = "09120000000" });
        res.EnsureSuccessStatusCode();
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("id").GetGuid();
    }
}
