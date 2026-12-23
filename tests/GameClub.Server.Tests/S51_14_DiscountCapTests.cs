using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using GameClub.Billing;
using GameClub.Server.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class S51_14_DiscountCapTests(GameClubWebApplicationFactory factory)
{
    private readonly HttpClient _api = factory.CreateClientWithKey();

    private Task<HttpClient> MgrAsync() => factory.CreateOperatorClientAsync("manager", "1234");

    private Task<HttpClient> OpAsync() => factory.CreateOperatorClientAsync();

    private static async Task<Guid> CreateCustomerAsync(HttpClient client, string mobile)
    {
        var response = await client.PostAsJsonAsync("/api/operator/customers", new { name = "عضو", mobile });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task<HttpResponseMessage> PutCapRawAsync(HttpClient client, string jsonBody)
    {
        using var content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
        return await client.PutAsync("/api/operator/members/settings/discount-cap", content);
    }

    private static async Task AssertInvalidCapAsync(HttpResponseMessage res)
    {
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("invalid_cap", body.GetProperty("code").GetString());
        Assert.Equal(
            "سقف درصد درست نیست. عددی بین ۰ و ۱۰۰ وارد کنید.",
            body.GetProperty("message").GetString());
    }

    [Fact]
    public async Task T3_1_operator_get_and_put_forbidden()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await OpAsync();
        var get = await op.GetAsync("/api/operator/members/settings/discount-cap");
        Assert.Equal(HttpStatusCode.Forbidden, get.StatusCode);
        var put = await op.PutAsJsonAsync(
            "/api/operator/members/settings/discount-cap",
            new { maxCombinedPercent = 40 });
        Assert.Equal(HttpStatusCode.Forbidden, put.StatusCode);
    }

    [Theory]
    [InlineData("""{"maxCombinedPercent":"50"}""")]
    [InlineData("""{"maxCombinedPercent":50.5}""")]
    [InlineData("""{"maxCombinedPercent":null}""")]
    [InlineData("""{"maxCombinedPercent":true}""")]
    [InlineData("""{}""")]
    [InlineData("""{"maxCombinedPercent":-1}""")]
    [InlineData("""{"maxCombinedPercent":101}""")]
    public async Task T3_2_rejects_non_strict_and_out_of_range(string raw)
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await MgrAsync();
        var res = await PutCapRawAsync(mgr, raw);
        await AssertInvalidCapAsync(res);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    public async Task T3_3_accepts_0_and_100_and_audits(int value)
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await MgrAsync();
        var put = await mgr.PutAsJsonAsync(
            "/api/operator/members/settings/discount-cap",
            new { maxCombinedPercent = value });
        Assert.Equal(HttpStatusCode.NoContent, put.StatusCode);
        var get = await mgr.GetFromJsonAsync<JsonElement>("/api/operator/members/settings/discount-cap");
        Assert.Equal(value, get.GetProperty("maxCombinedPercent").GetInt32());
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var audit = await db.AuditLog.AsNoTracking()
            .OrderByDescending(a => a.Id)
            .FirstOrDefaultAsync(a => a.Action == "settings.discount_cap");
        Assert.NotNull(audit);
    }

    [Fact]
    public async Task T3_4_cap_enforced_on_member_bill_level_plus_birthday()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await MgrAsync();
        var op = await OpAsync();

        (await mgr.PutAsJsonAsync(
            "/api/operator/members/settings/birthday",
            new { percent = 20, windowKind = "birth_month", windowDays = 1, anchor = "on_and_after" }))
            .EnsureSuccessStatusCode();
        (await mgr.PutAsJsonAsync(
            "/api/operator/members/settings/level-ladder",
            new[]
            {
                new { name = "Bronze", minimumLifetimeHours = 50, discountPercent = 10 },
            })).EnsureSuccessStatusCode();
        (await mgr.PutAsJsonAsync(
            "/api/operator/members/settings/discount-cap",
            new { maxCombinedPercent = 15 })).EnsureSuccessStatusCode();

        var getCap = await mgr.GetFromJsonAsync<JsonElement>("/api/operator/members/settings/discount-cap");
        Assert.Equal(15, getCap.GetProperty("maxCombinedPercent").GetInt32());

        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var customerId = await CreateCustomerAsync(mgr, "09125141320");
        (await mgr.PostAsJsonAsync(
            $"/api/operator/members/customers/{customerId}/opening-balance",
            new { lifetimeHours = 50L })).EnsureSuccessStatusCode();
        (await mgr.PutAsJsonAsync(
            $"/api/operator/members/customers/{customerId}/birthday",
            new { year = 1380, month = 3, day = 13 })).EnsureSuccessStatusCode();

        var groupId = GameTimerReference.Ps5GroupId;
        static string RateSql(string gid, long rate) =>
            $"""UPDATE rate_lines SET "HourlyToman" = {rate} WHERE "GroupId" = '{gid}' AND "PlayerCount" = 1 AND "PlayMode" = 'Offline' AND "IsSpecialBand" = false""";
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlRawAsync(RateSql(groupId, 3_000_000));
        try
        {
            await S3TestHelpers.RegisterConsole(_api, op, "PS5-CAP15", 1);
            var sessionId = await S3TestHelpers.StartSession(_api, "PS5-CAP15", 1);
            (await op.PutAsJsonAsync($"/api/operator/sessions/{sessionId}/customer", new { customerId }))
                .EnsureSuccessStatusCode();
            factory.Clock.SetTehran(2026, 6, 3, 14, 2);
            (await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null)).EnsureSuccessStatusCode();
            var bill = await op.GetFromJsonAsync<JsonElement>($"/api/operator/sessions/{sessionId}/bill");
            var timeGross = bill.GetProperty("timeGrossToman").GetInt64();
            Assert.Equal(100_000, timeGross);
            var level = bill.GetProperty("levelDiscountToman").GetInt64();
            var bday = bill.GetProperty("birthdayDiscountToman").GetInt64();
            // Uncapped would be 10%+20%=30% → 30_000; capped at 15% → 15_000 combined.
            Assert.Equal(15_000, level + bday);
            Assert.True(level + bday < 30_000);
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync(RateSql(groupId, 110_000));
        }
    }
}
