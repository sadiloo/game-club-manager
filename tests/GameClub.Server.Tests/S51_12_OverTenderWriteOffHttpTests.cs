using System.Net.Http.Json;
using System.Text.Json;
using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Kiosk;
using GameClub.Server.Operator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static GameClub.Server.Operator.CatalogSeed;

namespace GameClub.Server.Tests;

/// <summary>
/// S51-12/15 HTTP killers for M-15..M-20 (DB-backed; gated on ubuntu net10 CI).
/// Walk-in cash-over / ValidatePayments Extras / PO-3 / O17 surfaces are additionally
/// covered by Billing + Server unit killers (M-01..M-14) and existing KioskFixR4/R7 suites.
/// </summary>
[Collection("server")]
public sealed class S51_12_OverTenderWriteOffHttpTests(GameClubWebApplicationFactory factory)
{
    [Fact]
    public async Task e10b_q2_overshoot_get_bill_stays_15500()
    {
        var (sessionId, op) = await CreateOvershootWithBuffetAsync();
        var bill = await op.GetFromJsonAsync<JsonElement>($"/api/operator/sessions/{sessionId}/bill");
        Assert.Equal(15_500, bill.GetProperty("collectibleToman").GetInt64());
        Assert.True(bill.GetProperty("writeOffToman").GetInt64() >= 1_500);
    }

    [Fact]
    public async Task e10_e11_m15_overshoot_all_cash_preview_rounds_20000_change_5000()
    {
        var (sessionId, op) = await CreateOvershootWithBuffetAsync();
        var preview = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/preview",
            new { payments = new[] { new { method = "Cash", amountToman = 25_000L } } });
        preview.EnsureSuccessStatusCode();
        var body = await preview.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(20_000, body.GetProperty("collectibleToman").GetInt64());
        Assert.Equal(5_000, body.GetProperty("changeToman").GetInt64());

