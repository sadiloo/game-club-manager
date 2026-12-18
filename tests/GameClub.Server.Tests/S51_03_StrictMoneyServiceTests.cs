using System.Net.Http.Json;
using System.Text.Json;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Operator;
using GameClub.Server.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class S51_03_StrictMoneyServiceTests(GameClubWebApplicationFactory factory)
{
    private const string Q1 = "مبلغ را درست وارد کنید.";

    private static JsonElement El(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private async Task<(IServiceScope Scope, Guid CustomerId)> ReadyWalletAsync()
    {
        await S3TestHelpers.ResetAsync(factory);
        var client = await factory.CreateOperatorClientAsync("owner", "5678");
        var create = await client.PostAsJsonAsync("/api/operator/customers", new { name = "S51svc", mobile = "09121110000" });
        create.EnsureSuccessStatusCode();
        var body = await create.Content.ReadFromJsonAsync<JsonElement>();
        var customerId = body.GetProperty("id").GetGuid();
        var scope = factory.Services.CreateScope();
        var op = scope.ServiceProvider.GetRequiredService<OperatorContext>();
        op.UserId = Guid.NewGuid();
        op.Role = UserRole.Owner;
        return (scope, customerId);
    }

    [Fact]
    public async Task TopUp_service_rejects_json_string_amount_without_http()
    {
        var (scope, customerId) = await ReadyWalletAsync();
        using (scope)
        {
            var wallet = scope.ServiceProvider.GetRequiredService<OperatorMemberWalletService>();
            var ex = await Assert.ThrowsAsync<ApiException>(() =>
                wallet.TopUpAsync(
                    customerId,
                    "Cash",
                    El("\"100\""),
                    default,
                    null,
                    null,
                    Guid.NewGuid(),
                    CancellationToken.None));
            Assert.Equal(StatusCodes.Status400BadRequest, ex.Status);
            Assert.Equal("invalid_money", ex.Code);
            Assert.Equal(Q1, ex.Message);
        }
    }

    [Fact]
    public async Task CorrectTopUp_service_rejects_string_newAmount()
    {
        var (scope, customerId) = await ReadyWalletAsync();
        using (scope)
        {
            var wallet = scope.ServiceProvider.GetRequiredService<OperatorMemberWalletService>();
            await wallet.TopUpAsync(
                customerId,
                "Cash",
                El("50000"),
                El("0"),
                null,
                null,
                Guid.NewGuid(),
                CancellationToken.None);
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var groupId = await db.WalletLedger
                .Where(w => w.CustomerId == customerId && w.TopUpGroupId != null)
                .Select(w => w.TopUpGroupId!.Value)
                .FirstAsync();
            var ex = await Assert.ThrowsAsync<ApiException>(() =>
                wallet.CorrectTopUpAsync(
                    groupId,
                    new OperatorMemberWalletService.CorrectTopUpRequest(El("\"100\""), El("0"), "fix", Guid.NewGuid()),
                    CancellationToken.None));
            Assert.Equal("invalid_money", ex.Code);
            Assert.Equal(Q1, ex.Message);
        }
    }

    [Fact]
    public async Task OpeningBalance_service_accepts_negative_real_json_integer()
    {
        var (scope, customerId) = await ReadyWalletAsync();
        using (scope)
        {
            var wallet = scope.ServiceProvider.GetRequiredService<OperatorMemberWalletService>();
            await wallet.RecordOpeningBalanceAsync(
                customerId,
                new OperatorMemberWalletService.OpeningBalanceRequest(El("-10000"), null, null, null, null),
                CancellationToken.None);
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var member = await db.CustomerMembers.SingleAsync(m => m.CustomerId == customerId);
            Assert.Equal(-10_000L, member.RealToman);
        }
    }

    [Fact]
    public async Task DebtFloor_service_accepts_negative_floor_json_integer()
    {
        var (scope, _) = await ReadyWalletAsync();
        using (scope)
        {
            var wallet = scope.ServiceProvider.GetRequiredService<OperatorMemberWalletService>();
            await wallet.SetDebtFloorAsync(El("-50000"), CancellationToken.None);
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var settings = await db.BranchMemberSettings.SingleAsync();
            Assert.Equal(-50_000L, settings.WalletDebtFloorToman);
        }
    }

    [Fact]
    public void ParsePaymentWires_rejects_string_amount()
    {
        var wires = new[]
        {
            new OperatorBillService.PaymentWire("Cash", El("\"100\""), null, null),
        };
        var ex = Assert.Throws<ApiException>(() => OperatorBillService.ParsePaymentWires(wires));
        Assert.Equal("invalid_money", ex.Code);
        Assert.Equal(Q1, ex.Message);
    }
}
