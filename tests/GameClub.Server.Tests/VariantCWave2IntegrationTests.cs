using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using BuffetStationId = GameClub.Server.Data.Entities.BuffetSaleConstants;
using GameClub.Server.Operator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

/// <summary>Wave 2 HTTP/integration killers (plan §11, W2-T05..T09, E8, M-*).</summary>
[Collection("server")]
public sealed class VariantCWave2IntegrationTests(GameClubWebApplicationFactory factory)
{
    [Fact]
    public async Task W2_T05_console_online_two_players_bills_online_row()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        await mgr.PutAsJsonAsync(
            $"/api/operator/console-table-rates/{PilotSeed.ConsoleGroupId}",
            new
            {
                cells = new[]
                {
                    new { playerCount = 2, mode = "Online", isSpecialBand = false, hourlyToman = 66_000L },
                    new { playerCount = 2, mode = "Online", isSpecialBand = true, hourlyToman = 88_000L },
                },
            });

        var op = await factory.CreateOperatorClientAsync();
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "CON-W2", name = "Console W2", groupId = PilotSeed.ConsoleGroupId })).EnsureSuccessStatusCode();
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var start = await op.PostAsJsonAsync(
            "/api/operator/stations/CON-W2/start",
            new { playerCount = 2, mode = "Online" });
        start.EnsureSuccessStatusCode();
        var startJson = await start.Content.ReadFromJsonAsync<JsonElement>();
        var sessionId = startJson.TryGetProperty("id", out var idProp)
            ? idProp.GetGuid()
            : startJson.GetProperty("Id").GetGuid();

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var session = await db.Sessions.SingleAsync(s => s.Id == sessionId);
            Assert.Equal(2, session.PlayerCount);
            Assert.Equal(PlayMode.Online, session.Mode);
        }

        factory.Clock.SetTehran(2026, 6, 3, 14, 30);
        var bill = await op.PostAsync($"/api/operator/sessions/{sessionId}/bill/open", null);
        bill.EnsureSuccessStatusCode();
        var money = await bill.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(money.GetProperty("unroundedPayableToman").GetInt64() >= 33_000);
    }

    [Fact]
    public async Task W2_T06_transfer_preview_hourly_matches_transfer_target_group()
    {
        await S3TestHelpers.ResetAsync(factory);
        var api = factory.CreateClientWithKey();
        var op = await factory.CreateOperatorClientAsync();
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        // Use console group only — PS5 rate_lines are not reset by S3TestHelpers.TruncateSql.
        await mgr.PutAsJsonAsync(
            $"/api/operator/console-table-rates/{PilotSeed.ConsoleGroupId}",
            new
            {
                cells = new[]
                {
                    new { playerCount = 1, mode = "Offline", isSpecialBand = false, hourlyToman = 50_000L },
                },
            });
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "CON-A", name = "Console A", groupId = PilotSeed.ConsoleGroupId })).EnsureSuccessStatusCode();
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "CON-B", name = "Console B", groupId = PilotSeed.ConsoleGroupId })).EnsureSuccessStatusCode();
        await mgr.PatchAsJsonAsync(
            "/api/operator/stations/CON-A/defaults",
            new { playerCount = 1, mode = "Offline" });
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(api, "CON-A", 1);
        int auditBefore;
        using (var scope0 = factory.Services.CreateScope())
        {
            auditBefore = await scope0.ServiceProvider.GetRequiredService<AppDbContext>().AuditLog.CountAsync();
        }

        var preview = await op.GetAsync(
            $"/api/operator/sessions/{sessionId}/transfer-preview?targetStationId=CON-B");
        preview.EnsureSuccessStatusCode();
        var json = await preview.Content.ReadFromJsonAsync<JsonElement>();
        var targetHourly = json.GetProperty("targetLeg").GetProperty("hourlyToman").GetInt64();
        Assert.Equal(50_000, targetHourly);

        using (var scopeAudit = factory.Services.CreateScope())
        {
            var dbA = scopeAudit.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(auditBefore, await dbA.AuditLog.CountAsync());
            var openEnd = await dbA.Segments.Where(s => s.SessionId == sessionId && s.EndUtc == null).CountAsync();
            Assert.Equal(1, openEnd);
        }

        await mgr.PutAsJsonAsync(
            $"/api/operator/console-table-rates/{PilotSeed.ConsoleGroupId}",
            new
            {
                cells = new[]
                {
                    new { playerCount = 1, mode = "Offline", isSpecialBand = false, hourlyToman = 99_000L },
                },
            });
        var preview2 = await op.GetAsync(
            $"/api/operator/sessions/{sessionId}/transfer-preview?targetStationId=CON-B");
        preview2.EnsureSuccessStatusCode();
        var json2 = await preview2.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(50_000, json2.GetProperty("sourceLeg").GetProperty("hourlyToman").GetInt64());
    }

    [Fact]
    public async Task W2_M18_patch_role_returns_200_with_user_body()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var target = await db.OperatorUsers.FirstAsync(u => u.Username == "operator");
        var res = await mgr.PatchAsJsonAsync(
            $"/api/operator/users/{target.Id}/role",
            new { role = "Operator" });
        res.EnsureSuccessStatusCode();
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Operator", body.GetProperty("role").GetString());
    }

    [Fact]
    public async Task W2_M18_concurrent_transfer_preview_a_and_b_succeed()
    {
        await S3TestHelpers.ResetAsync(factory);
        var api = factory.CreateClientWithKey();
        var op = await factory.CreateOperatorClientAsync();
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        await mgr.PutAsJsonAsync(
            $"/api/operator/console-table-rates/{PilotSeed.ConsoleGroupId}",
            new
            {
                cells = new[]
                {
                    new { playerCount = 1, mode = "Offline", isSpecialBand = false, hourlyToman = 50_000L },
                },
            });
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "CON-A", name = "Console A", groupId = PilotSeed.ConsoleGroupId })).EnsureSuccessStatusCode();
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "CON-B", name = "Console B", groupId = PilotSeed.ConsoleGroupId })).EnsureSuccessStatusCode();
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(api, "CON-A", 1);
        var previews = await Task.WhenAll(
            op.GetAsync($"/api/operator/sessions/{sessionId}/transfer-preview?targetStationId=CON-B"),
            op.GetAsync($"/api/operator/sessions/{sessionId}/transfer-preview?targetStationId=CON-B"));
        Assert.All(previews, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
    }

    [Fact]
    public async Task W2_M62_preview_same_station_returns_same_station()
    {
        await S3TestHelpers.ResetAsync(factory);
        var api = factory.CreateClientWithKey();
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterConsole(api, op, "PS5-SAME", 1);
        var sessionId = await S3TestHelpers.StartSession(api, "PS5-SAME", 1);
        var res = await op.GetAsync(
            $"/api/operator/sessions/{sessionId}/transfer-preview?targetStationId=PS5-SAME");
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("same_station", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task W2_M1_preview_cross_kind_returns_transfer_type()
    {
        await S3TestHelpers.ResetAsync(factory);
        var api = factory.CreateClientWithKey();
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterConsole(api, op, "PS5-X", 1);
        await S3TestHelpers.RegisterPc(api, "PC-X", PilotSeed.PcNormalGroupId);
        var sessionId = await S3TestHelpers.StartSession(api, "PS5-X", 1);
        var res = await op.GetAsync(
            $"/api/operator/sessions/{sessionId}/transfer-preview?targetStationId=PC-X");
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Equal("transfer_type", (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task W2_T09_start_honors_player_count_and_mode_in_response()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        await mgr.PutAsJsonAsync(
            $"/api/operator/console-table-rates/{PilotSeed.ConsoleGroupId}",
            new
            {
                cells = new[]
                {
                    new { playerCount = 3, mode = "Offline", isSpecialBand = false, hourlyToman = 77_000L },
                },
            });
        var op = await factory.CreateOperatorClientAsync();
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "CON-PC", name = "C3", groupId = PilotSeed.ConsoleGroupId })).EnsureSuccessStatusCode();
        var start = await op.PostAsJsonAsync(
            "/api/operator/stations/CON-PC/start",
            new { playerCount = 3, isOnline = false });
        start.EnsureSuccessStatusCode();
        var json = await start.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(3, json.GetProperty("playerCount").GetInt32());
        Assert.Equal("Offline", json.GetProperty("mode").GetString());
    }

    [Fact]
    public async Task W2_start_quote_missing_tariff_returns_tariff_not_found_message()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        var op = await factory.CreateOperatorClientAsync();
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "TBL-EMPTY", name = "Table", groupId = PilotSeed.TableGroupId })).EnsureSuccessStatusCode();
        var res = await op.GetAsync(
            "/api/operator/stations/TBL-EMPTY/start-quote?playerCount=2&mode=Offline");
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("tariff_not_found", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task W2_M47_put_one_invalid_cell_leaves_db_unchanged()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        await mgr.PutAsJsonAsync(
            $"/api/operator/console-table-rates/{PilotSeed.ConsoleGroupId}",
            new
            {
                cells = new[]
                {
                    new { playerCount = 1, mode = "Offline", isSpecialBand = false, hourlyToman = 40_000L },
                },
            });
        var before = await DbRateHourly(factory, PilotSeed.ConsoleGroupId, 1, "Offline", false);
        var bad = await mgr.PutAsJsonAsync(
            $"/api/operator/console-table-rates/{PilotSeed.ConsoleGroupId}",
            new
            {
                cells = new[]
                {
                    new { playerCount = 1, mode = "Offline", isSpecialBand = false, hourlyToman = 99_000L },
                    new { playerCount = 2, mode = "Offline", isSpecialBand = false, hourlyToman = 0L },
                },
            });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal(before, await DbRateHourly(factory, PilotSeed.ConsoleGroupId, 1, "Offline", false));
    }

    [Fact]
    public async Task W2_M38_console_table_put_writes_rate_change_audit()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        (await mgr.PutAsJsonAsync(
            $"/api/operator/console-table-rates/{PilotSeed.TableGroupId}",
            new
            {
                cells = new[]
                {
                    new { playerCount = 1, mode = "Offline", isSpecialBand = false, hourlyToman = 55_000L },
                },
            })).EnsureSuccessStatusCode();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Contains(await db.AuditLog.Select(a => a.Action).ToListAsync(), a => a == "rate.change");
    }

    [Fact]
    public async Task W2_M28_duplicate_station_name_case_insensitive_409()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "DUPE-A", name = "Station Alpha", groupId = PilotSeed.ConsoleGroupId });
        var dup = await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "DUPE-B", name = "station alpha", groupId = PilotSeed.ConsoleGroupId });
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
    }



    [Fact]
    public async Task W2_M25_users_list_includes_is_active()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        var list = await mgr.GetAsync("/api/operator/users");
        list.EnsureSuccessStatusCode();
        var users = await list.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(users.ValueKind == JsonValueKind.Array);
        var op = users.EnumerateArray().First(u => u.GetProperty("username").GetString() == "operator");
        Assert.True(op.TryGetProperty("isActive", out var active));
        Assert.True(active.GetBoolean());
    }

    [Fact]
    public async Task W2_E8_admin_deactivate_open_session_returns_409()
    {
        await S3TestHelpers.ResetAsync(factory);
        var api = factory.CreateClientWithKey();
        var op = await factory.CreateOperatorClientAsync();
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        await S3TestHelpers.RegisterConsole(api, op, "PS5-OPEN", 1);
        _ = await S3TestHelpers.StartSession(api, "PS5-OPEN", 1);
        var res = await mgr.PostAsync("/api/operator/stations/admin/PS5-OPEN/deactivate", null);
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
    }

    [Theory]
    [InlineData("/api/operator/console-table-rates", "GET")]
    [InlineData("/api/operator/console-table-rates/console", "GET")]
    [InlineData("/api/operator/console-table-rates/console", "PUT")]
    [InlineData("/api/operator/stations/admin", "GET")]
    [InlineData("/api/operator/stations/admin", "POST")]
    [InlineData("/api/operator/catalog/items/soda/deactivate", "POST")]
    public async Task W2_T08_operator_forbidden_on_manager_routes(string path, string method)
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var res = method switch
        {
            "GET" => await op.GetAsync(path),
            "POST" when path.Contains("stations/admin", StringComparison.Ordinal) =>
                await op.PostAsJsonAsync(path, new { id = "X", name = "Y", groupId = PilotSeed.ConsoleGroupId }),
            "POST" => await op.PostAsync(path, null),
            "PUT" => await op.PutAsJsonAsync(path, new { cells = Array.Empty<object>() }),
            _ => throw new ArgumentOutOfRangeException(nameof(method)),
        };
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    private static async Task<long> DbRateHourly(
        GameClubWebApplicationFactory factory,
        string groupId,
        int players,
        string mode,
        bool special)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var line = await db.RateLines.SingleAsync(l =>
            l.GroupId == groupId
            && l.PlayerCount == players
            && l.PlayMode == mode
            && l.IsSpecialBand == special);
        return line.HourlyToman;
    }
}
