using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GameClub.Server.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace GameClub.Server.Tests;

/// <summary>
/// Issue #10 / 047-create-user-validation — HTTP + Postgres behavioural tests.
/// ADJ-1 deterministic 23505 race; ADJ-3 exact Persian message; ADJ-4 stored trim.
/// </summary>
[Collection("server")]
public sealed class CreateUserValidationTests(GameClubWebApplicationFactory factory)
{
    private const string GoodPin = "2468";

    internal const string InvalidRoleMessage =
        "نقش کاربر درست نیست. یکی از نقش‌های مالک، مدیر یا اپراتور را انتخاب کنید.";

    internal const string DuplicateUsernameMessage =
        "این نام کاربری قبلاً ثبت شده است. نام کاربری دیگری انتخاب کنید.";

    [Fact]
    public async Task ac1_bogus_role_returns_400_invalid_role_with_persian_message()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = Unique("bogus");

        var res = await manager.PostAsJsonAsync(
            "/api/operator/users",
            new { username, pin = GoodPin, role = "bogus" });

        Assert.True(
            res.StatusCode == HttpStatusCode.BadRequest,
            $"AC-1 RED: expected 400 for role=bogus, got {(int)res.StatusCode} {res.StatusCode}");
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("invalid_role", body.GetProperty("code").GetString());
        Assert.Equal(InvalidRoleMessage, body.GetProperty("message").GetString());
        await AssertNoUserAsync(username);
        await AssertNoUserCreateAuditAsync(username);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ac2_null_empty_whitespace_role_returns_400_invalid_role(string? role)
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = Unique("emptyr");

        HttpResponseMessage res;
        if (role is null)
        {
            using var content = new StringContent(
                $$"""{"username":"{{username}}","pin":"{{GoodPin}}","role":null}""",
                System.Text.Encoding.UTF8,
                "application/json");
            res = await manager.PostAsync("/api/operator/users", content);
        }
        else
        {
            res = await manager.PostAsJsonAsync(
                "/api/operator/users",
                new { username, pin = GoodPin, role });
        }

