using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Operator;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class PanelLoginLockTests(GameClubWebApplicationFactory factory)
{
    private const string WrongPin = "0000";
    private const string GoodPin = "2468";

    [Fact]
    public async Task real_login_after_four_wrong_pins_succeeds_and_resets_count()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);
        var client = factory.CreateClient();
        await FailLoginTimesAsync(client, username, 4);
        var ok = await PostLoginAsync(client, username, GoodPin);
        ok.EnsureSuccessStatusCode();
        var again = await PostLoginAsync(client, username, GoodPin);
        again.EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        await FailLoginTimesAsync(client, username, 4);
        (await PostLoginAsync(client, username, GoodPin)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task four_wrong_pins_return_401_invalid_login_body_unchanged()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);
        var client = factory.CreateClient();
        for (var i = 0; i < 4; i++)
        {
            await AssertInvalidLoginAsync(await PostLoginAsync(client, username, WrongPin));
        }
    }

    [Fact]
    public async Task fifth_wrong_pin_returns_429_login_locked_with_ruled_message_and_extras()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);
        var client = factory.CreateClient();
        var t0 = factory.Clock.UtcNow;
        for (var i = 0; i < 4; i++)
        {
            factory.Clock.SetUtc(t0.AddSeconds(i));
            await AssertInvalidLoginAsync(await PostLoginAsync(client, username, WrongPin));
        }

        var fifthAt = t0.AddMinutes(5).AddSeconds(2);
        factory.Clock.SetUtc(fifthAt);
        var locked = await PostLoginAsync(client, username, WrongPin);
        var body = await AssertLoginLockedAsync(locked);
        var expectedUntil = fifthAt.AddMinutes(LoginAttemptTracker.LockMinutes).UtcDateTime.ToString("O");
        Assert.Equal(expectedUntil, body.GetProperty("lockedUntilUtc").GetString());
        Assert.True(body.GetProperty("retryAfterSeconds").GetInt32() >= 1);
        factory.Clock.SetUtc(t0.AddMinutes(16));
        await AssertLoginLockedAsync(await PostLoginAsync(factory.CreateClient(), username, GoodPin));
    }

    [Fact]
    public async Task right_pin_during_lock_returns_429_and_no_cookie()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);
        var client = factory.CreateClient();
        await LockUserAsync(client, username);
        var res = await PostLoginAsync(client, username, GoodPin);
        await AssertLoginLockedAsync(res);
        Assert.False(res.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task lock_ends_after_15_minutes_on_test_clock()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);
        var client = factory.CreateClient();
        await LockUserAsync(client, username);
        var lockedAt = factory.Clock.UtcNow;
        factory.Clock.SetUtc(lockedAt.AddMinutes(14).AddSeconds(59));
        await AssertLoginLockedAsync(await PostLoginAsync(client, username, GoodPin));
        factory.Clock.SetUtc(lockedAt.AddMinutes(15));
        var ok = await PostLoginAsync(client, username, GoodPin);
        ok.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task three_wrong_then_one_15_minutes_later_returns_401_not_429()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);
        var client = factory.CreateClient();
        var t0 = factory.Clock.UtcNow;
        await FailLoginTimesAsync(client, username, 3);
        factory.Clock.SetUtc(t0.AddMinutes(15));
        await AssertInvalidLoginAsync(await PostLoginAsync(client, username, WrongPin));
    }

    [Fact]
    public async Task three_wrong_then_one_at_exactly_5_minutes_returns_401_and_count_restarts()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);
        var client = factory.CreateClient();
        var t0 = factory.Clock.UtcNow;
        await FailLoginTimesAsync(client, username, 3);
        factory.Clock.SetUtc(t0.Add(LoginAttemptTracker.FailureWindow));
        await AssertInvalidLoginAsync(await PostLoginAsync(client, username, WrongPin));
        await FailLoginTimesAsync(client, username, 2);
        await AssertInvalidLoginAsync(await PostLoginAsync(client, username, WrongPin));

        await S3TestHelpers.ResetAsync(factory);
        var managerForCadence = await factory.CreateOperatorClientAsync("manager", "1234");
        username = await CreateUserAsync(managerForCadence);
        client = factory.CreateClient();
        var cadenceStart = factory.Clock.UtcNow;
        for (var i = 0; i < 4; i++)
        {
            factory.Clock.SetUtc(cadenceStart.AddSeconds(75 * i));
            await AssertInvalidLoginAsync(await PostLoginAsync(client, username, WrongPin));
        }

        factory.Clock.SetUtc(cadenceStart.AddSeconds(75 * 4));
        await AssertLoginLockedAsync(await PostLoginAsync(client, username, WrongPin));
    }

    [Fact]
    public async Task fifth_wrong_at_4m59s_returns_429()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);
        var client = factory.CreateClient();
        var t0 = factory.Clock.UtcNow;
        for (var i = 0; i < 4; i++)
        {
            factory.Clock.SetUtc(t0);
            await AssertInvalidLoginAsync(await PostLoginAsync(client, username, WrongPin));
        }

        var edge = t0.Add(LoginAttemptTracker.FailureWindow - TimeSpan.FromSeconds(1));
        factory.Clock.SetUtc(edge);
        var knownBody = await AssertLoginLockedAsync(await PostLoginAsync(client, username, WrongPin));

        var unknown = $"unknown-{Guid.NewGuid():N}"[..20];
        for (var i = 0; i < 4; i++)
        {
            factory.Clock.SetUtc(t0);
            await PostLoginAsync(client, unknown, WrongPin);
        }

        factory.Clock.SetUtc(edge);
        var unknownBody = await AssertLoginLockedAsync(await PostLoginAsync(client, unknown, WrongPin));
        Assert.Equal(knownBody.GetProperty("lockedUntilUtc").GetString(), unknownBody.GetProperty("lockedUntilUtc").GetString());
        Assert.Equal(knownBody.GetProperty("retryAfterSeconds").GetInt32(), unknownBody.GetProperty("retryAfterSeconds").GetInt32());
    }

    [Fact]
    public async Task login_locked_audit_has_user_id_no_actor_no_pin()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);
        var userId = await FindUserIdAsync(username);
        var client = factory.CreateClient();
        await LockUserAsync(client, username);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = await db.AuditLog.SingleAsync(a => a.Action == "user.login_locked");
        Assert.Null(row.ActorUserId);
        Assert.DoesNotContain("pin", row.DetailsJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("hash", row.DetailsJson, StringComparison.OrdinalIgnoreCase);
        using var doc = JsonDocument.Parse(row.DetailsJson);
        Assert.Equal(userId, doc.RootElement.GetProperty("userId").GetGuid());
        Assert.Equal(username, doc.RootElement.GetProperty("username").GetString());
        Assert.True(doc.RootElement.TryGetProperty("lockedUntilUtc", out _));
    }

    [Fact]
    public async Task unknown_user_and_wrong_pin_each_verify_exactly_one_hash()
    {
        await S3TestHelpers.ResetAsync(factory);
        var client = factory.CreateClient();
        await PostLoginAsync(client, $"unknown-{Guid.NewGuid():N}", WrongPin);
        Assert.Equal(1, OperatorAuthService.HashVerificationsInLastLogin);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);
        var anon = factory.CreateClient();
        await PostLoginAsync(anon, username, WrongPin);
        Assert.Equal(1, OperatorAuthService.HashVerificationsInLastLogin);
    }

    [Fact]
    public async Task locked_attempt_verifies_no_hash()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);
        var client = factory.CreateClient();
        await LockUserAsync(client, username);
        await PostLoginAsync(client, username, GoodPin);
        Assert.Equal(0, OperatorAuthService.HashVerificationsInLastLogin);
    }

    [Fact]
    public async Task manager_unlocks_operator_then_right_pin_logs_in_at_once()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);
        var userId = await FindUserIdAsync(username);
        var client = factory.CreateClient();
        await LockUserAsync(client, username);
        var unlock = await manager.PostAsync($"/api/operator/users/{userId}/unlock", null);
        unlock.EnsureSuccessStatusCode();
        (await PostLoginAsync(factory.CreateClient(), username, GoodPin)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task other_manager_unlocks_locked_manager()
    {
        await S3TestHelpers.ResetAsync(factory);
        var owner = await factory.CreateOperatorClientAsync("owner", "5678");
        await owner.PostAsJsonAsync("/api/operator/users", new { username = "mgr2", pin = "3333", role = "Manager" });
        var client = factory.CreateClient();
        await LockUserAsync(client, "manager");
        var mgr2 = await factory.CreateOperatorClientAsync("mgr2", "3333");
        var managerId = await FindUserIdAsync("manager");
        (await mgr2.PostAsync($"/api/operator/users/{managerId}/unlock", null)).EnsureSuccessStatusCode();
        (await PostLoginAsync(factory.CreateClient(), "manager", "1234")).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task owner_unlocks_locked_manager_and_manager_unlocks_locked_owner()
    {
        await S3TestHelpers.ResetAsync(factory);
        var anon = factory.CreateClient();
        await LockUserAsync(anon, "manager");
        var owner = await factory.CreateOperatorClientAsync("owner", "5678");
        var managerId = await FindUserIdAsync("manager");
        (await owner.PostAsync($"/api/operator/users/{managerId}/unlock", null)).EnsureSuccessStatusCode();

        await LockUserAsync(factory.CreateClient(), "owner");
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var ownerId = await FindUserIdAsync("owner");
        (await manager.PostAsync($"/api/operator/users/{ownerId}/unlock", null)).EnsureSuccessStatusCode();
        (await PostLoginAsync(factory.CreateClient(), "owner", "5678")).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task manager_cannot_unlock_own_id_403_self_unlock_forbidden()
    {
        await S3TestHelpers.ResetAsync(factory);
        var bootstrap = await factory.CreateOperatorClientAsync("manager", "1234");
        var mgrUser = $"self-{Guid.NewGuid():N}"[..12];
        await bootstrap.PostAsJsonAsync("/api/operator/users", new { username = mgrUser, pin = GoodPin, role = "Manager" });
        var manager = await factory.CreateOperatorClientAsync(mgrUser, GoodPin);
        await LockUserAsync(factory.CreateClient(), mgrUser);
        var managerId = await FindUserIdAsync(mgrUser);
        var res = await manager.PostAsync($"/api/operator/users/{managerId}/unlock", null);
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("self_unlock_forbidden", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task operator_unlock_returns_403_and_lock_stays()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);
        var userId = await FindUserIdAsync(username);
        await LockUserAsync(factory.CreateClient(), username);
        var op = await factory.CreateOperatorClientAsync();
        var res = await op.PostAsync($"/api/operator/users/{userId}/unlock", null);
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        Assert.Equal("forbidden", (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        await AssertLoginLockedAsync(await PostLoginAsync(factory.CreateClient(), username, GoodPin));
    }

    [Fact]
    public async Task operator_unlock_of_own_id_returns_403_forbidden_not_self_unlock()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        var opId = await FindUserIdAsync("operator");
        var res = await op.PostAsync($"/api/operator/users/{opId}/unlock", null);
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        Assert.Equal("forbidden", (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task anonymous_unlock_returns_401()
    {
        await S3TestHelpers.ResetAsync(factory);
        var res = await factory.CreateClient().PostAsync($"/api/operator/users/{Guid.NewGuid()}/unlock", null);
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task unlock_unknown_id_returns_404_not_found()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var res = await manager.PostAsync($"/api/operator/users/{Guid.NewGuid()}/unlock", null);
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
        Assert.Equal("not_found", (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task unlock_when_not_locked_returns_204_and_audits_noop()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);
        var userId = await FindUserIdAsync(username);
        var res = await manager.PostAsync($"/api/operator/users/{userId}/unlock", null);
        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = await db.AuditLog.SingleAsync(a => a.Action == "user.unlock_noop");
        Assert.NotNull(row.ActorUserId);
    }

    [Fact]
    public async Task after_unlock_five_more_wrong_pins_are_needed()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);
        var userId = await FindUserIdAsync(username);
        var client = factory.CreateClient();
        await LockUserAsync(client, username);
        (await manager.PostAsync($"/api/operator/users/{userId}/unlock", null)).EnsureSuccessStatusCode();
        await FailLoginTimesAsync(client, username, 3);
        await AssertInvalidLoginAsync(await PostLoginAsync(client, username, WrongPin));
        await AssertLoginLockedAsync(await PostLoginAsync(client, username, WrongPin));
    }

    [Fact]
    public async Task unlock_clears_lock_and_count()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);
        var userId = await FindUserIdAsync(username);
        await LockUserAsync(factory.CreateClient(), username);
        (await manager.PostAsync($"/api/operator/users/{userId}/unlock", null)).EnsureSuccessStatusCode();
        var list = await manager.GetFromJsonAsync<JsonElement[]>("/api/operator/users");
        var row = list!.Single(u => u.GetProperty("username").GetString() == username);
        Assert.False(row.GetProperty("isLocked").GetBoolean());
        Assert.True(row.GetProperty("lockedUntilUtc").ValueKind is JsonValueKind.Null);
    }

    [Fact]
    public async Task users_list_shows_is_locked_and_locked_until_then_false_and_null()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);
        await LockUserAsync(factory.CreateClient(), username);
        var list = await manager.GetFromJsonAsync<JsonElement[]>("/api/operator/users");
        var locked = list!.Single(u => u.GetProperty("username").GetString() == username);
        Assert.True(locked.GetProperty("isLocked").GetBoolean());
        Assert.False(string.IsNullOrWhiteSpace(locked.GetProperty("lockedUntilUtc").GetString()));
        var userId = locked.GetProperty("id").GetGuid();
        (await manager.PostAsync($"/api/operator/users/{userId}/unlock", null)).EnsureSuccessStatusCode();
        list = await manager.GetFromJsonAsync<JsonElement[]>("/api/operator/users");
        var open = list!.Single(u => u.GetProperty("username").GetString() == username);
        Assert.False(open.GetProperty("isLocked").GetBoolean());
        Assert.True(open.GetProperty("lockedUntilUtc").ValueKind is JsonValueKind.Null);
    }

    [Fact]
    public async Task unlock_audit_has_actor_and_target_and_no_pin()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);
        var userId = await FindUserIdAsync(username);
        await LockUserAsync(factory.CreateClient(), username);
        (await manager.PostAsync($"/api/operator/users/{userId}/unlock", null)).EnsureSuccessStatusCode();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = await db.AuditLog.SingleAsync(a => a.Action == "user.unlocked");
        Assert.NotNull(row.ActorUserId);
        Assert.DoesNotContain("pin", row.DetailsJson, StringComparison.OrdinalIgnoreCase);
        using var doc = JsonDocument.Parse(row.DetailsJson);
        Assert.Equal(userId, doc.RootElement.GetProperty("targetUserId").GetGuid());
        Assert.Equal(username, doc.RootElement.GetProperty("username").GetString());
    }

    [Fact]
    public async Task failed_attempts_and_unknown_names_write_no_audit_rows()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);
        var client = factory.CreateClient();
        await FailLoginTimesAsync(client, username, 4);
        await PostLoginAsync(client, $"ghost-{Guid.NewGuid():N}", WrongPin);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Empty(await db.AuditLog.Where(a => a.Action.StartsWith("user.login")).ToListAsync());
    }

    [Fact]
    public async Task concurrent_wrong_pins_lock_once_and_audit_once()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);
        var client = factory.CreateClient();
        await FailLoginTimesAsync(client, username, 4);
        OperatorAuthService.ResetHashVerificationCountersForTests();
        var parallelWrong = await Task.WhenAll(
            Enumerable.Range(0, 64)
                .Select(_ => PostLoginAsync(factory.CreateClient(), username, WrongPin))
                .ToArray());
        Assert.Equal(1, OperatorAuthService.HashVerificationsTotal);
        Assert.True(parallelWrong.All(r => r.StatusCode == HttpStatusCode.TooManyRequests));
        Assert.Equal(0, parallelWrong.Count(r => r.StatusCode == HttpStatusCode.Unauthorized));

        await S3TestHelpers.ResetAsync(factory);
        var managerAfterReset = await factory.CreateOperatorClientAsync("manager", "1234");
        var burstUser = await CreateUserAsync(managerAfterReset);
        var wrongDone = new CountdownEvent(40);
        var wrongTasks = Enumerable.Range(0, 40).Select(_ => Task.Run(async () =>
        {
            var res = await PostLoginAsync(factory.CreateClient(), burstUser, WrongPin);
            wrongDone.Signal();
            return res;
        })).ToArray();
        var goodTask = Task.Run(async () =>
        {
            wrongDone.Wait();
            return await PostLoginAsync(factory.CreateClient(), burstUser, GoodPin);
        });
        await Task.WhenAll(wrongTasks.Append(goodTask));
        var wrongResponses = await Task.WhenAll(wrongTasks);
        Assert.True(wrongResponses.Count(r => r.StatusCode == HttpStatusCode.Unauthorized) <= 5);
        Assert.True(wrongResponses.All(r => r.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.TooManyRequests));
        var goodResponse = await goodTask;
        await AssertLoginLockedAsync(goodResponse);
        Assert.False(goodResponse.Headers.Contains("Set-Cookie"));

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.AuditLog.CountAsync(a => a.Action == "user.login_locked"));
    }

    [Fact]
    public async Task five_failed_attempts_as_upper_case_name_do_not_lock_the_real_account()
    {
        await S3TestHelpers.ResetAsync(factory);
        var client = factory.CreateClient();
        await FailLoginTimesAsync(client, "OPERATOR", 5);
        await AssertLoginLockedAsync(await PostLoginAsync(client, "OPERATOR", WrongPin));
        (await PostLoginAsync(factory.CreateClient(), "operator", "1111")).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task leading_space_name_has_its_own_key_and_does_not_lock_the_real_account()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);
        var client = factory.CreateClient();
        await LockUserAsync(client, " " + username);
        (await PostLoginAsync(factory.CreateClient(), username, GoodPin)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task wrong_pin_at_exactly_locked_until_returns_401_not_429()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);
        var client = factory.CreateClient();
        var t0 = factory.Clock.UtcNow;
        await LockUserAsync(client, username);
        var lockedUntil = factory.Clock.UtcNow;
        using (var scope = factory.Services.CreateScope())
        {
            var tracker = scope.ServiceProvider.GetRequiredService<LoginAttemptTracker>();
            lockedUntil = tracker.GetState(username, lockedUntil).LockedUntilUtc!.Value;
        }

        factory.Clock.SetUtc(lockedUntil);
        await AssertInvalidLoginAsync(await PostLoginAsync(factory.CreateClient(), username, WrongPin));
    }

    [Fact]
    public async Task login_locked_retry_after_uses_ceil_and_boundary_at_locked_until()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);
        var client = factory.CreateClient();
        var t0 = factory.Clock.UtcNow;
        for (var i = 0; i < 4; i++)
        {
            factory.Clock.SetUtc(t0);
            await AssertInvalidLoginAsync(await PostLoginAsync(client, username, WrongPin));
        }

        factory.Clock.SetUtc(t0);
        var locked = await PostLoginAsync(client, username, WrongPin);
        var body = await AssertLoginLockedAsync(locked);
        var lockedUntil = DateTimeOffset.Parse(body.GetProperty("lockedUntilUtc").GetString()!);
        var nowMid = t0.AddMinutes(7);
        factory.Clock.SetUtc(nowMid);
        var mid = await AssertLoginLockedAsync(await PostLoginAsync(factory.CreateClient(), username, GoodPin));
        var expected = (int)Math.Ceiling((lockedUntil - nowMid).TotalSeconds);
        Assert.True(expected >= 1);
        Assert.Equal(expected, mid.GetProperty("retryAfterSeconds").GetInt32());
        factory.Clock.SetUtc(lockedUntil);
        (await PostLoginAsync(factory.CreateClient(), username, GoodPin)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task login_locked_retry_after_subsecond_remainder_uses_ceil_not_floor()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);
        var client = factory.CreateClient();
        var t0 = factory.Clock.UtcNow;
        for (var i = 0; i < 4; i++)
        {
            factory.Clock.SetUtc(t0);
            await AssertInvalidLoginAsync(await PostLoginAsync(client, username, WrongPin));
        }

        factory.Clock.SetUtc(t0);
        var body = await AssertLoginLockedAsync(await PostLoginAsync(client, username, WrongPin));
        var lockedUntil = DateTimeOffset.Parse(body.GetProperty("lockedUntilUtc").GetString()!);
        var nowSub = lockedUntil.AddSeconds(-1.2);
        factory.Clock.SetUtc(nowSub);
        var mid = await AssertLoginLockedAsync(await PostLoginAsync(factory.CreateClient(), username, GoodPin));
        Assert.Equal(2, mid.GetProperty("retryAfterSeconds").GetInt32());
    }

    [Fact]
    [Trait("PanelLoginLock", "F1R5CaseDup")]
    public async Task case_sensitive_accounts_have_independent_failure_counters()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        (await manager.PostAsJsonAsync("/api/operator/users", new { username = "CaseDup", pin = GoodPin, role = "Operator" }))
            .EnsureSuccessStatusCode();
        (await manager.PostAsJsonAsync("/api/operator/users", new { username = "CASEDUP", pin = GoodPin, role = "Operator" }))
            .EnsureSuccessStatusCode();

        var client = factory.CreateClient();
        await LockUserAsync(client, "CaseDup");
        await AssertLoginLockedAsync(await PostLoginAsync(client, "CaseDup", GoodPin));
        (await PostLoginAsync(factory.CreateClient(), "CASEDUP", GoodPin)).EnsureSuccessStatusCode();
    }

    [Fact]
    [Trait("PanelLoginLock", "F1R5HexCollision")]
    public async Task failures_on_long_name_do_not_lock_account_whose_username_equals_legacy_hex_key()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var attacking = new string('a', 70);
        var legacyHex = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(attacking.ToUpperInvariant())));
        Assert.Equal(64, legacyHex.Length);
        (await manager.PostAsJsonAsync("/api/operator/users", new { username = legacyHex, pin = GoodPin, role = "Operator" }))
            .EnsureSuccessStatusCode();

        var client = factory.CreateClient();
        await LockUserAsync(client, attacking);
        (await PostLoginAsync(factory.CreateClient(), legacyHex, GoodPin)).EnsureSuccessStatusCode();
    }

    [Fact]
    [Trait("PanelLoginLock", "F1LongUsername")]
    public async Task username_over_64_chars_logs_in_locks_and_unlocks_like_normal_account()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = new string('o', 70);
        Assert.Equal(70, username.Length);
        (await manager.PostAsJsonAsync("/api/operator/users", new { username, pin = GoodPin, role = "Operator" }))
            .EnsureSuccessStatusCode();

        var client = factory.CreateClient();
        (await PostLoginAsync(client, username, GoodPin)).EnsureSuccessStatusCode();

        await FailLoginTimesAsync(client, username, 4);
        await AssertLoginLockedAsync(await PostLoginAsync(client, username, WrongPin));
        await AssertLoginLockedAsync(await PostLoginAsync(client, username, GoodPin));

        var userId = await FindUserIdAsync(username);
        (await manager.PostAsync($"/api/operator/users/{userId}/unlock", null)).EnsureSuccessStatusCode();
        (await PostLoginAsync(factory.CreateClient(), username, GoodPin)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task long_username_login_creates_hashed_per_username_gate()
    {
        await S3TestHelpers.ResetAsync(factory);
        var client = factory.CreateClient();
        LoginAttemptTracker tracker;
        using (var scope = factory.Services.CreateScope())
        {
            tracker = scope.ServiceProvider.GetRequiredService<LoginAttemptTracker>();
        }

        for (var i = 0; i < 20; i++)
        {
            var longName = new string('q', 64 + 1) + i.ToString("D4");
            await AssertInvalidLoginAsync(await PostLoginAsync(client, longName, WrongPin));
            Assert.True(tracker.HasGateForKey(longName));
        }

        Assert.InRange(tracker.KeyGateCountForTests, 1, LoginAttemptTracker.MaxEntries);
    }

    [Fact]
    public async Task usernames_of_any_length_are_tracked_by_sha256_key()
    {
        await S3TestHelpers.ResetAsync(factory);
        var client = factory.CreateClient();
        var len64 = new string('a', 64);
        var len65 = new string('b', 65);
        await FailLoginTimesAsync(client, len64, 4);
        await AssertLoginLockedAsync(await PostLoginAsync(client, len64, WrongPin));

        await FailLoginTimesAsync(client, len65, 4);
        await AssertLoginLockedAsync(await PostLoginAsync(client, len65, WrongPin));

        using var scope = factory.Services.CreateScope();
        var tracker = scope.ServiceProvider.GetRequiredService<LoginAttemptTracker>();
        var now = factory.Clock.UtcNow;
        Assert.True(tracker.GetState(len64, now).IsLocked);
        Assert.True(tracker.GetState(len65, now).IsLocked);
        Assert.Equal(5, tracker.GetState(len65, now).FailureCount);
    }

    [Fact]
    public async Task unknown_username_locks_with_same_status_and_body_shape()
    {
        await S3TestHelpers.ResetAsync(factory);
        var unknown = $"unknown-{Guid.NewGuid():N}";
        var client = factory.CreateClient();
        await FailLoginTimesAsync(client, unknown, 4);
        var body = await AssertLoginLockedAsync(await PostLoginAsync(client, unknown, WrongPin));
        Assert.True(body.TryGetProperty("retryAfterSeconds", out _));
        Assert.True(body.TryGetProperty("lockedUntilUtc", out _));
    }

    [Fact]
    public async Task inactive_user_counts_like_unknown_and_never_logs_in()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await db.OperatorUsers.SingleAsync(u => u.Username == username);
            user.IsActive = false;
            await db.SaveChangesAsync();
        }

        var client = factory.CreateClient();
        await LockUserAsync(client, username);
        var res = await PostLoginAsync(client, username, GoodPin);
        Assert.Equal(HttpStatusCode.TooManyRequests, res.StatusCode);
    }

    [Fact]
    public async Task lock_applies_to_operator_manager_and_owner()
    {
        await S3TestHelpers.ResetAsync(factory);
        var admin = await factory.CreateOperatorClientAsync("manager", "1234");
        var operatorUser = await CreateUserAsync(admin);
        var managerUser = $"mgr-{Guid.NewGuid():N}"[..14];
        await admin.PostAsJsonAsync("/api/operator/users", new { username = managerUser, pin = GoodPin, role = "Manager" });
        var ownerUser = $"own-{Guid.NewGuid():N}"[..14];
        await admin.PostAsJsonAsync("/api/operator/users", new { username = ownerUser, pin = GoodPin, role = "Owner" });
        var client = factory.CreateClient();
        foreach (var name in new[] { operatorUser, managerUser, ownerUser })
        {
            await LockUserAsync(factory.CreateClient(), name);
            await AssertLoginLockedAsync(await PostLoginAsync(client, name, GoodPin));
        }
    }

    [Fact]
    public async Task existing_cookie_survives_a_lock()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        // AC-9: intent is "issued cookie survives a later lock", not "Operator may list users".
        var username = await CreateUserAsync(manager, role: "Manager");
        var login = await PostLoginAsync(factory.CreateClient(), username, GoodPin);
        login.EnsureSuccessStatusCode();
        var cookie = login.Headers.GetValues("Set-Cookie").First().Split(';')[0];
        await LockUserAsync(factory.CreateClient(), username);
        var authed = factory.CreateClient();
        authed.DefaultRequestHeaders.Add("Cookie", cookie);
        var list = await authed.GetAsync("/api/operator/users");
        list.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task panel_lock_and_kiosk_setup_lock_do_not_affect_each_other()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);
        await LockUserAsync(factory.CreateClient(), username);

        (await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "KioskM1" })).EnsureSuccessStatusCode();
        (await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/operator", new { newPassword = "KioskO2" })).EnsureSuccessStatusCode();
        var kiosk = factory.CreateClient();
        kiosk.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.99");
        await kiosk.PostAsJsonAsync("/api/kiosk/setup/verify-admin-password", new { password = "wrong1" });
        await kiosk.PostAsJsonAsync("/api/kiosk/setup/verify-admin-password", new { password = "wrong2" });
        var kioskLock = await kiosk.PostAsJsonAsync("/api/kiosk/setup/verify-admin-password", new { password = "KioskM1" });
        Assert.Equal(HttpStatusCode.TooManyRequests, kioskLock.StatusCode);
        var body = await kioskLock.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("kiosk_locked", body.GetProperty("code").GetString());

        await AssertLoginLockedAsync(await PostLoginAsync(factory.CreateClient(), username, GoodPin));
    }

    [Fact]
    public async Task distinct_usernames_from_one_client_ip_trip_ip_limit_with_audit()
    {
        await S3TestHelpers.ResetAsync(factory);
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.44");
        var client = factory.CreateClient();
        for (var i = 0; i < PanelLoginLockPolicy.ClientIpWrongLimit - 1; i++)
        {
            var name = $"ip-a-{i}-{Guid.NewGuid():N}"[..20];
            await AssertInvalidLoginAsync(await PostLoginAsync(client, name, WrongPin));
        }

        var last = $"ip-a-{PanelLoginLockPolicy.ClientIpWrongLimit}-{Guid.NewGuid():N}"[..20];
        await AssertLoginLockedAsync(await PostLoginAsync(client, last, WrongPin));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = await db.AuditLog.SingleAsync(a => a.Action == "user.login_locked");
        using var doc = JsonDocument.Parse(row.DetailsJson);
        Assert.Equal("203.0.113.44", doc.RootElement.GetProperty("clientIp").GetString());
        Assert.False(doc.RootElement.TryGetProperty("userId", out _));
    }

    [Fact]
    public async Task client_ip_lock_does_not_block_other_client_ip()
    {
        await S3TestHelpers.ResetAsync(factory);
        factory.SimulatedRemoteIpAddress = null;
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.45");
        var clientA = factory.CreateClient();
        for (var i = 0; i < PanelLoginLockPolicy.ClientIpWrongLimit - 1; i++)
        {
            await AssertInvalidLoginAsync(await PostLoginAsync(clientA, $"ip-b-{i}-{Guid.NewGuid():N}"[..18], WrongPin));
        }

        await AssertLoginLockedAsync(await PostLoginAsync(clientA, $"ip-b-{PanelLoginLockPolicy.ClientIpWrongLimit}-{Guid.NewGuid():N}"[..18], WrongPin));

        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.46");
        (await PostLoginAsync(factory.CreateClient(), username, GoodPin)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task client_ip_success_does_not_reset_other_client_ip_failures()
    {
        await S3TestHelpers.ResetAsync(factory);
        factory.SimulatedRemoteIpAddress = null;
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var userA = await CreateUserAsync(manager);
        var userB = await CreateUserAsync(manager);
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.47");
        await FailLoginTimesAsync(factory.CreateClient(), userA, 2);
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.48");
        await FailLoginTimesAsync(factory.CreateClient(), userB, 2);
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.47");
        (await PostLoginAsync(factory.CreateClient(), userA, GoodPin)).EnsureSuccessStatusCode();
        using (var scope = factory.Services.CreateScope())
        {
            var tracker = scope.ServiceProvider.GetRequiredService<LoginAttemptTracker>();
            var ipA = IPAddress.Parse("203.0.113.47");
            var ipB = IPAddress.Parse("203.0.113.48");
            Assert.Equal(2, tracker.GetClientIpState(ipA, factory.Clock.UtcNow).FailureCount);
            Assert.Equal(2, tracker.GetClientIpState(ipB, factory.Clock.UtcNow).FailureCount);
        }

        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.48");
        await FailLoginTimesAsync(factory.CreateClient(), userB, 2);
        await AssertLoginLockedAsync(await PostLoginAsync(factory.CreateClient(), userB, WrongPin));
    }

    [Fact]
    public async Task per_username_lock_still_works_when_client_ip_under_its_limit()
    {
        await S3TestHelpers.ResetAsync(factory);
        factory.SimulatedRemoteIpAddress = null;
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var target = await CreateUserAsync(manager);
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.49");
        var client = factory.CreateClient();
        for (var i = 0; i < 4; i++)
        {
            var spread = $"ip-spread-{i}-{Guid.NewGuid():N}"[..16];
            await AssertInvalidLoginAsync(await PostLoginAsync(client, spread, WrongPin));
        }

        await FailLoginTimesAsync(client, target, 4);
        await AssertLoginLockedAsync(await PostLoginAsync(client, target, WrongPin));
        await AssertLoginLockedAsync(await PostLoginAsync(factory.CreateClient(), target, GoodPin));
    }

    [Fact]
    public async Task client_ip_lock_rejects_wrong_and_correct_pin_with_retry_after()
    {
        await S3TestHelpers.ResetAsync(factory);
        factory.SimulatedRemoteIpAddress = null;
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.55");
        var client = factory.CreateClient();
        for (var i = 0; i < PanelLoginLockPolicy.ClientIpWrongLimit - 1; i++)
        {
            await AssertInvalidLoginAsync(
                await PostLoginAsync(client, $"ip-lock-{i}-{Guid.NewGuid():N}"[..18], WrongPin));
        }

        await AssertLoginLockedAsync(await PostLoginAsync(client, $"ip-lock-{PanelLoginLockPolicy.ClientIpWrongLimit}-{Guid.NewGuid():N}"[..18], WrongPin));
        await AssertLoginLockedAsync(await PostLoginAsync(client, username, WrongPin));
        var good = await PostLoginAsync(factory.CreateClient(), username, GoodPin);
        await AssertLoginLockedAsync(good);
        Assert.False(good.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    [Trait("PanelLoginLock", "M17Loopback")]
    public async Task loopback_client_ip_does_not_trip_ip_limit()
    {
        await S3TestHelpers.ResetAsync(factory);
        factory.SimulatedRemoteIpAddress = IPAddress.Loopback;
        var client = factory.CreateClient();
        for (var i = 0; i < PanelLoginLockPolicy.ClientIpWrongLimit + 5; i++)
        {
            await AssertInvalidLoginAsync(
                await PostLoginAsync(client, $"loop-{i}-{Guid.NewGuid():N}"[..18], WrongPin));
        }

        using var scope = factory.Services.CreateScope();
        var tracker = scope.ServiceProvider.GetRequiredService<LoginAttemptTracker>();
        Assert.Equal(0, tracker.GetClientIpState(IPAddress.Loopback, factory.Clock.UtcNow).FailureCount);
    }

    [Fact]
    public async Task login_uses_connection_remote_ip_not_x_forwarded_for_header()
    {
        await S3TestHelpers.ResetAsync(factory);
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.50");
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "198.51.100.99");
        for (var i = 0; i < PanelLoginLockPolicy.ClientIpWrongLimit - 1; i++)
        {
            await AssertInvalidLoginAsync(await PostLoginAsync(client, $"xff-{i}-{Guid.NewGuid():N}"[..18], WrongPin));
        }

        await AssertLoginLockedAsync(await PostLoginAsync(client, $"xff-{PanelLoginLockPolicy.ClientIpWrongLimit}-{Guid.NewGuid():N}"[..18], WrongPin));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = await db.AuditLog.SingleAsync(a => a.Action == "user.login_locked");
        using var doc = JsonDocument.Parse(row.DetailsJson);
        Assert.Equal("203.0.113.50", doc.RootElement.GetProperty("clientIp").GetString());
    }

    [Fact]
    [Trait("PanelLoginLock", "F2LongUsername72")]
    public async Task operator_username_72_chars_logs_in_after_create()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = new string('p', 72);
        (await manager.PostAsJsonAsync("/api/operator/users", new { username, pin = GoodPin, role = "Operator" }))
            .EnsureSuccessStatusCode();
        (await PostLoginAsync(factory.CreateClient(), username, GoodPin)).EnsureSuccessStatusCode();
    }

    [Fact]
    [Trait("PanelLoginLock", "F3IpAtomic")]
    public async Task parallel_same_name_burst_one_ip_allows_exactly_one_hash_verify()
    {
        await S3TestHelpers.ResetAsync(factory);
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.60");
        var client = factory.CreateClient();
        for (var i = 0; i < PanelLoginLockPolicy.ClientIpWrongLimit - 5; i++)
        {
            await AssertInvalidLoginAsync(await PostLoginAsync(client, $"ip-par-{i}-{Guid.NewGuid():N}"[..16], WrongPin));
        }

        var sameUnknown = $"ip-par-victim-{Guid.NewGuid():N}"[..20];
        await FailLoginTimesAsync(client, sameUnknown, 4);
        OperatorAuthService.ResetHashVerificationCountersForTests();
        var parallelWrong = await Task.WhenAll(
            Enumerable.Range(0, 64)
                .Select(_ => PostLoginAsync(factory.CreateClient(), sameUnknown, WrongPin))
                .ToArray());
        Assert.Equal(1, OperatorAuthService.HashVerificationsTotal);
        Assert.True(parallelWrong.All(r => r.StatusCode == HttpStatusCode.TooManyRequests));
    }

    [Fact]
    [Trait("PanelLoginLock", "R7N2")]
    [Trait("PanelLoginLock", "F3IpAtomic")]
    public async Task parallel_distinct_usernames_one_ip_allows_at_most_ip_wrong_limit_hash_verifies()
    {
        await S3TestHelpers.ResetAsync(factory);
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.240");
        var ipLimit = ReadCurrentIpPolicy().WrongLimit;
        Console.WriteLine("R7N2-MARKER rf3_distinct ipLimit=" + ipLimit);
        OperatorAuthService.ResetHashVerificationCountersForTests();
        var names = Enumerable.Range(0, 128).Select(i => $"r7-dn-{i:D3}-{Guid.NewGuid():N}"[..20]).ToArray();
        var responses = await Task.WhenAll(names.Select(n => PostLoginAsync(factory.CreateClient(), n, WrongPin)));
        var status401 = responses.Count(r => r.StatusCode == HttpStatusCode.Unauthorized);
        var status429 = responses.Count(r => r.StatusCode == HttpStatusCode.TooManyRequests);
        var hashes = OperatorAuthService.HashVerificationsTotal;
        Console.WriteLine("R7N2-MARKER rf3_distinct 401=" + status401 + " 429=" + status429 + " hashes=" + hashes);
        Assert.Equal(ipLimit - 1, status401);
        Assert.Equal(128 - (ipLimit - 1), status429);
        Assert.True(hashes <= ipLimit, "R7N2 per-IP gate: hashes " + hashes + " exceeded ipLimit " + ipLimit);
    }

    [Fact]
    [Trait("PanelLoginLock", "F6DualAudit")]
    public async Task fifth_user_and_ip_failure_same_login_audit_user_and_client_ip()
    {
        await S3TestHelpers.ResetAsync(factory);
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.61");
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);
        var client = factory.CreateClient();
        for (var i = 0; i < PanelLoginLockPolicy.ClientIpWrongLimit - 5; i++)
        {
            await AssertInvalidLoginAsync(await PostLoginAsync(client, $"ip-dual-{i}-{Guid.NewGuid():N}"[..16], WrongPin));
        }

        await FailLoginTimesAsync(client, username, 4);
        await AssertLoginLockedAsync(await PostLoginAsync(client, username, WrongPin));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.AuditLog.Where(a => a.Action == "user.login_locked").ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.Equal(1, rows.Count(r => r.DetailsJson.Contains("clientIp", StringComparison.Ordinal)));
        Assert.Equal(1, rows.Count(r => r.DetailsJson.Contains("userId", StringComparison.Ordinal)));
    }

    [Fact]
    [Trait("PanelLoginLock", "F1TrackerFullLogin")]
    public async Task tracker_at_capacity_real_operator_good_pin_returns_200_not_server_error()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);
        var now = factory.Clock.UtcNow;
        using (var scope = factory.Services.CreateScope())
        {
            var tracker = scope.ServiceProvider.GetRequiredService<LoginAttemptTracker>();
            for (var i = 0; i < LoginAttemptTracker.MaxEntries; i++)
            {
                tracker.RegisterFailure($"cap-http-{i}", now.AddMilliseconds(i));
            }
        }

        (await PostLoginAsync(factory.CreateClient(), username, GoodPin)).EnsureSuccessStatusCode();
    }

    [Fact]
    [Trait("PanelLoginLock", "R6ListIp")]
    public async Task manager_lists_locked_client_ips_with_counts_and_retry_after()
    {
        await S3TestHelpers.ResetAsync(factory);
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.70");
        var client = factory.CreateClient();
        for (var i = 0; i < PanelLoginLockPolicy.ClientIpWrongLimit - 1; i++)
        {
            await AssertInvalidLoginAsync(await PostLoginAsync(client, $"r6-list-{i}-{Guid.NewGuid():N}"[..18], WrongPin));
        }

        await AssertLoginLockedAsync(await PostLoginAsync(client, $"r6-list-last-{Guid.NewGuid():N}"[..16], WrongPin));
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.80");
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var list = await manager.GetAsync("/api/operator/panel-login-lock/client-ips");
        list.EnsureSuccessStatusCode();
        var rows = await list.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Array, rows.ValueKind);
        var row = rows.EnumerateArray().Single();
        Assert.Equal("203.0.113.70", row.GetProperty("clientIp").GetString());
        Assert.Equal(PanelLoginLockPolicy.ClientIpWrongLimit, row.GetProperty("failureCount").GetInt32());
        Assert.True(row.GetProperty("retryAfterSeconds").GetInt32() >= 1);
        Assert.False(string.IsNullOrWhiteSpace(row.GetProperty("lockedUntilUtc").GetString()));
    }

    [Fact]
    [Trait("PanelLoginLock", "R6UnlockIp")]
    public async Task manager_unlock_client_ip_clears_lock_and_writes_audit()
    {
        await S3TestHelpers.ResetAsync(factory);
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.71");
        var loginClient = factory.CreateClient();
        await LockClientIpAsync(loginClient);
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.80");
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.72");
        var unlock = await manager.PostAsJsonAsync(
            "/api/operator/panel-login-lock/client-ips/unlock",
            new { clientIp = "203.0.113.71" });
        unlock.EnsureSuccessStatusCode();
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.71");
        var username = await CreateUserAsync(manager);
        (await PostLoginAsync(factory.CreateClient(), username, GoodPin)).EnsureSuccessStatusCode();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = await db.AuditLog.SingleAsync(a => a.Action == "panel_login_ip_lock.client_ip_unlocked");
        using var doc = JsonDocument.Parse(row.DetailsJson);
        Assert.Equal("203.0.113.71", doc.RootElement.GetProperty("clientIp").GetString());
    }

    [Fact]
    [Trait("PanelLoginLock", "R6Role")]
    public async Task operator_cannot_list_or_unlock_client_ips_returns_403()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.73");
        await LockClientIpAsync(factory.CreateClient());
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.80");
        var op = await factory.CreateOperatorClientAsync();
        var list = await op.GetAsync("/api/operator/panel-login-lock/client-ips");
        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
        var unlock = await op.PostAsJsonAsync(
            "/api/operator/panel-login-lock/client-ips/unlock",
            new { clientIp = "203.0.113.73" });
        Assert.Equal(HttpStatusCode.Forbidden, unlock.StatusCode);
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.73");
        await AssertLoginLockedAsync(await PostLoginAsync(factory.CreateClient(), username, GoodPin));
    }

    [Fact]
    [Trait("PanelLoginLock", "R6SelfIp")]
    [Trait("PanelLoginLock", "R6bR7")]
    public async Task manager_unlocks_own_client_ip_returns_204_regression_of_former_403_rule()
    {
        // Superseded by BQ1 / Clarification 9 (t1301s5128, 2026-12-08 11:46 Tehran):
        // Manager and Owner MAY unlock the IP lock of their own current client IP (204, lock gone, audit written).
        await S3TestHelpers.ResetAsync(factory);
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.74");
        await LockClientIpAsync(factory.CreateClient());
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.80");
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.74");
        var res = await manager.PostAsJsonAsync(
            "/api/operator/panel-login-lock/client-ips/unlock",
            new { clientIp = "203.0.113.74" });
        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);

        using var scope = factory.Services.CreateScope();
        var tracker = scope.ServiceProvider.GetRequiredService<LoginAttemptTracker>();
        Assert.False(tracker.GetClientIpState(IPAddress.Parse("203.0.113.74"), factory.Clock.UtcNow).IsLocked);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var auditRow = await db.AuditLog.SingleAsync(a => a.Action == "panel_login_ip_lock.client_ip_unlocked");
        Assert.Contains("203.0.113.74", auditRow.DetailsJson, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("PanelLoginLock", "R6bR7")]
    public async Task manager_can_unlock_own_client_ip_returns_204_clears_lock_and_audits()
    {
        await S3TestHelpers.ResetAsync(factory);
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.190");
        await LockClientIpAsync(factory.CreateClient());
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.191");
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.190");
        var res = await manager.PostAsJsonAsync(
            "/api/operator/panel-login-lock/client-ips/unlock",
            new { clientIp = "203.0.113.190" });
        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);

        using var scope = factory.Services.CreateScope();
        var tracker = scope.ServiceProvider.GetRequiredService<LoginAttemptTracker>();
        Assert.False(tracker.GetClientIpState(IPAddress.Parse("203.0.113.190"), factory.Clock.UtcNow).IsLocked);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var mgr = await db.OperatorUsers.SingleAsync(u => u.Username == "manager");
        var row = await db.AuditLog.SingleAsync(a => a.Action == "panel_login_ip_lock.client_ip_unlocked");
        Assert.Equal(mgr.Id, row.ActorUserId);
        Assert.Contains("203.0.113.190", row.DetailsJson, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("PanelLoginLock", "R6bR7")]
    public async Task owner_can_unlock_own_client_ip_returns_204_clears_lock_and_audits()
    {
        await S3TestHelpers.ResetAsync(factory);
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.192");
        await LockClientIpAsync(factory.CreateClient());
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.193");
        var owner = await factory.CreateOperatorClientAsync("owner", "5678");
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.192");
        var res = await owner.PostAsJsonAsync(
            "/api/operator/panel-login-lock/client-ips/unlock",
            new { clientIp = "203.0.113.192" });
        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);

        using var scope = factory.Services.CreateScope();
        var tracker = scope.ServiceProvider.GetRequiredService<LoginAttemptTracker>();
        Assert.False(tracker.GetClientIpState(IPAddress.Parse("203.0.113.192"), factory.Clock.UtcNow).IsLocked);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ownerUser = await db.OperatorUsers.SingleAsync(u => u.Username == "owner");
        var row = await db.AuditLog.SingleAsync(a => a.Action == "panel_login_ip_lock.client_ip_unlocked");
        Assert.Equal(ownerUser.Id, row.ActorUserId);
        Assert.Contains("203.0.113.192", row.DetailsJson, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("PanelLoginLock", "R6SettingsDefault")]
    public async Task ip_lock_settings_default_to_20_failures_in_15_minute_window()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var res = await manager.GetAsync("/api/operator/panel-login-lock/ip-settings");
        res.EnsureSuccessStatusCode();
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(20, body.GetProperty("wrongLimit").GetInt32());
        Assert.Equal(15, body.GetProperty("failureWindowMinutes").GetInt32());
        Assert.Equal(15, body.GetProperty("lockMinutes").GetInt32());
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = await db.PanelLoginIpLockSettings.SingleAsync();
        Assert.Equal(1, row.Id);
        Assert.Equal(20, row.WrongLimit);
    }

    [Fact]
    [Trait("PanelLoginLock", "R6SettingsAudit")]
    public async Task changing_ip_lock_settings_is_audited()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var put = await manager.PutAsJsonAsync(
            "/api/operator/panel-login-lock/ip-settings",
            new { wrongLimit = 25, failureWindowMinutes = 20, lockMinutes = 10 });
        put.EnsureSuccessStatusCode();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = await db.AuditLog.SingleAsync(a => a.Action == "panel_login_ip_lock.settings_changed");
        Assert.Contains("25", row.DetailsJson, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("PanelLoginLock", "R6SettingsValidate")]
    public async Task ip_lock_settings_reject_out_of_range_wrong_limit()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var over = PanelLoginLockPolicy.MaxClientIpWrongLimit + 1;
        var res = await manager.PutAsJsonAsync(
            "/api/operator/panel-login-lock/ip-settings",
            new { wrongLimit = over, failureWindowMinutes = 15, lockMinutes = 15 });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("invalid_ip_lock_settings", body.GetProperty("code").GetString());
    }

    [Fact]
    [Trait("PanelLoginLock", "R6SettingsEffect")]
    public async Task lowered_ip_wrong_limit_applies_on_next_login_attempt()
    {
        await S3TestHelpers.ResetAsync(factory);
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.75");
        var client = factory.CreateClient();
        for (var i = 0; i < 2; i++)
        {
            await AssertInvalidLoginAsync(await PostLoginAsync(client, $"r6-set-{i}-{Guid.NewGuid():N}"[..18], WrongPin));
        }

        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.76");
        (await manager.PutAsJsonAsync(
            "/api/operator/panel-login-lock/ip-settings",
            new { wrongLimit = 3, failureWindowMinutes = 15, lockMinutes = 15 })).EnsureSuccessStatusCode();
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.75");
        await AssertLoginLockedAsync(await PostLoginAsync(factory.CreateClient(), $"r6-set-final-{Guid.NewGuid():N}"[..16], WrongPin));
    }

    [Fact]
    public async Task lock_is_cleared_by_a_server_restart_by_design()
    {
        await using var hostA = new GameClubWebApplicationFactory();
        await S3TestHelpers.ResetAsync(hostA);
        var manager = await hostA.CreateOperatorClientAsync("manager", "1234");
        var username = $"restart-{Guid.NewGuid():N}"[..20];
        await manager.PostAsJsonAsync("/api/operator/users", new { username, pin = GoodPin, role = "Operator" });
        await LockUserOnFactoryAsync(hostA, username);
        var cs = hostA.ConnectionString;
        await using var hostB = new GameClubWebApplicationFactory
        {
            ConnectionStringOverride = cs,
            PreserveDatabaseOnBootstrap = true,
        };
        (await PostLoginOnFactoryAsync(hostB, username, GoodPin)).EnsureSuccessStatusCode();
    }

    [Fact]
    [Trait("PanelLoginLock", "R6bR1")]
    public async Task unknown_username_locked_writes_no_user_login_audit_row()
    {
        await S3TestHelpers.ResetAsync(factory);
        var unknown = $"ghost-{Guid.NewGuid():N}"[..20];
        var client = factory.CreateClient();
        for (var i = 0; i < 4; i++)
        {
            await AssertInvalidLoginAsync(await PostLoginAsync(client, unknown, WrongPin));
        }

        await AssertLoginLockedAsync(await PostLoginAsync(client, unknown, WrongPin));

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.AuditLog.Where(a => a.Action.StartsWith("user.login")).ToListAsync();
        Assert.Empty(rows);
    }

    [Fact]
    [Trait("PanelLoginLock", "R6bR5")]
    public async Task ip_lock_settings_put_save_failure_leaves_db_policy_and_audit_unchanged()
    {
        await using var faultFactory = new FaultInjectingPanelLoginFactory();
        await S3TestHelpers.ResetAsync(faultFactory);
        var manager = await faultFactory.CreateOperatorClientAsync("manager", "1234");

        faultFactory.SaveFault.FailOnAuditAction = "panel_login_ip_lock.settings_changed";
        var res = await manager.PutAsJsonAsync(
            "/api/operator/panel-login-lock/ip-settings",
            new { wrongLimit = 7, failureWindowMinutes = 30, lockMinutes = 45 });
        faultFactory.SaveFault.FailOnAuditAction = null;

        Assert.Equal(HttpStatusCode.InternalServerError, res.StatusCode);

        using var scope = faultFactory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = await db.PanelLoginIpLockSettings.AsNoTracking().SingleAsync();
        Assert.Equal(20, row.WrongLimit);
        Assert.Equal(15, row.FailureWindowMinutes);
        Assert.Equal(15, row.LockMinutes);

        var policy = scope.ServiceProvider.GetRequiredService<PanelLoginClientIpPolicyState>().Current;
        Assert.Equal(PanelLoginClientIpThresholds.FromDefaults(), policy);

        var audits = await db.AuditLog.CountAsync(a => a.Action == "panel_login_ip_lock.settings_changed");
        Assert.Equal(0, audits);
    }

    [Fact]
    [Trait("PanelLoginLock", "R6bR5")]
    public async Task ip_lock_settings_put_persists_settings_and_audit_in_one_save()
    {
        await using var faultFactory = new FaultInjectingPanelLoginFactory();
        await S3TestHelpers.ResetAsync(faultFactory);
        var manager = await faultFactory.CreateOperatorClientAsync("manager", "1234");

        faultFactory.SaveFault.SaveCallCount = 0;
        var res = await manager.PutAsJsonAsync(
            "/api/operator/panel-login-lock/ip-settings",
            new { wrongLimit = 7, failureWindowMinutes = 30, lockMinutes = 45 });
        res.EnsureSuccessStatusCode();

        Assert.Equal(1, faultFactory.SaveFault.SaveCallCount);
    }

    [Fact]
    [Trait("PanelLoginLock", "R6bR5")]
    public async Task unlock_client_ip_audit_failure_leaves_lock_and_audit_unchanged()
    {
        await using var faultFactory = new FaultInjectingPanelLoginFactory();
        await S3TestHelpers.ResetAsync(faultFactory);
        faultFactory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.180");
        await LockClientIpAsync(faultFactory.CreateClient());
        faultFactory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.181");
        var manager = await faultFactory.CreateOperatorClientAsync("manager", "1234");

        faultFactory.SaveFault.FailOnAuditAction = "panel_login_ip_lock.client_ip_unlocked";
        var res = await manager.PostAsJsonAsync(
            "/api/operator/panel-login-lock/client-ips/unlock",
            new { clientIp = "203.0.113.180" });
        faultFactory.SaveFault.FailOnAuditAction = null;

        Assert.Equal(HttpStatusCode.InternalServerError, res.StatusCode);

        using var scope = faultFactory.Services.CreateScope();
        var tracker = scope.ServiceProvider.GetRequiredService<LoginAttemptTracker>();
        Assert.True(tracker.GetClientIpState(IPAddress.Parse("203.0.113.180"), faultFactory.Clock.UtcNow).IsLocked);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var audits = await db.AuditLog.CountAsync(a => a.Action == "panel_login_ip_lock.client_ip_unlocked");
        Assert.Equal(0, audits);
    }

    [Fact]
    [Trait("PanelLoginLock", "R6bR8")]
    public async Task account_lock_and_ip_lock_return_identical_persian_429_message_and_no_lock_type_or_count()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);

        // Account lock (15 min)
        var client = factory.CreateClient();
        await FailLoginTimesAsync(client, username, 4);
        var accountRes = await PostLoginAsync(client, username, WrongPin);
        var accountBody = await AssertLoginLockedAsync(accountRes);
        var accountMsg = accountBody.GetProperty("message").GetString();
        const string expected15 = "ورود موقتاً امکان‌پذیر نیست. لطفاً ۱۵ دقیقهٔ دیگر دوباره تلاش کنید یا با مدیر تماس بگیرید.";
        Assert.Equal(expected15, accountMsg);
        Assert.DoesNotContain("IP", accountMsg!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("حساب", accountMsg!, StringComparison.Ordinal);
        Assert.DoesNotContain("رمز اشتباه", accountMsg!, StringComparison.Ordinal);
        Assert.DoesNotContain("۲۰", accountMsg!, StringComparison.Ordinal);

        // IP lock (15 min)
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.201");
        var ipClient = factory.CreateClient();
        for (var i = 0; i < PanelLoginLockPolicy.ClientIpWrongLimit - 1; i++)
        {
            await PostLoginAsync(ipClient, $"r8-ip-{i}-{Guid.NewGuid():N}"[..16], WrongPin);
        }

        var ipRes = await PostLoginAsync(ipClient, $"r8-ip-last-{Guid.NewGuid():N}"[..16], WrongPin);
        var ipBody = await AssertLoginLockedAsync(ipRes);
        var ipMsg = ipBody.GetProperty("message").GetString();
        Assert.Equal(expected15, ipMsg);
        Assert.Equal(accountMsg, ipMsg);
    }

    [Fact]
    [Trait("PanelLoginLock", "R6bR8")]
    public async Task lock_429_message_rounds_up_remaining_minutes_with_persian_digits()
    {
        await S3TestHelpers.ResetAsync(factory);
        var t0 = new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);
        factory.Clock.SetUtc(t0);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager);
        var client = factory.CreateClient();
        await LockUserAsync(client, username);

        // 1 second remaining -> ۱
        factory.Clock.SetUtc(t0.AddMinutes(15).AddSeconds(-1));
        var r1 = await AssertLoginLockedAsync(await PostLoginAsync(client, username, GoodPin));
        Assert.Equal(
            "ورود موقتاً امکان‌پذیر نیست. لطفاً ۱ دقیقهٔ دیگر دوباره تلاش کنید یا با مدیر تماس بگیرید.",
            r1.GetProperty("message").GetString());

        // 60 seconds remaining -> ۱
        factory.Clock.SetUtc(t0.AddMinutes(15).AddSeconds(-60));
        var r60 = await AssertLoginLockedAsync(await PostLoginAsync(client, username, GoodPin));
        Assert.Equal(
            "ورود موقتاً امکان‌پذیر نیست. لطفاً ۱ دقیقهٔ دیگر دوباره تلاش کنید یا با مدیر تماس بگیرید.",
            r60.GetProperty("message").GetString());

        // 61 seconds remaining -> ۲
        factory.Clock.SetUtc(t0.AddMinutes(15).AddSeconds(-61));
        var r61 = await AssertLoginLockedAsync(await PostLoginAsync(client, username, GoodPin));
        Assert.Equal(
            "ورود موقتاً امکان‌پذیر نیست. لطفاً ۲ دقیقهٔ دیگر دوباره تلاش کنید یا با مدیر تماس بگیرید.",
            r61.GetProperty("message").GetString());
    }

    [Fact]
    [Trait("PanelLoginLock", "R6bR8")]
    public async Task both_account_and_ip_locks_active_429_uses_larger_remaining_time()
    {
        await S3TestHelpers.ResetAsync(factory);
        var t0 = new DateTimeOffset(2026, 12, 8, 13, 0, 0, TimeSpan.Zero);
        factory.Clock.SetUtc(t0);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var userA = await CreateUserAsync(manager);
        var userB = await CreateUserAsync(manager);

        // Case A: IP lock (45 min) > account lock (15 min)
        (await manager.PutAsJsonAsync(
            "/api/operator/panel-login-lock/ip-settings",
            new { wrongLimit = 3, failureWindowMinutes = 15, lockMinutes = 45 })).EnsureSuccessStatusCode();
        await LockUserAsync(factory.CreateClient(), userA); // loopback -> account locked 15m
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.202");
        for (var i = 0; i < 3; i++)
        {
            await PostLoginAsync(factory.CreateClient(), $"r8-bigip-{i}-{Guid.NewGuid():N}"[..16], WrongPin);
        }

        var resA = await AssertLoginLockedAsync(await PostLoginAsync(factory.CreateClient(), userA, GoodPin));
        Assert.Equal(
            "ورود موقتاً امکان‌پذیر نیست. لطفاً ۴۵ دقیقهٔ دیگر دوباره تلاش کنید یا با مدیر تماس بگیرید.",
            resA.GetProperty("message").GetString());
        Assert.InRange(resA.GetProperty("retryAfterSeconds").GetInt32(), 44 * 60 + 1, 45 * 60);

        // Case B: account lock (15 min) > IP lock (5 min)
        factory.SimulatedRemoteIpAddress = null;
        (await manager.PutAsJsonAsync(
            "/api/operator/panel-login-lock/ip-settings",
            new { wrongLimit = 3, failureWindowMinutes = 15, lockMinutes = 5 })).EnsureSuccessStatusCode();
        await LockUserAsync(factory.CreateClient(), userB); // loopback -> account locked 15m
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.203");
        for (var i = 0; i < 3; i++)
        {
            await PostLoginAsync(factory.CreateClient(), $"r8-smallip-{i}-{Guid.NewGuid():N}"[..16], WrongPin);
        }

        var resB = await AssertLoginLockedAsync(await PostLoginAsync(factory.CreateClient(), userB, GoodPin));
        Assert.Equal(
            "ورود موقتاً امکان‌پذیر نیست. لطفاً ۱۵ دقیقهٔ دیگر دوباره تلاش کنید یا با مدیر تماس بگیرید.",
            resB.GetProperty("message").GetString());
        Assert.InRange(resB.GetProperty("retryAfterSeconds").GetInt32(), 14 * 60 + 1, 15 * 60);
    }


    [Fact]
    [Trait("PanelLoginLock", "R7N7")]
    public async Task http_client_ip_sliding_19_at_t0_plus_one_at_14m59s_returns_429()
    {
        await S3TestHelpers.ResetAsync(factory);
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.230");
        var t0 = factory.Clock.UtcNow;
        var client = factory.CreateClient();
        factory.Clock.SetUtc(t0);
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostLoginAsync(client, $"r7-sw-0-{Guid.NewGuid():N}"[..16], WrongPin)).StatusCode);
        factory.Clock.SetUtc(t0.AddMinutes(14).AddSeconds(58));
        for (var i = 0; i < PanelLoginLockPolicy.ClientIpWrongLimit - 2; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await PostLoginAsync(client, $"r7-sw-{i}-{Guid.NewGuid():N}"[..16], WrongPin)).StatusCode);
        }

        factory.Clock.SetUtc(t0.AddMinutes(14).AddSeconds(59));
        var res = await PostLoginAsync(client, $"r7-sw-last-{Guid.NewGuid():N}"[..16], WrongPin);
        Console.WriteLine("R7N7-MARKER http_14m59 status=" + (int)res.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, res.StatusCode);
    }

    [Fact]
    [Trait("PanelLoginLock", "R7N7")]
    public async Task http_client_ip_sliding_19_at_t0_plus_one_at_15m00_returns_401()
    {
        await S3TestHelpers.ResetAsync(factory);
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.231");
        var t0 = factory.Clock.UtcNow;
        var client = factory.CreateClient();
        factory.Clock.SetUtc(t0);
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostLoginAsync(client, $"r7-swb-0-{Guid.NewGuid():N}"[..16], WrongPin)).StatusCode);
        factory.Clock.SetUtc(t0.AddMinutes(14).AddSeconds(58));
        for (var i = 0; i < PanelLoginLockPolicy.ClientIpWrongLimit - 2; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await PostLoginAsync(client, $"r7-swb-{i}-{Guid.NewGuid():N}"[..16], WrongPin)).StatusCode);
        }

        factory.Clock.SetUtc(t0.AddMinutes(15));
        var res = await PostLoginAsync(client, $"r7-swb-last-{Guid.NewGuid():N}"[..16], WrongPin);
        Console.WriteLine("R7N7-MARKER http_15m00 status=" + (int)res.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        Assert.False(IsClientIpLocked("203.0.113.231"));
    }

    [Fact]
    [Trait("PanelLoginLock", "R7N7")]
    public async Task http_client_ip_sliding_20_failures_spaced_10_minutes_never_locks()
    {
        await S3TestHelpers.ResetAsync(factory);
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.232");
        var t0 = factory.Clock.UtcNow;
        var client = factory.CreateClient();
        for (var i = 0; i < PanelLoginLockPolicy.ClientIpWrongLimit; i++)
        {
            factory.Clock.SetUtc(t0.AddMinutes(10 * i));
            var res = await PostLoginAsync(client, $"r7-s10-{i}-{Guid.NewGuid():N}"[..16], WrongPin);
            Console.WriteLine("R7N7-MARKER http_spaced10 i=" + i + " status=" + (int)res.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        }

        Assert.False(IsClientIpLocked("203.0.113.232"));
    }

    [Fact]
    [Trait("PanelLoginLock", "R7N7")]
    public async Task http_client_ip_sliding_20_failures_spaced_14_minutes_never_locks()
    {
        await S3TestHelpers.ResetAsync(factory);
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.233");
        var t0 = factory.Clock.UtcNow;
        var client = factory.CreateClient();
        for (var i = 0; i < PanelLoginLockPolicy.ClientIpWrongLimit; i++)
        {
            factory.Clock.SetUtc(t0.AddMinutes(14 * i));
            var res = await PostLoginAsync(client, $"r7-s14-{i}-{Guid.NewGuid():N}"[..16], WrongPin);
            Console.WriteLine("R7N7-MARKER http_spaced14 i=" + i + " status=" + (int)res.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        }

        Assert.False(IsClientIpLocked("203.0.113.233"));
    }


    private const string ClientIpsUrl = "/api/operator/panel-login-lock/client-ips";
    private const string UnlockClientIpUrl = "/api/operator/panel-login-lock/client-ips/unlock";
    private const string IpSettingsUrl = "/api/operator/panel-login-lock/ip-settings";

    [Fact]
    [Trait("PanelLoginLock", "R7G1")]
    public async Task list_locked_client_ips_marks_is_current_client_for_caller_ip_only()
    {
        await S3TestHelpers.ResetAsync(factory);
        await LockSpecificIpAsync("203.0.113.250");
        await LockSpecificIpAsync("203.0.113.251");

        // Login from an unlocked IP; then list while simulating the locked caller IP (Rule 1: prior RED was TEST — CreateOperatorClientAsync hit 429).
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.80");
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.250");
        var listRes = await manager.GetAsync(ClientIpsUrl);
        listRes.EnsureSuccessStatusCode();
        var list = await listRes.Content.ReadFromJsonAsync<JsonElement>();
        var rows = list.EnumerateArray().OrderBy(e => e.GetProperty("clientIp").GetString()).ToArray();
        Console.WriteLine("R7G1-MARKER isCurrentClient rows=" + string.Join(",", rows.Select(r => r.GetProperty("clientIp").GetString() + "=" + r.GetProperty("isCurrentClient").GetBoolean())));
        Assert.Equal(2, rows.Length);
        Assert.Equal("203.0.113.250", rows[0].GetProperty("clientIp").GetString());
        Assert.True(rows[0].GetProperty("isCurrentClient").GetBoolean());
        Assert.Equal("203.0.113.251", rows[1].GetProperty("clientIp").GetString());
        Assert.False(rows[1].GetProperty("isCurrentClient").GetBoolean());

        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.81");
        var owner = await factory.CreateOperatorClientAsync("owner", "5678");
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("::ffff:203.0.113.251");
        var list2Res = await owner.GetAsync(ClientIpsUrl);
        list2Res.EnsureSuccessStatusCode();
        var list2 = await list2Res.Content.ReadFromJsonAsync<JsonElement>();
        var row251 = list2.EnumerateArray().Single(e => e.GetProperty("clientIp").GetString() == "203.0.113.251");
        Assert.True(row251.GetProperty("isCurrentClient").GetBoolean());
        var row250 = list2.EnumerateArray().Single(e => e.GetProperty("clientIp").GetString() == "203.0.113.250");
        Assert.False(row250.GetProperty("isCurrentClient").GetBoolean());
    }


    [Fact]
    [Trait("PanelLoginLock", "R7O3")]
    public async Task unlock_ipv4_mapped_form_clears_plain_ipv4_lock_and_audits_unlocked()
    {
        await S3TestHelpers.ResetAsync(factory);
        await LockSpecificIpAsync("172.30.0.2");
        Assert.True(IsClientIpLocked("172.30.0.2"));
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var res = await manager.PostAsJsonAsync(UnlockClientIpUrl, new { clientIp = "::ffff:172.30.0.2" });
        Console.WriteLine("R7O3-MARKER unlock_mapped status=" + (int)res.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
        Assert.False(IsClientIpLocked("172.30.0.2"));
        Assert.False(IsClientIpLocked("::ffff:172.30.0.2"));

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = await db.AuditLog.SingleAsync(a => a.Action.StartsWith("panel_login_ip_lock."));
        Assert.Equal("panel_login_ip_lock.client_ip_unlocked", row.Action);
        Assert.Contains("172.30.0.2", row.DetailsJson, StringComparison.Ordinal);
        Assert.DoesNotContain("::ffff:", row.DetailsJson, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("PanelLoginLock", "R7O3")]
    public async Task list_locked_client_ips_shows_plain_ipv4_after_mapped_failures()
    {
        await S3TestHelpers.ResetAsync(factory);
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("::ffff:203.0.113.44");
        var client = factory.CreateClient();
        for (var i = 0; i < PanelLoginLockPolicy.ClientIpWrongLimit; i++)
        {
            await PostLoginAsync(client, $"r7-map-{i}-{Guid.NewGuid():N}"[..16], WrongPin);
        }

        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.80");
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var list = await (await manager.GetAsync(ClientIpsUrl)).Content.ReadFromJsonAsync<JsonElement>();
        var row = list.EnumerateArray().Single();
        Console.WriteLine("R7O3-MARKER list_ip=" + row.GetProperty("clientIp").GetString());
        Assert.Equal("203.0.113.44", row.GetProperty("clientIp").GetString());
    }

    private async Task<HttpClient> CreateClientForRoleAsync(string role) => role switch
    {
        "owner" => await factory.CreateOperatorClientAsync("owner", "5678"),
        "manager" => await factory.CreateOperatorClientAsync("manager", "1234"),
        "operator" => await factory.CreateOperatorClientAsync(),
        _ => factory.CreateClient(),
    };

    private async Task LockSpecificIpAsync(string ip)
    {
        var prev = factory.SimulatedRemoteIpAddress;
        factory.SimulatedRemoteIpAddress = IPAddress.Parse(ip);
        var client = factory.CreateClient();
        for (var i = 0; i < PanelLoginLockPolicy.ClientIpWrongLimit; i++)
        {
            await PostLoginAsync(client, $"r6b-ip-{i}-{Guid.NewGuid():N}"[..16], WrongPin);
        }

        factory.SimulatedRemoteIpAddress = prev;
    }

    private bool IsClientIpLocked(string ip)
    {
        using var scope = factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<LoginAttemptTracker>()
            .GetClientIpState(IPAddress.Parse(ip), factory.Clock.UtcNow).IsLocked;
    }

    private async Task<PanelLoginIpLockSettingsEntity> ReadIpSettingsRowAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.PanelLoginIpLockSettings.AsNoTracking().SingleAsync();
    }

    private PanelLoginClientIpThresholds ReadCurrentIpPolicy()
    {
        using var scope = factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<PanelLoginClientIpPolicyState>().Current;
    }

    private static void FillAllUserEntriesLocked(LoginAttemptTracker tracker, DateTimeOffset now)
    {
        for (var i = 0; i < LoginAttemptTracker.MaxEntries; i++)
        {
            for (var k = 0; k < LoginAttemptTracker.WrongLimit; k++)
            {
                tracker.RegisterFailure($"r6b-cap-{i}", now.AddMilliseconds(i));
            }
        }
    }

    [Fact]
    [Trait("PanelLoginLock", "R6bR4")]
    [Trait("PanelLoginLock", "R7N1")]
    public async Task capacity_full_active_locks_real_operator_good_pin_returns_200()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager, $"r6b-real-{Guid.NewGuid():N}"[..16]);
        using (var scope = factory.Services.CreateScope())
        {
            var tracker = scope.ServiceProvider.GetRequiredService<LoginAttemptTracker>();
            FillAllUserEntriesLocked(tracker, factory.Clock.UtcNow);
            Assert.Equal(
                LoginAttemptTracker.FailureResult.NotTrackedCapacityFull,
                tracker.RegisterFailure("r6b-probe", factory.Clock.UtcNow));
        }

        var res = await PostLoginAsync(factory.CreateClient(), username, GoodPin);
        Console.WriteLine("R7N1-MARKER capacity_full_good_pin status=" + (int)res.StatusCode);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    [Trait("PanelLoginLock", "R7Clar2F1")]
    public async Task capacity_full_correct_pin_issues_session_and_does_not_track_username()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager, $"r7-c2f1-{Guid.NewGuid():N}"[..16]);
        using (var scope = factory.Services.CreateScope())
        {
            var tracker = scope.ServiceProvider.GetRequiredService<LoginAttemptTracker>();
            FillAllUserEntriesLocked(tracker, factory.Clock.UtcNow);
            Assert.Equal(
                LoginAttemptTracker.FailureResult.NotTrackedCapacityFull,
                tracker.RegisterFailure("r7-c2f1-probe", factory.Clock.UtcNow));
        }

        Console.WriteLine("R7CLAR2F1-MARKER body-ran username=" + username);
        var res = await PostLoginAsync(factory.CreateClient(), username, GoodPin);
        Console.WriteLine("R7CLAR2F1-MARKER capacity_full_correct_pin status=" + (int)res.StatusCode
            + " set_cookie=" + res.Headers.Contains("Set-Cookie"));
        Assert.True(
            res.StatusCode == HttpStatusCode.OK,
            "Clar2-amended F1: correct PIN at full cap must return 200, got " + (int)res.StatusCode);
        Assert.True(
            res.Headers.Contains("Set-Cookie"),
            "Clar2-amended F1: correct PIN at full cap must issue session cookie");

        using (var scope = factory.Services.CreateScope())
        {
            var tracker = scope.ServiceProvider.GetRequiredService<LoginAttemptTracker>();
            var now = factory.Clock.UtcNow;
            var state = tracker.GetState(username, now);
            Console.WriteLine("R7CLAR2F1-MARKER tracked failureCount=" + state.FailureCount
                + " isLocked=" + state.IsLocked
                + " register=" + tracker.RegisterFailure(username, now));
            Assert.False(
                state.IsLocked,
                "Clar2-amended F1: untracked correct-PIN login must not lock the username");
            Assert.Equal(
                0,
                state.FailureCount);
            Assert.Equal(
                LoginAttemptTracker.FailureResult.NotTrackedCapacityFull,
                tracker.RegisterFailure(username, now));
        }
    }

    [Fact]
    [Trait("PanelLoginLock", "R7N1")]
    public async Task capacity_full_active_locks_real_operator_wrong_pin_returns_401_and_counts_ip()
    {
        await S3TestHelpers.ResetAsync(factory);
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.220");
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager, $"r7-capw-{Guid.NewGuid():N}"[..16]);
        using (var scope = factory.Services.CreateScope())
        {
            var tracker = scope.ServiceProvider.GetRequiredService<LoginAttemptTracker>();
            FillAllUserEntriesLocked(tracker, factory.Clock.UtcNow);
        }

        var client = factory.CreateClient();
        for (var i = 0; i < PanelLoginLockPolicy.ClientIpWrongLimit - 1; i++)
        {
            var res = await PostLoginAsync(client, username, WrongPin);
            Console.WriteLine("R7N1-MARKER capacity_full_wrong_pin iter=" + i + " status=" + (int)res.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        }

        var locked = await PostLoginAsync(client, username, WrongPin);
        Console.WriteLine("R7N1-MARKER capacity_full_wrong_pin lock_status=" + (int)locked.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, locked.StatusCode);
        Assert.True(IsClientIpLocked("203.0.113.220"));

        using (var scope = factory.Services.CreateScope())
        {
            var tracker = scope.ServiceProvider.GetRequiredService<LoginAttemptTracker>();
            var now = factory.Clock.UtcNow;
            var state = tracker.GetState(username, now);
            Console.WriteLine("R7N1-MARKER capacity_full_wrong_pin tracked failureCount=" + state.FailureCount
                + " isLocked=" + state.IsLocked);
            Assert.False(state.IsLocked);
            Assert.Equal(0, state.FailureCount);
            Assert.Equal(
                LoginAttemptTracker.FailureResult.NotTrackedCapacityFull,
                tracker.RegisterFailure(username, now));
        }
    }

    [Fact]
    [Trait("PanelLoginLock", "R7N1")]
    public async Task capacity_full_correct_pin_from_locked_ip_returns_429()
    {
        await S3TestHelpers.ResetAsync(factory);
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.221");
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager, $"r7-capip-{Guid.NewGuid():N}"[..16]);
        await LockClientIpAsync(factory.CreateClient());
        using (var scope = factory.Services.CreateScope())
        {
            var tracker = scope.ServiceProvider.GetRequiredService<LoginAttemptTracker>();
            FillAllUserEntriesLocked(tracker, factory.Clock.UtcNow);
        }

        var res = await PostLoginAsync(factory.CreateClient(), username, GoodPin);
        Console.WriteLine("R7N1-MARKER capacity_full_ip_locked status=" + (int)res.StatusCode);
        await AssertLoginLockedAsync(res);
    }

    [Fact]
    [Trait("PanelLoginLock", "R7N1")]
    public async Task capacity_full_parallel_correct_and_wrong_pins_return_only_200_or_401_never_500()
    {
        await S3TestHelpers.ResetAsync(factory);
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.222");
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var username = await CreateUserAsync(manager, $"r7-capp-{Guid.NewGuid():N}"[..16]);
        using (var scope = factory.Services.CreateScope())
        {
            var tracker = scope.ServiceProvider.GetRequiredService<LoginAttemptTracker>();
            FillAllUserEntriesLocked(tracker, factory.Clock.UtcNow);
        }

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 32).Select(i =>
                PostLoginAsync(factory.CreateClient(), username, i % 2 == 0 ? GoodPin : WrongPin)));
        for (var i = 0; i < responses.Length; i++)
        {
            var res = responses[i];
            Console.WriteLine("R7N1-MARKER capacity_full_parallel i=" + i + " status=" + (int)res.StatusCode);
            Assert.True(
                res.StatusCode is HttpStatusCode.OK or HttpStatusCode.Unauthorized,
                "R7N1 expected only 200/401 at capacity, got " + (int)res.StatusCode);
            if (i % 2 == 0)
            {
                Assert.Equal(HttpStatusCode.OK, res.StatusCode);
            }
            else
            {
                Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
            }
        }
    }

    [Fact]
    [Trait("PanelLoginLock", "R6bR4")]
    public async Task capacity_full_unknown_user_verifies_exactly_one_dummy_hash()
    {
        await S3TestHelpers.ResetAsync(factory);
        using (var scope = factory.Services.CreateScope())
        {
            var tracker = scope.ServiceProvider.GetRequiredService<LoginAttemptTracker>();
            FillAllUserEntriesLocked(tracker, factory.Clock.UtcNow);
        }

        OperatorAuthService.ResetHashVerificationCountersForTests();
        var res = await PostLoginAsync(factory.CreateClient(), "r6b-cap-unknown", WrongPin);
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        Assert.Equal(1, OperatorAuthService.HashVerificationsInLastLogin);
    }

    [Theory]
    [Trait("PanelLoginLock", "R6bR4")]
    [InlineData("owner", 200)]
    [InlineData("manager", 200)]
    [InlineData("operator", 403)]
    [InlineData("anonymous", 401)]
    public async Task role_matrix_list_locked_client_ips(string role, int expectedStatus)
    {
        await S3TestHelpers.ResetAsync(factory);
        await LockSpecificIpAsync("203.0.113.210");
        var client = await CreateClientForRoleAsync(role);
        var res = await client.GetAsync(ClientIpsUrl);
        Assert.Equal(expectedStatus, (int)res.StatusCode);
        if (expectedStatus == 200)
        {
            var rows = await res.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("203.0.113.210", rows.EnumerateArray().Single().GetProperty("clientIp").GetString());
        }

        if (expectedStatus == 403)
        {
            var body = await res.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("forbidden", body.GetProperty("code").GetString());
        }
    }

    [Theory]
    [Trait("PanelLoginLock", "R6bR4")]
    [InlineData("owner", 204)]
    [InlineData("manager", 204)]
    [InlineData("operator", 403)]
    [InlineData("anonymous", 401)]
    public async Task role_matrix_unlock_client_ip(string role, int expectedStatus)
    {
        await S3TestHelpers.ResetAsync(factory);
        await LockSpecificIpAsync("203.0.113.211");
        var client = await CreateClientForRoleAsync(role);
        var res = await client.PostAsJsonAsync(UnlockClientIpUrl, new { clientIp = "203.0.113.211" });
        Assert.Equal(expectedStatus, (int)res.StatusCode);
        if (expectedStatus == 403)
        {
            var body = await res.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("forbidden", body.GetProperty("code").GetString());
        }

        Assert.Equal(expectedStatus != 204, IsClientIpLocked("203.0.113.211"));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var auditCount = await db.AuditLog.CountAsync(a => a.Action == "panel_login_ip_lock.client_ip_unlocked");
        Assert.Equal(expectedStatus == 204 ? 1 : 0, auditCount);
    }

    [Theory]
    [Trait("PanelLoginLock", "R6bR4")]
    [InlineData("owner", 200)]
    [InlineData("manager", 200)]
    [InlineData("operator", 403)]
    [InlineData("anonymous", 401)]
    public async Task role_matrix_get_ip_lock_settings(string role, int expectedStatus)
    {
        await S3TestHelpers.ResetAsync(factory);
        var client = await CreateClientForRoleAsync(role);
        var res = await client.GetAsync(IpSettingsUrl);
        Assert.Equal(expectedStatus, (int)res.StatusCode);
        if (expectedStatus == 403)
        {
            var body = await res.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("forbidden", body.GetProperty("code").GetString());
        }
    }

    [Theory]
    [Trait("PanelLoginLock", "R6bR4")]
    [InlineData("owner", 200)]
    [InlineData("manager", 200)]
    [InlineData("operator", 403)]
    [InlineData("anonymous", 401)]
    public async Task role_matrix_put_ip_lock_settings(string role, int expectedStatus)
    {
        await S3TestHelpers.ResetAsync(factory);
        var client = await CreateClientForRoleAsync(role);
        var res = await client.PutAsJsonAsync(IpSettingsUrl, new { wrongLimit = 7, failureWindowMinutes = 30, lockMinutes = 45 });
        Assert.Equal(expectedStatus, (int)res.StatusCode);
        if (expectedStatus == 403)
        {
            var body = await res.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("forbidden", body.GetProperty("code").GetString());
        }

        var changed = expectedStatus == 200;
        var row = await ReadIpSettingsRowAsync();
        Assert.Equal(changed ? 7 : 20, row.WrongLimit);
        Assert.Equal(changed ? 30 : 15, row.FailureWindowMinutes);
        Assert.Equal(changed ? 45 : 15, row.LockMinutes);
        Assert.Equal(changed ? 7 : 20, ReadCurrentIpPolicy().WrongLimit);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var auditCount = await db.AuditLog.CountAsync(a => a.Action == "panel_login_ip_lock.settings_changed");
        Assert.Equal(changed ? 1 : 0, auditCount);
    }

    [Theory]
    [Trait("PanelLoginLock", "R6bR4")]
    [InlineData(0, 15, 15)]
    [InlineData(-1, 15, 15)]
    [InlineData(501, 15, 15)]
    [InlineData(20, 0, 15)]
    [InlineData(20, 1441, 15)]
    [InlineData(20, 15, 0)]
    [InlineData(20, 15, 1441)]
    public async Task out_of_range_ip_lock_settings_rejected_without_side_effects(int wrongLimit, int windowMinutes, int lockMinutes)
    {
        await S3TestHelpers.ResetAsync(factory);
        var owner = await factory.CreateOperatorClientAsync("owner", "5678");
        var res = await owner.PutAsJsonAsync(IpSettingsUrl, new { wrongLimit, failureWindowMinutes = windowMinutes, lockMinutes });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("invalid_ip_lock_settings", body.GetProperty("code").GetString());

        var row = await ReadIpSettingsRowAsync();
        Assert.Equal(20, row.WrongLimit);
        Assert.Equal(15, row.FailureWindowMinutes);
        Assert.Equal(15, row.LockMinutes);
        Assert.Equal(PanelLoginClientIpThresholds.FromDefaults(), ReadCurrentIpPolicy());

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(0, await db.AuditLog.CountAsync(a => a.Action == "panel_login_ip_lock.settings_changed"));
    }

    [Theory]
    [Trait("PanelLoginLock", "R6bR4")]
    [InlineData(1, 1, 1)]
    [InlineData(500, 1440, 1440)]
    public async Task boundary_ip_lock_settings_accepted(int wrongLimit, int windowMinutes, int lockMinutes)
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var res = await manager.PutAsJsonAsync(IpSettingsUrl, new { wrongLimit, failureWindowMinutes = windowMinutes, lockMinutes });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(wrongLimit, body.GetProperty("wrongLimit").GetInt32());
        Assert.Equal(windowMinutes, body.GetProperty("failureWindowMinutes").GetInt32());
        Assert.Equal(lockMinutes, body.GetProperty("lockMinutes").GetInt32());
    }

    [Fact]
    [Trait("PanelLoginLock", "R6bR4")]
    public async Task ip_lock_settings_audit_records_previous_current_and_actor()
    {
        await S3TestHelpers.ResetAsync(factory);
        var owner = await factory.CreateOperatorClientAsync("owner", "5678");
        (await owner.PutAsJsonAsync(IpSettingsUrl, new { wrongLimit = 7, failureWindowMinutes = 30, lockMinutes = 45 }))
            .EnsureSuccessStatusCode();

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ownerUser = await db.OperatorUsers.SingleAsync(u => u.Username == "owner");
        var row = await db.AuditLog.SingleAsync(a => a.Action == "panel_login_ip_lock.settings_changed");
        Assert.Equal(ownerUser.Id, row.ActorUserId);
        using var doc = JsonDocument.Parse(row.DetailsJson);
        var root = doc.RootElement;
        Assert.Equal(ownerUser.Id.ToString(), root.GetProperty("actorUserId").GetString());
        Assert.Equal(20, root.GetProperty("previous").GetProperty("WrongLimit").GetInt32());
        Assert.Equal(15, root.GetProperty("previous").GetProperty("LockMinutes").GetInt32());
        Assert.Equal(7, root.GetProperty("current").GetProperty("WrongLimit").GetInt32());
        Assert.Equal(30, root.GetProperty("current").GetProperty("FailureWindowMinutes").GetInt32());
        Assert.Equal(45, root.GetProperty("current").GetProperty("LockMinutes").GetInt32());
    }

    [Fact]
    [Trait("PanelLoginLock", "R6bR4")]
    public async Task configured_ip_lock_minutes_drive_retry_after_and_expiry()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        (await manager.PutAsJsonAsync(IpSettingsUrl, new { wrongLimit = 3, failureWindowMinutes = 15, lockMinutes = 60 }))
            .EnsureSuccessStatusCode();

        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.212");
        var client = factory.CreateClient();
        HttpResponseMessage last = null!;
        for (var i = 0; i < 3; i++)
        {
            last = await PostLoginAsync(client, $"r6b-lm-{i}-{Guid.NewGuid():N}"[..16], WrongPin);
        }

        var body = await AssertLoginLockedAsync(last);
        Assert.InRange(body.GetProperty("retryAfterSeconds").GetInt32(), 3500, 3600);
        factory.Clock.SetUtc(factory.Clock.UtcNow.AddMinutes(30));
        Assert.True(IsClientIpLocked("203.0.113.212"));
        factory.Clock.SetUtc(factory.Clock.UtcNow.AddMinutes(31));
        Assert.False(IsClientIpLocked("203.0.113.212"));
    }

    [Fact]
    [Trait("PanelLoginLock", "R6bR4")]
    public async Task configured_ip_failure_window_resets_count()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        (await manager.PutAsJsonAsync(IpSettingsUrl, new { wrongLimit = 3, failureWindowMinutes = 2, lockMinutes = 15 }))
            .EnsureSuccessStatusCode();

        factory.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.213");
        var client = factory.CreateClient();
        for (var i = 0; i < 2; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await PostLoginAsync(client, $"r6b-win-{i}-{Guid.NewGuid():N}"[..16], WrongPin)).StatusCode);
        }

        factory.Clock.SetUtc(factory.Clock.UtcNow.AddMinutes(3));
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostLoginAsync(client, $"r6b-win-x-{Guid.NewGuid():N}"[..16], WrongPin)).StatusCode);
        Assert.False(IsClientIpLocked("203.0.113.213"));
    }

    [Fact]
    [Trait("PanelLoginLock", "R6bR4")]
    public async Task persisted_ip_lock_settings_apply_after_restart_via_bootstrap()
    {
        await using var hostA = new GameClubWebApplicationFactory();
        await S3TestHelpers.ResetAsync(hostA);
        var manager = await hostA.CreateOperatorClientAsync("manager", "1234");
        (await manager.PutAsJsonAsync(IpSettingsUrl, new { wrongLimit = 3, failureWindowMinutes = 30, lockMinutes = 45 }))
            .EnsureSuccessStatusCode();

        var cs = hostA.ConnectionString;
        await using var hostB = new GameClubWebApplicationFactory
        {
            ConnectionStringOverride = cs,
            PreserveDatabaseOnBootstrap = true,
        };
        _ = hostB.CreateClient();
        using (var scope0 = hostB.Services.CreateScope())
        {
            Assert.Equal(
                PanelLoginClientIpThresholds.FromDefaults(),
                scope0.ServiceProvider.GetRequiredService<PanelLoginClientIpPolicyState>().Current);
        }

        await ActivatorUtilities.CreateInstance<PanelLoginIpLockSettingsBootstrap>(hostB.Services).StartAsync(default);
        using (var scope = hostB.Services.CreateScope())
        {
            var policy = scope.ServiceProvider.GetRequiredService<PanelLoginClientIpPolicyState>().Current;
            Assert.Equal(3, policy.WrongLimit);
            Assert.Equal(TimeSpan.FromMinutes(30), policy.FailureWindow);
            Assert.Equal(TimeSpan.FromMinutes(45), policy.LockDuration);
        }

        hostB.SimulatedRemoteIpAddress = IPAddress.Parse("203.0.113.214");
        var client = hostB.CreateClient();
        HttpResponseMessage last = null!;
        for (var i = 0; i < 3; i++)
        {
            last = await PostLoginAsync(client, $"r6b-rst-{i}-{Guid.NewGuid():N}"[..16], WrongPin);
        }

        await AssertLoginLockedAsync(last);
    }

    [Fact]
    [Trait("PanelLoginLock", "R6bR4")]
    public async Task unlock_non_locked_client_ip_writes_noop_audit()
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var res = await manager.PostAsJsonAsync(UnlockClientIpUrl, new { clientIp = "203.0.113.215" });
        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = await db.AuditLog.SingleAsync(a => a.Action.StartsWith("panel_login_ip_lock."));
        Assert.Equal("panel_login_ip_lock.client_ip_unlock_noop", row.Action);
        Assert.Contains("203.0.113.215", row.DetailsJson, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("PanelLoginLock", "R6bR4")]
    [InlineData("not-an-ip")]
    [InlineData("")]
    public async Task unlock_invalid_client_ip_returns_400_with_no_audit(string ip)
    {
        await S3TestHelpers.ResetAsync(factory);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var res = await manager.PostAsJsonAsync(UnlockClientIpUrl, new { clientIp = ip });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("invalid_client_ip", body.GetProperty("code").GetString());

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(0, await db.AuditLog.CountAsync(a => a.Action.StartsWith("panel_login_ip_lock.")));
    }

    [Fact]
    [Trait("PanelLoginLock", "R6bR4")]
    public async Task unlock_client_ip_audit_carries_actor_and_clears_only_target_ip()
    {
        await S3TestHelpers.ResetAsync(factory);
        await LockSpecificIpAsync("203.0.113.216");
        await LockSpecificIpAsync("203.0.113.217");
        var owner = await factory.CreateOperatorClientAsync("owner", "5678");
        (await owner.PostAsJsonAsync(UnlockClientIpUrl, new { clientIp = "203.0.113.216" })).EnsureSuccessStatusCode();

        Assert.False(IsClientIpLocked("203.0.113.216"));
        Assert.True(IsClientIpLocked("203.0.113.217"));

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ownerUser = await db.OperatorUsers.SingleAsync(u => u.Username == "owner");
        var row = await db.AuditLog.SingleAsync(a => a.Action == "panel_login_ip_lock.client_ip_unlocked");
        Assert.Equal(ownerUser.Id, row.ActorUserId);
        using var doc = JsonDocument.Parse(row.DetailsJson);
        Assert.Equal(ownerUser.Id.ToString(), doc.RootElement.GetProperty("actorUserId").GetString());

        var list = await (await owner.GetAsync(ClientIpsUrl)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(new[] { "203.0.113.217" }, list.EnumerateArray().Select(e => e.GetProperty("clientIp").GetString()).ToArray());
    }

    private sealed class PanelLoginSaveFaultInterceptor : SaveChangesInterceptor
    {
        public string? FailOnAuditAction { get; set; }

        public int SaveCallCount { get; set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            SaveCallCount++;
            if (FailOnAuditAction is not null
                && eventData.Context is not null
                && eventData.Context.ChangeTracker.Entries<AuditLogEntry>()
                    .Any(e => e.State == EntityState.Added && e.Entity.Action == FailOnAuditAction))
            {
                throw new InvalidOperationException($"simulated_save_failure:{FailOnAuditAction}");
            }

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    private sealed class PanelLoginSaveFaultDbContextOptions(PanelLoginSaveFaultInterceptor interceptor)
        : IDbContextOptionsConfiguration<AppDbContext>
    {
        public void Configure(IServiceProvider serviceProvider, DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.AddInterceptors(interceptor);
    }

    private sealed class FaultInjectingPanelLoginFactory : GameClubWebApplicationFactory
    {
        public PanelLoginSaveFaultInterceptor SaveFault { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton(SaveFault);
                services.TryAddEnumerable(
                    ServiceDescriptor.Singleton<IDbContextOptionsConfiguration<AppDbContext>, PanelLoginSaveFaultDbContextOptions>());
            });
        }
    }

    private static Task<HttpResponseMessage> PostLoginAsync(HttpClient client, string username, string pin)
        => client.PostAsJsonAsync("/api/operator/auth/login", new { username, pin });

    private static Task<HttpResponseMessage> PostLoginOnFactoryAsync(GameClubWebApplicationFactory f, string username, string pin)
        => PostLoginAsync(f.CreateClient(), username, pin);

    private async Task<string> CreateUserAsync(HttpClient manager, string? username = null, string role = "Operator")
    {
        username ??= $"pll-{Guid.NewGuid():N}"[..16];
        var res = await manager.PostAsJsonAsync("/api/operator/users", new { username, pin = GoodPin, role });
        res.EnsureSuccessStatusCode();
        return username;
    }

    private static async Task FailLoginTimesAsync(HttpClient client, string username, int count)
    {
        for (var i = 0; i < count; i++)
        {
            await PostLoginAsync(client, username, WrongPin);
        }
    }

    private static async Task LockUserAsync(HttpClient client, string username)
    {
        await FailLoginTimesAsync(client, username, 4);
        await PostLoginAsync(client, username, WrongPin);
    }

    private static async Task LockClientIpAsync(HttpClient client)
    {
        for (var i = 0; i < PanelLoginLockPolicy.ClientIpWrongLimit - 1; i++)
        {
            await PostLoginAsync(client, $"r6-lock-{i}-{Guid.NewGuid():N}"[..18], WrongPin);
        }

        await PostLoginAsync(client, $"r6-lock-final-{Guid.NewGuid():N}"[..16], WrongPin);
    }

    private static async Task LockUserOnFactoryAsync(GameClubWebApplicationFactory f, string username)
        => await LockUserAsync(f.CreateClient(), username);

    private async Task<Guid> FindUserIdAsync(string username)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.OperatorUsers.Where(u => u.Username == username).Select(u => u.Id).SingleAsync();
    }

    private static async Task AssertInvalidLoginAsync(HttpResponseMessage res)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("invalid_login", body.GetProperty("code").GetString());
        Assert.Equal("Invalid username or PIN.", body.GetProperty("message").GetString());
        Assert.Equal("invalid_login", body.GetProperty("error").GetString());
    }

    private static string ToPersianDigitsForTest(int value)
    {
        var ascii = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var chars = new char[ascii.Length];
        for (var i = 0; i < ascii.Length; i++)
        {
            chars[i] = ascii[i] is >= '0' and <= '9' ? (char)('\u06F0' + (ascii[i] - '0')) : ascii[i];
        }

        return new string(chars);
    }

    private static async Task<JsonElement> AssertLoginLockedAsync(HttpResponseMessage res)
    {
        Assert.Equal(HttpStatusCode.TooManyRequests, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("login_locked", body.GetProperty("code").GetString());
        Assert.Equal("login_locked", body.GetProperty("error").GetString());
        var retryAfterSeconds = body.GetProperty("retryAfterSeconds").GetInt32();
        Assert.True(retryAfterSeconds >= 1);
        var expectedMinutes = Math.Max(1, (retryAfterSeconds + 59) / 60);
        var expectedMessage = $"ورود موقتاً امکان‌پذیر نیست. لطفاً {ToPersianDigitsForTest(expectedMinutes)} دقیقهٔ دیگر دوباره تلاش کنید یا با مدیر تماس بگیرید.";
        Assert.Equal(expectedMessage, body.GetProperty("message").GetString());
        Assert.True(body.TryGetProperty("lockedUntilUtc", out var until));
        Assert.False(string.IsNullOrWhiteSpace(until.GetString()));
        return body;
    }
}
