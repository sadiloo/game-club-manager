using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using GameClub.Billing;
using GameClub.Kiosk.Core.Protocol;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Kiosk;
using GameClub.Server.Time;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class KioskPasswordUiContractTests(GameClubWebApplicationFactory factory)
{
    private async Task ResetKioskCredentialsAsync()
    {
        factory.SimulatedRemoteIpAddress = null;
        await S3TestHelpers.ResetAsync(factory);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlRawAsync("DELETE FROM kiosk_credentials");
        await db.Database.ExecuteSqlRawAsync(
            """DELETE FROM audit_log WHERE "Action" LIKE 'kiosk.credential%'""");
        scope.ServiceProvider.GetRequiredService<KioskCredentialOldPasswordLockTracker>().ResetAll();
        await using (var lockScope = factory.Services.CreateAsyncScope())
        {
            lockScope.ServiceProvider.GetRequiredService<KioskSetupLockTracker>().RegisterSuccess("unknown");
        }
    }

    [Fact]
    public async Task ins07_manager_real_login_status_false_then_put_manager_and_operator_status_true()
    {
        await ResetKioskCredentialsAsync();
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var login = await manager.PostAsJsonAsync("/api/operator/auth/login", new { username = "manager", pin = "1234" });
        login.EnsureSuccessStatusCode();
        var loginDoc = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        Assert.Equal("Manager", loginDoc.RootElement.GetProperty("role").GetString());

        var before = await manager.GetFromJsonAsync<JsonElement>("/api/operator/kiosk-credentials");
        Assert.False(before.GetProperty("managerSet").GetBoolean());
        Assert.False(before.GetProperty("operatorSet").GetBoolean());

        (await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "KioskM1" }))
            .EnsureSuccessStatusCode();
        var mid = await manager.GetFromJsonAsync<JsonElement>("/api/operator/kiosk-credentials");
        Assert.True(mid.GetProperty("managerSet").GetBoolean());
        Assert.False(mid.GetProperty("operatorSet").GetBoolean());
        Assert.NotNull(mid.GetProperty("managerUpdatedAtUtc").GetString());

        (await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/operator", new { newPassword = "KioskO2" }))
            .EnsureSuccessStatusCode();
        var after = await manager.GetFromJsonAsync<JsonElement>("/api/operator/kiosk-credentials");
        Assert.True(after.GetProperty("managerSet").GetBoolean());
        Assert.True(after.GetProperty("operatorSet").GetBoolean());
    }

    [Fact]
    public async Task ins07_stored_value_is_hash_not_plaintext_and_audit_has_actor_role_no_secret()
    {
        await ResetKioskCredentialsAsync();
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "KioskM1x" });
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = await db.KioskCredentials.SingleAsync(r => r.Role == "manager");
        Assert.NotEqual("KioskM1x", row.PasswordHash);
        Assert.DoesNotContain("KioskM1x", row.PasswordHash);
        Assert.True(row.PasswordHash.Length > 40);

        var managerUser = await db.OperatorUsers.SingleAsync(u => u.Username == "manager");
        Assert.Equal(managerUser.Id, row.UpdatedByUserId);

        var audit = await db.AuditLog.SingleAsync(a => a.Action == "kiosk.credential_set");
        Assert.Contains("\"role\":\"manager\"", audit.DetailsJson);
        Assert.DoesNotContain("KioskM1x", audit.DetailsJson);
        Assert.Equal(managerUser.Id, audit.ActorUserId);
    }

    [Fact]
    public async Task ins07_owner_real_login_can_put()
    {
        await ResetKioskCredentialsAsync();
        var owner = await factory.CreateOperatorClientAsync("owner", "5678");
        var put = await owner.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "OwnerM1" });
        put.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task ins07_same_password_for_both_roles_rejected_400_must_differ_and_hash_unchanged()
    {
        await ResetKioskCredentialsAsync();
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "SamePw1" });
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/operator", new { newPassword = "KioskO2" });

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var opHashBefore = (await db.KioskCredentials.SingleAsync(r => r.Role == "operator")).PasswordHash;
        var auditBefore = await db.AuditLog.CountAsync(a => a.Action == "kiosk.credential_set");

        var second = await manager.PutAsJsonAsync(
            "/api/operator/kiosk-credentials/operator",
            new { newPassword = "SamePw1", oldPassword = "KioskO2" });
        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
        var body = JsonDocument.Parse(await second.Content.ReadAsStringAsync());
        Assert.Equal("kiosk_passwords_must_differ", body.RootElement.GetProperty("code").GetString());

        var opHashAfter = (await db.KioskCredentials.SingleAsync(r => r.Role == "operator")).PasswordHash;
        Assert.Equal(opHashBefore, opHashAfter);
        Assert.Equal(auditBefore, await db.AuditLog.CountAsync(a => a.Action == "kiosk.credential_set"));
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("abcde")]
    [InlineData("abc 1234")]
    [InlineData("abc-1234")]
    [InlineData("۱۲۳۴۵۶")]
    [InlineData("pässword1")]
    [InlineData("")]
    public async Task ins07_format_rejections_return_400_invalid_password(string password)
    {
        await ResetKioskCredentialsAsync();
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rowsBefore = await db.KioskCredentials.CountAsync();
        var auditBefore = await db.AuditLog.CountAsync(a => a.Action == "kiosk.credential_set");

        var response = await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = password });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("invalid_password", body.RootElement.GetProperty("code").GetString());

        Assert.Equal(rowsBefore, await db.KioskCredentials.CountAsync());
        Assert.Equal(auditBefore, await db.AuditLog.CountAsync(a => a.Action == "kiosk.credential_set"));
    }

    [Fact]
    public async Task ins07_invalid_role_returns_400_invalid_role()
    {
        await ResetKioskCredentialsAsync();
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var response = await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/admin", new { newPassword = "ValidPw1" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("invalid_role", body.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task kio17_put_new_password_bumps_credentials_version_in_station_config_and_heartbeat_ack()
    {
        await ResetKioskCredentialsAsync();
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "OldPw111" });
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/operator", new { newPassword = "KioskO2x" });

        var api = factory.CreateClientWithKey();
        await S3TestHelpers.RegisterPc(api, "PC-KPW", PilotSeed.PcNormalGroupId);
        var (deviceId, deviceKey, _) = await PairAsync("PC-KPW");
        var kiosk = factory.CreateClient();
        kiosk.DefaultRequestHeaders.Add(KioskDeviceAuthMiddleware.DeviceIdHeader, deviceId.ToString());
        kiosk.DefaultRequestHeaders.Add(KioskDeviceAuthMiddleware.DeviceKeyHeader, deviceKey);
        var config1 = await kiosk.GetFromJsonAsync<JsonElement>("/api/kiosk/stations/PC-KPW/config");
        var v1 = config1.GetProperty("credentialsVersion").GetInt32();
        var h1 = config1.GetProperty("kioskManagerHash").GetString();

        var change = await manager.PutAsJsonAsync(
            "/api/operator/kiosk-credentials/manager",
            new { newPassword = "NewPw222", oldPassword = "OldPw111" });
        change.EnsureSuccessStatusCode();

        var config2 = await kiosk.GetFromJsonAsync<JsonElement>("/api/kiosk/stations/PC-KPW/config");
        Assert.True(config2.GetProperty("credentialsVersion").GetInt32() > v1);
        Assert.NotEqual(h1, config2.GetProperty("kioskManagerHash").GetString());

        var baseUri = factory.CreateClient().BaseAddress!;
        await using var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(baseUri, "hubs/kiosk"), options =>
            {
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.Headers.Add(KioskDeviceAuthMiddleware.DeviceIdHeader, deviceId.ToString());
                options.Headers.Add(KioskDeviceAuthMiddleware.DeviceKeyHeader, deviceKey);
            })
            .Build();
        await connection.StartAsync();
        var ack = await connection.InvokeAsync<KioskHeartbeatAck>(
            "Heartbeat",
            new KioskHeartbeatRequest { ClientMonotonicMs = 1_000 });
        Assert.True(ack.CredentialsVersion > v1);
    }

    [Fact]
    public async Task kio17_verify_admin_password_accepts_new_refuses_old_over_real_endpoint()
    {
        await ResetKioskCredentialsAsync();
        factory.SimulatedRemoteIpAddress = IPAddress.Parse("198.51.100." + Random.Shared.Next(1, 200));
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "OldPw111" });
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/operator", new { newPassword = "KioskO2x" });
        (await manager.PutAsJsonAsync(
            "/api/operator/kiosk-credentials/manager",
            new { newPassword = "NewPw222", oldPassword = "OldPw111" })).EnsureSuccessStatusCode();

        var client = factory.CreateClient();
        var ok = await client.PostAsJsonAsync("/api/kiosk/setup/verify-admin-password", new { password = "NewPw222" });
        ok.EnsureSuccessStatusCode();
        var bad = await client.PostAsJsonAsync("/api/kiosk/setup/verify-admin-password", new { password = "OldPw111" });
        Assert.Equal(HttpStatusCode.Unauthorized, bad.StatusCode);
        var body = JsonDocument.Parse(await bad.Content.ReadAsStringAsync());
        Assert.Equal("invalid_password", body.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task oldpw_manager_change_requires_manager_old_and_succeeds_when_correct()
    {
        await ResetKioskCredentialsAsync();
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "OldPw111" });
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hashBefore = (await db.KioskCredentials.SingleAsync(r => r.Role == "manager")).PasswordHash;
        var auditBefore = await db.AuditLog.CountAsync(a => a.Action == "kiosk.credential_set");

        var change = await manager.PutAsJsonAsync(
            "/api/operator/kiosk-credentials/manager",
            new { newPassword = "NewPw222", oldPassword = "OldPw111" });
        change.EnsureSuccessStatusCode();

        var hashAfter = await db.KioskCredentials.AsNoTracking().SingleAsync(r => r.Role == "manager");
        Assert.NotEqual(hashBefore, hashAfter.PasswordHash);
        Assert.Equal(auditBefore + 1, await db.AuditLog.CountAsync(a => a.Action == "kiosk.credential_set"));
    }

    [Fact]
    public async Task oldpw_operator_change_requires_operator_old_and_succeeds_when_correct()
    {
        await ResetKioskCredentialsAsync();
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "KioskM1x" });
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/operator", new { newPassword = "OldOp111" });
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var mgrHashBefore = (await db.KioskCredentials.SingleAsync(r => r.Role == "manager")).PasswordHash;

        var change = await manager.PutAsJsonAsync(
            "/api/operator/kiosk-credentials/operator",
            new { newPassword = "NewOp222", oldPassword = "OldOp111" });
        change.EnsureSuccessStatusCode();

        Assert.Equal(mgrHashBefore, (await db.KioskCredentials.SingleAsync(r => r.Role == "manager")).PasswordHash);
    }

    [Fact]
    public async Task oldpw_manager_old_does_not_satisfy_operator_change()
    {
        await ResetKioskCredentialsAsync();
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "KioskM1x" });
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/operator", new { newPassword = "OldOp111" });
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var versionBefore = await db.AuditLog.CountAsync(a => a.Action == "kiosk.credential_set");
        var opHashBefore = (await db.KioskCredentials.SingleAsync(r => r.Role == "operator")).PasswordHash;

        var bad = await manager.PutAsJsonAsync(
            "/api/operator/kiosk-credentials/operator",
            new { newPassword = "NewOp222", oldPassword = "KioskM1x" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        var body = JsonDocument.Parse(await bad.Content.ReadAsStringAsync());
        Assert.Equal("kiosk_old_password_wrong", body.RootElement.GetProperty("code").GetString());
        Assert.Equal(opHashBefore, (await db.KioskCredentials.SingleAsync(r => r.Role == "operator")).PasswordHash);
        Assert.Equal(versionBefore, await db.AuditLog.CountAsync(a => a.Action == "kiosk.credential_set"));
        Assert.True(await db.AuditLog.AnyAsync(a => a.Action == "kiosk.credential_old_password_failed"));
    }

    [Fact]
    public async Task oldpw_wrong_old_returns_400_kiosk_old_password_wrong_hash_version_unchanged_audit_failed_row()
    {
        await ResetKioskCredentialsAsync();
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "OldPw111" });
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = await db.KioskCredentials.SingleAsync(r => r.Role == "manager");
        var hashBefore = row.PasswordHash;
        var updatedBefore = row.UpdatedAtUtc;
        var versionBefore = await db.AuditLog.CountAsync(a => a.Action == "kiosk.credential_set");
        var failedBefore = await db.AuditLog.CountAsync(a => a.Action == "kiosk.credential_old_password_failed");

        var bad = await manager.PutAsJsonAsync(
            "/api/operator/kiosk-credentials/manager",
            new { newPassword = "NewPw222", oldPassword = "wrong" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        var body = JsonDocument.Parse(await bad.Content.ReadAsStringAsync());
        Assert.Equal("kiosk_old_password_wrong", body.RootElement.GetProperty("code").GetString());
        Assert.Equal("رمز فعلی اشتباه است.", body.RootElement.GetProperty("message").GetString());

        await using var verifyScope = factory.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        row = await verifyDb.KioskCredentials.AsNoTracking().SingleAsync(r => r.Role == "manager");
        Assert.Equal(hashBefore, row.PasswordHash);
        Assert.Equal(updatedBefore, row.UpdatedAtUtc);
        Assert.Equal(versionBefore, await verifyDb.AuditLog.AsNoTracking().CountAsync(a => a.Action == "kiosk.credential_set"));
        Assert.Equal(failedBefore + 1, await verifyDb.AuditLog.AsNoTracking().CountAsync(a => a.Action == "kiosk.credential_old_password_failed"));
        var failed = await verifyDb.AuditLog.AsNoTracking().OrderByDescending(a => a.Id).FirstAsync(a => a.Action == "kiosk.credential_old_password_failed");
        Assert.Contains("manager", failed.DetailsJson);
        Assert.Equal(row.UpdatedByUserId, failed.ActorUserId);
        Assert.DoesNotContain("wrong", failed.DetailsJson, StringComparison.Ordinal);
        Assert.DoesNotContain("NewPw222", failed.DetailsJson, StringComparison.Ordinal);
        Assert.DoesNotContain("oldPassword", failed.DetailsJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("newPassword", failed.DetailsJson, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task oldpw_wrong_old_precedes_must_differ_when_new_matches_other_role_password()
    {
        await ResetKioskCredentialsAsync();
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "KioskM1x" });
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/operator", new { newPassword = "OldOp111" });
        var bad = await manager.PutAsJsonAsync(
            "/api/operator/kiosk-credentials/manager",
            new { newPassword = "OldOp111", oldPassword = "not-the-manager-old" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        var body = JsonDocument.Parse(await bad.Content.ReadAsStringAsync());
        Assert.Equal("kiosk_old_password_wrong", body.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task oldpw_owner_change_manager_does_not_write_failed_audit()
    {
        await ResetKioskCredentialsAsync();
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "OldPw111" });
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var failedBefore = await db.AuditLog.CountAsync(a => a.Action == "kiosk.credential_old_password_failed");
        var owner = await factory.CreateOperatorClientAsync("owner", "5678");
        (await owner.PutAsJsonAsync(
            "/api/operator/kiosk-credentials/manager",
            new { newPassword = "OwnPw01", oldPassword = "ignored" })).EnsureSuccessStatusCode();
        await using var verifyScope = factory.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(failedBefore, await verifyDb.AuditLog.AsNoTracking().CountAsync(a => a.Action == "kiosk.credential_old_password_failed"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task oldpw_empty_or_missing_old_when_set_returns_400_kiosk_old_password_required(string? oldPassword)
    {
        await ResetKioskCredentialsAsync();
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "OldPw111" });
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hashBefore = (await db.KioskCredentials.SingleAsync(r => r.Role == "manager")).PasswordHash;
        var versionBefore = await db.AuditLog.CountAsync(a => a.Action == "kiosk.credential_set");

        HttpResponseMessage response;
        if (oldPassword is null)
        {
            response = await manager.PutAsJsonAsync(
                "/api/operator/kiosk-credentials/manager",
                new { newPassword = "NewPw222" });
        }
        else
        {
            response = await manager.PutAsJsonAsync(
                "/api/operator/kiosk-credentials/manager",
                new { newPassword = "NewPw222", oldPassword });
        }

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("kiosk_old_password_required", body.RootElement.GetProperty("code").GetString());
        Assert.Equal("رمز فعلی را وارد کنید.", body.RootElement.GetProperty("message").GetString());
        Assert.Equal(hashBefore, (await db.KioskCredentials.SingleAsync(r => r.Role == "manager")).PasswordHash);
        Assert.Equal(versionBefore, await db.AuditLog.CountAsync(a => a.Action == "kiosk.credential_set"));
        Assert.True(await db.AuditLog.AnyAsync(a => a.Action == "kiosk.credential_old_password_failed"));
    }

    [Fact]
    public async Task oldpw_owner_can_change_without_old_and_ignores_wrong_or_empty_old()
    {
        await ResetKioskCredentialsAsync();
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "OldPw111" });
        var owner = await factory.CreateOperatorClientAsync("owner", "5678");

        foreach (object body in new object[]
                 {
                     new { newPassword = "OwnPw01" },
                     new { newPassword = "OwnPw02", oldPassword = "" },
                     new { newPassword = "OwnPw03", oldPassword = "wrong" },
                 })
        {
            (await owner.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", body)).EnsureSuccessStatusCode();
        }
    }

    [Fact]
    public async Task oldpw_manager_cannot_bypass()
    {
        await ResetKioskCredentialsAsync();
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "OldPw111" });
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hashBefore = (await db.KioskCredentials.SingleAsync(r => r.Role == "manager")).PasswordHash;

        var bad = await manager.PutAsJsonAsync(
            "/api/operator/kiosk-credentials/manager",
            new { newPassword = "NewPw222" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        await using var verifyScope = factory.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(hashBefore, (await verifyDb.KioskCredentials.AsNoTracking().SingleAsync(r => r.Role == "manager")).PasswordHash);
    }

    [Fact]
    public async Task oldpw_first_time_without_old_succeeds()
    {
        await ResetKioskCredentialsAsync();
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        (await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "FirstPw1" }))
            .EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task oldpw_wrong_old_does_not_touch_setup_lock_or_login()
    {
        await ResetKioskCredentialsAsync();
        const string clientIp = "198.51.100.77";
        factory.SimulatedRemoteIpAddress = IPAddress.Parse(clientIp);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "OldPw111" });
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/operator", new { newPassword = "KioskO2x" });

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var tracker = scope.ServiceProvider.GetRequiredService<KioskSetupLockTracker>();
            var utc = scope.ServiceProvider.GetRequiredService<IClock>().UtcNow.UtcDateTime;
            tracker.IsLocked(clientIp, utc, out var beforeUntil);
            _ = beforeUntil;
            for (var i = 0; i < 5; i++)
            {
                await manager.PutAsJsonAsync(
                    "/api/operator/kiosk-credentials/manager",
                    new { newPassword = "NewPw222", oldPassword = "bad" + i });
            }

            Assert.False(tracker.IsLocked(clientIp, utc, out _));
        }

        var login = await factory.CreateClient().PostAsJsonAsync(
            "/api/operator/auth/login",
            new { username = "manager", pin = "1234" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task oldpw_server_400_messages_exact_match_kioskpw_err_oldEmpty_and_oldWrong_v271()
    {
        await ResetKioskCredentialsAsync();
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "OldPw111" });

        var required = await manager.PutAsJsonAsync(
            "/api/operator/kiosk-credentials/manager",
            new { newPassword = "NewPw222" });
        var reqBody = JsonDocument.Parse(await required.Content.ReadAsStringAsync());
        Assert.Equal("رمز فعلی را وارد کنید.", reqBody.RootElement.GetProperty("message").GetString());

        var wrong = await manager.PutAsJsonAsync(
            "/api/operator/kiosk-credentials/manager",
            new { newPassword = "NewPw222", oldPassword = "nope" });
        var wrongBody = JsonDocument.Parse(await wrong.Content.ReadAsStringAsync());
        Assert.Equal("رمز فعلی اشتباه است.", wrongBody.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public async Task acl18_operator_real_login_get_and_put_both_roles_403_and_nothing_changes()
    {
        await ResetKioskCredentialsAsync();
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "KioskM1" });
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/operator", new { newPassword = "KioskO2" });
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var mgrHash = (await db.KioskCredentials.SingleAsync(r => r.Role == "manager")).PasswordHash;
        var opHash = (await db.KioskCredentials.SingleAsync(r => r.Role == "operator")).PasswordHash;
        var auditCount = await db.AuditLog.CountAsync(a => a.Action == "kiosk.credential_set");

        var op = await factory.CreateOperatorClientAsync("operator", "1111");
        Assert.Equal(HttpStatusCode.Forbidden, (await op.GetAsync("/api/operator/kiosk-credentials")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await op.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "HackPw1" })).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await op.PutAsJsonAsync("/api/operator/kiosk-credentials/operator", new { newPassword = "HackPw2" })).StatusCode);

        Assert.Equal(mgrHash, (await db.KioskCredentials.SingleAsync(r => r.Role == "manager")).PasswordHash);
        Assert.Equal(opHash, (await db.KioskCredentials.SingleAsync(r => r.Role == "operator")).PasswordHash);
        Assert.Equal(auditCount, await db.AuditLog.CountAsync(a => a.Action == "kiosk.credential_set"));
    }

    [Fact]
    public async Task acl18_anonymous_get_and_put_401()
    {
        await ResetKioskCredentialsAsync();
        var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/operator/kiosk-credentials")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "AnonPw1" })).StatusCode);
    }

    [Fact]
    public async Task oldpw_parallel_manager_puts_with_same_old_only_one_succeeds()
    {
        await ResetKioskCredentialsAsync();
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "OldPw111" });

        var first = manager.PutAsJsonAsync(
            "/api/operator/kiosk-credentials/manager",
            new { newPassword = "NewPw222", oldPassword = "OldPw111" });
        var second = manager.PutAsJsonAsync(
            "/api/operator/kiosk-credentials/manager",
            new { newPassword = "NewPw333", oldPassword = "OldPw111" });
        var responses = await Task.WhenAll(first, second);
        var codes = new[] { (int)responses[0].StatusCode, (int)responses[1].StatusCode };
        Assert.Equal(1, codes.Count(c => c == 204));
        Assert.Equal(1, codes.Count(c => c == 400));

        await using var verifyScope = factory.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = await verifyDb.KioskCredentials.AsNoTracking().SingleAsync(r => r.Role == "manager");
        var hasher = new PasswordHasher<KioskCredentialEntity>();
        var matches222 = hasher.VerifyHashedPassword(row, row.PasswordHash, "NewPw222")
            is not PasswordVerificationResult.Failed;
        var matches333 = hasher.VerifyHashedPassword(row, row.PasswordHash, "NewPw333")
            is not PasswordVerificationResult.Failed;
        Assert.True(matches222 ^ matches333, "Exactly one new password must be stored.");
    }

    [Fact]
    public async Task oldpw_parallel_first_time_manager_create_only_one_succeeds()
    {
        for (var run = 0; run < 20; run++)
        {
            await ResetKioskCredentialsAsync();
            var clients = await Task.WhenAll(
                Enumerable.Range(0, 8)
                    .Select(_ => factory.CreateOperatorClientAsync("manager", "1234")));
            var barrier = new Barrier(8);
            var tasks = Enumerable.Range(0, 8)
                .Select(i => Task.Run(() =>
                {
                    barrier.SignalAndWait();
                    return clients[i].PutAsJsonAsync(
                        "/api/operator/kiosk-credentials/manager",
                        new { newPassword = $"Init{run:00}Ab12" }).GetAwaiter().GetResult();
                }))
                .ToArray();
            var responses = await Task.WhenAll(tasks);
            var codes = responses.Select(r => (int)r.StatusCode).ToArray();
            Assert.Equal(1, codes.Count(c => c == 204));
            Assert.Equal(7, codes.Count(c => c == 409));
            Assert.DoesNotContain(codes, c => c >= 500);
            foreach (var response in responses.Where(r => (int)r.StatusCode == 409))
            {
                var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                Assert.Equal("kiosk_credential_conflict", body.RootElement.GetProperty("code").GetString());
            }
        }
    }

    [Fact]
    public async Task oldpw_s1_four_wrong_olds_stay_400_wrong_before_lock()
    {
        await ResetKioskCredentialsAsync();
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "OldPw111" });
        for (var i = 0; i < 4; i++)
        {
            var bad = await manager.PutAsJsonAsync(
                "/api/operator/kiosk-credentials/manager",
                new { newPassword = "NewPw222", oldPassword = "wrong" });
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
            var body = JsonDocument.Parse(await bad.Content.ReadAsStringAsync());
            Assert.Equal("kiosk_old_password_wrong", body.RootElement.GetProperty("code").GetString());
        }
    }

    [Fact]
    public async Task oldpw_s1_fifth_wrong_old_returns_429_locked()
    {
        await ResetKioskCredentialsAsync();
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "OldPw111" });
        for (var i = 0; i < 4; i++)
        {
            await manager.PutAsJsonAsync(
                "/api/operator/kiosk-credentials/manager",
                new { newPassword = "NewPw222", oldPassword = "wrong" });
        }

        var fifth = await manager.PutAsJsonAsync(
            "/api/operator/kiosk-credentials/manager",
            new { newPassword = "NewPw222", oldPassword = "wrong" });
        Assert.Equal(HttpStatusCode.TooManyRequests, fifth.StatusCode);
        var doc = JsonDocument.Parse(await fifth.Content.ReadAsStringAsync());
        Assert.Equal("kiosk_old_password_locked", doc.RootElement.GetProperty("code").GetString());
        Assert.Equal(
            KioskCredentialOldPasswordLockTracker.LockedMessagePersian,
            doc.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public async Task oldpw_s1_still_locked_at_14_minutes_unlocks_at_15_without_sleep()
    {
        await ResetKioskCredentialsAsync();
        var lockStarted = DateTimeOffset.Parse("2026-12-03T10:00:00Z");
        factory.Clock.SetUtc(lockStarted);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "OldPw111" });
        for (var i = 0; i < 5; i++)
        {
            await manager.PutAsJsonAsync(
                "/api/operator/kiosk-credentials/manager",
                new { newPassword = "NewPw222", oldPassword = "wrong" });
        }

        factory.Clock.SetUtc(lockStarted.AddMinutes(14));
        var stillLocked = await manager.PutAsJsonAsync(
            "/api/operator/kiosk-credentials/manager",
            new { newPassword = "NewPw333", oldPassword = "OldPw111" });
        Assert.Equal(HttpStatusCode.TooManyRequests, stillLocked.StatusCode);

        factory.Clock.SetUtc(lockStarted.AddMinutes(15));
        var unlocked = await manager.PutAsJsonAsync(
            "/api/operator/kiosk-credentials/manager",
            new { newPassword = "NewPw333", oldPassword = "OldPw111" });
        Assert.Equal(HttpStatusCode.NoContent, unlocked.StatusCode);
    }

    [Fact]
    public async Task oldpw_s1_successful_change_resets_wrong_count()
    {
        await ResetKioskCredentialsAsync();
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "OldPw111" });
        for (var i = 0; i < 4; i++)
        {
            await manager.PutAsJsonAsync(
                "/api/operator/kiosk-credentials/manager",
                new { newPassword = "NewPw222", oldPassword = "wrong" });
        }

        Assert.Equal(
            HttpStatusCode.NoContent,
            (await manager.PutAsJsonAsync(
                "/api/operator/kiosk-credentials/manager",
                new { newPassword = "NewPw222", oldPassword = "OldPw111" })).StatusCode);
        for (var i = 0; i < 4; i++)
        {
            var bad = await manager.PutAsJsonAsync(
                "/api/operator/kiosk-credentials/manager",
                new { newPassword = "NewPw333", oldPassword = "wrong" });
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        }
    }

    [Fact]
    public async Task oldpw_s1_manager_lock_does_not_block_operator_role()
    {
        await ResetKioskCredentialsAsync();
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "OldPw111" });
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/operator", new { newPassword = "OldOp111" });
        for (var i = 0; i < 5; i++)
        {
            await manager.PutAsJsonAsync(
                "/api/operator/kiosk-credentials/manager",
                new { newPassword = "NewPw222", oldPassword = "wrong" });
        }

        var operatorLockedTry = await manager.PutAsJsonAsync(
            "/api/operator/kiosk-credentials/manager",
            new { newPassword = "NewPw333", oldPassword = "OldPw111" });
        Assert.Equal(HttpStatusCode.TooManyRequests, operatorLockedTry.StatusCode);
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await manager.PutAsJsonAsync(
                "/api/operator/kiosk-credentials/operator",
                new { newPassword = "NewOp222", oldPassword = "OldOp111" })).StatusCode);
    }

    [Fact]
    public async Task oldpw_owner_new_same_as_current_returns_400_without_requiring_old_password()
    {
        await ResetKioskCredentialsAsync();
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "OwnBase1" });
        var owner = await factory.CreateOperatorClientAsync("owner", "5678");
        var same = await owner.PutAsJsonAsync(
            "/api/operator/kiosk-credentials/manager",
            new { newPassword = "OwnBase1" });
        Assert.Equal(HttpStatusCode.BadRequest, same.StatusCode);
        var body = JsonDocument.Parse(await same.Content.ReadAsStringAsync());
        Assert.Equal("kiosk_new_password_same_as_current", body.RootElement.GetProperty("code").GetString());
        Assert.Equal("رمز جدید باید با رمز فعلی فرق داشته باشد.", body.RootElement.GetProperty("message").GetString());
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await owner.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "OwnNew22" })).StatusCode);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(
            0,
            await db.AuditLog.AsNoTracking().CountAsync(a => a.Action == "kiosk.credential_old_password_failed"));
    }

    [Fact]
    public async Task oldpw_s1_owner_put_succeeds_while_manager_credential_locked()
    {
        await ResetKioskCredentialsAsync();
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        await manager.PutAsJsonAsync("/api/operator/kiosk-credentials/manager", new { newPassword = "OldPw111" });
        for (var i = 0; i < 5; i++)
        {
            await manager.PutAsJsonAsync(
                "/api/operator/kiosk-credentials/manager",
                new { newPassword = "NewPw222", oldPassword = "wrong" });
        }

        Assert.Equal(
            HttpStatusCode.TooManyRequests,
            (await manager.PutAsJsonAsync(
                "/api/operator/kiosk-credentials/manager",
                new { newPassword = "NewPw333", oldPassword = "OldPw111" })).StatusCode);
        var owner = await factory.CreateOperatorClientAsync("owner", "5678");
        var ownerChange = await owner.PutAsJsonAsync(
            "/api/operator/kiosk-credentials/manager",
            new { newPassword = "OwnM2222" });
        Assert.Equal(HttpStatusCode.NoContent, ownerChange.StatusCode);
        Assert.NotEqual(HttpStatusCode.TooManyRequests, ownerChange.StatusCode);
    }

    [Fact]
    public async Task oldpw_new_same_as_current_rejected_400_before_first_time_set_unchanged()
    {
        await ResetKioskCredentialsAsync();
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var first = await manager.PutAsJsonAsync(
            "/api/operator/kiosk-credentials/manager",
            new { newPassword = "FirstPw1" });
        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        var initial = await manager.PutAsJsonAsync(
            "/api/operator/kiosk-credentials/manager",
            new { newPassword = "OldPw111", oldPassword = "FirstPw1" });
        initial.EnsureSuccessStatusCode();
        var same = await manager.PutAsJsonAsync(
            "/api/operator/kiosk-credentials/manager",
            new { newPassword = "OldPw111", oldPassword = "OldPw111" });
        Assert.Equal(HttpStatusCode.BadRequest, same.StatusCode);
        var body = JsonDocument.Parse(await same.Content.ReadAsStringAsync());
        Assert.Equal("kiosk_new_password_same_as_current", body.RootElement.GetProperty("code").GetString());
        Assert.Equal("رمز جدید باید با رمز فعلی فرق داشته باشد.", body.RootElement.GetProperty("message").GetString());
        var diff = await manager.PutAsJsonAsync(
            "/api/operator/kiosk-credentials/manager",
            new { newPassword = "NewPw222", oldPassword = "OldPw111" });
        Assert.Equal(HttpStatusCode.NoContent, diff.StatusCode);
    }

    [Fact]
    public async Task oldpw_password_length_128_accepted()
    {
        await ResetKioskCredentialsAsync();
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var pw128 = new string('a', 126) + "12";
        Assert.Equal(128, pw128.Length);
        var response = await manager.PutAsJsonAsync(
            "/api/operator/kiosk-credentials/manager",
            new { newPassword = pw128 });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task oldpw_password_length_129_rejected_invalid_password()
    {
        await ResetKioskCredentialsAsync();
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        var pw129 = new string('a', 127) + "12";
        Assert.Equal(129, pw129.Length);
        var response = await manager.PutAsJsonAsync(
            "/api/operator/kiosk-credentials/manager",
            new { newPassword = pw129 });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("invalid_password", body.RootElement.GetProperty("code").GetString());
        Assert.Equal("رمز نباید بیش از ۱۲۸ نویسه باشد.", body.RootElement.GetProperty("message").GetString());
    }

    private async Task<(Guid DeviceId, string DeviceKey, string PublicKey)> PairAsync(string stationId)
    {
        var op = await factory.CreateOperatorClientAsync();
        var codeBody = await op.PostAsync($"/api/operator/stations/{stationId}/pairing-code", null);
        codeBody.EnsureSuccessStatusCode();
        var code = JsonDocument.Parse(await codeBody.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString();
        var client = factory.CreateClient();
        var pair = await client.PostAsJsonAsync("/api/kiosk/pair", new { code });
        pair.EnsureSuccessStatusCode();
        var doc = JsonDocument.Parse(await pair.Content.ReadAsStringAsync());
        return (
            doc.RootElement.GetProperty("deviceId").GetGuid(),
            doc.RootElement.GetProperty("deviceKey").GetString()!,
            doc.RootElement.GetProperty("leaseVerifyPublicKeyPem").GetString()!);
    }
}