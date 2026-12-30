using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using GameClub.Server.Data;
using GameClub.Server.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class S51_09_RoundingSettingsHttpTests(GameClubWebApplicationFactory factory)
{
    private const string Path = "/api/operator/settings/rounding";
    private const string MoneyMsg = "مبلغ را درست وارد کنید.";
    private const string ForbiddenMsg = "شما اجازهٔ این کار را ندارید.";
    private const string RoundingMsg = "گام گرد کردن باید بیشتر از صفر باشد.";

    private static StringContent Json(string body)
        => new(body, Encoding.UTF8, "application/json");

    private static string FullJson(
        bool enabled = true,
        long step = 5000,
        string direction = "Up",
        bool apply = true,
        long walletMin = 5000,
        bool allowDebt = true)
        => $$"""
            {"enabled":{{(enabled ? "true" : "false")}},"stepToman":{{step}},"direction":"{{direction}}","applyToWallet":{{(apply ? "true" : "false")}},"walletMinBillToman":{{walletMin}},"allowWalletShortBalanceDebt":{{(allowDebt ? "true" : "false")}}}
            """;

    private static async Task AssertShapeAsync(HttpResponseMessage res, HttpStatusCode status, string code, string message)
    {
        Assert.Equal(status, res.StatusCode);
        Assert.DoesNotContain("problem", res.Content.Headers.ContentType?.MediaType ?? "", StringComparison.OrdinalIgnoreCase);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(code, body.GetProperty("code").GetString());
        Assert.Equal(code, body.GetProperty("error").GetString());
        Assert.Equal(message, body.GetProperty("message").GetString());
    }

    private async Task ResetRoundingAsync()
    {
        await S3TestHelpers.ResetAsync(factory);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = await db.BranchRounding.SingleAsync();
        row.Enabled = true;
        row.StepToman = 5_000;
        row.Direction = "Up";
        // AC-4 / Lane 1: stored ApplyToWallet is always false.
        row.ApplyToWallet = false;
        row.WalletMinBillToman = 5_000;
        row.AllowWalletShortBalanceDebt = true;
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task anonymous_get_put_401()
    {
        await ResetRoundingAsync();
        var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Path)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PutAsync(Path, Json(FullJson()))).StatusCode);
    }

    [Fact]
    public async Task operator_get_200_put_403_catalog()
    {
        await ResetRoundingAsync();
        var op = await factory.CreateOperatorClientAsync();
        var get = await op.GetAsync(Path);
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        var body = await get.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("enabled").GetBoolean());
        Assert.Equal(5_000, body.GetProperty("stepToman").GetInt64());
        Assert.Equal("Up", body.GetProperty("direction").GetString());
        Assert.False(body.GetProperty("applyToWallet").GetBoolean());
        Assert.Equal(5_000, body.GetProperty("walletMinBillToman").GetInt64());
        Assert.True(body.GetProperty("allowWalletShortBalanceDebt").GetBoolean());

        var put = await op.PutAsync(Path, Json(FullJson(step: 1000)));
        await AssertShapeAsync(put, HttpStatusCode.Forbidden, "forbidden", ForbiddenMsg);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(5_000, await db.BranchRounding.AsNoTracking().Select(r => r.StepToman).SingleAsync());
        Assert.Equal(0, await db.AuditLog.CountAsync(a => a.Action == RoundingSettingsService.AuditAction));
    }

    [Fact]
    public async Task manager_and_owner_put_round_trip_all_six_fields()
    {
        await ResetRoundingAsync();
        foreach (var (user, pin) in new[] { ("manager", "1234"), ("owner", "5678") })
        {
            await ResetRoundingAsync();
            var client = await factory.CreateOperatorClientAsync(user, pin);
            var put = await client.PutAsync(
                Path,
                Json(FullJson(enabled: false, step: 2500, direction: "down", apply: false, walletMin: 0, allowDebt: false)));
            Assert.Equal(HttpStatusCode.OK, put.StatusCode);
            var putBody = await put.Content.ReadFromJsonAsync<JsonElement>();
            Assert.False(putBody.GetProperty("enabled").GetBoolean());
            Assert.Equal(2500, putBody.GetProperty("stepToman").GetInt64());
            Assert.Equal("Down", putBody.GetProperty("direction").GetString());
            Assert.False(putBody.GetProperty("applyToWallet").GetBoolean());
            Assert.Equal(0, putBody.GetProperty("walletMinBillToman").GetInt64());
            Assert.False(putBody.GetProperty("allowWalletShortBalanceDebt").GetBoolean());

            var get = await client.GetFromJsonAsync<JsonElement>(Path);
            Assert.False(get.GetProperty("enabled").GetBoolean());
            Assert.Equal(2500, get.GetProperty("stepToman").GetInt64());
            Assert.Equal("Down", get.GetProperty("direction").GetString());
            Assert.False(get.GetProperty("applyToWallet").GetBoolean());
            Assert.Equal(0, get.GetProperty("walletMinBillToman").GetInt64());
            Assert.False(get.GetProperty("allowWalletShortBalanceDebt").GetBoolean());

            // reset for next role
            await client.PutAsync(Path, Json(FullJson()));
        }
    }

    [Theory]
    [InlineData("{bad")]
    [InlineData("")]
    [InlineData("[]")]
    public async Task manager_malformed_or_non_object_body_invalid_money(string raw)
    {
        await ResetRoundingAsync();
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var res = await mgr.PutAsync(Path, new StringContent(raw, Encoding.UTF8, "application/json"));
        await AssertShapeAsync(res, HttpStatusCode.BadRequest, "invalid_money", MoneyMsg);
    }

    [Fact]
    public async Task operator_malformed_body_still_403()
    {
        await ResetRoundingAsync();
        var op = await factory.CreateOperatorClientAsync();
        var res = await op.PutAsync(Path, new StringContent("{bad", Encoding.UTF8, "application/json"));
        await AssertShapeAsync(res, HttpStatusCode.Forbidden, "forbidden", ForbiddenMsg);
    }

    [Fact]
    public async Task http_strict_and_range_codes()
    {
        await ResetRoundingAsync();
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");

        async Task PutAssert(string json, string code, string message)
        {
            var res = await mgr.PutAsync(Path, Json(json));
            await AssertShapeAsync(res, HttpStatusCode.BadRequest, code, message);
        }

        await PutAssert(FullJson(step: 0), "invalid_rounding", RoundingMsg);
        await PutAssert(
            FullJson().Replace("\"walletMinBillToman\":5000", "\"walletMinBillToman\":-1"),
            "invalid_money",
            MoneyMsg);
        await PutAssert(
            FullJson().Replace("\"stepToman\":5000", "\"stepToman\":\"5000\""),
            "invalid_money",
            MoneyMsg);
        await PutAssert(
            FullJson().Replace("\"enabled\":true", "\"enabled\":\"true\""),
            "invalid_money",
            MoneyMsg);
        await PutAssert(
            FullJson(direction: "Nearest"),
            "invalid_rounding",
            RoundingMsg);

        var omit = """{"enabled":true,"stepToman":5000,"direction":"Up","applyToWallet":true,"walletMinBillToman":5000}""";
        await PutAssert(omit, "invalid_money", MoneyMsg);
    }

    [Fact]
    public async Task changing_put_writes_one_audit_noop_writes_zero()
    {
        await ResetRoundingAsync();
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var managerId = await db.OperatorUsers.Where(u => u.Username == "manager").Select(u => u.Id).SingleAsync();

        // AC-6: before-count + latest-by-Id (not ExecuteDeleteAsync, not Single over all rows).
        var before = await db.AuditLog.CountAsync(a => a.Action == RoundingSettingsService.AuditAction);

        var change = await mgr.PutAsync(Path, Json(FullJson(step: 3000)));
        Assert.Equal(HttpStatusCode.OK, change.StatusCode);
        Assert.Equal(before + 1, await db.AuditLog.CountAsync(a => a.Action == RoundingSettingsService.AuditAction));

        var entry = await db.AuditLog
            .Where(a => a.Action == RoundingSettingsService.AuditAction)
            .OrderByDescending(a => a.Id)
            .FirstAsync();
        Assert.Equal(managerId, entry.ActorUserId);
        using var details = JsonDocument.Parse(entry.DetailsJson);
        Assert.Equal(5000, details.RootElement.GetProperty("before").GetProperty("StepToman").GetInt64());
        Assert.Equal(3000, details.RootElement.GetProperty("after").GetProperty("StepToman").GetInt64());

        var noop = await mgr.PutAsync(Path, Json(FullJson(step: 3000)));
        Assert.Equal(HttpStatusCode.OK, noop.StatusCode);
        Assert.Equal(before + 1, await db.AuditLog.CountAsync(a => a.Action == RoundingSettingsService.AuditAction));
    }

    [Fact]
    public async Task wallet_min_zero_persists()
    {
        await ResetRoundingAsync();
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var put = await mgr.PutAsync(Path, Json(FullJson(walletMin: 0)));
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var get = await mgr.GetFromJsonAsync<JsonElement>(Path);
        Assert.Equal(0, get.GetProperty("walletMinBillToman").GetInt64());
    }
}
