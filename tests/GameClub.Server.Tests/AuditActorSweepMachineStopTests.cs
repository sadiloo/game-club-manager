using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Kiosk;
using GameClub.Server.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class AuditActorSweepMachineStopTests(GameClubWebApplicationFactory factory)
{
    private readonly HttpClient _api = factory.CreateClientWithKey();

    [Fact]
    public async Task internal_sweep_stamps_session_stop_as_system()
    {
        var sessionId = await SeedDuePcAsync("PC-SW1");
        var sweep = await _api.PostAsync("/api/internal/dead-pc-sweep", null);
        sweep.EnsureSuccessStatusCode();

        var stop = await SingleAuditAsync("session.stop", sessionId);
        Assert.Equal("system", stop.ActorKind);
        Assert.Null(stop.ActorUserId);
        AssertReason(stop, "auto-close");
    }

    [Fact]
    public async Task internal_sweep_stamps_internet_auto_on_as_system()
    {
        var sessionId = await SeedDuePcAsync("PC-SW2");
        (await _api.PostAsync("/api/internal/dead-pc-sweep", null)).EnsureSuccessStatusCode();

        var row = await SingleAuditAsync("internet.auto_on", sessionId);
        Assert.Equal("system", row.ActorKind);
        Assert.Null(row.ActorUserId);
    }

    [Fact]
    public async Task hosted_sweep_stamps_session_stop_as_system()
    {
        try
        {
            var sessionId = await SeedDuePcAsync("PC-SWH");
            factory.DeadPcBackgroundSweepEnabled = true;
            AuditLogEntry? stop = null;
            for (var attempt = 0; attempt < 40 && stop is null; attempt++)
            {
                await Task.Delay(250);
                stop = await FindAuditAsync("session.stop", sessionId);
            }

            Assert.NotNull(stop);
            Assert.Equal("system", stop!.ActorKind);
            Assert.Null(stop.ActorUserId);
            AssertReason(stop, "auto-close");
        }
        finally
        {
            factory.DeadPcBackgroundSweepEnabled = false;
        }
    }

    [Fact]
    public async Task sweep_pc_overshoot_is_system_with_null_user()
    {
        var sessionId = await SeedOvershootMemberSessionAsync("PC-SWO", "swo1");
        factory.Clock.SetTehran(2026, 6, 3, 14, 3);
        await S3TestHelpers.CheckpointAsync(_api, sessionId, TestTimes.T(2026, 6, 3, 14, 3));
        factory.Clock.SetTehran(2026, 6, 3, 14, 13);
        (await _api.PostAsync("/api/internal/dead-pc-sweep", null)).EnsureSuccessStatusCode();

        var rows = await AuditsAsync("pc_overshoot", sessionId);
        var row = Assert.Single(rows);
        Assert.Equal("system", row.ActorKind);
        Assert.Null(row.ActorUserId);
    }

    [Fact]
    public async Task two_session_sweep_stamps_every_stop_and_auto_on_as_system()
    {
        await S3TestHelpers.ResetAsync(factory);
        await S3TestHelpers.RegisterPc(_api, "PC-A1", PilotSeed.PcNormalGroupId);
        await S3TestHelpers.RegisterPc(_api, "PC-A2", PilotSeed.PcNormalGroupId);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var first = await S3TestHelpers.StartSession(_api, "PC-A1");
        var second = await S3TestHelpers.StartSession(_api, "PC-A2");
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);
        await S3TestHelpers.CheckpointAsync(_api, first, TestTimes.T(2026, 6, 3, 15, 0));
        await S3TestHelpers.CheckpointAsync(_api, second, TestTimes.T(2026, 6, 3, 15, 0));
        factory.Clock.SetTehran(2026, 6, 3, 15, 10);
        (await _api.PostAsync("/api/internal/dead-pc-sweep", null)).EnsureSuccessStatusCode();

        foreach (var sessionId in new[] { first, second })
        {
            var stop = await SingleAuditAsync("session.stop", sessionId);
            var autoOn = await SingleAuditAsync("internet.auto_on", sessionId);
            Assert.Equal("system", stop.ActorKind);
            Assert.Null(stop.ActorUserId);
            Assert.Equal("system", autoOn.ActorKind);
            Assert.Null(autoOn.ActorUserId);
        }
    }

    [Fact]
    public async Task internal_sweep_with_operator_cookie_still_stamps_system()
    {
        var sessionId = await SeedDuePcAsync("PC-SWC");
        var op = await factory.CreateOperatorClientAsync();
        op.DefaultRequestHeaders.Add(ApiKeyMiddleware.HeaderName, "dev-key");
        (await op.PostAsync("/api/internal/dead-pc-sweep", null)).EnsureSuccessStatusCode();

        var stop = await SingleAuditAsync("session.stop", sessionId);
        Assert.Equal("system", stop.ActorKind);
        Assert.Null(stop.ActorUserId);
    }

    [Fact]
    public async Task machine_key_pc_stop_stamps_session_stop_as_machine_key()
    {
        var sessionId = await SeedOpenPcAsync("PC-MK1");
        (await _api.PostAsync($"/api/sessions/{sessionId}/stop", null)).EnsureSuccessStatusCode();

        var stop = await SingleAuditAsync("session.stop", sessionId);
        Assert.Equal("machine-key", stop.ActorKind);
        Assert.Null(stop.ActorUserId);
        AssertReason(stop, "stop");
    }

    [Fact]
    public async Task machine_key_pc_stop_stamps_internet_auto_on_as_machine_key()
    {
        var sessionId = await SeedOpenPcAsync("PC-MK2");
        (await _api.PostAsync($"/api/sessions/{sessionId}/stop", null)).EnsureSuccessStatusCode();

        var row = await SingleAuditAsync("internet.auto_on", sessionId);
        Assert.Equal("machine-key", row.ActorKind);
        Assert.Null(row.ActorUserId);
    }

    [Fact]
    public async Task machine_key_console_stop_stamps_session_stop_as_machine_key()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterConsole(_api, op, "PS5-MK", 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PS5-MK");
        factory.Clock.SetTehran(2026, 6, 3, 14, 5);
        var stopResponse = await _api.PostAsync($"/api/sessions/{sessionId}/stop", null);
        Assert.Equal(HttpStatusCode.Forbidden, stopResponse.StatusCode);
        var body = await stopResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("machine_console_stop_forbidden", body.GetProperty("code").GetString());
        Assert.Empty(await AuditsAsync("session.stop", sessionId));
        Assert.Empty(await AuditsAsync("internet.auto_on", sessionId));
    }

    [Fact]
    public async Task machine_key_pc_overshoot_is_machine_key_with_null_user()
    {
        var sessionId = await SeedOvershootMemberSessionAsync("PC-MKO", "mko1");
        factory.Clock.SetTehran(2026, 6, 3, 14, 3);
        (await _api.PostAsync($"/api/sessions/{sessionId}/stop", null)).EnsureSuccessStatusCode();

        var row = Assert.Single(await AuditsAsync("pc_overshoot", sessionId));
        Assert.Equal("machine-key", row.ActorKind);
        Assert.Null(row.ActorUserId);
    }

    [Fact]
    public async Task operator_force_logout_stamps_operator_pair()
    {
        var sessionId = await SeedOpenPcAsync("PC-OP1");
        var op = await factory.CreateOperatorClientAsync();
        var operatorId = await OperatorIdAsync("operator");
        (await op.PostAsync($"/api/operator/sessions/{sessionId}/force-logout", null)).EnsureSuccessStatusCode();

        var stop = await SingleAuditAsync("session.stop", sessionId);
        Assert.Equal("operator", stop.ActorKind);
        Assert.Equal(operatorId, stop.ActorUserId);
    }

    [Fact]
    public async Task operator_station_start_stamps_operator_pair()
    {
        await S3TestHelpers.ResetAsync(factory);
        await S3TestHelpers.RegisterPc(_api, "PC-OP2", PilotSeed.PcNormalGroupId);
        var op = await factory.CreateOperatorClientAsync();
        var operatorId = await OperatorIdAsync("operator");
        (await op.PostAsync("/api/operator/stations/PC-OP2/start", null)).EnsureSuccessStatusCode();

        using var scope = factory.Services.CreateScope();
        var row = await scope.ServiceProvider.GetRequiredService<AppDbContext>()
            .AuditLog.SingleAsync(a => a.Action == "session.start");
        Assert.Equal("operator", row.ActorKind);
        Assert.Equal(operatorId, row.ActorUserId);
    }

    [Fact]
    public async Task machine_key_stop_with_operator_cookie_keeps_operator_pair()
    {
        var sessionId = await SeedOpenPcAsync("PC-MIX");
        var op = await factory.CreateOperatorClientAsync();
        op.DefaultRequestHeaders.Add(ApiKeyMiddleware.HeaderName, "dev-key");
        var operatorId = await OperatorIdAsync("operator");
        (await op.PostAsync($"/api/sessions/{sessionId}/stop", null)).EnsureSuccessStatusCode();

        var stop = await SingleAuditAsync("session.stop", sessionId);
        Assert.Equal("operator", stop.ActorKind);
        Assert.Equal(operatorId, stop.ActorUserId);
    }

    [Fact]
    public async Task kiosk_logout_leaves_session_stop_actor_null()
    {
        await S3TestHelpers.ResetAsync(factory);
        await S3TestHelpers.RegisterPc(_api, "PC-K1", PilotSeed.PcNormalGroupId);
        var opener = await factory.CreateOperatorClientAsync();
        (await opener.PostAsync("/api/operator/stations/PC-K1/start", null)).EnsureSuccessStatusCode();
        var sessionId = await DbAsync(db => db.Sessions.Select(s => s.Id).SingleAsync());
        var device = await PairDeviceAsync("PC-K1");
        (await CreateKioskClient(device.DeviceId, device.DeviceKey)
            .PostAsync($"/api/kiosk/sessions/{sessionId}/logout", null)).EnsureSuccessStatusCode();

        var stop = await SingleAuditAsync("session.stop", sessionId);
        Assert.Null(stop.ActorKind);
        Assert.Null(stop.ActorUserId);
    }

    [Fact]
    public async Task login_locked_keeps_null_actor_kind_and_user()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = $"lk-{Guid.NewGuid():N}"[..12];
        (await manager.PostAsJsonAsync("/api/operator/users", new { username, pin = "1111", role = "Operator" }))
            .EnsureSuccessStatusCode();
        var client = factory.CreateClient();
        for (var i = 0; i < 5; i++)
        {
            await client.PostAsJsonAsync("/api/operator/auth/login", new { username, pin = "0000" });
        }

        using var scope = factory.Services.CreateScope();
        var row = await scope.ServiceProvider.GetRequiredService<AppDbContext>()
            .AuditLog.SingleAsync(a => a.Action == "user.login_locked");
        Assert.Null(row.ActorUserId);
        Assert.Null(row.ActorKind);
    }

    [Fact]
    public async Task machine_key_session_start_leaves_actor_kind_null()
    {
        var sessionId = await SeedOpenPcAsync("PC-ST");
        var start = await SingleAuditAsync("session.start", sessionId);
        Assert.Null(start.ActorKind);
        Assert.Null(start.ActorUserId);
    }

    [Fact]
    public async Task get_api_audit_still_returns_only_id_and_action()
    {
        await SeedOpenPcAsync("PC-AUD");
        var response = await _api.GetAsync("/api/audit");
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var first = doc.RootElement.EnumerateArray().First();
        Assert.Equal(new[] { "action", "id" }, first.EnumerateObject().Select(p => p.Name).OrderBy(n => n).ToArray());
    }

    [Fact]
    public async Task stop_from_machine_key_clears_ambient_kind_after_not_found()
    {
        await S3TestHelpers.ResetAsync(factory);
        using var scope = factory.Services.CreateScope();
        var sessions = scope.ServiceProvider.GetRequiredService<SessionService>();
        var actor = scope.ServiceProvider.GetRequiredService<AuditActorContext>();

        var ex = await Assert.ThrowsAsync<ApiException>(() =>
            sessions.StopFromMachineKeyAsync(Guid.NewGuid(), CancellationToken.None));
        Assert.Equal(404, ex.Status);
        Assert.Null(actor.NonOperatorKind);
    }

    [Fact]
    public async Task stop_from_machine_key_clears_ambient_kind_after_pc_awaiting_payment_conflict()
    {
        var sessionId = await SeedOpenPcAsync("PC-AMB");
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);
        await S3TestHelpers.CheckpointAsync(_api, sessionId, TestTimes.T(2026, 6, 3, 15, 0));
        (await _api.PostAsync($"/api/sessions/{sessionId}/stop", null)).EnsureSuccessStatusCode();

        using var scope = factory.Services.CreateScope();
        var sessions = scope.ServiceProvider.GetRequiredService<SessionService>();
        var actor = scope.ServiceProvider.GetRequiredService<AuditActorContext>();

        var ex = await Assert.ThrowsAsync<ApiException>(() =>
            sessions.StopFromMachineKeyAsync(sessionId, CancellationToken.None));
        Assert.Equal(409, ex.Status);
        Assert.Equal("awaiting_payment", ex.Code);
        Assert.Null(actor.NonOperatorKind);
    }

    [Fact]
    public void audit_actor_context_is_scoped_not_singleton()
    {
        using var first = factory.Services.CreateScope();
        using var second = factory.Services.CreateScope();
        var a = first.ServiceProvider.GetRequiredService<AuditActorContext>();
        var b = second.ServiceProvider.GetRequiredService<AuditActorContext>();
        Assert.False(ReferenceEquals(a, b));
    }

    [Fact]
    public async Task migration_from_pc_overshoot_adds_nullable_actor_kind_without_backfill()
    {
        using var isolated = new GameClubPrefixedTestDatabase(GameClubPrefixedTestDatabase.NamePrefix + "053mig_");
        isolated.EnsureInitialized();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(isolated.ConnectionString).Options;
        await using var db = new AppDbContext(options);
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261220140000_PcOvershootWriteOffCap");
        await GameClub.Server.Program.ApplyAuditImmutabilityAsync(db);
        await db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO audit_log ("AtUtc", "Action", "DetailsJson", "ActorUserId")
            VALUES (NOW() AT TIME ZONE 'UTC', 'historical.null', '{{}}', NULL)
            """);

        await db.Database.MigrateAsync();

        var historical = await db.AuditLog.AsNoTracking().SingleAsync(a => a.Action == "historical.null");
        Assert.Null(historical.ActorKind);
        Assert.Null(historical.ActorUserId);

        var dataType = await db.Database.SqlQueryRaw<string>(
            """
            SELECT data_type AS "Value"
            FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'audit_log' AND column_name = 'ActorKind'
            """).SingleAsync();
        var maxLen = await db.Database.SqlQueryRaw<int>(
            """
            SELECT character_maximum_length AS "Value"
            FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'audit_log' AND column_name = 'ActorKind'
            """).SingleAsync();
        var nullable = await db.Database.SqlQueryRaw<string>(
            """
            SELECT is_nullable AS "Value"
            FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'audit_log' AND column_name = 'ActorKind'
            """).SingleAsync();
        Assert.Equal("character varying", dataType);
        Assert.Equal(32, maxLen);
        Assert.Equal("YES", nullable);

        var updateEx = await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlRawAsync("""UPDATE audit_log SET "Action" = 'tamper' WHERE "Action" = 'historical.null'"""));
        Assert.Equal("P0001", updateEx.SqlState);

        await migrator.MigrateAsync("20261220140000_PcOvershootWriteOffCap");
        var remaining = await db.Database.SqlQueryRaw<int>(
            """
            SELECT COUNT(*)::int AS "Value"
            FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'audit_log' AND column_name = 'ActorKind'
            """).SingleAsync();
        Assert.Equal(0, remaining);

        await db.Database.MigrateAsync();
        await db.Database.MigrateAsync();
        var applied = (await db.Database.GetAppliedMigrationsAsync()).ToList();
        Assert.Equal(db.Database.GetMigrations().ToList(), applied);
        Assert.Contains(applied, name => name.Contains("053AuditActorSweepMachineStop", StringComparison.Ordinal));
    }

    private async Task<Guid> SeedDuePcAsync(string stationId)
    {
        var sessionId = await SeedOpenPcAsync(stationId);
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);
        await S3TestHelpers.CheckpointAsync(_api, sessionId, TestTimes.T(2026, 6, 3, 15, 0));
        factory.Clock.SetTehran(2026, 6, 3, 15, 10);
        return sessionId;
    }

    private async Task<Guid> SeedOpenPcAsync(string stationId)
    {
        await S3TestHelpers.ResetAsync(factory);
        await S3TestHelpers.RegisterPc(_api, stationId, PilotSeed.PcNormalGroupId);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        return await S3TestHelpers.StartSession(_api, stationId);
    }

    private async Task<Guid> SeedOvershootMemberSessionAsync(string stationId, string loginName)
    {
        await S3TestHelpers.ResetAsync(factory);
        await S3TestHelpers.RegisterPc(_api, stationId, PilotSeed.PcNormalGroupId);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.ExecuteSqlRawAsync(
                """UPDATE rate_lines SET "HourlyToman" = 80000 WHERE "GroupId" = 'pc-normal' AND "PlayMode" = 'Online' AND "PlayerCount" IS NULL""");
            var customer = new CustomerEntity { Id = Guid.NewGuid(), Name = loginName, Mobile = "0912" + loginName.PadRight(7, '0')[..7], CreatedAtUtc = DateTime.UtcNow };
            db.Customers.Add(customer);
            db.CustomerMembers.Add(new CustomerMemberEntity { CustomerId = customer.Id, RealToman = 1_833 });
            var settings = await db.BranchMemberSettings.SingleAsync();
            settings.PcOvershootWriteOffEnabled = true;
            settings.PcOvershootWriteOffCapToman = 1_000_000_000;
            await db.SaveChangesAsync();
            await scope.ServiceProvider.GetRequiredService<KioskCustomerAuthService>()
                .SetCredentialAsync(customer.Id, loginName, "pass", default);
        }

        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var device = await PairDeviceAsync(stationId);
        (await CreateKioskClient(device.DeviceId, device.DeviceKey).PostAsJsonAsync(
            "/api/kiosk/auth/login",
            new { loginName, password = "pass", stationId })).EnsureSuccessStatusCode();
        var sessionId = await DbAsync(db => db.Sessions.Select(s => s.Id).SingleAsync());
        factory.Clock.SetTehran(2026, 6, 3, 14, 3);
        var payload = JsonSerializer.Serialize(new
        {
            sessionId,
            powered = true,
            segmentEndUtc = factory.Clock.UtcNow.UtcDateTime.ToString("O"),
        });
        var ev = new GameClub.Kiosk.Core.Protocol.KioskOutboundEvent
        {
            EventId = Guid.NewGuid(),
            Type = "offline_play_segment",
            PayloadJson = payload,
            CreatedUtc = factory.Clock.UtcNow.UtcDateTime,
        };
        (await CreateKioskClient(device.DeviceId, device.DeviceKey)
            .PostAsJsonAsync("/api/kiosk/devices/events", new[] { ev })).EnsureSuccessStatusCode();
        return sessionId;
    }

    private async Task<AuditLogEntry> SingleAuditAsync(string action, Guid sessionId)
        => Assert.Single(await AuditsAsync(action, sessionId));

    private async Task<AuditLogEntry?> FindAuditAsync(string action, Guid sessionId)
        => (await AuditsAsync(action, sessionId)).SingleOrDefault();

    private async Task<List<AuditLogEntry>> AuditsAsync(string action, Guid sessionId)
    {
        using var scope = factory.Services.CreateScope();
        var rows = await scope.ServiceProvider.GetRequiredService<AppDbContext>()
            .AuditLog.AsNoTracking()
            .Where(a => a.Action == action)
            .ToListAsync();
        return rows.Where(a => a.DetailsJson.Contains(sessionId.ToString(), StringComparison.OrdinalIgnoreCase)).ToList();
    }

    private static void AssertReason(AuditLogEntry row, string reason)
    {
        using var doc = JsonDocument.Parse(row.DetailsJson);
        Assert.Equal(reason, doc.RootElement.GetProperty("reason").GetString());
    }

    private async Task<Guid> OperatorIdAsync(string username)
        => await DbAsync(db => db.OperatorUsers.Where(u => u.Username == username).Select(u => u.Id).SingleAsync());

    private async Task<T> DbAsync<T>(Func<AppDbContext, Task<T>> query)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private HttpClient CreateKioskClient(Guid deviceId, string deviceKey)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(KioskDeviceAuthMiddleware.DeviceIdHeader, deviceId.ToString());
        client.DefaultRequestHeaders.Add(KioskDeviceAuthMiddleware.DeviceKeyHeader, deviceKey);
        return client;
    }

    private async Task<(Guid DeviceId, string DeviceKey)> PairDeviceAsync(string stationId)
    {
        var op = await factory.CreateOperatorClientAsync();
        var codeBody = await op.PostAsync($"/api/operator/stations/{stationId}/pairing-code", null);
        codeBody.EnsureSuccessStatusCode();
        var code = JsonDocument.Parse(await codeBody.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString();
        var pair = await factory.CreateClient().PostAsJsonAsync("/api/kiosk/pair", new { code });
        pair.EnsureSuccessStatusCode();
        var doc = JsonDocument.Parse(await pair.Content.ReadAsStringAsync());
        return (doc.RootElement.GetProperty("deviceId").GetGuid(), doc.RootElement.GetProperty("deviceKey").GetString()!);
    }
}
