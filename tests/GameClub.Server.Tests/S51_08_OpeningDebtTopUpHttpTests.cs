using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GameClub.Server.Data;
using GameClub.Server.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class S51_08_OpeningDebtTopUpHttpTests(GameClubWebApplicationFactory factory)
{
    private static string Msg(string code) => BillingExceptionUserMessages.ForCode(code);

    private static async Task<Guid> CreateCustomerAsync(HttpClient client, string mobile)
    {
        var res = await client.PostAsJsonAsync("/api/operator/customers", new { name = "S51-08-tu", mobile });
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task SetGiftCapAsync(HttpClient mgr, long maxToman, int maxPercent)
    {
        (await mgr.PutAsJsonAsync("/api/operator/members/settings/operator-gift-cap",
            new { maxToman, maxPercent })).EnsureSuccessStatusCode();
    }

    private static async Task OpenDebtAsync(HttpClient mgr, Guid customerId, long debt = 40_000)
    {
        (await mgr.PostAsJsonAsync(
            $"/api/operator/members/customers/{customerId}/opening-balance",
            new { debtToman = debt })).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task E9_E10_E11_topup_clears_opening_debt()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.EnableShiftsAsync(mgr, true);
        await S3TestHelpers.OpenShiftAsync(op, 0);

        var partialId = await CreateCustomerAsync(mgr, "09120801001");
        await OpenDebtAsync(mgr, partialId);
        (await op.PostAsJsonAsync(
            $"/api/operator/members/customers/{partialId}/wallet/top-up",
            new { method = "Cash", amountToman = 25_000L, giftToman = 0L, commandId = Guid.NewGuid() }))
            .EnsureSuccessStatusCode();
        var w1 = await op.GetFromJsonAsync<JsonElement>($"/api/operator/members/customers/{partialId}/wallet");
        Assert.Equal(-15_000, w1.GetProperty("realToman").GetInt64());

        var exactId = await CreateCustomerAsync(mgr, "09120801002");
        await OpenDebtAsync(mgr, exactId);
        (await op.PostAsJsonAsync(
            $"/api/operator/members/customers/{exactId}/wallet/top-up",
            new { method = "Cash", amountToman = 40_000L, giftToman = 0L, commandId = Guid.NewGuid() }))
            .EnsureSuccessStatusCode();
        var w2 = await op.GetFromJsonAsync<JsonElement>($"/api/operator/members/customers/{exactId}/wallet");
        Assert.Equal(0, w2.GetProperty("realToman").GetInt64());

        var overId = await CreateCustomerAsync(mgr, "09120801003");
        await OpenDebtAsync(mgr, overId);
        (await op.PostAsJsonAsync(
            $"/api/operator/members/customers/{overId}/wallet/top-up",
            new { method = "CardReader", amountToman = 60_000L, giftToman = 0L, commandId = Guid.NewGuid() }))
            .EnsureSuccessStatusCode();
        var w3 = await op.GetFromJsonAsync<JsonElement>($"/api/operator/members/customers/{overId}/wallet");
        Assert.Equal(20_000, w3.GetProperty("realToman").GetInt64());
    }

    [Fact]
    public async Task E12_gift_blocked_while_debt_remains()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var op = await factory.CreateOperatorClientAsync();
        await SetGiftCapAsync(mgr, 500_000, 100);
        var customerId = await CreateCustomerAsync(mgr, "09120801004");
        await OpenDebtAsync(mgr, customerId);
        var res = await op.PostAsJsonAsync(
            $"/api/operator/members/customers/{customerId}/wallet/top-up",
            new { method = "Cash", amountToman = 30_000L, giftToman = 3_000L, commandId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        var err = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("gift_not_allowed_with_debt", err.GetProperty("code").GetString());
        Assert.Equal(Msg("gift_not_allowed_with_debt"), err.GetProperty("message").GetString());
        var wallet = await op.GetFromJsonAsync<JsonElement>($"/api/operator/members/customers/{customerId}/wallet");
        Assert.Equal(-40_000, wallet.GetProperty("realToman").GetInt64());
        Assert.Equal(0, wallet.GetProperty("giftToman").GetInt64());
    }

    [Fact]
    public async Task E13_exact_clearance_allows_gift_in_same_topup()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var op = await factory.CreateOperatorClientAsync();
        await SetGiftCapAsync(mgr, 500_000, 100);
        var customerId = await CreateCustomerAsync(mgr, "09120801005");
        await OpenDebtAsync(mgr, customerId);
        (await op.PostAsJsonAsync(
            $"/api/operator/members/customers/{customerId}/wallet/top-up",
            new { method = "Cash", amountToman = 40_000L, giftToman = 4_000L, commandId = Guid.NewGuid() }))
            .EnsureSuccessStatusCode();
        var wallet = await op.GetFromJsonAsync<JsonElement>($"/api/operator/members/customers/{customerId}/wallet");
        Assert.Equal(0, wallet.GetProperty("realToman").GetInt64());
        Assert.Equal(4_000, wallet.GetProperty("giftToman").GetInt64());
    }

    [Fact]
    public async Task E14_manager_gift_exempt_with_opening_debt()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var customerId = await CreateCustomerAsync(mgr, "09120801006");
        await OpenDebtAsync(mgr, customerId);
        var res = await mgr.PostAsJsonAsync(
            $"/api/operator/members/customers/{customerId}/wallet/gift",
            new { giftToman = 5_000L });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var wallet = await mgr.GetFromJsonAsync<JsonElement>($"/api/operator/members/customers/{customerId}/wallet");
        Assert.Equal(-40_000, wallet.GetProperty("realToman").GetInt64());
        Assert.Equal(5_000, wallet.GetProperty("giftToman").GetInt64());
    }

    [Fact]
    public async Task ConfirmPending_exempt_when_debt_accrues_before_confirm()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.EnableShiftsAsync(mgr, true);
        await S3TestHelpers.OpenShiftAsync(op, 0);
        await SetGiftCapAsync(mgr, 500_000, 100);
        await mgr.PutAsJsonAsync("/api/operator/destination-cards/card-a", new { label = "A" });
        var customerId = await CreateCustomerAsync(op, "09120801007");
        // Register C2C while Real=0 (projectedReal >= 0). Then accrue opening debt larger than
        // the pending amount so confirm-time projectedReal stays negative — M-23 would 409.
        (await op.PostAsJsonAsync(
            $"/api/operator/members/customers/{customerId}/wallet/top-up",
            new
            {
                method = "CardToCard",
                amountToman = 50_000L,
                giftToman = 5_000L,
                destinationCardId = "card-a",
                reference = "s5108-c2c",
                commandId = Guid.NewGuid(),
            })).EnsureSuccessStatusCode();
        await OpenDebtAsync(mgr, customerId, 100_000);
        long pendingId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            pendingId = await db.PendingWalletTopUps.AsNoTracking()
                .Where(p => p.CustomerId == customerId)
                .Select(p => p.Id)
                .SingleAsync();
        }

        var confirm = await op.PostAsync($"/api/operator/members/wallet/pending/{pendingId}/confirm", null);
        Assert.Equal(HttpStatusCode.NoContent, confirm.StatusCode);
        var wallet = await op.GetFromJsonAsync<JsonElement>($"/api/operator/members/customers/{customerId}/wallet");
        Assert.Equal(-50_000, wallet.GetProperty("realToman").GetInt64());
        Assert.Equal(5_000, wallet.GetProperty("giftToman").GetInt64());
    }

    [Fact]
    public async Task CorrectTopUp_gift_while_still_in_debt_is_exempt()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var op = await factory.CreateOperatorClientAsync();
        await SetGiftCapAsync(mgr, 500_000, 100);
        var customerId = await CreateCustomerAsync(op, "09120801008");
        await OpenDebtAsync(mgr, customerId, 40_000);
        (await op.PostAsJsonAsync(
            $"/api/operator/members/customers/{customerId}/wallet/top-up",
            new { method = "Cash", amountToman = 30_000L, giftToman = 0L, commandId = Guid.NewGuid() }))
            .EnsureSuccessStatusCode();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var groupId = await db.WalletLedger
            .Where(w => w.CustomerId == customerId && w.TopUpGroupId != null)
            .Select(w => w.TopUpGroupId!.Value)
            .FirstAsync();
        (await op.PostAsJsonAsync(
            $"/api/operator/members/wallet/top-ups/{groupId}/correct",
            new { newAmountToman = 30_000L, newGiftToman = 5_000L, description = "gift while debt", commandId = Guid.NewGuid() }))
            .EnsureSuccessStatusCode();
        var wallet = await op.GetFromJsonAsync<JsonElement>($"/api/operator/members/customers/{customerId}/wallet");
        Assert.Equal(-10_000, wallet.GetProperty("realToman").GetInt64());
        Assert.Equal(5_000, wallet.GetProperty("giftToman").GetInt64());
    }
}
