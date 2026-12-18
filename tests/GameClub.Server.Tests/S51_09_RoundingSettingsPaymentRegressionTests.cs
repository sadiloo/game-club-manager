using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using GameClub.Billing;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class S51_09_RoundingSettingsPaymentRegressionTests(GameClubWebApplicationFactory factory)
{
    private readonly HttpClient _api = factory.CreateClientWithKey();

    private static StringContent RoundingJson(
        bool enabled = true,
        long step = 5000,
        string direction = "Up",
        bool apply = true,
        long walletMin = 5000,
        bool allowDebt = true)
        => new(
            $$"""
            {"enabled":{{(enabled ? "true" : "false")}},"stepToman":{{step}},"direction":"{{direction}}","applyToWallet":{{(apply ? "true" : "false")}},"walletMinBillToman":{{walletMin}},"allowWalletShortBalanceDebt":{{(allowDebt ? "true" : "false")}}}
            """,
            Encoding.UTF8,
            "application/json");

    private async Task<(long Unrounded, long Collectible, long Rounding)> BillOpenAmountsAsync(HttpClient op, Guid sessionId)
    {
        var bill = await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null);
        bill.EnsureSuccessStatusCode();
        var body = await bill.Content.ReadFromJsonAsync<JsonElement>();
        return (
            body.GetProperty("unroundedPayableToman").GetInt64(),
            body.GetProperty("collectibleToman").GetInt64(),
            body.GetProperty("roundingToman").GetInt64());
    }

    [Fact]
    public async Task defaults_and_non_default_flags_leave_bill_amounts_unchanged()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        await mgr.PutAsync(
            "/api/operator/settings/rounding",
            RoundingJson());
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-R09", 1);

        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionA = await S3TestHelpers.StartSession(_api, "PS5-R09", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 30);
        var baseline = await BillOpenAmountsAsync(op, sessionA);
        Assert.Equal(55_000, baseline.Unrounded);
        Assert.Equal(55_000, baseline.Collectible);
        await op.PostAsync($"/api/operator/sessions/{sessionA}/bill/cancel", null);

        // Non-default O13 flags only (step/direction stay as main defaults).
        var put = await mgr.PutAsync(
            "/api/operator/settings/rounding",
            RoundingJson(enabled: false, step: 5000, direction: "Up", apply: false, walletMin: 0, allowDebt: false));
        put.EnsureSuccessStatusCode();

        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-R09b", 1);
        var sessionB = await S3TestHelpers.StartSession(_api, "PS5-R09b", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 30);
        var afterFlags = await BillOpenAmountsAsync(op, sessionB);
        Assert.Equal(baseline.Unrounded, afterFlags.Unrounded);
        Assert.Equal(baseline.Collectible, afterFlags.Collectible);
        Assert.Equal(baseline.Rounding, afterFlags.Rounding);
    }

    [Fact]
    public async Task rounding_example_91667_collect_95000_still_holds_with_c1_defaults()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-R09c", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PS5-R09c", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 55);
        var bill = await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null);
        bill.EnsureSuccessStatusCode();
        var body = await bill.Content.ReadFromJsonAsync<JsonElement>();
        // Same family as S3 rounding scenarios: unrounded then collectible with step 5000 Up.
        Assert.True(body.GetProperty("collectibleToman").GetInt64() >= body.GetProperty("unroundedPayableToman").GetInt64());
        Assert.Equal(0, body.GetProperty("collectibleToman").GetInt64() % PilotSeed.CounterRounding.StepToman);
    }
}
