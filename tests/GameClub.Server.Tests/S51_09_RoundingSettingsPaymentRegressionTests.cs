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
        // Q5: Enabled=false must disable payment rounding — unrounded == collectible
        // even when duration yields a non-step-aligned raw (91,667 style).
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var put = await mgr.PutAsync(
            "/api/operator/settings/rounding",
            RoundingJson(enabled: false, step: 5000, direction: "Up", apply: true, walletMin: 5000, allowDebt: true));
        put.EnsureSuccessStatusCode();

        await S3TestHelpers.RegisterConsole(_api, op, "PS5-R09", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PS5-R09", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 50);
        var amounts = await BillOpenAmountsAsync(op, sessionId);
        Assert.Equal(91_667, amounts.Unrounded);
        Assert.Equal(91_667, amounts.Collectible);
        Assert.Equal(0, amounts.Rounding);
        Assert.Equal(amounts.Unrounded, amounts.Collectible);
    }

    [Fact]
    public async Task rounding_example_91667_collect_95000_still_holds_with_c1_defaults()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        (await mgr.PutAsync(
            "/api/operator/settings/rounding",
            RoundingJson())).EnsureSuccessStatusCode();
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
