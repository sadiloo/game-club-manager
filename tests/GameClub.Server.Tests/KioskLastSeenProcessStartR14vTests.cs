using System.Net.Http.Json;
using System.Text.Json;
using GameClub.Billing;
using GameClub.Kiosk.Core.Protocol;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Kiosk;
using GameClub.Server.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

/// <summary>R14v pins for process-start LastSeen cutoff (connectivity only, not billing).</summary>
[Collection("server")]
public sealed class KioskLastSeenProcessStartR14vTests(GameClubWebApplicationFactory factory)
{
    private async Task<Guid> PairPcAsync(HttpClient api, string stationId, bool registerStation = true)
    {
        if (registerStation)
        {
            await S3TestHelpers.RegisterPc(api, stationId, PilotSeed.PcNormalGroupId);
        }
        var op = await factory.CreateOperatorClientAsync();
        var codeRes = await op.PostAsync($"/api/operator/stations/{stationId}/pairing-code", null);
        codeRes.EnsureSuccessStatusCode();
        var code = (await codeRes.Content.ReadFromJsonAsync<JsonElement>())!.GetProperty("code").GetString()!;
        var pair = await api.PostAsJsonAsync("/api/kiosk/pair", new { code });
        pair.EnsureSuccessStatusCode();
        var doc = JsonDocument.Parse(await pair.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("deviceId").GetGuid();
    }

    private void SimulateProcessRestartUtc(DateTimeOffset startedAt)
    {
        var processStart = factory.Services.GetRequiredService<KioskServerProcessStartClock>();
        processStart.ProcessStartedAtUtc = startedAt;
        factory.Services.GetRequiredService<Hosting.ServerRuntimeStatus>().ApplicationStartedAtUtc = startedAt;
    }

    [Fact]
    public async Task process_restart_cutoff_never_reports_connected_before_first_post_restart_heartbeat()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var api = factory.CreateClientWithKey();
        factory.Clock.SetUtc(new DateTimeOffset(2026, 6, 1, 10, 0, 0, TimeSpan.Zero));
        var deviceId = await PairPcAsync(api, "PC-RESTART-NFC");
        var sessionId = await S3TestHelpers.StartSession(api, "PC-RESTART-NFC");
        _ = sessionId;
        var coordinator = factory.Services.CreateScope().ServiceProvider.GetRequiredService<KioskCheckpointCoordinator>();
        var beforeRestart = factory.Clock.UtcNow.UtcDateTime;
        await coordinator.OnHeartbeatAsync(deviceId, sessionId, 0, default);
        SimulateProcessRestartUtc(beforeRestart.AddSeconds(1));

        for (var i = 0; i < 5; i++)
        {
            var tiles = await op.GetFromJsonAsync<JsonElement[]>("/api/operator/grid");
            var tile = tiles!.Single(t => t.GetProperty("id").GetString() == "PC-RESTART-NFC");
            Assert.False(
                tile.GetProperty("kioskConnected").GetBoolean(),
                "must stay disconnected until first post-restart heartbeat");
            factory.Clock.SetUtc(factory.Clock.UtcNow.UtcDateTime.AddMilliseconds(200));
        }
    }

    [Fact]
    public async Task first_post_restart_heartbeat_marks_kiosk_connected_on_grid()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var api = factory.CreateClientWithKey();
        factory.Clock.SetUtc(new DateTimeOffset(2026, 6, 1, 10, 0, 0, TimeSpan.Zero));
        var deviceId = await PairPcAsync(api, "PC-RESTART-A");
        var sessionId = await S3TestHelpers.StartSession(api, "PC-RESTART-A");
        _ = sessionId;
        var coordinator = factory.Services.CreateScope().ServiceProvider.GetRequiredService<KioskCheckpointCoordinator>();
        var beforeRestart = factory.Clock.UtcNow.UtcDateTime;
        await coordinator.OnHeartbeatAsync(deviceId, sessionId, 0, default);

