using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using GameClub.Server.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class MembersDebtFloorGetHttpTests(GameClubWebApplicationFactory factory)
{
    private const string Path = "/api/operator/members/settings/debt-floor";

    private Task<HttpClient> MgrAsync() => factory.CreateOperatorClientAsync("manager", "1234");

    private Task<HttpClient> OpAsync() => factory.CreateOperatorClientAsync();

    private static async Task<long?> ReadStoredFloorAsync(GameClubWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return (await db.BranchMemberSettings.AsNoTracking().SingleAsync()).WalletDebtFloorToman;
    }

    private static async Task<JsonElement> GetFloorJsonAsync(HttpClient client)
    {
        var res = await client.GetAsync(Path);
        res.EnsureSuccessStatusCode();
        return await res.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static long? JsonFloorOrNull(JsonElement body)
    {
        if (body.TryGetProperty("floorToman", out var el))
        {
            return el.ValueKind switch
            {
                JsonValueKind.Null => null,
                JsonValueKind.Number => el.GetInt64(),
                _ => throw new InvalidOperationException("unexpected floorToman kind"),
            };
        }

        return null;
    }

    [Fact]
    public async Task get_on_fresh_db_returns_default_null_floor_toman()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await MgrAsync();
        var body = await GetFloorJsonAsync(mgr);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("floorToman").ValueKind);
        Assert.Null(await ReadStoredFloorAsync(factory));
    }

    [Fact]
    public async Task put_negative_then_get_returns_same_value()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await MgrAsync();
        (await mgr.PutAsJsonAsync(Path, new { floorToman = -500_000L })).EnsureSuccessStatusCode();
        var body = await GetFloorJsonAsync(mgr);
        Assert.Equal(-500_000L, body.GetProperty("floorToman").GetInt64());
        Assert.Equal(-500_000L, await ReadStoredFloorAsync(factory));
    }

    [Fact]
    public async Task put_null_then_get_returns_null()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await MgrAsync();
        (await mgr.PutAsJsonAsync(Path, new { floorToman = -1L })).EnsureSuccessStatusCode();
        (await mgr.PutAsJsonAsync(Path, new { floorToman = (long?)null })).EnsureSuccessStatusCode();
        var body = await GetFloorJsonAsync(mgr);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("floorToman").ValueKind);
        Assert.Null(await ReadStoredFloorAsync(factory));
    }

    [Fact]
    public async Task put_zero_then_get_returns_zero()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await MgrAsync();
        (await mgr.PutAsJsonAsync(Path, new { floorToman = 0L })).EnsureSuccessStatusCode();
        var body = await GetFloorJsonAsync(mgr);
        Assert.Equal(0L, body.GetProperty("floorToman").GetInt64());
        Assert.Equal(0L, await ReadStoredFloorAsync(factory));
    }

    [Fact]
    public async Task operator_get_200_with_value_manager_put_still_forbidden()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await MgrAsync();
        var op = await OpAsync();
        (await mgr.PutAsJsonAsync(Path, new { floorToman = -50_000L })).EnsureSuccessStatusCode();

        var get = await op.GetAsync(Path);
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        var body = await get.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(-50_000L, body.GetProperty("floorToman").GetInt64());

        var put = await op.PutAsJsonAsync(Path, new { floorToman = -1L });
        Assert.Equal(HttpStatusCode.Forbidden, put.StatusCode);
        Assert.Equal(-50_000L, await ReadStoredFloorAsync(factory));
    }

    [Fact]
    public async Task anonymous_get_returns_401()
    {
        await S3TestHelpers.ResetAsync(factory);
        var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Path)).StatusCode);
    }

    [Fact]
    public async Task get_has_no_side_effects_on_settings_row()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await MgrAsync();
        (await mgr.PutAsJsonAsync(Path, new { floorToman = -25_000L })).EnsureSuccessStatusCode();

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var before = await db.BranchMemberSettings.AsNoTracking().SingleAsync();

        _ = await GetFloorJsonAsync(mgr);
        _ = await GetFloorJsonAsync(mgr);

        var after = await db.BranchMemberSettings.AsNoTracking().SingleAsync();
        Assert.Equal(before.WalletDebtFloorToman, after.WalletDebtFloorToman);
        Assert.Equal(before.LevelLadderJson, after.LevelLadderJson);
        Assert.Equal(before.MaxCombinedDiscountPercent, after.MaxCombinedDiscountPercent);
        Assert.Equal(before.Id, after.Id);
    }
}