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
    public async Task M4_transfer_preview_between_two_console_group_stations_returns_ok()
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
            new { id = "CON-X", name = "Console X", groupId = PilotSeed.ConsoleGroupId })).EnsureSuccessStatusCode();
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "CON-Y", name = "Console Y", groupId = PilotSeed.ConsoleGroupId })).EnsureSuccessStatusCode();
        factory.Clock.SetTehran(2026, 6, 3, 14, 0);
        var s1 = await S3TestHelpers.StartSession(api, "CON-X", 1);
        var res = await op.GetAsync($"/api/operator/sessions/{s1}/transfer-preview?targetStationId=CON-Y");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task M5_pc_to_pc_transfer_preview_ok()
    {
        await S3TestHelpers.ResetAsync(factory);
        var api = factory.CreateClientWithKey();
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterPc(api, "PC-A", PilotSeed.PcNormalGroupId);
        await S3TestHelpers.RegisterPc(api, "PC-B", PilotSeed.PcNormalGroupId);
        var s1 = await S3TestHelpers.StartSession(api, "PC-A", 1);
        var res = await op.GetAsync($"/api/operator/sessions/{s1}/transfer-preview?targetStationId=PC-B");
        res.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task M6_start_quote_returns_game_tariff_label()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        await S3TestHelpers.RegisterConsole(factory.CreateClientWithKey(), op, "PS5-GT", 2);
        var res = await op.GetAsync("/api/operator/stations/PS5-GT/start-quote?playerCount=2&mode=Online");
        res.EnsureSuccessStatusCode();
        var json = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(json.GetProperty("hourlyToman").GetInt64() > 0);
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
    public async Task M53_manual_settle_user_deactivate_blocked()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        foreach (var o in await db.OperatorUsers.Where(u => u.Role == UserRole.Owner).ToListAsync())
        {
            o.IsActive = false;
        }

        var mgrA = await db.OperatorUsers.SingleAsync(u => u.Username == "manager");
        var mgrB = new OperatorUserEntity { Id = Guid.NewGuid(), Username = "mgr-ms", Role = UserRole.Manager, IsActive = true };
        mgrB.PinHash = OperatorAuthService.HashPin(mgrB, "aBc9");
        db.OperatorUsers.Add(mgrB);
        await db.SaveChangesAsync();
        var clientB = await factory.CreateOperatorClientAsync("mgr-ms", "aBc9");
        (await clientB.PostAsync($"/api/operator/users/{mgrA.Id}/deactivate", null)).EnsureSuccessStatusCode();
        var res = await clientB.PostAsync($"/api/operator/users/{mgrB.Id}/deactivate", null);
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
    }

    [Fact]
    public async Task M54_deactivate_station_with_open_session_returns_conflict()
    {
        await S3TestHelpers.ResetAsync(factory);
        var api = factory.CreateClientWithKey();
        var op = await factory.CreateOperatorClientAsync();
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "CON-RACE", name = "Race", groupId = PilotSeed.ConsoleGroupId })).EnsureSuccessStatusCode();
        _ = await S3TestHelpers.StartSession(api, "CON-RACE", 1);
        var deactivateRes = await mgr.PostAsync("/api/operator/stations/admin/CON-RACE/deactivate", null);
        Assert.Equal(HttpStatusCode.Conflict, deactivateRes.StatusCode);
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
    public async Task M63_rate_boundary_0200_tehran_uses_night_band()
    {
        await S3TestHelpers.ResetAsync(factory);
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
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "CON-BND", name = "Bnd", groupId = PilotSeed.ConsoleGroupId })).EnsureSuccessStatusCode();
        factory.Clock.SetTehran(2026, 6, 3, 2, 0);
        var quote = await mgr.GetFromJsonAsync<JsonElement>(
            "/api/operator/stations/CON-BND/start-quote?playerCount=1&mode=Offline");
        Assert.Equal(70_000, quote.GetProperty("hourlyToman").GetInt64());
    }

    [Fact]
    public async Task M46_operator_forbidden_wave2_catalog_include_inactive()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await op.GetAsync("/api/operator/catalog?includeInactive=true")).StatusCode);
    }
}