        Assert.True(
            res.StatusCode == HttpStatusCode.BadRequest,
            $"AC-2 RED: expected 400 for role={role ?? "<null>"}, got {(int)res.StatusCode}");
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("invalid_role", body.GetProperty("code").GetString());
        await AssertNoUserAsync(username);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("1")]
    [InlineData("2")]
    [InlineData("+1")]
    [InlineData(" 1 ")]
    [InlineData("02")]
    [InlineData("3")]
    [InlineData("-1")]
    [InlineData("999")]
    public async Task ac3_numeric_role_returns_400_invalid_role(string role)
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = Unique("num");

        var res = await manager.PostAsJsonAsync(
            "/api/operator/users",
            new { username, pin = GoodPin, role });

        Assert.True(
            res.StatusCode == HttpStatusCode.BadRequest,
            $"AC-3 RED: expected 400 for numeric role={role}, got {(int)res.StatusCode} (must never be 201)");
        Assert.NotEqual(HttpStatusCode.Created, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("invalid_role", body.GetProperty("code").GetString());
        await AssertNoUserAsync(username);
    }

    [Theory]
    [InlineData("Owner,Manager")]
    [InlineData("Operator,Owner")]
    public async Task ac4_comma_list_role_returns_400_invalid_role(string role)
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = Unique("comma");

        var res = await manager.PostAsJsonAsync(
            "/api/operator/users",
            new { username, pin = GoodPin, role });

        Assert.True(
            res.StatusCode == HttpStatusCode.BadRequest,
            $"AC-4 RED: expected 400 for comma role={role}, got {(int)res.StatusCode}");
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("invalid_role", body.GetProperty("code").GetString());
        await AssertNoUserAsync(username);
    }

    [Theory]
    [InlineData("Owner", "Owner")]
    [InlineData("Manager", "Manager")]
    [InlineData("Operator", "Operator")]
    [InlineData("owner", "Owner")]
    [InlineData("MANAGER", "Manager")]
    [InlineData(" Operator ", "Operator")]
    public async Task ac5_valid_role_returns_201_canonical(string role, string canonical)
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = Unique("ok");

        var res = await manager.PostAsJsonAsync(
            "/api/operator/users",
            new { username, pin = GoodPin, role });

        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(username, body.GetProperty("username").GetString());
        Assert.Equal(canonical, body.GetProperty("role").GetString());
        Assert.True(body.TryGetProperty("id", out _));

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = await db.OperatorUsers.AsNoTracking().SingleAsync(u => u.Username == username);
        Assert.Equal(canonical, row.Role.ToString());
    }

    [Fact]
    public async Task ac6_duplicate_username_returns_409_with_persian_message()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = Unique("dup");
        (await manager.PostAsJsonAsync(
            "/api/operator/users",
            new { username, pin = GoodPin, role = "Operator" })).EnsureSuccessStatusCode();

        var res = await manager.PostAsJsonAsync(
            "/api/operator/users",
            new { username, pin = GoodPin, role = "Operator" });

        Assert.True(
            res.StatusCode == HttpStatusCode.Conflict,
            $"AC-6 RED: expected 409 for duplicate username, got {(int)res.StatusCode} {res.StatusCode}");
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("duplicate_username", body.GetProperty("code").GetString());
        Assert.Equal(DuplicateUsernameMessage, body.GetProperty("message").GetString());

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.OperatorUsers.CountAsync(u => u.Username == username));
    }

    [Fact]
    public async Task ac7_duplicate_after_trim_returns_409()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        const string stored = "ali";
        (await manager.PostAsJsonAsync(
            "/api/operator/users",
            new { username = stored, pin = GoodPin, role = "Operator" })).EnsureSuccessStatusCode();

        var res = await manager.PostAsJsonAsync(
            "/api/operator/users",
            new { username = "  ali  ", pin = GoodPin, role = "Manager" });

        Assert.True(
            res.StatusCode == HttpStatusCode.Conflict,
            $"AC-7 RED: expected 409 for trimmed duplicate, got {(int)res.StatusCode}");
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("duplicate_username", body.GetProperty("code").GetString());
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.OperatorUsers.CountAsync(u => u.Username == stored));
    }

    [Fact]
    public async Task ac8_concurrent_creates_one_201_rest_409()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = Unique("race");

        var tasks = Enumerable.Range(0, 4)
            .Select(_ => manager.PostAsJsonAsync(
                "/api/operator/users",
                new { username, pin = GoodPin, role = "Operator" }))
            .ToArray();
        var results = await Task.WhenAll(tasks);
        var statuses = results.Select(r => r.StatusCode).OrderBy(s => (int)s).ToArray();

        Assert.DoesNotContain(HttpStatusCode.InternalServerError, statuses);
        Assert.Equal(1, statuses.Count(s => s == HttpStatusCode.Created));
        Assert.Equal(3, statuses.Count(s => s == HttpStatusCode.Conflict));

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.OperatorUsers.CountAsync(u => u.Username == username));
    }

    /// <summary>
    /// ADJ-1: force unique-index wait after pre-check by holding an uncommitted INSERT.
    /// </summary>
    [Fact]
    public async Task adj1_uncommitted_holder_forces_23505_path_to_409_duplicate_username()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = Unique("adj1");
        var holderId = Guid.NewGuid();

        await using var holder = new NpgsqlConnection(factory.ConnectionString);
        await holder.OpenAsync();
        await using var tx = await holder.BeginTransactionAsync();
        try
        {
            await using (var insert = new NpgsqlCommand(
                             """
                             INSERT INTO operator_users ("Id", "Username", "PinHash", "Role", "IsActive")
                             VALUES (@id, @u, @p, @r, TRUE)
                             """,
                             holder,
                             (NpgsqlTransaction)tx))
            {
                insert.Parameters.AddWithValue("id", holderId);
                insert.Parameters.AddWithValue("u", username);
                insert.Parameters.AddWithValue("p", "holder-pin-hash");
                insert.Parameters.AddWithValue("r", "Operator");
                await insert.ExecuteNonQueryAsync();
            }

            var postTask = manager.PostAsJsonAsync(
                "/api/operator/users",
                new { username, pin = GoodPin, role = "Operator" });

            await WaitUntilLockWaitingOnOperatorUsersAsync(factory.ConnectionString);

            await tx.CommitAsync();

            var res = await postTask;
            Assert.True(
                res.StatusCode == HttpStatusCode.Conflict,
                $"ADJ-1 RED: expected 409 from 23505 catch, got {(int)res.StatusCode} {res.StatusCode}");
            var body = await res.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("duplicate_username", body.GetProperty("code").GetString());
            Assert.Equal(DuplicateUsernameMessage, body.GetProperty("message").GetString());

            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(1, await db.OperatorUsers.CountAsync(u => u.Username == username));
            Assert.Equal(holderId, await db.OperatorUsers.Where(u => u.Username == username).Select(u => u.Id).SingleAsync());
            var createAudits = await db.AuditLog.AsNoTracking()
                .Where(a => a.Action == "operator.user_create")
                .Select(a => a.DetailsJson)
                .ToListAsync();
            Assert.DoesNotContain(createAudits, json => json.Contains(username, StringComparison.Ordinal));
        }
        finally
        {
            try
            {
                await tx.RollbackAsync();
            }
            catch
            {
                // committed or disposed
            }
        }
    }

    [Fact]
    public async Task ac9_case_sensitive_username_allows_ali_then_Ali()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        (await manager.PostAsJsonAsync(
            "/api/operator/users",
            new { username = "ali", pin = GoodPin, role = "Operator" })).EnsureSuccessStatusCode();

        var res = await manager.PostAsJsonAsync(
            "/api/operator/users",
            new { username = "Ali", pin = GoodPin, role = "Operator" });

        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(2, await db.OperatorUsers.CountAsync(u => u.Username == "ali" || u.Username == "Ali"));
    }

    [Fact]
    public async Task ac10_empty_pin_returns_400_invalid_user()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = Unique("nopin");

        var res = await manager.PostAsJsonAsync(
            "/api/operator/users",
            new { username, pin = "  ", role = "Operator" });

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("invalid_user", body.GetProperty("code").GetString());
        await AssertNoUserAsync(username);
    }

    [Fact]
    public async Task adj4_stored_username_is_trimmed_in_response_db_and_list()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var id = Guid.NewGuid().ToString("N")[..8];
        var raw = $"  trim-{id}  ";
        var trimmed = $"trim-{id}";

        var res = await manager.PostAsJsonAsync(
            "/api/operator/users",
            new { username = raw, pin = GoodPin, role = "Operator" });

        Assert.True(
            res.StatusCode == HttpStatusCode.Created,
            $"ADJ-4: expected 201 for padded username, got {(int)res.StatusCode}");
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(trimmed, body.GetProperty("username").GetString());

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.True(
                await db.OperatorUsers.AnyAsync(u => u.Username == trimmed),
                $"ADJ-4 RED: DB must store trimmed '{trimmed}'");
            Assert.False(await db.OperatorUsers.AnyAsync(u => u.Username == raw));
        }

        var list = await manager.GetFromJsonAsync<JsonElement[]>("/api/operator/users");
        Assert.Contains(list!, u => u.GetProperty("username").GetString() == trimmed);
        Assert.DoesNotContain(list!, u => u.GetProperty("username").GetString() == raw);
    }

    [Fact]
    public async Task ac11_anonymous_returns_401_plain_text()
    {
        await S3TestHelpers.ResetAsync(factory);
        var res = await factory.CreateClient().PostAsJsonAsync(
            "/api/operator/users",
            new { username = Unique("anon"), pin = GoodPin, role = "bogus" });
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        Assert.Equal("Operator login required.", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ac11_operator_bogus_role_returns_403_forbidden_not_400()
    {
        await S3TestHelpers.ResetAsync(factory);
        var username = Unique("opbog");
        var op = await factory.CreateOperatorClientAsync();

        var res = await op.PostAsJsonAsync(
            "/api/operator/users",
            new { username, pin = GoodPin, role = "bogus" });

        Assert.True(
            res.StatusCode == HttpStatusCode.Forbidden,
            $"AC-11 RED: Operator+bogus must be 403 (auth before parse), got {(int)res.StatusCode}");
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("forbidden", body.GetProperty("code").GetString());
        await AssertNoUserAsync(username);
    }

    [Fact]
    public async Task ac11_operator_duplicate_username_returns_403_forbidden()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = Unique("opdup");
        (await manager.PostAsJsonAsync(
            "/api/operator/users",
            new { username, pin = GoodPin, role = "Operator" })).EnsureSuccessStatusCode();

        var op = await factory.CreateOperatorClientAsync();
        var res = await op.PostAsJsonAsync(
            "/api/operator/users",
            new { username, pin = GoodPin, role = "Operator" });

        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("forbidden", body.GetProperty("code").GetString());
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.OperatorUsers.CountAsync(u => u.Username == username));
    }

    private async Task AssertNoUserAsync(string username)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await db.OperatorUsers.AnyAsync(u => u.Username == username));
    }

    private async Task AssertNoUserCreateAuditAsync(string username)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var createAudits = await db.AuditLog.AsNoTracking()
            .Where(a => a.Action == "operator.user_create")
            .Select(a => a.DetailsJson)
            .ToListAsync();
        Assert.DoesNotContain(createAudits, json => json.Contains(username, StringComparison.Ordinal));
    }

    private static string Unique(string prefix)
        => $"{prefix}-{Guid.NewGuid():N}"[..Math.Min(16, prefix.Length + 1 + 12)];

    private static async Task WaitUntilLockWaitingOnOperatorUsersAsync(string connectionString)
    {
        var dbName = new NpgsqlConnectionStringBuilder(connectionString).Database
                     ?? throw new InvalidOperationException("missing database name");
        var deadline = DateTime.UtcNow.AddSeconds(20);
        while (DateTime.UtcNow < deadline)
        {
            await using var probe = new NpgsqlConnection(connectionString);
            await probe.OpenAsync();
            await using var cmd = new NpgsqlCommand(
                """
                SELECT COUNT(*)::int
                FROM pg_stat_activity
                WHERE datname = @db
                  AND wait_event_type = 'Lock'
                  AND query ILIKE '%operator_users%'
                """,
                probe);
            cmd.Parameters.AddWithValue("db", dbName);
            var count = (int)(await cmd.ExecuteScalarAsync() ?? 0);
            if (count > 0)
            {
                return;
            }

            await Task.Delay(25);
        }

        Assert.Fail(
            "ADJ-1: timed out waiting for pg_stat_activity Lock wait on operator_users (HTTP create never blocked on unique index)");
    }

    [Fact]
    public async Task create_user_rejects_weak_pin_with_pin_weak_code()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = Unique("weakpin");

        var res = await manager.PostAsJsonAsync(
            "/api/operator/users",
            new { username, pin = "1234", role = "Operator" });

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("pin_weak", body.GetProperty("code").GetString());
        await AssertNoUserAsync(username);
    }

    [Fact]
    public async Task create_user_accepts_alphanumeric_pin()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = Unique("alnum");

        var res = await manager.PostAsJsonAsync(
            "/api/operator/users",
            new { username, pin = "aBc9", role = "Operator" });

        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
    }
}
