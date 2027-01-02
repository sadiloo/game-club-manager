using System.Globalization;
using GameClub.Server.Operator;

namespace GameClub.Server.Tests;

/// <summary>
/// ADJ-2 / M1..M13 — DB-free token, lifetime, expiry, HMAC, and jti-denylist killers.
/// </summary>
public sealed class OperatorSessionTokenUnitTests
{
    private const string Secret = "unit-operator-secret";
    private static readonly Guid UserA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid JtiA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid JtiB = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly DateTimeOffset T0 = new(2026, 12, 23, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void m1_create_emits_five_part_token_with_exp_epoch_and_jti()
    {
        var token = OperatorAuthService.CreateSessionToken(UserA, Secret, T0, TimeSpan.FromHours(12), 2u, JtiA);
        var parts = token.Split('.');
        Assert.Equal(5, parts.Length);
        Assert.Equal(UserA.ToString("N"), parts[0]);
        Assert.Equal(T0.AddHours(12).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture), parts[1]);
        Assert.Equal("2", parts[2]);
        Assert.Equal(JtiA.ToString("N"), parts[3]);
        Assert.False(string.IsNullOrWhiteSpace(parts[4]));
    }

    [Fact]
    public void m1b_legacy_four_part_token_parses_as_epoch_zero()
    {
        var token = OperatorAuthService.CreateLegacySessionToken(UserA, Secret, T0, TimeSpan.FromHours(12), JtiA);
        Assert.True(OperatorAuthService.TryParseSessionToken(token, Secret, T0, out var ticket));
        Assert.Equal(0u, ticket.Epoch);
        Assert.Equal(JtiA, ticket.Jti);
    }

    [Fact]
    public void m2_default_lifetime_is_twelve_hours()
    {
        Assert.Equal(TimeSpan.FromHours(12), OperatorAuthService.DefaultSessionLifetime);
        Assert.Equal(TimeSpan.FromHours(12), OperatorAuthService.ResolveSessionLifetime(null));
        Assert.Equal(TimeSpan.FromHours(12), OperatorAuthService.ResolveSessionLifetime(""));
        var token = OperatorAuthService.CreateSessionToken(
            UserA, Secret, T0, OperatorAuthService.ResolveSessionLifetime(null), 0u, JtiA);
        Assert.True(OperatorAuthService.TryParseSessionToken(token, Secret, T0, out var ticket));
        Assert.Equal(T0.AddHours(12), ticket.ExpiresAtUtc);
    }

    [Fact]
    public void m3_configured_lifetime_overrides_default()
    {
        var lifetime = OperatorAuthService.ResolveSessionLifetime("01:00:00");
        Assert.Equal(TimeSpan.FromHours(1), lifetime);
        var token = OperatorAuthService.CreateSessionToken(UserA, Secret, T0, lifetime, 0u, JtiA);
        Assert.True(OperatorAuthService.TryParseSessionToken(token, Secret, T0.AddMinutes(59), out _));
        Assert.False(OperatorAuthService.TryParseSessionToken(token, Secret, T0.AddHours(1), out _));
    }

    [Fact]
    public void m4_now_equal_to_exp_is_rejected()
    {
        var token = OperatorAuthService.CreateSessionToken(UserA, Secret, T0, TimeSpan.FromHours(12), 0u, JtiA);
        Assert.False(OperatorAuthService.TryParseSessionToken(token, Secret, T0.AddHours(12), out _));
    }

    [Fact]
    public void m5_parse_uses_supplied_clock_instant_not_wall_clock()
    {
        var token = OperatorAuthService.CreateSessionToken(UserA, Secret, T0, TimeSpan.FromHours(12), 0u, JtiA);
        Assert.True(OperatorAuthService.TryParseSessionToken(token, Secret, T0.AddHours(11), out _));
        Assert.False(OperatorAuthService.TryParseSessionToken(token, Secret, T0.AddHours(12), out _));
    }

    [Fact]
    public void m6_unexpired_token_is_accepted()
    {
        var token = OperatorAuthService.CreateSessionToken(UserA, Secret, T0, TimeSpan.FromHours(12), 0u, JtiA);
        Assert.True(OperatorAuthService.TryParseSessionToken(token, Secret, T0.AddHours(1), out var ticket));
        Assert.Equal(UserA, ticket.UserId);
        Assert.Equal(JtiA, ticket.Jti);
    }

    [Fact]
    public void m7_flipped_signature_is_rejected()
    {
        var token = OperatorAuthService.CreateSessionToken(UserA, Secret, T0, TimeSpan.FromHours(12), 0u, JtiA);
        var parts = token.Split('.');
        var flipped = parts[4][0] == '0' ? '1' : '0';
        var tampered = $"{parts[0]}.{parts[1]}.{parts[2]}.{parts[3]}.{flipped}{parts[4][1..]}";
        Assert.False(OperatorAuthService.TryParseSessionToken(tampered, Secret, T0, out _));
    }

    [Fact]
    public void m8_altered_exp_with_original_signature_is_rejected()
    {
        var token = OperatorAuthService.CreateSessionToken(UserA, Secret, T0, TimeSpan.FromHours(12), 0u, JtiA);
        var parts = token.Split('.');
        var tampered = $"{parts[0]}.{T0.AddHours(24).ToUnixTimeSeconds()}.{parts[2]}.{parts[3]}.{parts[4]}";
        Assert.False(OperatorAuthService.TryParseSessionToken(tampered, Secret, T0, out _));
    }

    [Fact]
    public void m9_altered_jti_with_original_signature_is_rejected()
    {
        var token = OperatorAuthService.CreateSessionToken(UserA, Secret, T0, TimeSpan.FromHours(12), 0u, JtiA);
        var parts = token.Split('.');
        var tampered = $"{parts[0]}.{parts[1]}.{parts[2]}.{JtiB:N}.{parts[4]}";
        Assert.False(OperatorAuthService.TryParseSessionToken(tampered, Secret, T0, out _));
    }

    [Fact]
    public void m10_altered_user_id_with_original_signature_is_rejected()
    {
        var token = OperatorAuthService.CreateSessionToken(UserA, Secret, T0, TimeSpan.FromHours(12), 0u, JtiA);
        var parts = token.Split('.');
        var other = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var tampered = $"{other:N}.{parts[1]}.{parts[2]}.{parts[3]}.{parts[4]}";
        Assert.False(OperatorAuthService.TryParseSessionToken(tampered, Secret, T0, out _));
    }

    [Fact]
    public void m11_legacy_two_part_token_is_rejected()
    {
        var payload = UserA.ToString("N");
        var sig = Convert.ToHexString(
            System.Security.Cryptography.HMACSHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(Secret),
                System.Text.Encoding.UTF8.GetBytes(payload)));
        Assert.False(OperatorAuthService.TryParseSessionToken($"{payload}.{sig}", Secret, T0, out _));
    }

    [Fact]
    public void m12_revocation_store_consults_jti_until_exp()
    {
        var store = new OperatorSessionRevocationStore();
        store.Revoke(JtiA, T0.AddHours(12));
        Assert.True(store.IsRevoked(JtiA, T0.AddHours(1)));
        Assert.False(store.IsRevoked(JtiA, T0.AddHours(12)));
        Assert.False(store.IsRevoked(JtiB, T0.AddHours(1)));
    }

    [Fact]
    public void m13_revoking_one_jti_leaves_the_other_jti_valid()
    {
        var store = new OperatorSessionRevocationStore();
        store.Revoke(JtiA, T0.AddHours(12));
        Assert.True(store.IsRevoked(JtiA, T0));
        Assert.False(store.IsRevoked(JtiB, T0));
    }
}