        SimulateProcessRestartUtc(beforeRestart.AddSeconds(1));
        var tiles = await op.GetFromJsonAsync<JsonElement[]>("/api/operator/grid");
        var tile = tiles!.Single(t => t.GetProperty("id").GetString() == "PC-RESTART-A");
        Assert.False(tile.GetProperty("kioskConnected").GetBoolean());

        factory.Clock.SetUtc(new DateTimeOffset(2026, 6, 1, 10, 0, 2, TimeSpan.Zero));
        await coordinator.OnHeartbeatAsync(deviceId, sessionId, 1_000, default);

        op = await factory.CreateOperatorClientAsync();
        tiles = await op.GetFromJsonAsync<JsonElement[]>("/api/operator/grid");
        tile = tiles!.Single(t => t.GetProperty("id").GetString() == "PC-RESTART-A");
        Assert.True(tile.GetProperty("kioskConnected").GetBoolean());
    }

    [Fact]
    public async Task internet_toggle_while_stale_last_seen_pending_then_single_heartbeat_applies_once()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        (await mgr.PutAsJsonAsync(
            $"/api/operator/pc-rates/{PilotSeed.PcNormalGroupId}",
            new { onlineDay = 80_000L, onlineNight = 100_000L, offlineDay = 60_000L, offlineNight = 80_000L }))
            .EnsureSuccessStatusCode();
        var api = factory.CreateClientWithKey();
        factory.Clock.SetUtc(new DateTimeOffset(2026, 6, 1, 11, 0, 0, TimeSpan.Zero));
        var deviceId = await PairPcAsync(api, "PC-PND-1");
        var sessionId = await S3TestHelpers.StartSession(api, "PC-PND-1");
        var coordinator = factory.Services.CreateScope().ServiceProvider.GetRequiredService<KioskCheckpointCoordinator>();
        await coordinator.OnHeartbeatAsync(deviceId, sessionId, 0, default);

        SimulateProcessRestartUtc(factory.Clock.UtcNow.UtcDateTime.AddSeconds(1));
        uint rv;
        using (var scope = factory.Services.CreateScope())
        {
            rv = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Sessions.Where(s => s.Id == sessionId)
                .Select(s => s.RowVersion).SingleAsync();
        }

        (await op.PostAsJsonAsync($"/api/operator/sessions/{sessionId}/internet", new
        {
            on = false,
            expectedVersion = rv,
            commandId = Guid.NewGuid(),
        })).EnsureSuccessStatusCode();

        var tiles = await op.GetFromJsonAsync<JsonElement[]>("/api/operator/grid");
        var tile = tiles!.Single(t => t.GetProperty("id").GetString() == "PC-PND-1");
        Assert.True(tile.GetProperty("internetPending").GetBoolean());
        Assert.False(tile.GetProperty("kioskConnected").GetBoolean());

        using var readScope = factory.Services.CreateScope();
        var db = readScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var inet = await db.StationInternetStates.AsNoTracking().SingleAsync(s => s.StationId == "PC-PND-1");
        var report = new KioskInternetAppliedReport
        {
            Epoch = inet.Epoch,
            Version = inet.DesiredVersion,
            On = inet.DesiredOn,
            AppliedAtUtc = factory.Clock.UtcNow.UtcDateTime,
        };
        factory.Clock.SetUtc(factory.Clock.UtcNow.UtcDateTime.AddSeconds(1));
        await coordinator.OnHeartbeatAsync(deviceId, sessionId, 5_000, report, CancellationToken.None);

        tiles = await op.GetFromJsonAsync<JsonElement[]>("/api/operator/grid");
        tile = tiles!.Single(t => t.GetProperty("id").GetString() == "PC-PND-1");
        Assert.False(tile.GetProperty("internetPending").GetBoolean());
        Assert.False(tile.GetProperty("internetOn").GetBoolean());

        var appliedAudits = (await db.AuditLog.AsNoTracking()
            .Where(a => a.Action == "internet.applied")
            .ToListAsync())
            .Where(a => a.DetailsJson.Contains("PC-PND-1", StringComparison.Ordinal))
            .ToList();
        Assert.Single(appliedAudits);
    }

    [Fact]
    public async Task process_start_cutoff_does_not_change_hourly_session_bill_amounts()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        (await mgr.PutAsJsonAsync(
            $"/api/operator/pc-rates/{PilotSeed.PcNormalGroupId}",
            new { onlineDay = 80_000L, onlineNight = 100_000L, offlineDay = 60_000L, offlineNight = 80_000L }))
            .EnsureSuccessStatusCode();
        var api = factory.CreateClientWithKey();
        factory.Clock.SetUtc(new DateTimeOffset(2026, 6, 1, 14, 0, 0, TimeSpan.Zero));
        var deviceId = await PairPcAsync(api, "PC-BILL-R14V");
        var sessionId = await S3TestHelpers.StartSession(api, "PC-BILL-R14V");
        var coordinator = factory.Services.CreateScope().ServiceProvider.GetRequiredService<KioskCheckpointCoordinator>();
        await coordinator.OnHeartbeatAsync(deviceId, sessionId, 0, default);
        factory.Clock.SetUtc(factory.Clock.UtcNow.UtcDateTime.AddMinutes(30));

        await using var scope = factory.Services.CreateAsyncScope();
        var billing = scope.ServiceProvider.GetRequiredService<SessionBilling>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var session = await db.Sessions.AsNoTracking()
            .Include(s => s.Segments).Include(s => s.Station)!.ThenInclude(st => st!.Group)
            .SingleAsync(s => s.Id == sessionId);
        var endUtc = factory.Clock.UtcNow.UtcDateTime;
        var chargeBefore = await billing.BuildChargeAsync(session, endUtc);
        var prepaidBefore = session.PrepaidBookedActiveSeconds;

        SimulateProcessRestartUtc(factory.Clock.UtcNow.UtcDateTime);
        await coordinator.OnHeartbeatAsync(deviceId, sessionId, 60_000, default);

        session = await db.Sessions.AsNoTracking()
            .Include(s => s.Segments).Include(s => s.Station)!.ThenInclude(st => st!.Group)
            .SingleAsync(s => s.Id == sessionId);
        var chargeAfter = await billing.BuildChargeAsync(session, endUtc);
        Assert.Equal(chargeBefore.TotalAmountToman, chargeAfter.TotalAmountToman);
        Assert.Equal(prepaidBefore, session.PrepaidBookedActiveSeconds);

        Assert.Equal(40_000L, chargeAfter.TotalAmountToman);
        (await api.PostAsync($"/api/sessions/{sessionId}/stop", null)).EnsureSuccessStatusCode();
        var bill = (await op.GetFromJsonAsync<JsonElement>($"/api/operator/sessions/{sessionId}/bill"))!;
        Assert.Equal(40_000L, bill.GetProperty("timeGrossToman").GetInt64());
        Assert.Equal(40_000L, bill.GetProperty("collectibleToman").GetInt64());
        await S3TestHelpers.FinishPcPaymentAsync(factory, sessionId, bill.GetProperty("collectibleToman").GetInt64());
        _ = deviceId;
    }

    [Fact]
    public async Task process_start_cutoff_does_not_change_prepaid_session_bill_amounts()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        (await mgr.PutAsJsonAsync(
            $"/api/operator/pc-rates/{PilotSeed.PcNormalGroupId}",
            new { onlineDay = 80_000L, onlineNight = 100_000L, offlineDay = 60_000L, offlineNight = 80_000L }))
            .EnsureSuccessStatusCode();
        var api = factory.CreateClientWithKey();
        await S3TestHelpers.RegisterPc(api, "PC-PRE-R14V", PilotSeed.PcNormalGroupId);
        factory.Clock.SetTehran(2026, 6, 2, 20, 0);
        (await op.PostAsJsonAsync(
            "/api/operator/stations/PC-PRE-R14V/start-guest",
            new { prepaidKind = 2, amountToman = 40_000L, openPayAtEnd = false }))
            .EnsureSuccessStatusCode();
        var deviceId = await PairPcAsync(api, "PC-PRE-R14V", registerStation: false);
        Guid sessionId;
        using (var scope = factory.Services.CreateScope())
        {
            sessionId = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Sessions.Select(s => s.Id).SingleAsync();
        }

        var coordinator = factory.Services.CreateScope().ServiceProvider.GetRequiredService<KioskCheckpointCoordinator>();
        await coordinator.OnHeartbeatAsync(deviceId, sessionId, 0, default);
        factory.Clock.SetTehran(2026, 6, 2, 20, 15);
        (await api.PostAsJsonAsync($"/api/sessions/{sessionId}/checkpoints", new { at = factory.Clock.UtcNow }))
            .EnsureSuccessStatusCode();
        factory.Clock.SetTehran(2026, 6, 2, 20, 35);
        (await api.PostAsJsonAsync($"/api/sessions/{sessionId}/checkpoints", new { at = factory.Clock.UtcNow }))
            .EnsureSuccessStatusCode();

        long chargeBeforeAmount;
        long? bookedBefore;
        var endUtc = factory.Clock.UtcNow.UtcDateTime;
        await using (var billingScope = factory.Services.CreateAsyncScope())
        {
            var billing = billingScope.ServiceProvider.GetRequiredService<SessionBilling>();
            var db2 = billingScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var session = await db2.Sessions.AsNoTracking()
                .Include(s => s.Segments).Include(s => s.Station)!.ThenInclude(st => st!.Group)
                .SingleAsync(s => s.Id == sessionId);
            chargeBeforeAmount = (await billing.BuildChargeAsync(session, endUtc)).TotalAmountToman;
            bookedBefore = session.PrepaidBookedActiveSeconds;
        }

        SimulateProcessRestartUtc(factory.Clock.UtcNow.UtcDateTime);
        using (var hbScope = factory.Services.CreateScope())
        {
            await hbScope.ServiceProvider.GetRequiredService<KioskCheckpointCoordinator>()
                .OnHeartbeatAsync(deviceId, sessionId, 30_000, default);
        }

        long chargeAfterAmount;
        long? bookedAfter;
        await using (var afterScope = factory.Services.CreateAsyncScope())
        {
            var billing = afterScope.ServiceProvider.GetRequiredService<SessionBilling>();
            var db2 = afterScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var session = await db2.Sessions.AsNoTracking()
                .Include(s => s.Segments).Include(s => s.Station)!.ThenInclude(st => st!.Group)
                .SingleAsync(s => s.Id == sessionId);
            chargeAfterAmount = (await billing.BuildChargeAsync(session, endUtc)).TotalAmountToman;
            bookedAfter = session.PrepaidBookedActiveSeconds;
        }

        var chargeBefore = chargeBeforeAmount;
        var chargeAfter = chargeAfterAmount;
        Assert.Equal(chargeBefore, chargeAfter);
        Assert.Equal(bookedBefore, bookedAfter);
        Assert.Equal(46_667L, chargeAfter);
        (await api.PostAsync($"/api/sessions/{sessionId}/stop", null)).EnsureSuccessStatusCode();
        var bill = (await op.GetFromJsonAsync<JsonElement>($"/api/operator/sessions/{sessionId}/bill"))!;
        Assert.Equal(46_667L, bill.GetProperty("timeGrossToman").GetInt64());
        Assert.Equal(50_000L, bill.GetProperty("collectibleToman").GetInt64());
        await S3TestHelpers.FinishPcPaymentAsync(factory, sessionId, bill.GetProperty("collectibleToman").GetInt64());
    }
}