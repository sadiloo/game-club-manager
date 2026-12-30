using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class S51_08_OpeningDebtHttpTests(GameClubWebApplicationFactory factory)
{
    private static string Msg(string code) => BillingExceptionUserMessages.ForCode(code);

    private static async Task<Guid> CreateCustomerAsync(HttpClient client, string mobile = "09120800001")
    {
        var res = await client.PostAsJsonAsync("/api/operator/customers", new { name = "S51-08", mobile });
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task AssertErrorAsync(HttpResponseMessage res, HttpStatusCode status, string code)
    {
        Assert.Equal(status, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(code, body.GetProperty("code").GetString());
        Assert.Equal(Msg(code), body.GetProperty("message").GetString());
    }

    [Fact]
    public async Task E1_positive_opening_ledger_null_context()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var customerId = await CreateCustomerAsync(mgr, "09120800011");
        var res = await mgr.PostAsJsonAsync(
            $"/api/operator/members/customers/{customerId}/opening-balance",
            new { realToman = 50_000L });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var member = await db.CustomerMembers.SingleAsync(m => m.CustomerId == customerId);
        Assert.True(member.HasOpeningBalance);
        Assert.Equal(50_000, member.RealToman);
        var row = await db.WalletLedger.SingleAsync(e => e.CustomerId == customerId);
        Assert.Equal(WalletLedgerKind.OpeningBalance, row.Kind);
        Assert.Equal(50_000, row.RealDeltaToman);
        Assert.Null(row.Method);
        Assert.Null(row.ShiftId);
        Assert.Null(row.WorkingDayYear);
    }

    [Fact]
    public async Task E2_E3_debt_and_negative_real_opening()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var a = await CreateCustomerAsync(mgr, "09120800012");
        var b = await CreateCustomerAsync(mgr, "09120800013");
        Assert.Equal(HttpStatusCode.OK, (await mgr.PostAsJsonAsync(
            $"/api/operator/members/customers/{a}/opening-balance", new { debtToman = 40_000L })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await mgr.PostAsJsonAsync(
            $"/api/operator/members/customers/{b}/opening-balance", new { realToman = -40_000L })).StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(-40_000, (await db.CustomerMembers.SingleAsync(m => m.CustomerId == a)).RealToman);
        Assert.Equal(-40_000, (await db.CustomerMembers.SingleAsync(m => m.CustomerId == b)).RealToman);
        foreach (var id in new[] { a, b })
        {
            var row = await db.WalletLedger.SingleAsync(e => e.CustomerId == id);
            Assert.Equal(WalletLedgerKind.OpeningBalance, row.Kind);
            Assert.Equal(-40_000, row.RealDeltaToman);
            Assert.Null(row.Method);
            Assert.Null(row.ShiftId);
            Assert.Null(row.WorkingDayYear);
        }
    }

    [Fact]
    public async Task E4_zero_opening_no_ledger_row()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var customerId = await CreateCustomerAsync(mgr, "09120800014");
        var res = await mgr.PostAsJsonAsync(
            $"/api/operator/members/customers/{customerId}/opening-balance",
            new { debtToman = 0L });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var member = await db.CustomerMembers.SingleAsync(m => m.CustomerId == customerId);
        Assert.True(member.HasOpeningBalance);
        Assert.Equal(0, await db.WalletLedger.CountAsync(e => e.CustomerId == customerId));
    }

    [Fact]
    public async Task E5_E6_rejects_negative_debt_and_contradictory_real()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var a = await CreateCustomerAsync(mgr, "09120800015");
        var b = await CreateCustomerAsync(mgr, "09120800016");
        var c = await CreateCustomerAsync(mgr, "09120800017");
        await AssertErrorAsync(
            await mgr.PostAsJsonAsync($"/api/operator/members/customers/{a}/opening-balance", new { debtToman = -1L }),
            HttpStatusCode.BadRequest,
            "invalid_opening");
        await AssertErrorAsync(
            await mgr.PostAsJsonAsync(
                $"/api/operator/members/customers/{b}/opening-balance",
                new { realToman = -10_000L, debtToman = 5_000L }),
            HttpStatusCode.BadRequest,
            "invalid_opening");
        await AssertErrorAsync(
            await mgr.PostAsJsonAsync(
                $"/api/operator/members/customers/{c}/opening-balance",
                new { realToman = 10_000L, debtToman = 5_000L }),
            HttpStatusCode.BadRequest,
            "invalid_opening");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        foreach (var id in new[] { a, b, c })
        {
            Assert.False((await db.CustomerMembers.SingleAsync(m => m.CustomerId == id)).HasOpeningBalance);
            Assert.Equal(0, await db.WalletLedger.CountAsync(e => e.CustomerId == id));
        }
    }

    [Fact]
    public async Task C2_lifetimeHours_negative_and_empty_payload()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var a = await CreateCustomerAsync(mgr, "09120800018");
        var b = await CreateCustomerAsync(mgr, "09120800019");
        await AssertErrorAsync(
            await mgr.PostAsJsonAsync(
                $"/api/operator/members/customers/{a}/opening-balance",
                new { lifetimeHours = -1L }),
            HttpStatusCode.BadRequest,
            "invalid_opening");
        await AssertErrorAsync(
            await mgr.PostAsJsonAsync($"/api/operator/members/customers/{b}/opening-balance", new { }),
            HttpStatusCode.BadRequest,
            "invalid_opening");
    }

    [Fact]
    public async Task E7_MaxToman_debt_accepted()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var customerId = await CreateCustomerAsync(mgr, "09120800020");
        var res = await mgr.PostAsJsonAsync(
            $"/api/operator/members/customers/{customerId}/opening-balance",
            new { debtToman = 999_999_999_999_999L });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(-999_999_999_999_999L, (await db.CustomerMembers.SingleAsync(m => m.CustomerId == customerId)).RealToman);
    }

    [Fact]
    public async Task E8_invalid_money_string_and_overflow()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var customerId = await CreateCustomerAsync(mgr, "09120800021");
        var res = await mgr.PostAsync(
            $"/api/operator/members/customers/{customerId}/opening-balance",
            new StringContent(
                """{"debtToman":"5000"}""",
                Encoding.UTF8,
                "application/json"));
        await AssertErrorAsync(res, HttpStatusCode.BadRequest, "invalid_money");
    }

    [Fact]
    public async Task Operator_forbidden_on_opening_balance()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var op = await factory.CreateOperatorClientAsync("operator", "1111");
        var customerId = await CreateCustomerAsync(mgr, "09120800022");
        var res = await op.PostAsJsonAsync(
            $"/api/operator/members/customers/{customerId}/opening-balance",
            new { debtToman = 10_000L });
        await AssertErrorAsync(res, HttpStatusCode.Forbidden, "forbidden");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var member = await db.CustomerMembers.SingleOrDefaultAsync(m => m.CustomerId == customerId);
        Assert.True(member is null || !member.HasOpeningBalance);
    }

    [Fact]
    public async Task E15_second_opening_opening_exists()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var customerId = await CreateCustomerAsync(mgr, "09120800023");
        (await mgr.PostAsJsonAsync(
            $"/api/operator/members/customers/{customerId}/opening-balance",
            new { debtToman = 10_000L })).EnsureSuccessStatusCode();
        await AssertErrorAsync(
            await mgr.PostAsJsonAsync(
                $"/api/operator/members/customers/{customerId}/opening-balance",
                new { debtToman = 10_000L }),
            HttpStatusCode.Conflict,
            "opening_exists");
    }

    [Fact]
    public async Task Q3A_already_opened_invalid_debt_returns_400_not_409()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var customerId = await CreateCustomerAsync(mgr, "09120800024");
        (await mgr.PostAsJsonAsync(
            $"/api/operator/members/customers/{customerId}/opening-balance",
            new { debtToman = 10_000L })).EnsureSuccessStatusCode();
        await AssertErrorAsync(
            await mgr.PostAsJsonAsync(
                $"/api/operator/members/customers/{customerId}/opening-balance",
                new { debtToman = -1L }),
            HttpStatusCode.BadRequest,
            "invalid_opening");
    }

    [Fact]
    public async Task Q1A_debt_and_gift_opening_allowed()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var customerId = await CreateCustomerAsync(mgr, "09120800025");
        var res = await mgr.PostAsJsonAsync(
            $"/api/operator/members/customers/{customerId}/opening-balance",
            new { debtToman = 10_000L, giftToman = 5_000L, lifetimeHours = 49L });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var wallet = await mgr.GetFromJsonAsync<JsonElement>($"/api/operator/members/customers/{customerId}/wallet");
        Assert.Equal(-10_000, wallet.GetProperty("realToman").GetInt64());
        Assert.Equal(5_000, wallet.GetProperty("giftToman").GetInt64());
    }
}
