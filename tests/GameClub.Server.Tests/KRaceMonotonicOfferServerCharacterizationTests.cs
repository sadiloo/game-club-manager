using System.Net.Http.Json;
using System.Text.Json;
using GameClub.Billing;
using GameClub.Kiosk.Core.Protocol;
using GameClub.Server.Data;
using GameClub.Server.Kiosk;
using GameClub.Server.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

/// <summary>
/// KERNEL-SK k-race: read-only characterization — server/dashboard terminality when v1
/// <c>rejected_stale</c> arrives after v2 is already applied (Q3=B / Q8). No product server changes.
/// </summary>
[Collection("server")]
public sealed class KRaceMonotonicOfferServerCharacterizationTests(GameClubWebApplicationFactory factory)
{
    [Fact]
    public async Task KRace_stale_v1_rejected_stale_after_v2_applied_station_not_pending_grid_not_pending()
    {
        await S3TestHelpers.ResetAsync(factory);
        var api = factory.CreateClientWithKey();
        await S3TestHelpers.RegisterPc(api, "PC-KRACE", PilotSeed.PcNormalGroupId);
        factory.Clock.SetTehran(2026, 6, 2, 12, 0);
        var sessionId = await S3TestHelpers.StartSession(api, "PC-KRACE");
        var op = await factory.CreateOperatorClientAsync();
        var codeRes = await op.PostAsync("/api/operator/stations/PC-KRACE/pairing-code", null);
        codeRes.EnsureSuccessStatusCode();
        var code = JsonDocument.Parse(await codeRes.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString();
        var pairRes = await factory.CreateClient().PostAsJsonAsync("/api/kiosk/pair", new { code });
        pairRes.EnsureSuccessStatusCode();
        var deviceId = JsonDocument.Parse(await pairRes.Content.ReadAsStringAsync()).RootElement.GetProperty("deviceId").GetGuid();

        Guid epoch;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.StationInternetStates.SingleAsync(s => s.StationId == "PC-KRACE");
            epoch = row.Epoch;
            row.DesiredVersion = 2;
            row.DesiredOn = false;
            row.AppliedVersion = 1;
            row.AppliedOn = true;
            row.LastError = "apply_failed:harness";
            await db.SaveChangesAsync();
        }

        using var coordinatorScope = factory.Services.CreateScope();
        var coordinator = coordinatorScope.ServiceProvider.GetRequiredService<KioskCheckpointCoordinator>();
        var appliedAt = factory.Clock.UtcNow.UtcDateTime;
        await coordinator.OnHeartbeatAsync(deviceId, sessionId, 100, new KioskInternetAppliedReport
        {
            Epoch = epoch,
            Version = 2,
            On = false,
            AppliedAtUtc = appliedAt,
        }, CancellationToken.None);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.StationInternetStates.AsNoTracking().SingleAsync(s => s.StationId == "PC-KRACE");
            Assert.Equal(2, row.AppliedVersion);
            Assert.False(row.AppliedOn);
            Assert.Equal(2, row.DesiredVersion);
            Assert.False(StationInternetStateService.IsPending(row));
        }

        await coordinator.OnHeartbeatAsync(deviceId, sessionId, 200, new KioskInternetAppliedReport
        {
            Epoch = epoch,
            Version = 1,
            On = true,
            AppliedAtUtc = appliedAt,
            Error = "rejected_stale",
        }, CancellationToken.None);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.StationInternetStates.AsNoTracking().SingleAsync(s => s.StationId == "PC-KRACE");
            Assert.Equal(2, row.AppliedVersion);
            Assert.False(row.AppliedOn);
            Assert.Equal(2, row.DesiredVersion);
            Assert.False(StationInternetStateService.IsPending(row), "v1 rejected_stale must not leave station internet pending after v2 applied");
        }

        var tiles = await op.GetFromJsonAsync<JsonElement[]>("/api/operator/grid");
        var tile = tiles!.Single(t => t.GetProperty("id").GetString() == "PC-KRACE");
        Assert.False(
            tile.GetProperty("internetPending").GetBoolean(),
            $"dashboard grid must not show internet pending after stale v1 report; tile={tile}");

        var ack = await coordinator.OnHeartbeatAsync(deviceId, sessionId, 300, null, CancellationToken.None);
        Assert.NotNull(ack.Internet);
        Assert.Equal(2, ack.Internet!.Payload.Version);
        Assert.Equal(epoch, ack.Internet.Payload.Epoch);
    }
}
