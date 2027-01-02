using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GameClub.Server;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Operator;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Microsoft.Extensions.Logging;

namespace GameClub.Server.Tests;

/// <summary>065 change-password — T-API-1..16, T-MIG hooks, CSRF matrix (F-1).</summary>
[Collection("server")]
public sealed class ChangeMyPasswordApiTests(GameClubWebApplicationFactory factory)
{
    private const string ChangePath = "/api/operator/auth/change-password";
    private const string PreviousMigration = "20261223235021_057FirstRunSetupAndCleanInstaller";

    [Fact]
    public async Task T_API_1_manager_change_returns_204_and_new_pin_logs_in()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var res = await PostChangePasswordAsync(mgr, "1234", "4321");
        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
        Assert.True(res.Headers.CacheControl?.NoStore == true);
        var fresh = factory.CreateClient();
        var login = await fresh.PostAsJsonAsync("/api/operator/auth/login", new { username = "manager", pin = "4321" });
        login.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task T_API_2_wrong_current_returns_400_current_pin_invalid_session_stays_valid()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var bad = await PostChangePasswordAsync(mgr, "0000", "4321");
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        var body = await bad.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("current_pin_invalid", body.GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.OK, (await mgr.GetAsync("/api/operator/grid")).StatusCode);
    }

    [Fact]
    public async Task T_API_3_operator_forbidden_pin_unchanged_session_ok()
    {
        await S3TestHelpers.ResetAsync(factory);
        var hashBefore = await PinHashAsync("operator");
        var op = await factory.CreateOperatorClientAsync();
        var res = await PostChangePasswordAsync(op, "1111", "2222");
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("forbidden", body.GetProperty("code").GetString());
        Assert.Equal(hashBefore, await PinHashAsync("operator"));
        Assert.Equal(HttpStatusCode.OK, (await op.GetAsync("/api/operator/grid")).StatusCode);
    }

    [Fact]
    public async Task T_API_4_no_cookie_returns_401()
    {
        await S3TestHelpers.ResetAsync(factory);
        var anon = factory.CreateClient();
        var res = await PostChangePasswordAsync(anon, "1234", "4321");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task T_API_5a_pin_too_long_returns_pin_too_long_message()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var longPin = new string('a', 33);
        var res = await PostChangePasswordAsync(mgr, "1234", longPin);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("pin_too_long", body.GetProperty("code").GetString());
        Assert.Equal("newPin", body.GetProperty("field").GetString());
        Assert.Equal("رمز جدید نباید بیشتر از ۳۲ نویسه باشد.", body.GetProperty("message").GetString());
    }

    [Fact]
    public async Task T_API_5b_pin_invalid_chars_returns_pin_invalid_chars_message()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var res = await PostChangePasswordAsync(mgr, "1234", "ab 12");
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("pin_invalid_chars", body.GetProperty("code").GetString());
        Assert.Equal("newPin", body.GetProperty("field").GetString());
        Assert.Equal(
            "رمز جدید فقط می‌تواند شامل حروف انگلیسی و اعداد باشد. حرف فارسی، فاصله و علامت‌ها مجاز نیستند.",
            body.GetProperty("message").GetString());
    }

    [Fact]
    public async Task T_API_5b2_invalid_chars_before_length_len3_returns_pin_invalid_chars_not_too_short()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var res = await PostChangePasswordAsync(mgr, "1234", "1@3");
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("pin_invalid_chars", body.GetProperty("code").GetString());
        Assert.Equal("newPin", body.GetProperty("field").GetString());
    }

    [Fact]
    public async Task T_API_5c_pin_too_short_len3_returns_pin_too_short_message()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var res = await PostChangePasswordAsync(mgr, "1234", "859");
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("pin_too_short", body.GetProperty("code").GetString());
        Assert.Equal("newPin", body.GetProperty("field").GetString());
        Assert.Equal("رمز جدید باید دست‌کم ۴ نویسه باشد.", body.GetProperty("message").GetString());
    }

    [Fact]
    public async Task T_API_5d_pin_len4_boundary_accepted()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var res = await PostChangePasswordAsync(mgr, "1234", "b7k9");
        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
    }

    [Fact]
    public async Task T_API_5e_pin_len32_boundary_accepted()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var pin32 = "a1b2c3d4e5f6g7h8i9j0k1l2m3n4o5p6";
        Assert.Equal(32, pin32.Length);
        var res = await PostChangePasswordAsync(mgr, "1234", pin32);
        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
    }

    [Fact]
    public async Task T_API_5_weak_new_pin_returns_400_with_new_pin_field()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var res = await PostChangePasswordAsync(mgr, "1234", "1111");
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("newPin", body.GetProperty("field").GetString());
    }

    [Fact]
    public async Task T_API_6_persian_digit_current_pin_verifies()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var res = await PostChangePasswordAsync(mgr, "۱۲۳۴", "4321");
        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
    }

    [Fact]
    public async Task T_API_7_other_session_revoked_current_stays_valid()
    {
        await S3TestHelpers.ResetAsync(factory);
        var clientA = await factory.CreateOperatorClientAsync("manager", "1234");
        var clientB = await factory.CreateOperatorClientAsync("manager", "1234");
        var change = await PostChangePasswordAsync(clientA, "1234", "5678");
        change.EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await clientB.GetAsync("/api/operator/grid")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await clientA.GetAsync("/api/operator/grid")).StatusCode);
    }

    [Fact]
    public async Task T_API_8a_account_lock_after_five_wrong_current_on_change_password()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateTrackedUserAsync(mgr, "cp8a");
        var client = factory.CreateClient();
        await LoginClientAsync(client, username, "2468");
        for (var i = 0; i < 4; i++)
        {
            await AssertChangePasswordFieldErrorAsync(await PostChangePasswordAsync(client, "0000", "9999"), "current_pin_invalid");
        }

        await AssertPasswordChangeLockedAsync(await PostChangePasswordAsync(client, "0000", "9999"));
        var locked = await PostChangePasswordAsync(client, "2468", "9998");
        await AssertPasswordChangeLockedAsync(locked);
    }

    [Fact]
    public async Task T_API_8b_login_locked_after_change_password_account_lock()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateTrackedUserAsync(mgr, "cp8b");
        var client = factory.CreateClient();
        await LoginClientAsync(client, username, "2468");
        for (var i = 0; i < 5; i++)
        {
            await PostChangePasswordAsync(client, "0000", "9999");
        }

        var login = await factory.CreateClient().PostAsJsonAsync("/api/operator/auth/login", new { username, pin = "2468" });
        Assert.Equal(HttpStatusCode.TooManyRequests, login.StatusCode);
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("login_locked", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task T_API_8c_login_lock_blocks_change_password_even_with_correct_current()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateTrackedUserAsync(mgr, "cp8c");
        var client = factory.CreateClient();
        await LoginClientAsync(client, username, "2468");
        using var attempts = factory.CreateClient();
        for (var i = 0; i < 5; i++)
        {
            await attempts.PostAsJsonAsync("/api/operator/auth/login", new { username, pin = "0000" });
        }

        await AssertPasswordChangeLockedAsync(await PostChangePasswordAsync(client, "2468", "9997"));
        // A wrong PIN must also return the lock response before verification.
        await AssertPasswordChangeLockedAsync(await PostChangePasswordAsync(client, "0000", "9997"));
    }

    [Fact]
    public async Task T_API_8d_after_lock_expires_success_clears_counter()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateTrackedUserAsync(mgr, "cp8d");
        var client = factory.CreateClient();
        await LoginClientAsync(client, username, "2468");
        var t0 = factory.Clock.UtcNow;
        for (var i = 0; i < 5; i++)
        {
            factory.Clock.SetUtc(t0.AddSeconds(i));
            await PostChangePasswordAsync(client, "0000", "9999");
        }

        factory.Clock.SetUtc(t0.AddMinutes(LoginAttemptTracker.LockMinutes + 1));
        var ok = await PostChangePasswordAsync(client, "2468", "8591");
        Assert.Equal(HttpStatusCode.NoContent, ok.StatusCode);
    }

    [Fact]
    public async Task T_API_9_manager_patch_self_forbidden_patch_other_ok()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var selfId = await UserIdAsync("manager");
        var other = await CreateTrackedUserAsync(mgr, "patch-other");
        var otherId = await UserIdByNameAsync(other);
        Assert.Equal(HttpStatusCode.Forbidden, (await mgr.PatchAsJsonAsync($"/api/operator/users/{selfId}/pin", new { pin = "2468" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await mgr.PatchAsJsonAsync($"/api/operator/users/{otherId}/pin", new { pin = "2468" })).StatusCode);
    }

    [Fact]
    public async Task T_API_9b_owner_change_password_ok_patch_self_forbidden()
    {
        await S3TestHelpers.ResetAsync(factory);
        var owner = await factory.CreateOperatorClientAsync("owner", "5678");
        Assert.Equal(HttpStatusCode.NoContent, (await PostChangePasswordAsync(owner, "5678", "6789")).StatusCode);
        var selfId = await UserIdAsync("owner");
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PatchAsJsonAsync($"/api/operator/users/{selfId}/pin", new { pin = "2468" })).StatusCode);
    }

    [Fact]
    public async Task T_API_10_extra_user_id_field_ignored()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var other = Guid.NewGuid();
        var res = await mgr.PostAsJsonAsync(ChangePath, new { currentPin = "1234", newPin = "4321", userId = other });
        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
        var loginOther = await factory.CreateClient().PostAsJsonAsync("/api/operator/auth/login", new { username = "operator", pin = "1111" });
        loginOther.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task T_API_11_restart_preserves_auth_epoch_and_revokes_old_sessions()
    {
        await S3TestHelpers.ResetAsync(factory);
        var connectionString = factory.ConnectionString;
        using var clientA = factory.CreateClient();
        using var clientB = factory.CreateClient();
        await LoginClientAsync(clientA, "manager", "1234");
        var oldSession = await clientB.PostAsJsonAsync("/api/operator/auth/login", new { username = "manager", pin = "1234" });
        oldSession.EnsureSuccessStatusCode();
        var newSession = await PostChangePasswordAsync(clientA, "1234", "7890");
        newSession.EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await clientB.GetAsync("/api/operator/grid")).StatusCode);

        await using var restarted = new GameClubWebApplicationFactory
        {
            PreserveDatabaseOnBootstrap = true,
            ConnectionStringOverride = connectionString,
        };
        restarted.Clock.SetUtc(factory.Clock.UtcNow);
        Assert.Equal(HttpStatusCode.Unauthorized, (await ReliveClient(oldSession, restarted).GetAsync("/api/operator/grid")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ReliveClient(newSession, restarted).GetAsync("/api/operator/grid")).StatusCode);
        using var scope = restarted.Services.CreateScope();
        var user = await scope.ServiceProvider.GetRequiredService<AppDbContext>().OperatorUsers.SingleAsync(u => u.Username == "manager");
        Assert.Equal(1, user.AuthEpoch);
    }

    [Fact]
    public async Task T_API_12_legacy_four_part_cookie_works_until_epoch_bump()
    {
        await S3TestHelpers.ResetAsync(factory);
        var userId = await UserIdAsync("manager");
        var secret = OperatorAuthService.ResolveSessionSecret(factory.Services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>());
        var now = factory.Clock.UtcNow;
        var legacy = OperatorAuthService.CreateLegacySessionToken(userId, secret, now, TimeSpan.FromHours(12), Guid.NewGuid());
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("Cookie", $"{OperatorSessionMiddleware.CookieName}={legacy}");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/operator/grid")).StatusCode);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        (await PostChangePasswordAsync(mgr, "1234", "1357")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/operator/grid")).StatusCode);
    }

    [Fact]
    public async Task T_API_13_csrf_cross_site_rejects_forbidden_pin_unchanged()
    {
        await S3TestHelpers.ResetAsync(factory);
        var hashBefore = await PinHashAsync("manager");
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var res = await PostChangePasswordAsync(
            mgr,
            "1234",
            "4321",
            h =>
            {
                h.Headers.TryAddWithoutValidation("Origin", "https://evil.example");
                h.Headers.TryAddWithoutValidation("Sec-Fetch-Site", "cross-site");
            });
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        Assert.Equal("forbidden", (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        Assert.Equal(hashBefore, await PinHashAsync("manager"));
    }

    [Fact]
    public async Task T_API_13_allow_same_origin_origin_header()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var origin = OriginFor(mgr);
        var res = await PostChangePasswordAsync(
            mgr,
            "1234",
            "4321",
            h =>
            {
                h.Headers.TryAddWithoutValidation("Origin", origin);
                h.Headers.TryAddWithoutValidation("Sec-Fetch-Site", "same-origin");
            });
        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
    }

    [Fact]
    public async Task T_API_13_allow_sec_fetch_site_none()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var res = await PostChangePasswordAsync(
            mgr,
            "1234",
            "4321",
            h => h.Headers.TryAddWithoutValidation("Sec-Fetch-Site", "none"));
        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
    }

    [Fact]
    public async Task T_API_13_allow_same_site_matching_origin()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var origin = OriginFor(mgr);
        var res = await PostChangePasswordAsync(
            mgr,
            "1234",
            "4321",
            h =>
            {
                h.Headers.TryAddWithoutValidation("Origin", origin);
                h.Headers.TryAddWithoutValidation("Sec-Fetch-Site", "same-site");
            });
        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
    }

    [Fact]
    public async Task T_API_13_reject_same_site_missing_origin()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var res = await PostChangePasswordAsync(
            mgr,
            "1234",
            "4321",
            h => h.Headers.TryAddWithoutValidation("Sec-Fetch-Site", "same-site"));
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public async Task T_API_13_reject_same_site_wrong_origin()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var res = await PostChangePasswordAsync(
            mgr,
            "1234",
            "4321",
            h =>
            {
                h.Headers.TryAddWithoutValidation("Origin", "https://other.test");
                h.Headers.TryAddWithoutValidation("Sec-Fetch-Site", "same-site");
            });
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public async Task T_API_14_concurrent_change_one_204_one_409_auth_epoch_plus_one()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var userId = await UserIdAsync("manager");
        await using var holderConn = new NpgsqlConnection(factory.ConnectionString);
        await holderConn.OpenAsync();
        await using var begin = new NpgsqlCommand("BEGIN", holderConn);
        await begin.ExecuteNonQueryAsync();
        await using var lockCmd = new NpgsqlCommand(
            """SELECT "Id" FROM operator_users WHERE "Id" = @id FOR UPDATE""",
            holderConn);
        lockCmd.Parameters.AddWithValue("id", userId);
        await lockCmd.ExecuteScalarAsync();
        var holderPid = holderConn.ProcessID;

        var mgr2 = await factory.CreateOperatorClientAsync("manager", "1234");
        var task1 = PostChangePasswordAsync(mgr, "1234", "2468");
        var task2 = PostChangePasswordAsync(mgr2, "1234", "1357");
        await WaitForBlockingWaitersAsync(factory.ConnectionString, holderPid, minimum: 2);

        await using (var commit = new NpgsqlCommand("COMMIT", holderConn))
        {
            await commit.ExecuteNonQueryAsync();
        }

        var responses = await Task.WhenAll(task1, task2);
        var codes = responses.Select(r => r.StatusCode).ToHashSet();
        Assert.Contains(HttpStatusCode.Conflict, codes);
        Assert.Contains(HttpStatusCode.NoContent, codes);
        var conflict = responses.Single(r => r.StatusCode == HttpStatusCode.Conflict);
        var conflictBody = await conflict.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("password_change_conflict", conflictBody.GetProperty("code").GetString());
        using var scope = factory.Services.CreateScope();
        var epoch = await scope.ServiceProvider.GetRequiredService<AppDbContext>().OperatorUsers
            .Where(u => u.Id == userId).Select(u => u.AuthEpoch).SingleAsync();
        Assert.Equal(1, epoch);
    }

    [Fact]
    public async Task T_API_15_audit_record_without_pin_substrings()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        const string newPin = "Test8590Pin";
        var logs = new TestLogCollector();
        factory.Services.GetRequiredService<ILoggerFactory>().AddProvider(new TestLogCollectorProvider(logs));
        var res = await PostChangePasswordAsync(mgr, "1234", newPin);
        res.EnsureSuccessStatusCode();
        var raw = await res.Content.ReadAsStringAsync();
        Assert.DoesNotContain(newPin, raw);
        Assert.All(logs.Entries.ToArray(), entry =>
        {
            Assert.DoesNotContain(newPin, entry.Message);
            Assert.DoesNotContain(newPin, entry.Exception?.ToString() ?? "");
        });
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var audit = await db.AuditLog.AsNoTracking().Where(a => a.Action == "operator.change_password").OrderByDescending(a => a.Id).FirstAsync();
        Assert.DoesNotContain(newPin, audit.DetailsJson);
        Assert.DoesNotContain("\"pin\"", audit.DetailsJson, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task T_API_16_client_ip_lock_after_twenty_wrong_attempts()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        var client = factory.CreateClient();
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("192.0.2.10");
        for (var i = 0; i < 20; i++)
        {
            var username = await CreateTrackedUserAsync(mgr, $"ip{i}");
            await LoginClientAsync(client, username, "2468");
            await PostChangePasswordAsync(client, "0000", "9999");
        }

        await AssertPasswordChangeLockedAsync(await PostChangePasswordAsync(mgr, "1234", "4321"));
    }

    [Fact]
    public async Task T_MIG_065_up_down_schema_only_then_optional_reup()
    {
        await using var template = new GameClubWebApplicationFactory();
        using var boot = template.CreateClient();
        var cs = template.ConnectionString;
        using (var scope = template.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var migrator = db.Database.GetInfrastructure().GetRequiredService<IMigrator>();
            await migrator.MigrateAsync(PreviousMigration);
            await migrator.MigrateAsync("20261229051200_065ChangeMyPassword");
            Assert.True(await ColumnExistsAsync(cs, "AuthEpoch"));
            await migrator.MigrateAsync(PreviousMigration);
            Assert.False(await ColumnExistsAsync(cs, "AuthEpoch"));
            Assert.False(await MigrationAppliedAsync(cs, "20261229051200_065ChangeMyPassword"));
            await db.Database.MigrateAsync();
        }

        await using var after = new GameClubWebApplicationFactory { ConnectionStringOverride = cs, PreserveDatabaseOnBootstrap = true };
        using var _ = after.CreateClient();
        var login = await after.CreateClient().PostAsJsonAsync("/api/operator/auth/login", new { username = "manager", pin = "1234" });
        login.EnsureSuccessStatusCode();
    }

    private static async Task<bool> ColumnExistsAsync(string connectionString, string column)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(
            """
            SELECT 1 FROM information_schema.columns
            WHERE table_name = 'operator_users' AND column_name = @col
            LIMIT 1
            """,
            conn);
        cmd.Parameters.AddWithValue("col", column);
        return await cmd.ExecuteScalarAsync() is not null;
    }

    private static async Task<bool> MigrationAppliedAsync(string connectionString, string migrationId)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(
            """SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = @id LIMIT 1""",
            conn);
        cmd.Parameters.AddWithValue("id", migrationId);
        return await cmd.ExecuteScalarAsync() is not null;
    }

    private static async Task WaitForBlockingWaitersAsync(string connectionString, int holderPid, int minimum)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            var count = await CountBlockingWaitersAsync(connectionString, holderPid);
            if (count >= minimum)
            {
                return;
            }

            await Task.Delay(50);
        }

        var final = await CountBlockingWaitersAsync(connectionString, holderPid);
        Assert.Fail($"Timed out waiting for {minimum} waiter(s) blocked by holder pid {holderPid}; saw {final}.");
    }

    private static async Task<int> CountBlockingWaitersAsync(string connectionString, int holderPid)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(
            """
            SELECT count(DISTINCT a.pid)::int
            FROM pg_stat_activity a
            WHERE a.datname = current_database()
              AND a.wait_event_type = 'Lock'
              AND a.query ILIKE '%operator_users%'
              AND (@holder = ANY (pg_blocking_pids(a.pid)) OR EXISTS (
                  SELECT 1 FROM unnest(pg_blocking_pids(a.pid)) AS blocker(pid)
                  WHERE @holder = ANY (pg_blocking_pids(blocker.pid))))
            """,
            conn);
        cmd.Parameters.AddWithValue("holder", holderPid);
        return (int)(await cmd.ExecuteScalarAsync() ?? 0);
    }

    private static HttpClient ReliveClient(HttpResponseMessage response, GameClubWebApplicationFactory targetFactory)
    {
        var revived = targetFactory.CreateClient();
        var cookie = response.Headers.GetValues("Set-Cookie").Single(c =>
            c.StartsWith(OperatorSessionMiddleware.CookieName + "=", StringComparison.Ordinal));
        revived.DefaultRequestHeaders.Add("Cookie", cookie.Split(';')[0]);
        return revived;
    }

    private static string OriginFor(HttpClient client)
    {
        var baseUri = client.BaseAddress ?? new Uri("http://localhost");
        return $"{baseUri.Scheme}://{baseUri.Authority}";
    }

    private static async Task<HttpResponseMessage> PostChangePasswordAsync(
        HttpClient client,
        string currentPin,
        string newPin,
        Action<HttpRequestMessage>? configure = null)
    {
        var message = new HttpRequestMessage(HttpMethod.Post, ChangePath)
        {
            Content = JsonContent.Create(new { currentPin, newPin }),
        };
        configure?.Invoke(message);
        return await client.SendAsync(message);
    }

    private async Task<string> PinHashAsync(string username)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().OperatorUsers
            .Where(u => u.Username == username)
            .Select(u => u.PinHash)
            .SingleAsync();
    }

    private async Task<Guid> UserIdAsync(string username)
        => await UserIdByNameAsync(username);

    private async Task<Guid> UserIdByNameAsync(string username)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().OperatorUsers
            .Where(u => u.Username == username)
            .Select(u => u.Id)
            .SingleAsync();
    }

    private static async Task LoginClientAsync(HttpClient client, string username, string pin)
    {
        var login = await client.PostAsJsonAsync("/api/operator/auth/login", new { username, pin });
        login.EnsureSuccessStatusCode();
    }

    private async Task<string> CreateTrackedUserAsync(HttpClient mgr, string prefix)
    {
        var username = $"{prefix}-{Guid.NewGuid():N}"[..20];
        (await mgr.PostAsJsonAsync("/api/operator/users", new { username, pin = "2468", role = "Manager" })).EnsureSuccessStatusCode();
        return username;
    }

    private static async Task AssertChangePasswordFieldErrorAsync(HttpResponseMessage res, string code)
    {
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(code, body.GetProperty("code").GetString());
    }

    private static async Task AssertPasswordChangeLockedAsync(HttpResponseMessage res)
    {
        Assert.Equal(HttpStatusCode.TooManyRequests, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("password_change_locked", body.GetProperty("code").GetString());
        Assert.True(body.TryGetProperty("retryAfterSeconds", out var retry));
        Assert.True(retry.GetInt32() >= 1);
        Assert.True(res.Headers.Contains("Retry-After"));
    }
}
