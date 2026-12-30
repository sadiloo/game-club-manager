using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GameClub.Billing;
using GameClub.Server;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class ForbidMachineKeyConsoleStopTests(GameClubWebApplicationFactory factory)
{
    private readonly HttpClient _api = factory.CreateClientWithKey();

    [Fact]
    public async Task open_console_machine_key_stop_returns_403_machine_console_stop_forbidden()
    {
        var sessionId = await SeedOpenConsoleAsync("PS5-F1");
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);

        var stop = await _api.PostAsync($"/api/sessions/{sessionId}/stop", null);
        Assert.Equal(HttpStatusCode.Forbidden, stop.StatusCode);
        await AssertForbiddenEnvelopeAsync(stop);
    }

    [Fact]
    public async Task open_console_machine_key_stop_has_zero_side_effects_and_bill_open_still_works()
    {
        var sessionId = await SeedOpenConsoleAsync("PS5-F2");
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);

        int auditBefore;
        DateTime? endedBefore;
        DateTime? openSegmentEndBefore;
        SessionStatus statusBefore;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var session = await db.Sessions.Include(s => s.Segments).SingleAsync(s => s.Id == sessionId);
            statusBefore = session.Status;
            endedBefore = session.EndedAtUtc;
            openSegmentEndBefore = session.Segments.Single(s => s.EndUtc is null).EndUtc;
            auditBefore = await db.AuditLog.CountAsync();
            Assert.Equal(SessionStatus.Open, statusBefore);
            Assert.Null(endedBefore);
            Assert.Null(openSegmentEndBefore);
        }

        var stop = await _api.PostAsync($"/api/sessions/{sessionId}/stop", null);
        Assert.Equal(HttpStatusCode.Forbidden, stop.StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var session = await db.Sessions.Include(s => s.Segments).SingleAsync(s => s.Id == sessionId);
            Assert.Equal(SessionStatus.Open, session.Status);
            Assert.Null(session.EndedAtUtc);
            Assert.Null(session.Segments.Single(s => s.EndUtc is null).EndUtc);
            Assert.Equal(0, await db.PendingBills.CountAsync(b => b.SessionId == sessionId));
            Assert.Equal(auditBefore, await db.AuditLog.CountAsync());
            Assert.False(await db.AuditLog.AnyAsync(a => a.Action == "session.stop"));
        }

        var op = await factory.CreateOperatorClientAsync();
        var open = await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null);
        open.EnsureSuccessStatusCode();
        var bill = await open.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(110_000, bill.GetProperty("collectibleToman").GetInt64());

        (await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/cancel", null)).EnsureSuccessStatusCode();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(SessionStatus.Open, (await db.Sessions.SingleAsync(s => s.Id == sessionId)).Status);
        }
    }

    [Fact]
    public async Task paused_console_machine_key_stop_returns_403_and_stays_paused()
    {
        var sessionId = await SeedOpenConsoleAsync("PS5-F3");
        factory.Clock.SetTehran(2026, 6, 3, 14, 30);
        Assert.Equal(HttpStatusCode.NoContent, (await _api.PostAsync($"/api/sessions/{sessionId}/pause", null)).StatusCode);
        factory.Clock.SetTehran(2026, 6, 3, 15, 20);

        var live = await _api.GetFromJsonAsync<JsonElement>($"/api/sessions/{sessionId}/live-amount");
        Assert.Equal(55_000, live.GetProperty("amountToman").GetInt64());

        var stop = await _api.PostAsync($"/api/sessions/{sessionId}/stop", null);
        Assert.Equal(HttpStatusCode.Forbidden, stop.StatusCode);
        await AssertForbiddenEnvelopeAsync(stop);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(SessionStatus.Paused, (await db.Sessions.SingleAsync(s => s.Id == sessionId)).Status);
        Assert.Equal(0, await db.PendingBills.CountAsync());
    }

    [Fact]
    public async Task unknown_session_machine_key_stop_returns_404_not_found()
    {
        await S3TestHelpers.ResetAsync(factory);
        var stop = await _api.PostAsync($"/api/sessions/{Guid.NewGuid()}/stop", null);
        Assert.Equal(HttpStatusCode.NotFound, stop.StatusCode);
        var body = await stop.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("not_found", body.GetProperty("code").GetString());
        Assert.Equal("not_found", body.GetProperty("error").GetString());
    }

    [Fact]
    public async Task bill_open_console_machine_key_stop_returns_403_not_409()
    {
        var sessionId = await SeedOpenConsoleAsync("PS5-F4");
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);
        var op = await factory.CreateOperatorClientAsync();
        (await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null)).EnsureSuccessStatusCode();

        var stop = await _api.PostAsync($"/api/sessions/{sessionId}/stop", null);
        Assert.Equal(HttpStatusCode.Forbidden, stop.StatusCode);
        await AssertForbiddenEnvelopeAsync(stop);
    }

    [Fact]
    public async Task awaiting_payment_console_machine_key_stop_returns_403_not_409()
    {
        var sessionId = await SeedOpenConsoleAsync("PS5-F5");
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);
        var op = await factory.CreateOperatorClientAsync();
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await op.PostAsync($"/api/operator/sessions/{sessionId}/force-logout", null)).StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(SessionStatus.AwaitingPayment, (await db.Sessions.SingleAsync(s => s.Id == sessionId)).Status);
        }

        var stop = await _api.PostAsync($"/api/sessions/{sessionId}/stop", null);
        Assert.Equal(HttpStatusCode.Forbidden, stop.StatusCode);
        await AssertForbiddenEnvelopeAsync(stop);
    }

    [Fact]
    public async Task closed_console_machine_key_stop_returns_403_not_409()
    {
        var sessionId = await SeedOpenConsoleAsync("PS5-F6");
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);
        var op = await factory.CreateOperatorClientAsync();
        (await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null)).EnsureSuccessStatusCode();
        await S3TestHelpers.ConfirmCashAsync(op, sessionId, 110_000);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(SessionStatus.Closed, (await db.Sessions.SingleAsync(s => s.Id == sessionId)).Status);
        }

        var stop = await _api.PostAsync($"/api/sessions/{sessionId}/stop", null);
        Assert.Equal(HttpStatusCode.Forbidden, stop.StatusCode);
        await AssertForbiddenEnvelopeAsync(stop);
    }

    [Fact]
    public async Task mixed_api_key_and_operator_cookie_console_stop_returns_403()
    {
        var sessionId = await SeedOpenConsoleAsync("PS5-F7");
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);
        var op = await factory.CreateOperatorClientAsync();
        op.DefaultRequestHeaders.Add(ApiKeyMiddleware.HeaderName, "dev-key");

        var stop = await op.PostAsync($"/api/sessions/{sessionId}/stop", null);
        Assert.Equal(HttpStatusCode.Forbidden, stop.StatusCode);
        await AssertForbiddenEnvelopeAsync(stop);
    }

    [Fact]
    public async Task operator_force_logout_on_console_still_succeeds()
    {
        var sessionId = await SeedOpenConsoleAsync("PS5-F8");
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);
        var op = await factory.CreateOperatorClientAsync();
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await op.PostAsync($"/api/operator/sessions/{sessionId}/force-logout", null)).StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(SessionStatus.AwaitingPayment, (await db.Sessions.SingleAsync(s => s.Id == sessionId)).Status);
        Assert.Equal(1, await db.PendingBills.CountAsync(b => b.SessionId == sessionId));
    }

    [Fact]
    public async Task pc_machine_key_stop_still_returns_200_with_machine_key_actor()
    {
        await S3TestHelpers.ResetAsync(factory);
        await S3TestHelpers.RegisterPc(_api, "PC-F9", PilotSeed.PcNormalGroupId);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(_api, "PC-F9");
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);
        await S3TestHelpers.CheckpointAsync(_api, sessionId, S3TestHelpers.T(2026, 6, 3, 15, 0));

        var stop = await _api.PostAsync($"/api/sessions/{sessionId}/stop", null);
        Assert.Equal(HttpStatusCode.OK, stop.StatusCode);
        var body = await stop.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(80_000, body.GetProperty("collectibleToman").GetInt64());

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(SessionStatus.AwaitingPayment, (await db.Sessions.SingleAsync(s => s.Id == sessionId)).Status);
        var sessionStop = await db.AuditLog.SingleAsync(a => a.Action == "session.stop");
        Assert.Equal("machine-key", sessionStop.ActorKind);
        var autoOn = await db.AuditLog.SingleAsync(a => a.Action == "internet.auto_on");
        Assert.Equal("machine-key", autoOn.ActorKind);
    }

    [Fact]
    public async Task stop_from_machine_key_async_console_throws_403_in_service()
    {
        var sessionId = await SeedOpenConsoleAsync("PS5-F10");
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);

        using var scope = factory.Services.CreateScope();
        var sessions = scope.ServiceProvider.GetRequiredService<SessionService>();
        var ex = await Assert.ThrowsAsync<ApiException>(() =>
            sessions.StopFromMachineKeyAsync(sessionId, CancellationToken.None));
        Assert.Equal(403, ex.Status);
        Assert.Equal("machine_console_stop_forbidden", ex.Code);
    }

    [Fact]
    public async Task timed_table_machine_key_stop_does_not_use_console_forbidden_code_when_startable()
    {
        await S3TestHelpers.ResetAsync(factory);

        // Seeded buffet-only is TimedTable, but StationIdNormalizer uppercases the id
        // ("buffet-only" → "BUFFET-ONLY"), so POST /api/sessions returns 404 for that station.
        var buffetStart = await _api.PostAsJsonAsync(
            "/api/sessions",
            new { stationId = BuffetSaleConstants.VirtualStationId, playerCount = 1 });
        Assert.Equal(HttpStatusCode.NotFound, buffetStart.StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            if (!await db.StationGroups.AnyAsync(g => g.Id == "tt-kind"))
            {
                db.StationGroups.Add(new StationGroupEntity
                {
                    Id = "tt-kind",
                    Name = "Timed table",
                    Kind = StationKind.TimedTable,
                });
            }

            if (!await db.RateLines.AnyAsync(r => r.GroupId == "tt-kind"))
            {
                db.RateLines.Add(new RateLineEntity
                {
                    GroupId = "tt-kind",
                    PlayMode = "Offline",
                    PlayerCount = 1,
                    IsSpecialBand = false,
                    HourlyToman = 60_000,
                });
            }

            await db.SaveChangesAsync();
        }

        (await _api.PostAsJsonAsync("/api/stations", new { id = "TT-1", name = "TT-1", groupId = "tt-kind" }))
            .EnsureSuccessStatusCode();
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var start = await _api.PostAsJsonAsync("/api/sessions", new { stationId = "TT-1", playerCount = 1 });
        Assert.Equal(HttpStatusCode.Created, start.StatusCode);
        var sessionId = (await start.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);

        var stop = await _api.PostAsync($"/api/sessions/{sessionId}/stop", null);
        Assert.NotEqual(HttpStatusCode.Forbidden, stop.StatusCode);
        var raw = await stop.Content.ReadAsStringAsync();
        if (!string.IsNullOrWhiteSpace(raw))
        {
            using var doc = JsonDocument.Parse(raw);
            if (doc.RootElement.TryGetProperty("code", out var code))
            {
                Assert.NotEqual("machine_console_stop_forbidden", code.GetString());
            }
        }
    }

    private async Task<Guid> SeedOpenConsoleAsync(string stationId)
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterConsole(_api, op, stationId, 1);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        return await S3TestHelpers.StartSession(_api, stationId);
    }

    private static async Task AssertForbiddenEnvelopeAsync(HttpResponseMessage stop)
    {
        var body = await stop.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("machine_console_stop_forbidden", body.GetProperty("code").GetString());
        Assert.Equal("machine_console_stop_forbidden", body.GetProperty("error").GetString());
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("message").GetString()));
    }
}
