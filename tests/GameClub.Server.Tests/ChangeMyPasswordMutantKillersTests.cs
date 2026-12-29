using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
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
        await S3TestHelpers.ResetAsync(factory);
        ChangePasswordTestMutations.ActiveMutant = ChangePasswordTestMutations.SkipRoleCheck;
        try
        {
            var op = await factory.CreateOperatorClientAsync();
            Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(op, "1111", "2222")).StatusCode);
        }
        finally
        {
            ChangePasswordTestMutations.ActiveMutant = null;
        }
    }

    [Fact]
    public async Task M02_wrong_current_401_killed_by_t_api_2()
    {
        await S3TestHelpers.ResetAsync(factory);
        ChangePasswordTestMutations.ActiveMutant = ChangePasswordTestMutations.WrongCurrent401;
        try
        {
            var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
            var res = await PostAsync(mgr, "0000", "4321");
            Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
            Assert.Equal("current_pin_invalid", (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        }
        finally
        {
            ChangePasswordTestMutations.ActiveMutant = null;
        }
    }

    [Fact]
    public async Task M03_skip_epoch_bump_killed_by_t_api_7()
    {
        await S3TestHelpers.ResetAsync(factory);
        ChangePasswordTestMutations.ActiveMutant = ChangePasswordTestMutations.SkipEpochBump;
        try
        {
            var clientA = await factory.CreateOperatorClientAsync("manager", "1234");
            var clientB = await factory.CreateOperatorClientAsync("manager", "1234");
            (await PostAsync(clientA, "1234", "5678")).EnsureSuccessStatusCode();
            Assert.Equal(HttpStatusCode.Unauthorized, (await clientB.GetAsync("/api/operator/grid")).StatusCode);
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
        await S3TestHelpers.ResetAsync(factory);
        ChangePasswordTestMutations.ActiveMutant = ChangePasswordTestMutations.PrivateRateTracker;
        try
        {
            var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
            var username = await CreateUserAsync(mgr);
            var client = factory.CreateClient();
            await LoginAsync(client, username, "2468");
            for (var i = 0; i < 5; i++)
            {
                await PostAsync(client, "0000", "9999");
            }

            var login = await factory.CreateClient().PostAsJsonAsync("/api/operator/auth/login", new { username, pin = "2468" });
            Assert.Equal(HttpStatusCode.TooManyRequests, login.StatusCode);
        }
        finally
        {
            ChangePasswordTestMutations.ActiveMutant = null;
        }
    }

    [Fact]
    public async Task M_RL2_verify_before_lock_killed_by_t_api_8c()
    {
        await S3TestHelpers.ResetAsync(factory);
        ChangePasswordTestMutations.ActiveMutant = ChangePasswordTestMutations.VerifyBeforeLock;
        try
        {
            var mgr = await factory.CreateOperatorClientAsync("manager", "1234");
            var username = await CreateUserAsync(mgr);
            var client = factory.CreateClient();
            for (var i = 0; i < 5; i++)
            {
                await client.PostAsJsonAsync("/api/operator/auth/login", new { username, pin = "0000" });
            }

            await LoginAsync(client, username, "2468");
            var locked = await PostAsync(client, "2468", "9997");
            Assert.Equal(HttpStatusCode.TooManyRequests, locked.StatusCode);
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

        Assert.Equal(HttpStatusCode.NoContent, (await PostAsync(mgr, "4321", "5678")).StatusCode);
    }

    [Fact]
    public async Task M409_skip_conflict_killed_by_t_api_14()
    {
        await S3TestHelpers.ResetAsync(factory);
        ChangePasswordTestMutations.ActiveMutant = ChangePasswordTestMutations.SkipConflict409;
        try
        {
            await Assert.ThrowsAsync<Xunit.Sdk.XunitException>(async () =>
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
            await Assert.ThrowsAnyAsync<Exception>(async () =>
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
            await Assert.ThrowsAnyAsync<Exception>(async () =>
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

    private static async Task LoginAsync(HttpClient client, string username, string pin)
    {
        var login = await client.PostAsJsonAsync("/api/operator/auth/login", new { username, pin });
        login.EnsureSuccessStatusCode();
    }

    private static async Task<string> CreateUserAsync(HttpClient mgr)
    {
        var username = $"mk-{Guid.NewGuid():N}"[..18];
        (await mgr.PostAsJsonAsync("/api/operator/users", new { username, pin = "2468", role = "Manager" })).EnsureSuccessStatusCode();
        return username;
    }
}
