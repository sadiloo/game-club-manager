using System.Net.Http.Json;
using System.Text.Json;
using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

/// <summary>
/// S51-K3 FU-2 — real HTTP/DB killers for AC-1..AC-9 / M-01..M-09 on GET /api/operator/grid.
/// ADJ-1..ADJ-4 from stage2-review-report applied.
/// </summary>
[Collection("operator-grid-fence")]
public sealed class OperatorGridKioskConnectivityRestartFenceTests(OperatorGridFenceWebApplicationFactory factory)
    : IAsyncLifetime
{
    private static int _indexDropped;

    public async Task InitializeAsync()
    {
        // Schema uniquely indexes non-revoked StationId; M-08 needs two unrevoked rows (ADJ-3).
        // Drop once on this dedicated DB so OrderByDescending(PairedAtUtc) is reachable.
        if (Interlocked.Exchange(ref _indexDropped, 1) == 0)
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.ExecuteSqlRawAsync(
                """DROP INDEX IF EXISTS "IX_kiosk_devices_StationId";""");
        }
    }

    public Task DisposeAsync()
    {
        factory.ProcessStartClock.ProcessStartedUtc = DateTime.MinValue;
        return Task.CompletedTask;
    }

    [Fact]
    public async Task ac1_pre_restart_stale_last_seen_grid_kiosk_connected_false_raw_last_seen_preserved()
    {
        await S3TestHelpers.ResetAsync(factory);
        var start = new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);
        factory.Clock.SetUtc(start);
        factory.ProcessStartClock.ProcessStartedUtc = start.UtcDateTime;

        const string stationId = "PC-GRID-AC1";
        var api = factory.CreateClientWithKey();
        await S3TestHelpers.RegisterPc(api, stationId, PilotSeed.PcNormalGroupId);

        // ADJ-3/M-04: PairedAtUtc after start, LastSeen before start — no kiosk HTTP after seed (ADJ-4).
        var lastSeen = start.UtcDateTime.AddSeconds(-1);
        var pairedAt = start.UtcDateTime.AddSeconds(1);
        await SeedDeviceAsync(stationId, pairedAt, lastSeen, revoked: false);

        factory.Clock.SetUtc(start.AddSeconds(5));
        var tile = await ReadGridTileAsync(stationId);
        Assert.False(tile.GetProperty("kioskConnected").GetBoolean());
        Assert.Equal(lastSeen, tile.GetProperty("kioskLastSeenUtc").GetDateTime().ToUniversalTime());
    }

    [Fact]
    public async Task ac2_post_restart_fresh_last_seen_grid_kiosk_connected_true()
    {
        await S3TestHelpers.ResetAsync(factory);
        var start = new DateTimeOffset(2026, 12, 20, 10, 10, 0, TimeSpan.Zero);
        factory.Clock.SetUtc(start);
        factory.ProcessStartClock.ProcessStartedUtc = start.UtcDateTime;

        const string stationId = "PC-GRID-AC2";
        var api = factory.CreateClientWithKey();
        await S3TestHelpers.RegisterPc(api, stationId, PilotSeed.PcNormalGroupId);

        var lastSeen = start.UtcDateTime.AddSeconds(2);
        await SeedDeviceAsync(stationId, start.UtcDateTime.AddSeconds(1), lastSeen, revoked: false);

        factory.Clock.SetUtc(start.AddSeconds(10));
        var tile = await ReadGridTileAsync(stationId);
        Assert.True(tile.GetProperty("kioskConnected").GetBoolean());
        Assert.Equal(lastSeen, tile.GetProperty("kioskLastSeenUtc").GetDateTime().ToUniversalTime());
    }

    [Fact]
    public async Task ac3_process_start_boundary_inclusive_and_one_ms_before()
    {
        await S3TestHelpers.ResetAsync(factory);
        var start = new DateTimeOffset(2026, 12, 20, 10, 20, 0, 0, TimeSpan.Zero);
        factory.Clock.SetUtc(start);
        factory.ProcessStartClock.ProcessStartedUtc = start.UtcDateTime;

        const string stationId = "PC-GRID-AC3";
        var api = factory.CreateClientWithKey();
        await S3TestHelpers.RegisterPc(api, stationId, PilotSeed.PcNormalGroupId);

        // Inclusive start boundary (ADJ-4: ms-precision clock).
        await SeedDeviceAsync(stationId, start.UtcDateTime, start.UtcDateTime, revoked: false);
        factory.Clock.SetUtc(start.AddSeconds(5));
        Assert.True((await ReadGridTileAsync(stationId)).GetProperty("kioskConnected").GetBoolean());

        // One millisecond before process start → false.
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var device = await db.KioskDevices.SingleAsync(d => d.StationId == stationId && !d.IsRevoked);
            device.LastSeenUtc = start.UtcDateTime.AddMilliseconds(-1);
            await db.SaveChangesAsync();
        }

        factory.Clock.SetUtc(start.AddSeconds(5));
        Assert.False((await ReadGridTileAsync(stationId)).GetProperty("kioskConnected").GetBoolean());
    }

    [Fact]
    public async Task ac4_fifteen_second_window_boundary_inclusive_and_one_ms_older()
    {
        await S3TestHelpers.ResetAsync(factory);
        // Process start far in the past so only the 15 s window matters.
        var processStart = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var now = new DateTimeOffset(2026, 12, 20, 10, 30, 0, 0, TimeSpan.Zero);
        factory.Clock.SetUtc(now);
        factory.ProcessStartClock.ProcessStartedUtc = processStart.UtcDateTime;

        const string stationId = "PC-GRID-AC4";
        var api = factory.CreateClientWithKey();
        await S3TestHelpers.RegisterPc(api, stationId, PilotSeed.PcNormalGroupId);

        var atWindow = now.UtcDateTime.AddSeconds(-15);
        await SeedDeviceAsync(stationId, processStart.UtcDateTime.AddDays(1), atWindow, revoked: false);
        Assert.True((await ReadGridTileAsync(stationId)).GetProperty("kioskConnected").GetBoolean());

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var device = await db.KioskDevices.SingleAsync(d => d.StationId == stationId && !d.IsRevoked);
            device.LastSeenUtc = now.UtcDateTime.AddSeconds(-15).AddMilliseconds(-1);
            await db.SaveChangesAsync();
        }

        factory.Clock.SetUtc(now);
        Assert.False((await ReadGridTileAsync(stationId)).GetProperty("kioskConnected").GetBoolean());
    }

    [Fact]
    public async Task ac5_null_last_seen_no_device_and_only_revoked_all_false()
    {
        await S3TestHelpers.ResetAsync(factory);
        var start = new DateTimeOffset(2026, 12, 20, 10, 40, 0, TimeSpan.Zero);
        factory.Clock.SetUtc(start);
        factory.ProcessStartClock.ProcessStartedUtc = start.UtcDateTime;
        var api = factory.CreateClientWithKey();

        const string nullSeenId = "PC-GRID-AC5N";
        await S3TestHelpers.RegisterPc(api, nullSeenId, PilotSeed.PcNormalGroupId);
        await SeedDeviceAsync(nullSeenId, start.UtcDateTime, lastSeenUtc: null, revoked: false);
        factory.Clock.SetUtc(start.AddSeconds(3));
        Assert.False((await ReadGridTileAsync(nullSeenId)).GetProperty("kioskConnected").GetBoolean());

        const string noDeviceId = "PC-GRID-AC5Z";
        await S3TestHelpers.RegisterPc(api, noDeviceId, PilotSeed.PcNormalGroupId);
        Assert.False((await ReadGridTileAsync(noDeviceId)).GetProperty("kioskConnected").GetBoolean());

        const string revokedId = "PC-GRID-AC5R";
        await S3TestHelpers.RegisterPc(api, revokedId, PilotSeed.PcNormalGroupId);
        await SeedDeviceAsync(
            revokedId,
            start.UtcDateTime.AddSeconds(1),
            start.UtcDateTime.AddSeconds(2),
            revoked: true);
        Assert.False((await ReadGridTileAsync(revokedId)).GetProperty("kioskConnected").GetBoolean());
    }

    [Fact]
    public async Task ac6_idle_and_playing_paths_both_fence_pre_and_post_restart()
    {
        // ADJ-1 (M-09): pre-restart false AND post-restart true on BOTH idle (:1297) and playing (:1366).
        await S3TestHelpers.ResetAsync(factory);
        var start = new DateTimeOffset(2026, 12, 20, 11, 0, 0, TimeSpan.Zero);
        factory.Clock.SetUtc(start);
        factory.ProcessStartClock.ProcessStartedUtc = start.UtcDateTime;

        var api = factory.CreateClientWithKey();
        await SeedOfflineRatesAsync();

        const string idleId = "PC-GRID-AC6I";
        const string playId = "PC-GRID-AC6P";
        await S3TestHelpers.RegisterPc(api, idleId, PilotSeed.PcNormalGroupId);
        await S3TestHelpers.RegisterPc(api, playId, PilotSeed.PcNormalGroupId);

        var preRestartSeen = start.UtcDateTime.AddSeconds(-1);
        await SeedDeviceAsync(idleId, start.UtcDateTime.AddSeconds(1), preRestartSeen, revoked: false);
        await SeedDeviceAsync(playId, start.UtcDateTime.AddSeconds(1), preRestartSeen, revoked: false);
        await S3TestHelpers.StartSession(api, playId);

        factory.Clock.SetUtc(start.AddSeconds(5));
        Assert.False((await ReadGridTileAsync(idleId)).GetProperty("kioskConnected").GetBoolean());
        Assert.False((await ReadGridTileAsync(playId)).GetProperty("kioskConnected").GetBoolean());

        var postRestartSeen = start.UtcDateTime.AddSeconds(6);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            foreach (var stationId in new[] { idleId, playId })
            {
                var device = await db.KioskDevices.SingleAsync(d => d.StationId == stationId && !d.IsRevoked);
                device.LastSeenUtc = postRestartSeen;
            }

            await db.SaveChangesAsync();
        }

        factory.Clock.SetUtc(start.AddSeconds(10));
        Assert.True((await ReadGridTileAsync(idleId)).GetProperty("kioskConnected").GetBoolean());
        Assert.True((await ReadGridTileAsync(playId)).GetProperty("kioskConnected").GetBoolean());
    }

    [Fact]
    public async Task ac_m08_two_unrevoked_devices_grid_follows_newest_paired_at()
    {
        // ADJ-3: seed both devices via AppDbContext with explicit PairedAtUtc/LastSeenUtc.
        await S3TestHelpers.ResetAsync(factory);
        var start = new DateTimeOffset(2026, 12, 20, 11, 10, 0, TimeSpan.Zero);
        factory.Clock.SetUtc(start);
        factory.ProcessStartClock.ProcessStartedUtc = start.UtcDateTime;

        const string stationId = "PC-GRID-M08";
        var api = factory.CreateClientWithKey();
        await S3TestHelpers.RegisterPc(api, stationId, PilotSeed.PcNormalGroupId);

        // Older device: fresh LastSeen (would be connected if selected).
        // Newer device: pre-start LastSeen (not connected) — OrderByDescending must pick this.
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.KioskDevices.Add(new KioskDeviceEntity
            {
                Id = Guid.NewGuid(),
                StationId = stationId,
                DeviceKeyHash = "older-hash",
                LeaseVerifyPublicKeyPem = "pem",
                PairedAtUtc = start.UtcDateTime.AddMinutes(-10),
                LastSeenUtc = start.UtcDateTime.AddSeconds(2),
                IsRevoked = false,
            });
            db.KioskDevices.Add(new KioskDeviceEntity
            {
                Id = Guid.NewGuid(),
                StationId = stationId,
                DeviceKeyHash = "newer-hash",
                LeaseVerifyPublicKeyPem = "pem",
                PairedAtUtc = start.UtcDateTime.AddMinutes(-1),
                LastSeenUtc = start.UtcDateTime.AddSeconds(-1),
                IsRevoked = false,
            });
            await db.SaveChangesAsync();
        }

        factory.Clock.SetUtc(start.AddSeconds(5));
        Assert.False((await ReadGridTileAsync(stationId)).GetProperty("kioskConnected").GetBoolean());
    }

    [Fact]
    public async Task ac7_grid_kiosk_connected_matches_session_internet_literal_expected()
    {
        // ADJ-2: literal expected bool + cross-check session internet endpoint — never IsConnected as oracle.
        await S3TestHelpers.ResetAsync(factory);
        var start = new DateTimeOffset(2026, 12, 20, 11, 20, 0, TimeSpan.Zero);
        factory.Clock.SetUtc(start);
        factory.ProcessStartClock.ProcessStartedUtc = start.UtcDateTime;

        const string stationId = "PC-GRID-AC7";
        var api = factory.CreateClientWithKey();
        await SeedOfflineRatesAsync();
        await S3TestHelpers.RegisterPc(api, stationId, PilotSeed.PcNormalGroupId);
        await SeedDeviceAsync(stationId, start.UtcDateTime.AddSeconds(1), start.UtcDateTime.AddSeconds(-1), revoked: false);
        var sessionId = await S3TestHelpers.StartSession(api, stationId);

        factory.Clock.SetUtc(start.AddSeconds(5));
        var tile = await ReadGridTileAsync(stationId);
        Assert.False(tile.GetProperty("kioskConnected").GetBoolean());

        var internetConnected = await ReadSessionInternetKioskConnectedAsync(sessionId);
        Assert.False(internetConnected);
        Assert.Equal(tile.GetProperty("kioskConnected").GetBoolean(), internetConnected);

        // Post-start fresh contact at same instant for both surfaces.
        var fresh = start.UtcDateTime.AddSeconds(6);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var device = await db.KioskDevices.SingleAsync(d => d.StationId == stationId && !d.IsRevoked);
            device.LastSeenUtc = fresh;
            await db.SaveChangesAsync();
        }

        factory.Clock.SetUtc(start.AddSeconds(10));
        var tileFresh = await ReadGridTileAsync(stationId);
        Assert.True(tileFresh.GetProperty("kioskConnected").GetBoolean());
        var internetFresh = await ReadSessionInternetKioskConnectedAsync(sessionId);
        Assert.True(internetFresh);
        Assert.Equal(tileFresh.GetProperty("kioskConnected").GetBoolean(), internetFresh);
    }

    [Fact]
    public async Task ac9_non_pc_station_kiosk_connected_false()
    {
        await S3TestHelpers.ResetAsync(factory);
        var start = new DateTimeOffset(2026, 12, 20, 11, 30, 0, TimeSpan.Zero);
        factory.Clock.SetUtc(start);
        factory.ProcessStartClock.ProcessStartedUtc = start.UtcDateTime;

        const string stationId = "PS5-GRID-AC9";
        var op = await factory.CreateOperatorClientAsync();
        var api = factory.CreateClientWithKey();
        await S3TestHelpers.RegisterConsole(api, op, stationId, 1);
        // Even with a fresh LastSeen seeded, non-PC returns Empty → false.
        await SeedDeviceAsync(stationId, start.UtcDateTime, start.UtcDateTime.AddSeconds(1), revoked: false);
        factory.Clock.SetUtc(start.AddSeconds(5));
        Assert.False((await ReadGridTileAsync(stationId)).GetProperty("kioskConnected").GetBoolean());
    }

    private async Task SeedOfflineRatesAsync()
    {
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        (await mgr.PutAsJsonAsync(
            $"/api/operator/pc-rates/{PilotSeed.PcNormalGroupId}",
            new { onlineDay = 80_000L, onlineNight = 100_000L, offlineDay = 60_000L, offlineNight = 80_000L }))
            .EnsureSuccessStatusCode();
    }

    private async Task SeedDeviceAsync(
        string stationId,
        DateTime pairedAtUtc,
        DateTime? lastSeenUtc,
        bool revoked)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.KioskDevices.Add(new KioskDeviceEntity
        {
            Id = Guid.NewGuid(),
            StationId = stationId,
            DeviceKeyHash = $"hash-{Guid.NewGuid():N}",
            LeaseVerifyPublicKeyPem = "pem",
            PairedAtUtc = pairedAtUtc,
            LastSeenUtc = lastSeenUtc,
            IsRevoked = revoked,
        });
        await db.SaveChangesAsync();
    }

    private async Task<JsonElement> ReadGridTileAsync(string stationId)
    {
        // ADJ-4: operator GET only — never a kiosk-authenticated request that rewrites LastSeenUtc.
        var op = await factory.CreateOperatorClientAsync();
        var tiles = await op.GetFromJsonAsync<JsonElement[]>("/api/operator/grid");
        return tiles!.Single(t => t.GetProperty("id").GetString() == stationId);
    }

    private async Task<bool> ReadSessionInternetKioskConnectedAsync(Guid sessionId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var rv = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Sessions
            .Where(s => s.Id == sessionId)
            .Select(s => s.RowVersion)
            .SingleAsync();
        var op = await factory.CreateOperatorClientAsync();
        var toggle = await op.PostAsJsonAsync(
            $"/api/operator/sessions/{sessionId}/internet",
            new { on = false, expectedVersion = rv, commandId = Guid.NewGuid() });
        toggle.EnsureSuccessStatusCode();
        var body = await toggle.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("kioskConnected").GetBoolean();
    }
}
