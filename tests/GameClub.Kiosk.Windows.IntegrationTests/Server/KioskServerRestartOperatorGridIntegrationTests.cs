#if NET10_0_OR_GREATER
using System.Net.Http.Json;
using System.Text.Json;
using GameClub.Kiosk.Core.Protocol;
using GameClub.Kiosk.Core.Runtime;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Hosting;
using GameClub.Server.Kiosk;
using GameClub.Server.Testing;
using GameClub.Server.Tests;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Kiosk.Windows.IntegrationTests.Server;

/// <summary>R14v 1a/1b: kiosk runtime + operator grid after server process-start boundary.</summary>
[Collection("windows-kiosk-server")]
[Trait("Category", "WindowsServer")]
public sealed class KioskServerRestartOperatorGridIntegrationTests(WindowsIntegrationApplicationFactory factory)
{
    [Fact(Timeout = 120_000)]
    public async Task kiosk_runtime_after_process_start_boundary_grid_connected_and_single_internet_apply()
    {
        var backend = KioskIntegrationBackend.Create(factory);
        await backend.ResetAsync();
        var mgr = await backend.CreateOperatorClientAsync("manager", "1234");
        (await mgr.PutAsJsonAsync(
            $"/api/operator/pc-rates/pc-normal",
            new { onlineDay = 80_000L, onlineNight = 100_000L, offlineDay = 60_000L, offlineNight = 80_000L }))
            .EnsureSuccessStatusCode();
        await backend.RegisterPcAsync(backend.CreateApiClient(), "PC-R14V-INT");
        var (deviceId, deviceKey, _) = await backend.PairAsync("PC-R14V-INT");
        var sessionId = await backend.StartSessionAsync("PC-R14V-INT");
        var kioskHttp = backend.CreateKioskHttpClient(deviceId, deviceKey);
        var queuePath = Path.Combine(Path.GetTempPath(), $"kiosk-r14v-{Guid.NewGuid():N}.db");
        await using var runtime = new KioskRuntime(() => kioskHttp);
        runtime.Configure(
            backend.HubUri,
            deviceId,
            deviceKey,
            "PC-R14V-INT",
            queuePath,
            legacyWindows: true,
            testHubHandler: backend.TestHubHandler);
        runtime.BindSession(sessionId);
        await runtime.StartAsync(default);
        var connectDeadline = DateTime.UtcNow.AddSeconds(45);
        while (DateTime.UtcNow < connectDeadline && !runtime.IsTransportConnected)
        {
            await Task.Delay(50);
        }

        Assert.True(runtime.IsTransportConnected);

        DateTime? lastSeenUtc;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            lastSeenUtc = await db.KioskDevices.AsNoTracking()
                .Where(d => d.Id == deviceId)
                .Select(d => d.LastSeenUtc)
                .SingleAsync();
        }

        Assert.NotNull(lastSeenUtc);
        var processStart = lastSeenUtc.Value.AddSeconds(1);
        using (var scope = factory.Services.CreateScope())
        {
            var clock = scope.ServiceProvider.GetRequiredService<KioskServerProcessStartClock>();
            clock.ProcessStartedAtUtc = new DateTimeOffset(processStart, TimeSpan.Zero);
            factory.Services.GetRequiredService<Hosting.ServerRuntimeStatus>().ApplicationStartedAtUtc =
                clock.ProcessStartedAtUtc;
        }

        var op = await backend.CreateOperatorClientAsync();
        var tiles = await op.GetFromJsonAsync<JsonElement[]>("/api/operator/grid");
        Assert.False(tiles!.Single(t => t.GetProperty("id").GetString() == "PC-R14V-INT").GetProperty("kioskConnected").GetBoolean());

        var beatDeadline = DateTime.UtcNow.AddSeconds(20);
        while (DateTime.UtcNow < beatDeadline)
        {
            tiles = await op.GetFromJsonAsync<JsonElement[]>("/api/operator/grid");
            if (tiles!.Single(t => t.GetProperty("id").GetString() == "PC-R14V-INT").GetProperty("kioskConnected").GetBoolean())
            {
                break;
            }

            await Task.Delay(200);
        }

        var connectedTile = tiles!.Single(t => t.GetProperty("id").GetString() == "PC-R14V-INT");
        Assert.True(connectedTile.GetProperty("kioskConnected").GetBoolean());

        Assert.NotNull(tiles);
        var rv = tiles!.Single(t => t.GetProperty("id").GetString() == "PC-R14V-INT").GetProperty("rowVersion").GetUInt32();
        (await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/internet", new
        {
            on = false,
            expectedVersion = rv,
            commandId = Guid.NewGuid(),
        })).EnsureSuccessStatusCode();

        tiles = await op.GetFromJsonAsync<JsonElement[]>("/api/operator/grid");
        Assert.True(tiles!.Single(t => t.GetProperty("id").GetString() == "PC-R14V-INT").GetProperty("internetPending").GetBoolean());

        StationInternetStateEntity inet;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            inet = await db.StationInternetStates.AsNoTracking().SingleAsync(s => s.StationId == "PC-R14V-INT");
        }

        var report = new KioskInternetAppliedReport
        {
            Epoch = inet.Epoch,
            Version = inet.DesiredVersion,
            On = inet.DesiredOn,
            AppliedAtUtc = DateTime.UtcNow,
        };
        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<KioskCheckpointCoordinator>()
                .OnHeartbeatAsync(deviceId, sessionId, 60_000, report, default);
        }

        tiles = await op.GetFromJsonAsync<JsonElement[]>("/api/operator/grid");
        var applied = tiles!.Single(t => t.GetProperty("id").GetString() == "PC-R14V-INT");
        Assert.False(applied.GetProperty("internetPending").GetBoolean());
        Assert.False(applied.GetProperty("internetOn").GetBoolean());

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var audits = (await db.AuditLog.AsNoTracking()
                .Where(a => a.Action == "internet.applied")
                .ToListAsync())
                .Where(a => a.DetailsJson.Contains("PC-R14V-INT", StringComparison.Ordinal))
                .ToList();
            Assert.Single(audits);
        }
    }
}
#endif