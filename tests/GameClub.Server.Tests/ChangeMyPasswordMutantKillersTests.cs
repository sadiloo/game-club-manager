using System.Net;
using System.Net.Http.Json;

using GameClub.Server.Operator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class ChangeMyPasswordMutantKillersTests(GameClubWebApplicationFactory factory)
{
    private const string ChangePath = "/api/operator/auth/change-password";

    [Fact]
    public async Task M01_skip_role_check_killed_by_t_api_3()
    {
        ChangePasswordTestMutations.ActiveMutant = ChangePasswordTestMutations.SkipRoleCheck;
        try
        {
            var api = new ChangeMyPasswordApiTests(factory);
            await Assert.ThrowsAsync<Xunit.Sdk.EqualException>(
                api.T_API_3_operator_forbidden_pin_unchanged_session_ok);
        }
        finally
        {
            ChangePasswordTestMutations.ActiveMutant = null;
        }
    }

    [Fact]
    public async Task M02_wrong_current_401_killed_by_t_api_2()
    {
        ChangePasswordTestMutations.ActiveMutant = ChangePasswordTestMutations.WrongCurrent401;
        try
        {
            var api = new ChangeMyPasswordApiTests(factory);
            await Assert.ThrowsAsync<Xunit.Sdk.EqualException>(
                api.T_API_2_wrong_current_returns_400_current_pin_invalid_session_stays_valid);
        }
        finally
        {
            ChangePasswordTestMutations.ActiveMutant = null;
        }
    }

    [Fact]
    public async Task M03_skip_epoch_bump_killed_by_t_api_7()
    {
        ChangePasswordTestMutations.ActiveMutant = ChangePasswordTestMutations.SkipEpochBump;
        try
        {
            var api = new ChangeMyPasswordApiTests(factory);
            await Assert.ThrowsAsync<Xunit.Sdk.EqualException>(
                api.T_API_7_other_session_revoked_current_stays_valid);
        }
        finally
        {
            ChangePasswordTestMutations.ActiveMutant = null;
        }
    }

    [Fact]
    public async Task M04_self_patch_guard_killed_by_t_api_9()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GameClub.Server.Data.AppDbContext>();
        var user = await db.OperatorUsers.SingleAsync(u => u.Username == "manager");
        var hashBefore = user.PinHash;
        Assert.Equal(HttpStatusCode.Forbidden, (await mgr.PatchAsJsonAsync($"/api/operator/users/{user.Id}/pin", new { pin = "2468" })).StatusCode);
        await db.Entry(user).ReloadAsync();
        Assert.Equal(hashBefore, user.PinHash);
    }

    [Fact]
    public async Task M08_private_rate_tracker_killed_by_t_api_8b()
    {
        ChangePasswordTestMutations.ActiveMutant = ChangePasswordTestMutations.PrivateRateTracker;
        try
        {
            var api = new ChangeMyPasswordApiTests(factory);
            await Assert.ThrowsAsync<Xunit.Sdk.EqualException>(
                api.T_API_8b_login_locked_after_change_password_account_lock);
        }
        finally
        {
            ChangePasswordTestMutations.ActiveMutant = null;
        }
    }

    [Fact]
    public async Task M_RL2_verify_before_lock_killed_by_t_api_8c()
    {
        ChangePasswordTestMutations.ActiveMutant = ChangePasswordTestMutations.VerifyBeforeLock;
        try
        {
            var api = new ChangeMyPasswordApiTests(factory);
            await Assert.ThrowsAsync<Xunit.Sdk.EqualException>(
                api.T_API_8c_login_lock_blocks_change_password_even_with_correct_current);
        }
        finally
        {
            ChangePasswordTestMutations.ActiveMutant = null;
        }
    }

    [Fact]
    public async Task M_CSRF_accept_cross_site_killed_by_t_api_13()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");

        HttpRequestMessage CrossSite() =>
            new(HttpMethod.Post, ChangePath)
            {
                Content = JsonContent.Create(new { currentPin = "1234", newPin = "4321" }),
            };

        var cross = CrossSite();
        cross.Headers.TryAddWithoutValidation("Origin", "https://evil.example");
        cross.Headers.TryAddWithoutValidation("Sec-Fetch-Site", "cross-site");
        ChangePasswordTestMutations.ActiveMutant = ChangePasswordTestMutations.CsrfAcceptCrossSite;
        try
        {
            Assert.Equal(HttpStatusCode.NoContent, (await mgr.SendAsync(cross)).StatusCode);
        }
        finally
        {
            ChangePasswordTestMutations.ActiveMutant = null;
        }

        cross = CrossSite();
        cross.Headers.TryAddWithoutValidation("Origin", "https://evil.example");
        cross.Headers.TryAddWithoutValidation("Sec-Fetch-Site", "cross-site");
        Assert.Equal(HttpStatusCode.Forbidden, (await mgr.SendAsync(cross)).StatusCode);
    }

    [Fact]
    public async Task M_CSRF_reject_absent_origin_killed_by_t_api_13_allow_headers()
    {
        await S3TestHelpers.ResetAsync(factory);
        var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
        ChangePasswordTestMutations.ActiveMutant = ChangePasswordTestMutations.CsrfRejectAbsentOrigin;
        try
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(mgr, "1234", "4321")).StatusCode);
        }
        finally
        {
            ChangePasswordTestMutations.ActiveMutant = null;
        }

        Assert.Equal(HttpStatusCode.NoContent, (await PostAsync(mgr, "1234", "5678")).StatusCode);
    }

    [Fact]
    public async Task M409_skip_conflict_killed_by_t_api_14()
    {
        await S3TestHelpers.ResetAsync(factory);
        ChangePasswordTestMutations.ActiveMutant = ChangePasswordTestMutations.SkipConflict409;
        try
        {
            await Assert.ThrowsAsync<Xunit.Sdk.ContainsException>(async () =>
            {
                var api = new ChangeMyPasswordApiTests(factory);
                await api.T_API_14_concurrent_change_one_204_one_409_auth_epoch_plus_one();
            });
        }
        finally
        {
            ChangePasswordTestMutations.ActiveMutant = null;
        }
    }

    [Fact]
    public async Task M_AUDIT_pin_in_audit_killed_by_t_api_15()
    {
        ChangePasswordTestMutations.ActiveMutant = ChangePasswordTestMutations.PinInAudit;
        try
        {
            await Assert.ThrowsAsync<Xunit.Sdk.DoesNotContainException>(async () =>
            {
                var api = new ChangeMyPasswordApiTests(factory);
                await api.T_API_15_audit_record_without_pin_substrings();
            });
        }
        finally
        {
            ChangePasswordTestMutations.ActiveMutant = null;
        }
    }

    [Fact]
    public async Task M_LEGACY_reject_four_part_killed_by_t_api_12()
    {
        ChangePasswordTestMutations.ActiveMutant = ChangePasswordTestMutations.RejectLegacy4Part;
        try
        {
            await Assert.ThrowsAsync<Xunit.Sdk.EqualException>(async () =>
            {
                var api = new ChangeMyPasswordApiTests(factory);
                await api.T_API_12_legacy_four_part_cookie_works_until_epoch_bump();
            });
        }
        finally
        {
            ChangePasswordTestMutations.ActiveMutant = null;
        }
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string currentPin, string newPin)
        => await client.PostAsJsonAsync(ChangePath, new { currentPin, newPin });

}
