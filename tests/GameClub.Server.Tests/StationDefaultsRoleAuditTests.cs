using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

/// <summary>
/// Issue #13 / 049-station-defaults-role-audit — HTTP + Postgres behavioural tests.
/// ADJ-1..ADJ-4; kills M1..M40.
/// </summary>
[Collection("server")]
public sealed class StationDefaultsRoleAuditTests(GameClubWebApplicationFactory factory)
{
    internal const string AuditAction = GameClub.Server.Services.StationService.DefaultsAuditAction;
    internal const string ForbiddenMsg = "شما اجازهٔ این کار را ندارید.";

    private static StringContent Json(string body)
        => new(body, Encoding.UTF8, "application/json");

    private async Task ResetAsync() => await S3TestHelpers.ResetAsync(factory);

    private async Task<(string Id, int PlayerCount, PlayMode Mode)> SeedStationAsync(
        string id,
        int playerCount = 1,
        PlayMode mode = PlayMode.Offline)
    {
        var api = factory.CreateClientWithKey();
        var create = await api.PostAsJsonAsync(
            "/api/stations",
            new { id, name = id, groupId = GameTimerReference.Ps5GroupId });
        create.EnsureSuccessStatusCode();

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var station = await db.Stations.SingleAsync(s => s.Id == id);
        station.DefaultPlayerCount = playerCount;
        station.DefaultPlayMode = mode;
        await db.SaveChangesAsync();
        return (id, playerCount, mode);
    }

