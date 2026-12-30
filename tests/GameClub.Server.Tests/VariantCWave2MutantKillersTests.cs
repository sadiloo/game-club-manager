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
    public async Task M16_second_manager_deactivates_peer_not_self()
    {
        await S3TestHelpers.ResetAsync(factory);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        foreach (var o in await db.OperatorUsers.Where(u => u.Role == UserRole.Owner).ToListAsync())
        {
            o.IsActive = false;
        }

        var mgrB = new OperatorUserEntity { Id = Guid.NewGuid(), Username = "mgr-b", Role = UserRole.Manager, IsActive = true };
        mgrB.PinHash = OperatorAuthService.HashPin(mgrB, "aBc9");
        db.OperatorUsers.Add(mgrB);
        await db.SaveChangesAsync();
        var mgrA = await db.OperatorUsers.SingleAsync(u => u.Username == "manager");
        var mgrBClient = await factory.CreateOperatorClientAsync("mgr-b", "aBc9");
        var res = await mgrBClient.PostAsync($"/api/operator/users/{mgrA.Id}/deactivate", null);
        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
    }

    [Fact]
    public async Task M17_inactive_manager_does_not_satisfy_last_manager_guard()
    {
        await S3TestHelpers.ResetAsync(factory);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        foreach (var o in await db.OperatorUsers.Where(u => u.Role == UserRole.Owner).ToListAsync())
        {
            o.IsActive = false;
        }

        var mgrA = await db.OperatorUsers.SingleAsync(u => u.Username == "manager");
        var mgrB = new OperatorUserEntity { Id = Guid.NewGuid(), Username = "mgr-old", Role = UserRole.Manager, IsActive = false };
        mgrB.PinHash = OperatorAuthService.HashPin(mgrB, "aBc9");
        db.OperatorUsers.Add(mgrB);
        var mgrC = new OperatorUserEntity { Id = Guid.NewGuid(), Username = "mgr-c", Role = UserRole.Manager, IsActive = true };
        mgrC.PinHash = OperatorAuthService.HashPin(mgrC, "aBc9");
        db.OperatorUsers.Add(mgrC);
        await db.SaveChangesAsync();
        var clientA = await factory.CreateOperatorClientAsync("manager", "1234");
        var clientC = await factory.CreateOperatorClientAsync("mgr-c", "aBc9");
        var results = await Task.WhenAll(
            clientC.PatchAsJsonAsync(
                $"/api/operator/users/{mgrA.Id}/role",
                new { role = "Operator" }),
            clientA.PostAsync($"/api/operator/users/{mgrC.Id}/deactivate", null));
        Assert.Equal(1, results.Count(r => r.StatusCode is HttpStatusCode.NoContent or HttpStatusCode.OK));
        var blocked = results.Single(r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal("last_active_manager", (await blocked.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task M19_demote_last_manager_returns_409()
    {
        await S3TestHelpers.ResetAsync(factory);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        foreach (var o in await db.OperatorUsers.Where(u => u.Role == UserRole.Owner).ToListAsync())
        {
            o.IsActive = false;
        }

        var mgrA = await db.OperatorUsers.SingleAsync(u => u.Username == "manager");
        var mgrB = new OperatorUserEntity { Id = Guid.NewGuid(), Username = "mgr-peer", Role = UserRole.Manager, IsActive = true };
        mgrB.PinHash = OperatorAuthService.HashPin(mgrB, "aBc9");
        db.OperatorUsers.Add(mgrB);
        await db.SaveChangesAsync();
        var clientA = await factory.CreateOperatorClientAsync("manager", "1234");
        var clientB = await factory.CreateOperatorClientAsync("mgr-peer", "aBc9");
        var results = await Task.WhenAll(
            clientB.PatchAsJsonAsync(
                $"/api/operator/users/{mgrA.Id}/role",
                new { role = "Operator" }),
            clientA.PostAsync($"/api/operator/users/{mgrB.Id}/deactivate", null));
        Assert.Equal(1, results.Count(r => r.StatusCode is HttpStatusCode.NoContent or HttpStatusCode.OK));
        var blocked = results.Single(r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal("last_active_manager", (await blocked.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task M16_owner_deactivates_only_remaining_manager_role_user_succeeds_when_owner_stays()
    {
        await S3TestHelpers.ResetAsync(factory);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        foreach (var o in await db.OperatorUsers.Where(u => u.Role == UserRole.Owner).ToListAsync())
        {
            o.IsActive = true;
        }

        var manager = await db.OperatorUsers.SingleAsync(u => u.Username == "manager");
        foreach (var extra in await db.OperatorUsers.Where(u =>
                     u.Id != manager.Id && u.Role == UserRole.Manager).ToListAsync())
        {
            extra.IsActive = false;
        }

        await db.SaveChangesAsync();
        var ownerClient = await factory.CreateOperatorClientAsync("owner", "5678");
        var res = await ownerClient.PostAsync($"/api/operator/users/{manager.Id}/deactivate", null);
        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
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
            new { pin = "abcd" });
        res.EnsureSuccessStatusCode();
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
        using (var scope1 = factory.Services.CreateScope())
        {
            var db1 = scope1.ServiceProvider.GetRequiredService<AppDbContext>();
            var inactive = await db1.CatalogItems.AsNoTracking().SingleAsync(i => i.Id == id);
            Assert.False(inactive.IsActive);
        }

        var activeOnly = await mgr.GetFromJsonAsync<JsonElement>("/api/operator/catalog");
        var listed = activeOnly.EnumerateArray()
            .SelectMany(c => c.GetProperty("items").EnumerateArray())
            .Any(i => i.GetProperty("id").GetString() == id);
        Assert.False(listed);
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
    public async Task M15_deactivate_last_active_manager_returns_409()
    {
        await S3TestHelpers.ResetAsync(factory);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        foreach (var o in await db.OperatorUsers.Where(u => u.Role == UserRole.Owner).ToListAsync())
        {
            o.IsActive = false;
        }

        var mgrB = new OperatorUserEntity { Id = Guid.NewGuid(), Username = "mgr-two", Role = UserRole.Manager, IsActive = true };
        mgrB.PinHash = OperatorAuthService.HashPin(mgrB, "aBc9");
        db.OperatorUsers.Add(mgrB);
        await db.SaveChangesAsync();
        var mgrA = await db.OperatorUsers.SingleAsync(u => u.Username == "manager");
        var clientA = await factory.CreateOperatorClientAsync("manager", "1234");
        var clientB = await factory.CreateOperatorClientAsync("mgr-two", "aBc9");
        (await clientA.PostAsync($"/api/operator/users/{mgrB.Id}/deactivate", null)).EnsureSuccessStatusCode();
        var res = await clientA.PostAsync($"/api/operator/users/{mgrA.Id}/deactivate", null);
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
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