        var confirm = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/confirm",
            new { payments = new[] { new { method = "Cash", amountToman = 25_000L } } });
        confirm.EnsureSuccessStatusCode();
        var confirmBody = await confirm.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(20_000, confirmBody.GetProperty("collectibleToman").GetInt64());
        Assert.Equal(5_000, confirmBody.GetProperty("changeToman").GetInt64());
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var inv = await db.Invoices.Include(i => i.PaymentLines).OrderByDescending(i => i.Number).FirstAsync();
        Assert.Equal(20_000, inv.CollectibleToman);
        Assert.Equal(20_000, inv.PaymentLines.Single(l => l.Method == PaymentMethod.Cash).AmountToman);
    }

    [Fact]
    public async Task e12_m10_overshoot_mixed_wallet_cash_preview_exact_15500()
    {
        var (sessionId, op) = await CreateOvershootWithBuffetAsync();
        var preview = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/bill/preview",
            new
            {
                payments = new object[]
                {
                    new { method = "Wallet", amountToman = 500L },
                    new { method = "Cash", amountToman = 15_000L },
                },
            });
        preview.EnsureSuccessStatusCode();
        var body = await preview.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(15_500, body.GetProperty("collectibleToman").GetInt64());
        Assert.Equal(0, body.GetProperty("changeToman").GetInt64());
    }

    [Fact]
    public async Task e18_m18_buffet_only_preview_exposes_change_toman()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var created = await op.PostAsJsonAsync("/api/operator/buffet-only/start", new { });
        created.EnsureSuccessStatusCode();
        var openSaleId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("openSaleId").GetGuid();
        (await op.PostAsJsonAsync($"/api/operator/buffet-only/{openSaleId}/lines", new { catalogItemId = SodaId }))
            .EnsureSuccessStatusCode();
        (await op.PostAsync($"/api/operator/buffet-only/{openSaleId}/checkout", null)).EnsureSuccessStatusCode();
        var preview = await op.PostAsJsonAsync(
            $"/api/operator/buffet-only/{openSaleId}/bill/preview",
            new { payments = new[] { new { method = "Cash", amountToman = 20_000L } } });
        preview.EnsureSuccessStatusCode();
        var body = await preview.Content.ReadFromJsonAsync<JsonElement>();
        var bill = body.GetProperty("bill");
        Assert.True(bill.TryGetProperty("changeToman", out var change));
        var collectible = bill.GetProperty("collectibleToman").GetInt64();
        Assert.True(collectible > 0);
        Assert.Equal(Math.Max(0, 20_000 - collectible), change.GetInt64());
    }

    private async Task<(Guid SessionId, HttpClient Op)> CreateOvershootWithBuffetAsync()
    {
        await S3TestHelpers.ResetAsync(factory);
        await S3TestHelpers.RegisterPc(factory.CreateClientWithKey(), "PC-1", PilotSeed.PcNormalGroupId);
        await using (var setup = factory.Services.CreateAsyncScope())
        {
            var db0 = setup.ServiceProvider.GetRequiredService<AppDbContext>();
            await db0.Database.ExecuteSqlInterpolatedAsync(
                $"""UPDATE rate_lines SET "HourlyToman" = 120000 WHERE "GroupId" = {PilotSeed.PcNormalGroupId} AND "PlayerCount" = 1""");
            var customer = new CustomerEntity { Id = Guid.NewGuid(), Name = "Over", Mobile = "09126666662", CreatedAtUtc = DateTime.UtcNow };
            db0.Customers.Add(customer);
            db0.CustomerMembers.Add(new CustomerMemberEntity { CustomerId = customer.Id, RealToman = 500 });
            await db0.SaveChangesAsync();
            await setup.ServiceProvider.GetRequiredService<KioskCustomerAuthService>()
                .SetCredentialAsync(customer.Id, "over12", "pass", default);
            var settings = await db0.BranchMemberSettings.SingleAsync();
            settings.GraceMinuteEnabled = false;
            await db0.SaveChangesAsync();
        }

        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var opPair = await factory.CreateOperatorClientAsync();
        var codeBody = await opPair.PostAsync("/api/operator/stations/PC-1/pairing-code", null);
        codeBody.EnsureSuccessStatusCode();
        var code = JsonDocument.Parse(await codeBody.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString();
        var pair = await factory.CreateClient().PostAsJsonAsync("/api/kiosk/pair", new { code });
        pair.EnsureSuccessStatusCode();
        var pairDoc = JsonDocument.Parse(await pair.Content.ReadAsStringAsync());
        var deviceId = pairDoc.RootElement.GetProperty("deviceId").GetGuid();
        var deviceKey = pairDoc.RootElement.GetProperty("deviceKey").GetString()!;
        var kiosk = factory.CreateClient();
        kiosk.DefaultRequestHeaders.Add(KioskDeviceAuthMiddleware.DeviceIdHeader, deviceId.ToString());
        kiosk.DefaultRequestHeaders.Add(KioskDeviceAuthMiddleware.DeviceKeyHeader, deviceKey);
        (await kiosk.PostAsJsonAsync("/api/kiosk/auth/login", new { loginName = "over12", password = "pass", stationId = "PC-1" }))
            .EnsureSuccessStatusCode();

        Guid sessionId;
        await using (var lookup = factory.Services.CreateAsyncScope())
        {
            sessionId = await lookup.ServiceProvider.GetRequiredService<AppDbContext>().Sessions.Select(s => s.Id).SingleAsync();
            var coordinator = lookup.ServiceProvider.GetRequiredService<KioskCheckpointCoordinator>();
            factory.Clock.SetTehran(2026, 6, 3, 14, 1);
            await coordinator.OnHeartbeatAsync(deviceId, sessionId, 60_000, default);
            factory.Clock.SetTehran(2026, 6, 3, 14, 2);
            await coordinator.OnHeartbeatAsync(deviceId, sessionId, 120_000, default);
        }

        var op = await factory.CreateOperatorClientAsync();
        await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/sale/lines", new { catalogItemId = SodaId });
        await op.PostAsync($"/api/operator/sessions/{sessionId}/force-logout", null);
        return (sessionId, op);
    }
}
