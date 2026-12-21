using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GameClub.Server.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

/// <summary>
/// AC-1..AC-5, AC-7 Create arm (ADJ-2), AC-3/AC-4 — real HTTP/DB killers for
/// RequireManager on GET /api/operator/users. Reuses shared "server" collection
/// factory (ADJ-3 / gameclub_test_ prefix). Zero factory edits.
/// </summary>
[Collection("server")]
public sealed class OperatorUsersListRequireManagerTests(GameClubWebApplicationFactory factory)
{
    private const string GoodPin = "2468";

    [Fact]
    public async Task ac1_operator_get_users_returns_403_forbidden()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var seeded = await CreateUserAsync(manager, $"opdeny-{Guid.NewGuid():N}"[..16]);

        var op = await factory.CreateOperatorClientAsync();
        var res = await op.GetAsync("/api/operator/users");

        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("forbidden", body.GetProperty("code").GetString());
        Assert.Contains(seeded, await manager.GetStringAsync("/api/operator/users"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ac2_operator_403_body_leaks_no_user_directory()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var seeded = await CreateUserAsync(manager, $"noleak-{Guid.NewGuid():N}"[..16]);
        await LockUserAsync(factory.CreateClient(), seeded);

        var op = await factory.CreateOperatorClientAsync();
        var res = await op.GetAsync("/api/operator/users");
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        var raw = await res.Content.ReadAsStringAsync();

        Assert.DoesNotContain(seeded, raw, StringComparison.Ordinal);
        Assert.DoesNotContain("isLocked", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("lockedUntilUtc", raw, StringComparison.Ordinal);
        using var doc = JsonDocument.Parse(raw);
        Assert.Equal(JsonValueKind.Object, doc.RootElement.ValueKind);
        Assert.False(doc.RootElement.ValueKind == JsonValueKind.Array);
        Assert.Equal("forbidden", doc.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task ac3_manager_get_users_returns_200_with_lock_state()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager, $"mgrlist-{Guid.NewGuid():N}"[..16]);
        await LockUserAsync(factory.CreateClient(), username);

        var list = await manager.GetFromJsonAsync<JsonElement[]>("/api/operator/users");
        var row = Assert.Single(list!, u => u.GetProperty("username").GetString() == username);
        Assert.True(row.TryGetProperty("id", out _));
        Assert.Equal("Operator", row.GetProperty("role").GetString());
        Assert.True(row.GetProperty("isLocked").GetBoolean());
        Assert.False(string.IsNullOrWhiteSpace(row.GetProperty("lockedUntilUtc").GetString()));
    }

    [Fact]
    public async Task ac4_owner_get_users_returns_200()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager, $"ownlist-{Guid.NewGuid():N}"[..16]);
        var owner = await factory.CreateOperatorClientAsync("owner", "5678");

        var list = await owner.GetFromJsonAsync<JsonElement[]>("/api/operator/users");
        Assert.Contains(list!, u => u.GetProperty("username").GetString() == username);
    }

    [Fact]
    public async Task ac5_anonymous_get_users_returns_401_plain_text()
    {
        await S3TestHelpers.ResetAsync(factory);
        var res = await factory.CreateClient().GetAsync("/api/operator/users");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        var raw = await res.Content.ReadAsStringAsync();
        Assert.Equal("Operator login required.", raw);
    }

    [Fact]
    public async Task adj2_operator_post_create_user_returns_403_and_user_not_created()
    {
        await S3TestHelpers.ResetAsync(factory);
        var username = $"opcreate-{Guid.NewGuid():N}"[..16];
        var op = await factory.CreateOperatorClientAsync();

        var res = await op.PostAsJsonAsync("/api/operator/users", new { username, pin = GoodPin, role = "Operator" });
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("forbidden", body.GetProperty("code").GetString());

        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var list = await manager.GetFromJsonAsync<JsonElement[]>("/api/operator/users");
        Assert.DoesNotContain(list!, u => u.GetProperty("username").GetString() == username);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await db.OperatorUsers.AnyAsync(u => u.Username == username));
    }

    [Fact]
    public async Task ac7_operator_unlock_still_returns_403_forbidden()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager, $"opunl-{Guid.NewGuid():N}"[..16]);
        Guid userId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            userId = await db.OperatorUsers.Where(u => u.Username == username).Select(u => u.Id).SingleAsync();
        }

        await LockUserAsync(factory.CreateClient(), username);
        var op = await factory.CreateOperatorClientAsync();
        var res = await op.PostAsync($"/api/operator/users/{userId}/unlock", null);
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        Assert.Equal("forbidden", (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }

    private static async Task<string> CreateUserAsync(HttpClient manager, string username)
    {
        var res = await manager.PostAsJsonAsync("/api/operator/users", new { username, pin = GoodPin, role = "Operator" });
        res.EnsureSuccessStatusCode();
        return username;
    }

    private static async Task LockUserAsync(HttpClient client, string username)
    {
        for (var i = 0; i < 4; i++)
        {
            await client.PostAsJsonAsync("/api/operator/auth/login", new { username, pin = "0000" });
        }

        await client.PostAsJsonAsync("/api/operator/auth/login", new { username, pin = "0000" });
    }
}
