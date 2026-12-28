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
public sealed class VariantCWave2MutantKillersTests(GameClubWebApplicationFactory factory)
{
    [Fact]
    public async Task M55_operator_rates_put_invalid_mode_returns_403_before_body_parse()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var res = await op.PutAsJsonAsync(
            "/api/operator/console-table-rates/console",
            new { cells = new[] { new { playerCount = 1, mode = "BOGUS_MODE", isSpecialBand = false, hourlyToman = 1 } } });
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public async Task M55_null_cells_returns_400()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        var res = await mgr.PutAsJsonAsync(
            $"/api/operator/console-table-rates/{PilotSeed.ConsoleGroupId}",
            new { });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task M28_patch_rename_with_groupId_duplicate_name_409()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "ST-A", name = "Alpha", groupId = PilotSeed.ConsoleGroupId })).EnsureSuccessStatusCode();
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "ST-B", name = "Beta", groupId = PilotSeed.ConsoleGroupId })).EnsureSuccessStatusCode();
        var res = await mgr.PatchAsJsonAsync(
            "/api/operator/stations/admin/ST-B",
            new { name = "alpha", groupId = PilotSeed.ConsoleGroupId });
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
    }

    [Fact]
    public async Task M_BL1_online_player_count_5_rejected_for_console()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        var res = await mgr.PutAsJsonAsync(
            $"/api/operator/console-table-rates/{PilotSeed.ConsoleGroupId}",
            new
            {
                cells = new[]
                {
                    new { playerCount = 5, mode = "Online", isSpecialBand = false, hourlyToman = 50_000L },
                },
            });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task M16_lone_owner_deactivate_blocked()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        foreach (var m in await db.OperatorUsers.Where(u => u.Role == UserRole.Manager && u.IsActive).ToListAsync())
        {
            m.IsActive = false;
        }

        await db.SaveChangesAsync();
        var owner = await db.OperatorUsers.SingleAsync(u => u.Role == UserRole.Owner && u.IsActive);
        var ownerClient = await factory.CreateOperatorClientAsync("owner", "5678");
        var res = await ownerClient.PostAsync($"/api/operator/users/{owner.Id}/deactivate", null);
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
    }

    [Fact]
    public async Task M17_one_active_one_inactive_manager_blocks_deactivate()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        foreach (var o in await db.OperatorUsers.Where(u => u.Role == UserRole.Owner).ToListAsync())
        {
            o.IsActive = false;
        }

        var extra = new OperatorUserEntity { Id = Guid.NewGuid(), Username = "mgr-inactive-test", Role = UserRole.Manager, IsActive = false };
        extra.PinHash = OperatorAuthService.HashPin(extra, "8888");
        db.OperatorUsers.Add(extra);
        await db.SaveChangesAsync();
        var activeMgr = await db.OperatorUsers.SingleAsync(u => u.Role == UserRole.Manager && u.IsActive && u.Username == "manager");
        var res = await mgr.PostAsync($"/api/operator/users/{activeMgr.Id}/deactivate", null);
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
    }

    [Fact]
    public async Task M19_demote_last_manager_returns_409()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var sole = await db.OperatorUsers.SingleAsync(u => u.Role == UserRole.Manager && u.IsActive);
        foreach (var o in await db.OperatorUsers.Where(u => u.Role == UserRole.Owner).ToListAsync())
        {
            o.IsActive = false;
        }

        await db.SaveChangesAsync();
        var res = await mgr.PatchAsJsonAsync(
            $"/api/operator/users/{sole.Id}/role",
            new { role = "Operator" });
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
    }

    [Fact]
    public async Task M23_patch_role_owner_returns_400()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var target = await db.OperatorUsers.FirstAsync(u => u.Role == UserRole.Operator);
        var res = await mgr.PatchAsJsonAsync(
            $"/api/operator/users/{target.Id}/role",
            new { role = "Owner" });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task M24_patch_pin_abcd_letters_only_returns_pin_weak()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var target = await db.OperatorUsers.FirstAsync(u => u.Role == UserRole.Operator);
        var res = await mgr.PatchAsJsonAsync(
            $"/api/operator/users/{target.Id}/pin",
            new { pin = "1234" });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("pin_weak", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task M22_operator_forbidden_user_admin_routes()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var any = await db.OperatorUsers.FirstAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await op.PostAsync($"/api/operator/users/{any.Id}/deactivate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await op.PostAsync($"/api/operator/users/{any.Id}/activate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await op.PatchAsJsonAsync($"/api/operator/users/{any.Id}/role", new { role = "Operator" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await op.PatchAsJsonAsync($"/api/operator/users/{any.Id}/pin", new { pin = "aBc9" })).StatusCode);
    }

    [Fact]
    public async Task M31_station_activate_after_deactivate()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        (await mgr.PostAsJsonAsync(
            "/api/operator/stations/admin",
            new { id = "ST-ACT", name = "Act", groupId = PilotSeed.ConsoleGroupId })).EnsureSuccessStatusCode();
        (await mgr.PostAsync("/api/operator/stations/admin/ST-ACT/deactivate", null)).EnsureSuccessStatusCode();
        (await mgr.PostAsync("/api/operator/stations/admin/ST-ACT/activate", null)).EnsureSuccessStatusCode();
        var row = await mgr.GetFromJsonAsync<JsonElement>("/api/operator/stations/admin/ST-ACT");
        Assert.True(row.GetProperty("isActive").GetBoolean());
    }

    [Fact]
    public async Task M39_catalog_deactivate_and_reactivate_via_put()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        var id = "w2-test-item";
        await mgr.PutAsJsonAsync(
            "/api/operator/catalog/items/" + id,
            new
            {
                categoryId = "drinks",
                name = "آب معدنی تست",
                kind = "Stocked",
                unitPriceToman = 10_000,
                stockQuantity = 5,
                lowStockWarningThreshold = 1,
            });
        (await mgr.PostAsync($"/api/operator/catalog/items/{id}/deactivate", null)).EnsureSuccessStatusCode();
        await mgr.PutAsJsonAsync(
            "/api/operator/catalog/items/" + id,
            new
            {
                categoryId = "drinks",
                name = "آب معدنی تست",
                kind = "Stocked",
                unitPriceToman = 10_000,
                stockQuantity = 5,
                lowStockWarningThreshold = 1,
                reactivate = true,
            });
        using (var scope2 = factory.Services.CreateScope())
        {
            var db2 = scope2.ServiceProvider.GetRequiredService<AppDbContext>();
            var entity = await db2.CatalogItems.SingleAsync(i => i.Id == id);
            Assert.True(entity.IsActive);
        }
    }

    [Fact]
    public async Task M15_deactivate_other_manager_when_two_managers()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var extra = new OperatorUserEntity { Id = Guid.NewGuid(), Username = "mgr2", Role = UserRole.Manager, IsActive = true };
        extra.PinHash = OperatorAuthService.HashPin(extra, "9999");
        db.OperatorUsers.Add(extra);
        await db.SaveChangesAsync();
        var other = await db.OperatorUsers.SingleAsync(u => u.Username == "mgr2");
        var res = await mgr.PostAsync($"/api/operator/users/{other.Id}/deactivate", null);
        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
    }

    [Fact]
    public async Task Get_admin_session_state_busy_when_open()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var mgr = await GameClubWebApplicationFactory.CreateLiveManagerClientAsync();
        await S3TestHelpers.RegisterConsole(factory.CreateClientWithKey(), op, "PS5-BUSY", 1);
        _ = await S3TestHelpers.StartSession(factory.CreateClientWithKey(), "PS5-BUSY", 1);
        var row = await mgr.GetFromJsonAsync<JsonElement>("/api/operator/stations/admin/PS5-BUSY");
        Assert.Equal("busy", row.GetProperty("sessionState").GetString());
    }
}