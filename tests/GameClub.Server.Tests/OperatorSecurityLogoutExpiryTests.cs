using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using GameClub.Server.Data;
using GameClub.Server.Operator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

/// <summary>
/// Issue #9 / 054 — HTTP killers for expiry, logout, cookie flags, and M14..M21.
/// </summary>
[Collection("server")]
public sealed class OperatorSecurityLogoutExpiryTests(GameClubWebApplicationFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync()
    {
        factory.Clock.SetUtc(DateTimeOffset.UtcNow);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task login_cookie_is_five_part_httponly_lax_path_with_max_age()
    {
        await using var lifetimeFactory = new DefaultLifetimeFactory();
        lifetimeFactory.Clock.SetUtc(new DateTimeOffset(2026, 12, 23, 8, 0, 0, TimeSpan.Zero));
        var client = lifetimeFactory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/operator/auth/login", new { username = "operator", pin = "1111" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var setCookie = Assert.Single(login.Headers.GetValues("Set-Cookie"));
        Assert.Contains("gameclub_operator=", setCookie, StringComparison.Ordinal);
        Assert.Contains("httponly", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.True(
            setCookie.Contains("max-age=", StringComparison.OrdinalIgnoreCase)
            || setCookie.Contains("expires=", StringComparison.OrdinalIgnoreCase),
            "login Set-Cookie must include Max-Age or Expires");

        var token = CookieValue(setCookie);
        var parts = token.Split('.');
        Assert.Equal(5, parts.Length);
        var exp = DateTimeOffset.FromUnixTimeSeconds(long.Parse(parts[1], CultureInfo.InvariantCulture));
        Assert.Equal(lifetimeFactory.Clock.UtcNow.AddHours(12).ToUnixTimeSeconds(), exp.ToUnixTimeSeconds());
    }

    [Fact]
    public async Task unexpired_session_can_read_grid()
    {
        await ResetClockAsync();
        var client = await factory.CreateOperatorClientAsync();
        factory.Clock.SetUtc(factory.Clock.UtcNow.AddHours(1));
        try
        {
            var res = await client.GetAsync("/api/operator/grid");
            Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        }
        finally
        {
            await ResetClockAsync();
        }
    }

    [Fact]
    public async Task session_is_rejected_when_clock_reaches_exp()
    {
        await using var lifetimeFactory = new DefaultLifetimeFactory();
        lifetimeFactory.Clock.SetUtc(new DateTimeOffset(2026, 12, 23, 8, 0, 0, TimeSpan.Zero));
        var client = await lifetimeFactory.CreateOperatorClientAsync();
        lifetimeFactory.Clock.SetUtc(lifetimeFactory.Clock.UtcNow.AddHours(12));
        var res = await client.GetAsync("/api/operator/grid");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task configured_one_hour_lifetime_expires_at_t_plus_one_hour()
    {
        await using var shortFactory = new ShortLifetimeFactory();
        shortFactory.Clock.SetUtc(new DateTimeOffset(2026, 12, 23, 8, 0, 0, TimeSpan.Zero));
        var client = await shortFactory.CreateOperatorClientAsync();
        shortFactory.Clock.SetUtc(shortFactory.Clock.UtcNow.AddHours(1));
        var res = await client.GetAsync("/api/operator/grid");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task request_at_t_plus_one_hour_does_not_slide_expiry()
    {
        await using var lifetimeFactory = new DefaultLifetimeFactory();
        lifetimeFactory.Clock.SetUtc(new DateTimeOffset(2026, 12, 23, 8, 0, 0, TimeSpan.Zero));
        var loginAt = lifetimeFactory.Clock.UtcNow;
        var client = await lifetimeFactory.CreateOperatorClientAsync();
        lifetimeFactory.Clock.SetUtc(loginAt.AddHours(1));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/operator/grid")).StatusCode);
        lifetimeFactory.Clock.SetUtc(loginAt.AddHours(12));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/operator/grid")).StatusCode);
    }

    [Fact]
    public async Task tampered_and_legacy_tokens_are_unauthorized()
    {
        await ResetClockAsync();
        var login = await LoginRawAsync();
        var token = CookieValue(Assert.Single(login.Headers.GetValues("Set-Cookie")));
        var parts = token.Split('.');
        Assert.Equal(5, parts.Length);

        await AssertUnauthorizedCookieAsync(FlipSig(parts));
        await AssertUnauthorizedCookieAsync($"{parts[0]}.{long.Parse(parts[1], CultureInfo.InvariantCulture) + 3600}.{parts[2]}.{parts[3]}.{parts[4]}");
        await AssertUnauthorizedCookieAsync($"{parts[0]}.{parts[1]}.{parts[2]}.{Guid.NewGuid():N}.{parts[4]}");
        await AssertUnauthorizedCookieAsync($"{Guid.NewGuid():N}.{parts[1]}.{parts[2]}.{parts[3]}.{parts[4]}");

        var userId = parts[0];
        var exp = parts[1];
        var jti = Guid.NewGuid().ToString("N");
        var legacyPayload = $"{userId}.{exp}.{jti}";
        var legacySig = Convert.ToHexString(
            System.Security.Cryptography.HMACSHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes("test-operator-secret"),
                System.Text.Encoding.UTF8.GetBytes(legacyPayload)));
        var legacyClient = factory.CreateClient();
        legacyClient.DefaultRequestHeaders.Add("Cookie", $"{OperatorSessionMiddleware.CookieName}={legacyPayload}.{legacySig}");
        Assert.Equal(HttpStatusCode.OK, (await legacyClient.GetAsync("/api/operator/grid")).StatusCode);
    }

    [Fact]
    public async Task logout_returns_204_clears_cookie_and_blocks_replay()
    {
        await ResetClockAsync();
        var loginClient = factory.CreateClient();
        var login = await loginClient.PostAsJsonAsync("/api/operator/auth/login", new { username = "operator", pin = "1111" });
        login.EnsureSuccessStatusCode();
        var saved = CookieValue(Assert.Single(login.Headers.GetValues("Set-Cookie")));

        var logout = await loginClient.PostAsync("/api/operator/auth/logout", null);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.True(logout.Headers.Contains("Set-Cookie"));
        var cleared = string.Join("\n", logout.Headers.GetValues("Set-Cookie"));
        Assert.Contains("gameclub_operator=", cleared, StringComparison.Ordinal);
        Assert.True(
            cleared.Contains("expires=", StringComparison.OrdinalIgnoreCase)
            || cleared.Contains("max-age=0", StringComparison.OrdinalIgnoreCase)
            || cleared.Contains("max-age=-1", StringComparison.OrdinalIgnoreCase),
            "logout Set-Cookie must expire or delete gameclub_operator");

        await AssertUnauthorizedCookieAsync(saved);
    }

    [Fact]
    public async Task logout_without_cookie_or_api_key_returns_204()
    {
        var client = factory.CreateClient();
        var res = await client.PostAsync("/api/operator/auth/logout", null);
        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
    }

    [Fact]
    public async Task logout_with_expired_cookie_returns_204()
    {
        await ResetClockAsync();
        var login = await LoginRawAsync();
        var saved = CookieValue(Assert.Single(login.Headers.GetValues("Set-Cookie")));
        factory.Clock.SetUtc(factory.Clock.UtcNow.AddHours(12));
        try
        {
            var client = factory.CreateClient();
            client.DefaultRequestHeaders.Add("Cookie", "gameclub_operator=" + saved);
            var res = await client.PostAsync("/api/operator/auth/logout", null);
            Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
        }
        finally
        {
            await ResetClockAsync();
        }
    }

    [Fact]
    public async Task logout_of_one_session_leaves_the_other_session_valid()
    {
        await ResetClockAsync();
        var first = factory.CreateClient();
        var login1 = await first.PostAsJsonAsync("/api/operator/auth/login", new { username = "operator", pin = "1111" });
        login1.EnsureSuccessStatusCode();
        var second = await factory.CreateOperatorClientAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await first.PostAsync("/api/operator/auth/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await second.GetAsync("/api/operator/grid")).StatusCode);
    }

    [Fact]
    public async Task deactivated_user_with_unexpired_token_is_unauthorized()
    {
        await ResetClockAsync();
        var client = await factory.CreateOperatorClientAsync();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await db.OperatorUsers.SingleAsync(u => u.Username == "operator");
            user.IsActive = false;
            await db.SaveChangesAsync();
        }

        try
        {
            var res = await client.GetAsync("/api/operator/grid");
            Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        }
        finally
        {
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await db.OperatorUsers.SingleAsync(u => u.Username == "operator");
            user.IsActive = true;
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task operator_users_list_stays_forbidden_and_manager_ok()
    {
        await S3TestHelpers.ResetAsync(factory);
        var op = await factory.CreateOperatorClientAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await op.GetAsync("/api/operator/users")).StatusCode);
        var manager = await factory.CreateOperatorClientAsync("manager", "1234");
        Assert.Equal(HttpStatusCode.OK, (await manager.GetAsync("/api/operator/users")).StatusCode);
    }

    private async Task ResetClockAsync()
    {
        factory.Clock.SetUtc(DateTimeOffset.UtcNow);
        await S3TestHelpers.ResetAsync(factory);
        factory.Clock.SetUtc(new DateTimeOffset(2026, 12, 23, 8, 0, 0, TimeSpan.Zero));
    }

    private async Task<HttpResponseMessage> LoginRawAsync()
    {
        var client = factory.CreateClient();
        return await client.PostAsJsonAsync("/api/operator/auth/login", new { username = "operator", pin = "1111" });
    }

    private async Task AssertUnauthorizedCookieAsync(string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("Cookie", "gameclub_operator=" + token);
        var res = await client.GetAsync("/api/operator/grid");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    private static string CookieValue(string setCookie)
        => setCookie.Split(';')[0].Split('=', 2)[1];

    private static string FlipSig(string[] parts)
    {
        var flipped = parts[4][0] == '0' ? '1' : '0';
        return $"{parts[0]}.{parts[1]}.{parts[2]}.{parts[3]}.{flipped}{parts[4][1..]}";
    }

    private sealed class ShortLifetimeFactory : GameClubWebApplicationFactory
    {
        protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.UseSetting("OperatorSessionLifetime", "01:00:00");
        }
    }

    private sealed class DefaultLifetimeFactory : GameClubWebApplicationFactory
    {
        protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.UseSetting("OperatorSessionLifetime", "12:00:00");
        }
    }
}
