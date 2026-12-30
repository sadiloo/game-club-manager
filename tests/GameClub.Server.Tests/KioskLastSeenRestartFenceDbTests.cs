using System.Net.Http.Json;
using System.Text.Json;
using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Kiosk;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

/// <summary>DB-backed killers for M-04..M-08 (audited line-by-line; run on ubuntu net10 CI).</summary>
[Collection("pr52-r4-http-lastseen")]
public sealed class KioskLastSeenRestartFenceDbTests(Pr52R4HttpLastSeenWebApplicationFactory factory)
    : IAsyncLifetime
{
    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync()
    {
        // Do not leave ProcessStartedUtc = 2026-12-20 for later classes in this collection.
        factory.ProcessStartClock.ProcessStartedUtc = DateTime.MinValue;
        return Task.CompletedTask;
    }

    [Fact]
    public async Task m04_singleton_process_start_keeps_post_start_last_seen_connected()
    {
        await S3TestHelpers.ResetAsync(factory);
        var start = new DateTimeOffset(2026, 12, 20, 8, 0, 0, TimeSpan.Zero);
        factory.Clock.SetUtc(start);
        factory.ProcessStartClock.ProcessStartedUtc = start.UtcDateTime;

        const string stationId = "PC-M04";
        var api = factory.CreateClientWithKey();
        await S3TestHelpers.RegisterPc(api, stationId, PilotSeed.PcNormalGroupId);
        var (deviceId, _, _) = await PairDeviceAsync(stationId);

        factory.Clock.SetUtc(start.AddSeconds(1));
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var device = await db.KioskDevices.SingleAsync(d => d.Id == deviceId);
            device.LastSeenUtc = factory.Clock.UtcNow.UtcDateTime;
            await db.SaveChangesAsync();
        }

        factory.Clock.SetUtc(start.AddSeconds(5));
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var processStart = scope.ServiceProvider.GetRequiredService<IKioskServerProcessStartClock>();
            Assert.Same(factory.ProcessStartClock, processStart);
            Assert.Equal(start.UtcDateTime, processStart.ProcessStartedUtc);
            Assert.True(KioskLastSeenConnectivity.IsConnected(
                start.UtcDateTime.AddSeconds(1),
                factory.Clock.UtcNow.UtcDateTime,
                processStart.ProcessStartedUtc));
        }
    }

    [Fact]
    public async Task m05_session_internet_support_uses_shared_fence_not_local_15s()
    {
        await S3TestHelpers.ResetAsync(factory);
        var start = new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
        factory.Clock.SetUtc(start);
        factory.ProcessStartClock.ProcessStartedUtc = start.UtcDateTime;

        const string stationId = "PC-M05";
        var api = factory.CreateClientWithKey();
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        // Seed offline rates so on=false reaches IsKioskConnectedAsync (not 409 offline_rate_missing).
        (await mgr.PutAsJsonAsync(
            $"/api/operator/pc-rates/{PilotSeed.PcNormalGroupId}",
            new { onlineDay = 80_000L, onlineNight = 100_000L, offlineDay = 60_000L, offlineNight = 80_000L }))
            .EnsureSuccessStatusCode();
        await S3TestHelpers.RegisterPc(api, stationId, PilotSeed.PcNormalGroupId);
        var (deviceId, _, _) = await PairDeviceAsync(stationId);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var device = await db.KioskDevices.SingleAsync(d => d.Id == deviceId);
            device.LastSeenUtc = start.UtcDateTime.AddSeconds(-5);
            await db.SaveChangesAsync();
        }

        factory.Clock.SetUtc(start.AddSeconds(3));
        var sessionId = await S3TestHelpers.StartSession(api, stationId);
        var op = await factory.CreateOperatorClientAsync();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var rv = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Sessions
                .Where(s => s.Id == sessionId)
                .Select(s => s.RowVersion)
                .SingleAsync();
            var toggle = await op.PostAsJsonAsync(
                $"/api/operator/sessions/{sessionId}/internet",
                new { on = false, expectedVersion = rv, commandId = Guid.NewGuid() });
            toggle.EnsureSuccessStatusCode();
            var body = await toggle.Content.ReadFromJsonAsync<JsonElement>();
            // LastSeen < ProcessStartedUtc even within wall 15 s → not connected (kills M-05 raw 15 s).
            Assert.False(body.GetProperty("kioskConnected").GetBoolean());
        }

        // Post-start heartbeat contact: LastSeen ≥ ProcessStartedUtc within 15 s → connected.
        factory.Clock.SetUtc(start.AddSeconds(4));
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var device = await db.KioskDevices.SingleAsync(d => d.Id == deviceId);
            device.LastSeenUtc = factory.Clock.UtcNow.UtcDateTime;
            await db.SaveChangesAsync();
        }

        factory.Clock.SetUtc(start.AddSeconds(5));
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var rv = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Sessions
                .Where(s => s.Id == sessionId)
                .Select(s => s.RowVersion)
                .SingleAsync();
            var toggle = await op.PostAsJsonAsync(
                $"/api/operator/sessions/{sessionId}/internet",
                new { on = false, expectedVersion = rv, commandId = Guid.NewGuid() });
            toggle.EnsureSuccessStatusCode();
            var body = await toggle.Content.ReadFromJsonAsync<JsonElement>();
            Assert.True(body.GetProperty("kioskConnected").GetBoolean());
        }
    }

    [Fact]
    public async Task m06_free_use_report_pre_start_last_seen_not_live()
    {
        await S3TestHelpers.ResetAsync(factory);
        var start = new DateTimeOffset(2026, 12, 20, 11, 0, 0, TimeSpan.Zero);
        factory.Clock.SetUtc(start);
        factory.ProcessStartClock.ProcessStartedUtc = start.UtcDateTime;

        const string stationId = "PC-M06";
        var api = factory.CreateClientWithKey();
        await S3TestHelpers.RegisterPc(api, stationId, PilotSeed.PcNormalGroupId);
        var (deviceId, _, _) = await PairDeviceAsync(stationId);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var device = await db.KioskDevices.SingleAsync(d => d.Id == deviceId);
            device.LastSeenUtc = start.UtcDateTime.AddSeconds(-5);
            await db.SaveChangesAsync();
            var svc = scope.ServiceProvider.GetRequiredService<KioskOperatorLockService>();
            await svc.StartFreeUseAsync(stationId, deviceId, "operator", default);
        }

        factory.Clock.SetUtc(start.AddSeconds(3));
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var fromUtc = start.UtcDateTime.AddDays(-1).ToString("O");
        var toUtc = start.UtcDateTime.AddDays(1).ToString("O");
        var report = await manager.GetFromJsonAsync<JsonElement>(
            $"/api/operator/reports/free-use?fromUtc={Uri.EscapeDataString(fromUtc)}&toUtc={Uri.EscapeDataString(toUtc)}");
        var row = report.GetProperty("rows").EnumerateArray()
            .Single(e => e.GetProperty("stationId").GetString() == stationId);
        Assert.True(row.GetProperty("noContact").GetBoolean());
    }

    [Fact]
    public async Task m07_http_contact_writes_when_last_seen_before_process_start_within_30s()
    {
        await S3TestHelpers.ResetAsync(factory);
        var start = new DateTimeOffset(2026, 12, 20, 13, 0, 0, TimeSpan.Zero);
        factory.Clock.SetUtc(start);
        factory.ProcessStartClock.ProcessStartedUtc = start.UtcDateTime;

        const string stationId = "PC-M07";
        var api = factory.CreateClientWithKey();
        await S3TestHelpers.RegisterPc(api, stationId, PilotSeed.PcNormalGroupId);
        var (deviceId, deviceKey, _) = await PairDeviceAsync(stationId);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var device = await db.KioskDevices.SingleAsync(d => d.Id == deviceId);
            device.LastSeenUtc = start.UtcDateTime.AddSeconds(-5);
            await db.SaveChangesAsync();
        }

        factory.Clock.SetUtc(start.AddSeconds(2));
        var kiosk = CreateKioskClient(deviceId, deviceKey);
        (await kiosk.GetAsync($"/api/kiosk/stations/{stationId}/config")).EnsureSuccessStatusCode();
        var contactUtc = factory.Clock.UtcNow.UtcDateTime;

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var device = await scope.ServiceProvider.GetRequiredService<AppDbContext>().KioskDevices.AsNoTracking()
                .SingleAsync(d => d.Id == deviceId);
            Assert.Equal(contactUtc, device.LastSeenUtc);
            Assert.True(KioskLastSeenConnectivity.IsConnected(
                device.LastSeenUtc,
                contactUtc,
                factory.ProcessStartClock.ProcessStartedUtc));
        }
    }

    [Fact]
    public async Task m08_throttle_still_skips_second_write_within_30s_post_start()
    {
        await S3TestHelpers.ResetAsync(factory);
        var start = new DateTimeOffset(2026, 12, 20, 14, 0, 0, TimeSpan.Zero);
        factory.Clock.SetUtc(start);
        factory.ProcessStartClock.ProcessStartedUtc = start.UtcDateTime;

        const string stationId = "PC-M08";
        var api = factory.CreateClientWithKey();
        await S3TestHelpers.RegisterPc(api, stationId, PilotSeed.PcNormalGroupId);
        var (deviceId, deviceKey, _) = await PairDeviceAsync(stationId);
        var kiosk = CreateKioskClient(deviceId, deviceKey);

        factory.Clock.SetUtc(start.AddSeconds(10));
        (await kiosk.GetAsync($"/api/kiosk/stations/{stationId}/config")).EnsureSuccessStatusCode();
        var firstSeen = await ReadLastSeenAsync(deviceId);

        factory.Clock.SetUtc(start.AddSeconds(15));
        (await kiosk.GetAsync($"/api/kiosk/stations/{stationId}/config")).EnsureSuccessStatusCode();
        var secondSeen = await ReadLastSeenAsync(deviceId);
        Assert.Equal(firstSeen, secondSeen);
    }

    private async Task<DateTime?> ReadLastSeenAsync(Guid deviceId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().KioskDevices.AsNoTracking()
            .Where(d => d.Id == deviceId)
            .Select(d => d.LastSeenUtc)
            .SingleAsync();
    }

    private HttpClient CreateKioskClient(Guid deviceId, string deviceKey)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(KioskDeviceAuthMiddleware.DeviceIdHeader, deviceId.ToString());
        client.DefaultRequestHeaders.Add(KioskDeviceAuthMiddleware.DeviceKeyHeader, deviceKey);
        return client;
    }

    private async Task<(Guid DeviceId, string DeviceKey, string PublicKey)> PairDeviceAsync(string stationId)
    {
        var op = await factory.CreateOperatorClientAsync();
        var codeBody = await op.PostAsync($"/api/operator/stations/{stationId}/pairing-code", null);
        codeBody.EnsureSuccessStatusCode();
        var code = JsonDocument.Parse(await codeBody.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString();
        var pair = await factory.CreateClient().PostAsJsonAsync("/api/kiosk/pair", new { code });
        pair.EnsureSuccessStatusCode();
        var doc = JsonDocument.Parse(await pair.Content.ReadAsStringAsync());
        return (
            doc.RootElement.GetProperty("deviceId").GetGuid(),
            doc.RootElement.GetProperty("deviceKey").GetString()!,
            doc.RootElement.GetProperty("leaseVerifyPublicKeyPem").GetString()!);
    }
}