    private async Task<Guid> UserIdAsync(string username)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.OperatorUsers.Where(u => u.Username == username).Select(u => u.Id).SingleAsync();
    }

    private async Task<(int PlayerCount, PlayMode Mode)> ReadDefaultsAsync(string id)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = await db.Stations.AsNoTracking().SingleAsync(s => s.Id == id);
        return (row.DefaultPlayerCount, row.DefaultPlayMode);
    }

    private async Task<int> AuditCountAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.AuditLog.CountAsync(a => a.Action == AuditAction);
    }

    private async Task<int> TotalAuditCountAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.AuditLog.CountAsync();
    }

    private async Task<AuditLogEntry> LatestAuditAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.AuditLog.AsNoTracking()
            .Where(a => a.Action == AuditAction)
            .OrderByDescending(a => a.Id)
            .FirstAsync();
    }

    private static void AssertExactDetails(
        string detailsJson,
        string stationId,
        int beforeCount,
        string beforeMode,
        int afterCount,
        string afterMode)
    {
        using var doc = JsonDocument.Parse(detailsJson);
        var root = doc.RootElement;
        Assert.Equal(JsonValueKind.Object, root.ValueKind);
        var topKeys = root.EnumerateObject().Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        Assert.Equal(new[] { "after", "before", "stationId" }, topKeys);
        Assert.Equal(stationId, root.GetProperty("stationId").GetString());

        var before = root.GetProperty("before");
        var after = root.GetProperty("after");
        Assert.Equal(new[] { "mode", "playerCount" }, before.EnumerateObject().Select(p => p.Name).OrderBy(n => n).ToArray());
        Assert.Equal(new[] { "mode", "playerCount" }, after.EnumerateObject().Select(p => p.Name).OrderBy(n => n).ToArray());

        Assert.Equal(JsonValueKind.Number, before.GetProperty("playerCount").ValueKind);
        Assert.Equal(JsonValueKind.Number, after.GetProperty("playerCount").ValueKind);
        Assert.Equal(JsonValueKind.String, before.GetProperty("mode").ValueKind);
        Assert.Equal(JsonValueKind.String, after.GetProperty("mode").ValueKind);

        Assert.Equal(beforeCount, before.GetProperty("playerCount").GetInt32());
        Assert.Equal(beforeMode, before.GetProperty("mode").GetString());
        Assert.Equal(afterCount, after.GetProperty("playerCount").GetInt32());
        Assert.Equal(afterMode, after.GetProperty("mode").GetString());
    }

    private static async Task AssertForbiddenAsync(HttpResponseMessage res)
    {
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("forbidden", body.GetProperty("code").GetString());
        Assert.Equal(ForbiddenMsg, body.GetProperty("message").GetString());
    }

    // --- AC-1 / ADJ-2: Operator deny ---

    [Fact]
    public async Task operator_change_returns_403_forbidden_message_row_unchanged_zero_audit()
    {
        await ResetAsync();
        var seeded = await SeedStationAsync("PS5-OP1", playerCount: 1, mode: PlayMode.Offline);
        var op = await factory.CreateOperatorClientAsync();
        var beforeAction = await AuditCountAsync();
        var beforeTotal = await TotalAuditCountAsync();

        var res = await op.PatchAsJsonAsync(
            $"/api/operator/stations/{seeded.Id}/defaults",
            new { playerCount = 2, mode = "Online" });

        await AssertForbiddenAsync(res);
        var stored = await ReadDefaultsAsync(seeded.Id);
        Assert.Equal(1, stored.PlayerCount);
        Assert.Equal(PlayMode.Offline, stored.Mode);
        Assert.Equal(beforeAction, await AuditCountAsync());
        Assert.Equal(beforeTotal, await TotalAuditCountAsync());
    }

    [Fact]
    public async Task operator_unknown_station_returns_403_not_404_zero_audit()
    {
        await ResetAsync();
        var op = await factory.CreateOperatorClientAsync();
        var beforeAction = await AuditCountAsync();

        var res = await op.PatchAsJsonAsync(
            "/api/operator/stations/MISSING-XX/defaults",
            new { playerCount = 2, mode = "Online" });

        await AssertForbiddenAsync(res);
        Assert.Equal(beforeAction, await AuditCountAsync());
    }

    [Fact]
    public async Task operator_noop_body_returns_403_row_unchanged_zero_audit()
    {
        await ResetAsync();
        var seeded = await SeedStationAsync("PS5-OPN", playerCount: 2, mode: PlayMode.Online);
        var op = await factory.CreateOperatorClientAsync();
        var beforeAction = await AuditCountAsync();

        var res = await op.PatchAsync(
            $"/api/operator/stations/{seeded.Id}/defaults",
            Json("""{"playerCount":9,"mode":"bogus"}"""));

        await AssertForbiddenAsync(res);
        var stored = await ReadDefaultsAsync(seeded.Id);
        Assert.Equal(2, stored.PlayerCount);
        Assert.Equal(PlayMode.Online, stored.Mode);
        Assert.Equal(beforeAction, await AuditCountAsync());
    }

    // --- AC-2 / AC-3: Manager / Owner change + audit ---

    [Fact]
    public async Task manager_both_fields_change_200_one_audit_exact_details_actor()
    {
        await ResetAsync();
        var seeded = await SeedStationAsync("PS5-MB", playerCount: 3, mode: PlayMode.Online);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var managerId = await UserIdAsync("manager");
        var beforeAction = await AuditCountAsync();
        var beforeTotal = await TotalAuditCountAsync();

        var res = await mgr.PatchAsJsonAsync(
            $"/api/operator/stations/{seeded.Id}/defaults",
            new { playerCount = 2, mode = "Offline" });

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(seeded.Id, body.GetProperty("id").GetString());
        Assert.Equal(2, body.GetProperty("defaultPlayerCount").GetInt32());
        Assert.Equal("Offline", body.GetProperty("mode").GetString());

        var stored = await ReadDefaultsAsync(seeded.Id);
        Assert.Equal(2, stored.PlayerCount);
        Assert.Equal(PlayMode.Offline, stored.Mode);
        Assert.Equal(beforeAction + 1, await AuditCountAsync());
        Assert.Equal(beforeTotal + 1, await TotalAuditCountAsync());

        var audit = await LatestAuditAsync();
        Assert.Equal(AuditAction, audit.Action);
        Assert.Equal(managerId, audit.ActorUserId);
        AssertExactDetails(audit.DetailsJson, seeded.Id, 3, "Online", 2, "Offline");
    }

    [Fact]
    public async Task owner_change_200_one_audit_owner_actor()
    {
        await ResetAsync();
        var seeded = await SeedStationAsync("PS5-OW", playerCount: 1, mode: PlayMode.Offline);
        var owner = await factory.CreateOperatorClientAsync("owner", "5678");
        var ownerId = await UserIdAsync("owner");
        var managerId = await UserIdAsync("manager");
        var beforeAction = await AuditCountAsync();

        var res = await owner.PatchAsJsonAsync(
            $"/api/operator/stations/{seeded.Id}/defaults",
            new { playerCount = 4, mode = "Online" });

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal(beforeAction + 1, await AuditCountAsync());
        var audit = await LatestAuditAsync();
        Assert.Equal(ownerId, audit.ActorUserId);
        Assert.NotEqual(managerId, audit.ActorUserId);
        Assert.NotNull(audit.ActorUserId);
        AssertExactDetails(audit.DetailsJson, seeded.Id, 1, "Offline", 4, "Online");
    }

    [Fact]
    public async Task manager_playercount_only_change_audits_once_mode_unchanged_in_details()
    {
        await ResetAsync();
        var seeded = await SeedStationAsync("PS5-PC", playerCount: 1, mode: PlayMode.Online);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var beforeAction = await AuditCountAsync();
        var beforeTotal = await TotalAuditCountAsync();

        var res = await mgr.PatchAsJsonAsync(
            $"/api/operator/stations/{seeded.Id}/defaults",
            new { playerCount = 3 });

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var stored = await ReadDefaultsAsync(seeded.Id);
        Assert.Equal(3, stored.PlayerCount);
        Assert.Equal(PlayMode.Online, stored.Mode);
        Assert.Equal(beforeAction + 1, await AuditCountAsync());
        Assert.Equal(beforeTotal + 1, await TotalAuditCountAsync());
        var audit = await LatestAuditAsync();
        AssertExactDetails(audit.DetailsJson, seeded.Id, 1, "Online", 3, "Online");
    }

    [Fact]
    public async Task manager_mode_only_change_audits_once()
    {
        await ResetAsync();
        var seeded = await SeedStationAsync("PS5-MD", playerCount: 2, mode: PlayMode.Offline);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var beforeAction = await AuditCountAsync();

        var res = await mgr.PatchAsJsonAsync(
            $"/api/operator/stations/{seeded.Id}/defaults",
            new { mode = "Online" });

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var stored = await ReadDefaultsAsync(seeded.Id);
        Assert.Equal(2, stored.PlayerCount);
        Assert.Equal(PlayMode.Online, stored.Mode);
        Assert.Equal(beforeAction + 1, await AuditCountAsync());
        var audit = await LatestAuditAsync();
        AssertExactDetails(audit.DetailsJson, seeded.Id, 2, "Offline", 2, "Online");
    }

    [Fact]
    public async Task manager_mode_change_with_invalid_playercount_9_ignored_after_playercount_equals_stored()
    {
        await ResetAsync();
        var seeded = await SeedStationAsync("PS5-M9", playerCount: 3, mode: PlayMode.Offline);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var beforeAction = await AuditCountAsync();

        var res = await mgr.PatchAsJsonAsync(
            $"/api/operator/stations/{seeded.Id}/defaults",
            new { playerCount = 9, mode = "Online" });

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var stored = await ReadDefaultsAsync(seeded.Id);
        Assert.Equal(3, stored.PlayerCount);
        Assert.Equal(PlayMode.Online, stored.Mode);
        Assert.Equal(beforeAction + 1, await AuditCountAsync());
        var audit = await LatestAuditAsync();
        AssertExactDetails(audit.DetailsJson, seeded.Id, 3, "Offline", 3, "Online");
        using var doc = JsonDocument.Parse(audit.DetailsJson);
        Assert.NotEqual(9, doc.RootElement.GetProperty("after").GetProperty("playerCount").GetInt32());
    }

    [Fact]
    public async Task manager_partial_one_field_equal_other_changes_one_audit()
    {
        await ResetAsync();
        var seeded = await SeedStationAsync("PS5-EQ", playerCount: 1, mode: PlayMode.Offline);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var beforeAction = await AuditCountAsync();

        var res = await mgr.PatchAsJsonAsync(
            $"/api/operator/stations/{seeded.Id}/defaults",
            new { playerCount = 1, mode = "Online" });

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal(beforeAction + 1, await AuditCountAsync());
        var audit = await LatestAuditAsync();
        AssertExactDetails(audit.DetailsJson, seeded.Id, 1, "Offline", 1, "Online");
    }

    [Fact]
    public async Task manager_playercount_4_boundary_and_lowercase_online_and_response_matches_stored()
    {
        await ResetAsync();
        var seeded = await SeedStationAsync("PS5-BD", playerCount: 1, mode: PlayMode.Offline);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");

        var res = await mgr.PatchAsync(
            $"/api/operator/stations/{seeded.Id}/defaults",
            Json("""{"playerCount":4,"mode":"online"}"""));

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        var stored = await ReadDefaultsAsync(seeded.Id);
        Assert.Equal(4, stored.PlayerCount);
        Assert.Equal(PlayMode.Online, stored.Mode);
        Assert.Equal(seeded.Id, body.GetProperty("id").GetString());
        Assert.Equal(stored.PlayerCount, body.GetProperty("defaultPlayerCount").GetInt32());
        Assert.Equal(stored.Mode.ToString(), body.GetProperty("mode").GetString());
    }

    [Fact]
    public async Task manager_lowercase_station_id_normalized_in_audit_stationId()
    {
        await ResetAsync();
        var seeded = await SeedStationAsync("PS5-XX", playerCount: 2, mode: PlayMode.Offline);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var beforeAction = await AuditCountAsync();

        var res = await mgr.PatchAsJsonAsync(
            "/api/operator/stations/ps5-xx/defaults",
            new { playerCount = 3, mode = "Online" });

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal(beforeAction + 1, await AuditCountAsync());
        var audit = await LatestAuditAsync();
        using var doc = JsonDocument.Parse(audit.DetailsJson);
        Assert.Equal("PS5-XX", doc.RootElement.GetProperty("stationId").GetString());
        AssertExactDetails(audit.DetailsJson, "PS5-XX", 2, "Offline", 3, "Online");
    }

    // --- AC-4: no-op variants ---

    [Fact]
    public async Task manager_same_values_noop_zero_audit()
    {
        await ResetAsync();
        var seeded = await SeedStationAsync("PS5-NO1", playerCount: 2, mode: PlayMode.Online);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var beforeAction = await AuditCountAsync();
        var beforeTotal = await TotalAuditCountAsync();

        var res = await mgr.PatchAsJsonAsync(
            $"/api/operator/stations/{seeded.Id}/defaults",
            new { playerCount = 2, mode = "Online" });

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, body.GetProperty("defaultPlayerCount").GetInt32());
        Assert.Equal("Online", body.GetProperty("mode").GetString());
        Assert.Equal(beforeAction, await AuditCountAsync());
        Assert.Equal(beforeTotal, await TotalAuditCountAsync());
    }

    [Fact]
    public async Task manager_empty_body_noop_zero_audit()
    {
        await ResetAsync();
        var seeded = await SeedStationAsync("PS5-NO2", playerCount: 3, mode: PlayMode.Online);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var beforeAction = await AuditCountAsync();

        var res = await mgr.PatchAsync(
            $"/api/operator/stations/{seeded.Id}/defaults",
            Json("{}"));

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var stored = await ReadDefaultsAsync(seeded.Id);
        Assert.Equal(3, stored.PlayerCount);
        Assert.Equal(PlayMode.Online, stored.Mode);
        Assert.Equal(beforeAction, await AuditCountAsync());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public async Task manager_only_invalid_playercount_noop_zero_audit(int pc)
    {
        await ResetAsync();
        var seeded = await SeedStationAsync($"PS5-IV{pc}", playerCount: 2, mode: PlayMode.Offline);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var beforeAction = await AuditCountAsync();

        var res = await mgr.PatchAsync(
            $"/api/operator/stations/{seeded.Id}/defaults",
            Json($$"""{"playerCount":{{pc}},"mode":"bogus"}"""));

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var stored = await ReadDefaultsAsync(seeded.Id);
        Assert.Equal(2, stored.PlayerCount);
        Assert.Equal(PlayMode.Offline, stored.Mode);
        Assert.Equal(beforeAction, await AuditCountAsync());
    }

    [Fact]
    public async Task manager_one_field_equal_other_omitted_noop_zero_audit()
    {
        await ResetAsync();
        var seeded = await SeedStationAsync("PS5-NO3", playerCount: 2, mode: PlayMode.Online);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var beforeAction = await AuditCountAsync();

        var res = await mgr.PatchAsJsonAsync(
            $"/api/operator/stations/{seeded.Id}/defaults",
            new { playerCount = 2 });

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal(beforeAction, await AuditCountAsync());
        var stored = await ReadDefaultsAsync(seeded.Id);
        Assert.Equal(2, stored.PlayerCount);
        Assert.Equal(PlayMode.Online, stored.Mode);
    }

    // --- 404 / 401 ---

    [Fact]
    public async Task manager_unknown_station_404_not_found_zero_audit()
    {
        await ResetAsync();
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var beforeAction = await AuditCountAsync();

        var res = await mgr.PatchAsJsonAsync(
            "/api/operator/stations/NO-SUCH/defaults",
            new { playerCount = 2, mode = "Online" });

        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("not_found", body.GetProperty("code").GetString());
        Assert.Equal(beforeAction, await AuditCountAsync());
    }

    [Fact]
    public async Task owner_unknown_station_404_not_found_zero_audit()
    {
        await ResetAsync();
        var owner = await factory.CreateOperatorClientAsync("owner", "5678");
        var beforeAction = await AuditCountAsync();

        var res = await owner.PatchAsJsonAsync(
            "/api/operator/stations/NO-OWN/defaults",
            new { playerCount = 2 });

        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("not_found", body.GetProperty("code").GetString());
        Assert.Equal(beforeAction, await AuditCountAsync());
    }

    [Fact]
    public async Task anonymous_returns_401_plain_text_zero_audit()
    {
        await ResetAsync();
        var seeded = await SeedStationAsync("PS5-AN", playerCount: 1, mode: PlayMode.Offline);
        var anon = factory.CreateClient();
        var beforeAction = await AuditCountAsync();

        var res = await anon.PatchAsJsonAsync(
            $"/api/operator/stations/{seeded.Id}/defaults",
            new { playerCount = 2, mode = "Online" });

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        var text = await res.Content.ReadAsStringAsync();
        Assert.Equal("Operator login required.", text);
        var stored = await ReadDefaultsAsync(seeded.Id);
        Assert.Equal(1, stored.PlayerCount);
        Assert.Equal(PlayMode.Offline, stored.Mode);
        Assert.Equal(beforeAction, await AuditCountAsync());
    }
}
