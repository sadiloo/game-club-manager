using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Operator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class VariantCWave2MutantKillersR3Tests(GameClubWebApplicationFactory factory)
{
    [Fact]
    public async Task M2_transfer_preview_target_busy_returns_409()
    {
        await S3TestHelpers.ResetAsync(factory);
        var api = factory.CreateClientWithKey();
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterConsole(api, op, "PS5-BSY", 1);
        await S3TestHelpers.RegisterConsole(api, op, "PS5-BSY2", 1);
        var s1 = await S3TestHelpers.StartSession(api, "PS5-BSY", 1);
        _ = await S3TestHelpers.StartSession(api, "PS5-BSY2", 1);
        var res = await op.GetAsync($"/api/operator/sessions/{s1}/transfer-preview?targetStationId=PS5-BSY2");
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Equal("station_busy", (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task M4_transfer_preview_between_two_console_groups_asserts_both_leg_hourlies()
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
        await mgr.PutAsJsonAsync(
            "/api/operator/console-table-rates/ps5",
            new
            {
                cells = new[]
                {
                    new { playerCount = 1, mode = "Offline", isSpecialBand = false, hourlyToman = 82_000L },
                },
            });
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "CON-X", name = "Console X", groupId = PilotSeed.ConsoleGroupId })).EnsureSuccessStatusCode();
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "PS5-Y", name = "Console Y", groupId = "ps5" })).EnsureSuccessStatusCode();
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var s1 = await S3TestHelpers.StartSession(api, "CON-X", 1);
        var json = await op.GetFromJsonAsync<JsonElement>(
            $"/api/operator/sessions/{s1}/transfer-preview?targetStationId=PS5-Y");
        Assert.Equal(50_000, json.GetProperty("sourceLeg").GetProperty("hourlyToman").GetInt64());
        Assert.Equal(82_000, json.GetProperty("targetLeg").GetProperty("hourlyToman").GetInt64());
    }

    [Fact]
    public async Task M5_pc_to_pc_transfer_preview_target_leg_online_one_with_online_rate()
    {
        await S3TestHelpers.ResetAsync(factory);
        var api = factory.CreateClientWithKey();
        var op = await factory.CreateOperatorClientAsync();
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        await S3TestHelpers.RegisterPc(api, "PC-A", PilotSeed.PcNormalGroupId);
        await S3TestHelpers.RegisterPc(api, "PC-B", PilotSeed.PcNormalGroupId);
        await mgr.PutAsJsonAsync(
            $"/api/operator/pc-rates/{PilotSeed.PcNormalGroupId}",
            new { onlineDay = 95_000L, onlineNight = 95_000L, offlineDay = 60_000L, offlineNight = 80_000L });
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var s1 = await S3TestHelpers.StartSession(api, "PC-A", 1);
        var json = await op.GetFromJsonAsync<JsonElement>(
            $"/api/operator/sessions/{s1}/transfer-preview?targetStationId=PC-B");
        var target = json.GetProperty("targetLeg");
        Assert.Equal("Online", target.GetProperty("mode").GetString());
        Assert.Equal(1, target.GetProperty("playerCount").GetInt32());
        Assert.Equal(95_000, target.GetProperty("hourlyToman").GetInt64());
    }

    [Fact]
    public async Task M6_transfer_preview_uses_game_tariff_on_source_leg()
    {
        await S3TestHelpers.ResetAsync(factory);
        var api = factory.CreateClientWithKey();
        var op = await factory.CreateOperatorClientAsync();
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        await S3TestHelpers.RegisterConsole(api, op, "PS5-GT", 1);
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "PS5-GT2", name = "GT2", groupId = "ps5" })).EnsureSuccessStatusCode();
        var create = await mgr.PostAsJsonAsync(
            "/api/operator/game-titles",
            new
            {
                name = "M6Game",
                enabled = true,
                rates = new[]
                {
                    new { playerCount = (int?)1, mode = "Offline", hourlyToman = 61_000L },
                },
            });
        create.EnsureSuccessStatusCode();
        var gameId = (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var start = await op.PostAsJsonAsync("/api/operator/stations/PS5-GT/start", new { gameTitleId = gameId });
        start.EnsureSuccessStatusCode();
        var sessionId = (await start.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var json = await op.GetFromJsonAsync<JsonElement>(
            $"/api/operator/sessions/{sessionId}/transfer-preview?targetStationId=PS5-GT2");
        Assert.Equal(61_000, json.GetProperty("sourceLeg").GetProperty("hourlyToman").GetInt64());
        Assert.Equal(GameTimerReference.Ps5OnePlayerHourly, json.GetProperty("targetLeg").GetProperty("hourlyToman").GetInt64());
    }

    [Fact]
    public async Task M11_transfer_preview_returns_source_and_target_legs()
    {
        await S3TestHelpers.ResetAsync(factory);
        var api = factory.CreateClientWithKey();
        var op = await factory.CreateOperatorClientAsync();
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "CON-P", name = "P", groupId = PilotSeed.ConsoleGroupId })).EnsureSuccessStatusCode();
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "CON-Q", name = "Q", groupId = PilotSeed.ConsoleGroupId })).EnsureSuccessStatusCode();
        var s1 = await S3TestHelpers.StartSession(api, "CON-P", 1);
        var json = await op.GetFromJsonAsync<JsonElement>(
            $"/api/operator/sessions/{s1}/transfer-preview?targetStationId=CON-Q");
        Assert.True(json.TryGetProperty("sourceLeg", out _));
        Assert.True(json.TryGetProperty("targetLeg", out _));
    }

    [Fact]
    public async Task M21_deactivate_endpoint_revokes_session()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var target = await db.OperatorUsers.FirstAsync(u => u.Username == "operator");
        var op = await factory.CreateOperatorClientAsync("operator", "1111");
        (await op.GetAsync("/api/operator/grid")).EnsureSuccessStatusCode();
        (await mgr.PostAsync($"/api/operator/users/{target.Id}/deactivate", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await op.GetAsync("/api/operator/grid")).StatusCode);
    }

    [Fact]
    public async Task M30_patch_group_while_session_open_returns_409()
    {
        await S3TestHelpers.ResetAsync(factory);
        var api = factory.CreateClientWithKey();
        var op = await factory.CreateOperatorClientAsync();
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "CON-GRP", name = "G", groupId = PilotSeed.ConsoleGroupId })).EnsureSuccessStatusCode();
        _ = await S3TestHelpers.StartSession(api, "CON-GRP", 1);
        var res = await mgr.PatchAsJsonAsync(
            "/api/operator/stations/admin/CON-GRP",
            new { name = "G", groupId = PilotSeed.TableGroupId });
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
    }

    [Fact]
    public async Task M48_open_session_hourly_unchanged_after_rate_put()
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
                    new { playerCount = 1, mode = "Offline", isSpecialBand = false, hourlyToman = 40_000L },
                },
            });
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "CON-R", name = "R", groupId = PilotSeed.ConsoleGroupId })).EnsureSuccessStatusCode();
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "CON-R2", name = "R2", groupId = PilotSeed.ConsoleGroupId })).EnsureSuccessStatusCode();
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sid = await S3TestHelpers.StartSession(api, "CON-R", 1);
        await mgr.PutAsJsonAsync(
            $"/api/operator/console-table-rates/{PilotSeed.ConsoleGroupId}",
            new
            {
                cells = new[]
                {
                    new { playerCount = 1, mode = "Offline", isSpecialBand = false, hourlyToman = 99_000L },
                },
            });
        var preview = await op.GetFromJsonAsync<JsonElement>(
            $"/api/operator/sessions/{sid}/transfer-preview?targetStationId=CON-R2");
        Assert.Equal(40_000, preview.GetProperty("sourceLeg").GetProperty("hourlyToman").GetInt64());
    }

    [Fact]
    public async Task M51_paused_session_transfer_preview_ok()
    {
        await S3TestHelpers.ResetAsync(factory);
        var api = factory.CreateClientWithKey();
        var op = await factory.CreateOperatorClientAsync();
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        await S3TestHelpers.RegisterConsole(api, op, "PS5-PZ", 1);
        var sid2 = await S3TestHelpers.StartSession(api, "PS5-PZ", 1);
        (await op.PostAsync($"/api/operator/sessions/{sid2}/pause", null)).EnsureSuccessStatusCode();
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "PS5-PZ2", name = "Z2", groupId = "ps5" })).EnsureSuccessStatusCode();
        var res = await op.GetAsync($"/api/operator/sessions/{sid2}/transfer-preview?targetStationId=PS5-PZ2");
        res.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task M53_deactivate_station_with_manual_settle_session_returns_conflict()
    {
        await S3TestHelpers.ResetAsync(factory);
        var api = factory.CreateClientWithKey();
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        await S3TestHelpers.RegisterPc(api, "PC-MS53", PilotSeed.PcNormalGroupId);
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sessionId = await S3TestHelpers.StartSession(api, "PC-MS53", 1);
        factory.Clock.SetTehran(2026, 6, 3, 15, 0);
        await S3TestHelpers.CheckpointAsync(api, sessionId, S3TestHelpers.T(2026, 6, 3, 15, 0));
        await S3TestHelpers.CheckpointAsync(api, sessionId, S3TestHelpers.T(2026, 6, 3, 14, 30));
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(SessionStatus.ManualSettle, await db.Sessions.Where(s => s.Id == sessionId).Select(s => s.Status).SingleAsync());
        }

        var res = await mgr.PostAsync("/api/operator/stations/admin/PC-MS53/deactivate", null);
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        var code = (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString();
        Assert.Equal("station_busy", code);
    }

    [Fact]
    public async Task M54_concurrent_start_and_deactivate_station_one_conflict()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "TBL-RACE", name = "Race", groupId = PilotSeed.TableGroupId })).EnsureSuccessStatusCode();
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var startTask = op.PostAsJsonAsync("/api/operator/stations/TBL-RACE/start", new { playerCount = 1 });
        var deactivateTask = mgr.PostAsync("/api/operator/stations/admin/TBL-RACE/deactivate", null);
        await Task.WhenAll(startTask, deactivateTask);
        var startRes = await startTask;
        var deactivateRes = await deactivateTask;
        var codes = new List<HttpStatusCode> { startRes.StatusCode, deactivateRes.StatusCode };
        Assert.Contains(HttpStatusCode.Conflict, codes);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var sessions = await db.Sessions.CountAsync(s => s.StationId == "TBL-RACE" && s.Status != SessionStatus.Closed);
        Assert.InRange(sessions, 0, 1);
    }

    [Fact]
    public async Task M56_catalog_stock_zero_listed_as_out_of_stock_in_ui_data()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        await mgr.PutAsJsonAsync(
            "/api/operator/catalog/items/zero-stock",
            new
            {
                categoryId = "drinks",
                name = "خالی",
                kind = "Stocked",
                unitPriceToman = 1000,
                stockQuantity = 0,
                lowStockWarningThreshold = 1,
            });
        var json = await mgr.GetFromJsonAsync<JsonElement>("/api/operator/catalog?includeInactive=true");
        var item = json.EnumerateArray()
            .SelectMany(c => c.GetProperty("items").EnumerateArray())
            .First(i => i.GetProperty("id").GetString() == "zero-stock");
        Assert.Equal(0, item.GetProperty("stockQuantity").GetInt32());
    }

    [Fact]
    public async Task M63_transfer_preview_at_0200_both_legs_use_night_band()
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
                    new { playerCount = 1, mode = "Offline", isSpecialBand = true, hourlyToman = 70_000L },
                    new { playerCount = 1, mode = "Offline", isSpecialBand = false, hourlyToman = 50_000L },
                },
            });
        await mgr.PutAsJsonAsync(
            "/api/operator/console-table-rates/ps5",
            new
            {
                cells = new[]
                {
                    new { playerCount = 1, mode = "Offline", isSpecialBand = true, hourlyToman = 71_000L },
                    new { playerCount = 1, mode = "Offline", isSpecialBand = false, hourlyToman = 51_000L },
                },
            });
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "CON-BND", name = "Bnd", groupId = PilotSeed.ConsoleGroupId })).EnsureSuccessStatusCode();
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "PS5-BND2", name = "Bnd2", groupId = "ps5" })).EnsureSuccessStatusCode();
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var sid = await S3TestHelpers.StartSession(api, "CON-BND", 1);
        factory.Clock.SetTehran(2026, 6, 3, 2, 0);
        var json = await op.GetFromJsonAsync<JsonElement>(
            $"/api/operator/sessions/{sid}/transfer-preview?targetStationId=PS5-BND2");
        Assert.Equal(70_000, json.GetProperty("sourceLeg").GetProperty("hourlyToman").GetInt64());
        Assert.Equal(71_000, json.GetProperty("targetLeg").GetProperty("hourlyToman").GetInt64());
    }

    [Fact]
    public async Task M46_operator_forbidden_wave2_catalog_include_inactive()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await op.GetAsync("/api/operator/catalog?includeInactive=true")).StatusCode);
    }
}
