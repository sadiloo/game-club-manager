using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GameClub.Server.Data;
using GameClub.Server.Services;
using GameClub.Server.Data.Entities;
using GameClub.Server.Time;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace GameClub.Server.Operator;

public sealed class OperatorAuthService(
    AppDbContext db,
    OperatorContext context,
    LoginAttemptTracker tracker,
    IClock clock,
    AuditService audit,
    IConfiguration config,
    OperatorSessionRevocationStore revocation)
{
    private static readonly PasswordHasher<OperatorUserEntity> Hasher = new();
    private static readonly OperatorUserEntity DummyUser = new() { Id = Guid.Empty, Username = "__dummy__" };
    private static readonly string DummyPinHash = Hasher.HashPassword(DummyUser, "__dummy-pin-never-used__");

    /// <summary>Hash verifications performed in the most recent <see cref="LoginAsync"/> (tests only).</summary>
    internal static int HashVerificationsInLastLogin { get; private set; }

    private static long _hashVerificationsTotal;

    /// <summary>Cumulative hash verifications across parallel logins (tests only).</summary>
    internal static long HashVerificationsTotal => Interlocked.Read(ref _hashVerificationsTotal);

    internal static void ResetHashVerificationCountersForTests()
    {
        HashVerificationsInLastLogin = 0;
        Interlocked.Exchange(ref _hashVerificationsTotal, 0);
    }

    public async Task<OperatorUserEntity> LoginAsync(string username, string pin, IPAddress? remoteIp, CancellationToken ct)
    {
        HashVerificationsInLastLogin = 0;
        var now = clock.UtcNow;

        using var clientIpScope = await tracker.EnterClientIpDecisionAsync(remoteIp, now, ct).ConfigureAwait(false);
        EnsureClientIpNotLockedOrThrow(username, remoteIp, now);
        using (await tracker.EnterLoginDecisionAsync(username, now, ct).ConfigureAwait(false))
        {
            var reservation = tracker.ReservePinVerifySlot(username, now);
            if (reservation is LoginAttemptTracker.VerifyReservation.AlreadyLocked)
            {
                ThrowLoginLockedForActiveLocks(username, remoteIp, now);
            }

            EnsureNotLockedOrThrow(username, remoteIp, now);

            var lookupName = OperatorLoginUsername.NormalizeForLoginLookup(username);
            var user = await db.OperatorUsers.FirstOrDefaultAsync(u => u.Username == lookupName && u.IsActive, ct);

            // Clarification 12: a full username table never blocks a correct PIN and never 500s.
            // Verify without tracking the name; wrong PIN still counts against the client IP.
            if (reservation is LoginAttemptTracker.VerifyReservation.NotTrackableCapacityFull)
            {
                if (user is null)
                {
                    VerifyPinHash(DummyUser, DummyPinHash, pin);
                    await RecordFailuresAfterWrongPinAsync(user, username, remoteIp, now, ct).ConfigureAwait(false);
                    EnsureNotLockedOrThrow(username, remoteIp, now);
                    ThrowInvalidLogin();
                }

                var capacityResult = VerifyPinHash(user, user.PinHash, pin);
                if (capacityResult == PasswordVerificationResult.Failed)
                {
                    await RecordFailuresAfterWrongPinAsync(user, username, remoteIp, now, ct).ConfigureAwait(false);
                    EnsureNotLockedOrThrow(username, remoteIp, now);
                    ThrowInvalidLogin();
                }

                EnsureNotLockedOrThrow(username, remoteIp, now);
                context.UserId = user.Id;
                context.Role = user.Role;
                return user;
            }

            if (user is null)
            {
                VerifyPinHash(DummyUser, DummyPinHash, pin);
                await RecordFailuresAfterWrongPinAsync(user, username, remoteIp, now, ct).ConfigureAwait(false);
                EnsureNotLockedOrThrow(username, remoteIp, now);
                ThrowInvalidLogin();
            }

            if (reservation is not LoginAttemptTracker.VerifyReservation.MayVerify)
            {
                ThrowLoginLockedForActiveLocks(username, remoteIp, now);
            }

            var result = VerifyPinHash(user, user.PinHash, pin);
            if (result == PasswordVerificationResult.Failed)
            {
                await RecordFailuresAfterWrongPinAsync(user, username, remoteIp, now, ct).ConfigureAwait(false);
                EnsureNotLockedOrThrow(username, remoteIp, now);
                ThrowInvalidLogin();
            }

            EnsureNotLockedOrThrow(username, remoteIp, now);
            tracker.RegisterSuccess(username, now);
            EnsureNotLockedOrThrow(username, remoteIp, now);
            context.UserId = user.Id;
            context.Role = user.Role;
            return user;
        }
    }

    private void EnsureNotLockedOrThrow(string username, IPAddress? remoteIp, DateTimeOffset now)
    {
        var effectiveUntil = GetMaxActiveLockUntil(username, remoteIp, now);
        if (effectiveUntil is not null)
        {
            ThrowLoginLocked(now, effectiveUntil.Value);
        }
    }

    private void ThrowLoginLockedForActiveLocks(string username, IPAddress? remoteIp, DateTimeOffset now)
    {
        var effectiveUntil = GetMaxActiveLockUntil(username, remoteIp, now);
        if (effectiveUntil is not null)
        {
            ThrowLoginLocked(now, effectiveUntil.Value);
        }
    }

    private void EnsureClientIpNotLockedOrThrow(string username, IPAddress? remoteIp, DateTimeOffset now)
    {
        var ipState = tracker.GetClientIpState(remoteIp, now);
        if (ipState.IsLocked && ipState.LockedUntilUtc is not null)
        {
            var userState = tracker.GetState(username, now);
            var effectiveUntil = PanelLoginLockPolicy.MaxActiveLockUntil(
                userState.IsLocked ? userState.LockedUntilUtc : null,
                ipState.LockedUntilUtc);
            ThrowLoginLocked(now, effectiveUntil!.Value);
        }
    }

    private DateTimeOffset? GetMaxActiveLockUntil(string username, IPAddress? remoteIp, DateTimeOffset now)
    {
        var userState = tracker.GetState(username, now);
        var ipState = tracker.GetClientIpState(remoteIp, now);
        return PanelLoginLockPolicy.MaxActiveLockUntil(
            userState.IsLocked ? userState.LockedUntilUtc : null,
            ipState.IsLocked ? ipState.LockedUntilUtc : null);
    }

    private async Task RecordFailuresAfterWrongPinAsync(
        OperatorUserEntity? user,
        string username,
        IPAddress? remoteIp,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var userOutcome = tracker.RegisterFailure(username, now);
        var ipOutcome = tracker.RegisterClientIpFailure(remoteIp, now);

        if (userOutcome == LoginAttemptTracker.FailureResult.NewlyLocked && user is not null)
        {
            await audit.AppendAsync(
                "user.login_locked",
                new
                {
                    userId = user.Id,
                    username = user.Username,
                    lockedUntilUtc = tracker.GetState(username, now).LockedUntilUtc!.Value.UtcDateTime,
                },
                ct).ConfigureAwait(false);
        }

        if (ipOutcome == LoginAttemptTracker.FailureResult.NewlyLocked)
        {
            await AppendClientIpLoginLockedAuditAsync(remoteIp, now, ct).ConfigureAwait(false);
        }

        if (userOutcome == LoginAttemptTracker.FailureResult.NewlyLocked
            || ipOutcome == LoginAttemptTracker.FailureResult.NewlyLocked)
        {
            ThrowLoginLockedForActiveLocks(username, remoteIp, now);
        }
    }

    private async Task AppendClientIpLoginLockedAuditAsync(IPAddress? remoteIp, DateTimeOffset now, CancellationToken ct)
    {
        var lockedUntil = tracker.GetClientIpState(remoteIp, now).LockedUntilUtc!.Value.UtcDateTime;
        await audit.AppendAsync(
            "user.login_locked",
            new
            {
                clientIp = LoginAttemptTracker.FormatClientIp(remoteIp),
                lockedUntilUtc = lockedUntil,
            },
            ct).ConfigureAwait(false);
    }

    private PasswordVerificationResult VerifyPinHash(OperatorUserEntity userEntity, string storedHash, string pin)
    {
        HashVerificationsInLastLogin++;
        Interlocked.Increment(ref _hashVerificationsTotal);
        return Hasher.VerifyHashedPassword(userEntity, storedHash, pin);
    }

    [DoesNotReturn]
    private static void ThrowInvalidLogin()
        => throw new ApiException(StatusCodes.Status401Unauthorized, "invalid_login", "Invalid username or PIN.");

    [DoesNotReturn]
    private static void ThrowLoginLocked(DateTimeOffset now, DateTimeOffset lockedUntilUtc)
    {
        var seconds = LoginAttemptTracker.RetryAfterSeconds(now, lockedUntilUtc);
        var message = PanelLoginLockPolicy.FormatLockMessage(now, lockedUntilUtc);
        throw new ApiException(StatusCodes.Status429TooManyRequests, "login_locked", message)
        {
            Extras = new Dictionary<string, object>
            {
                ["retryAfterSeconds"] = seconds,
                ["lockedUntilUtc"] = lockedUntilUtc.UtcDateTime.ToString("O"),
            },
        };
    }

    public static string HashPin(OperatorUserEntity user, string pin) => Hasher.HashPassword(user, pin);

    internal static TimeSpan DefaultSessionLifetime => TimeSpan.FromHours(12);

    internal static TimeSpan ResolveSessionLifetime(string? configured)
    {
        if (string.IsNullOrWhiteSpace(configured))
        {
            return DefaultSessionLifetime;
        }

        if (!TimeSpan.TryParse(configured, System.Globalization.CultureInfo.InvariantCulture, out var lifetime)
            || lifetime <= TimeSpan.Zero)
        {
            throw new InvalidOperationException("OperatorSessionLifetime must be a positive TimeSpan.");
        }

        return lifetime;
    }

    internal static string ResolveSessionSecret(IConfiguration configuration)
        => configuration["OperatorSessionSecret"] ?? "dev-operator-secret";

    internal static string CreateSessionToken(Guid userId, string secret, DateTimeOffset now, TimeSpan lifetime, uint epoch, Guid jti)
    {
        var expUnix = now.Add(lifetime).ToUnixTimeSeconds();
        var payload = $"{userId:N}.{expUnix}.{epoch}.{jti:N}";
        var sig = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(payload)));
        return $"{payload}.{sig}";
    }

    /// <summary>Legacy 4-part token (epoch 0) for tests and pre-upgrade cookies.</summary>
    internal static string CreateLegacySessionToken(Guid userId, string secret, DateTimeOffset now, TimeSpan lifetime, Guid jti)
    {
        var expUnix = now.Add(lifetime).ToUnixTimeSeconds();
        var payload = $"{userId:N}.{expUnix}.{jti:N}";
        var sig = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(payload)));
        return $"{payload}.{sig}";
    }

    internal static bool TryParseSessionToken(
        string? token,
        string secret,
        DateTimeOffset now,
        out OperatorSessionTicket ticket)
    {
        if (!TryReadSessionTicket(token, secret, out ticket))
        {
            return false;
        }

        return now < ticket.ExpiresAtUtc;
    }

    internal static bool TryReadSessionTicket(string? token, string secret, out OperatorSessionTicket ticket)
    {
        ticket = default;
        if (string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        var parts = token.Split('.');
        if (parts.Length != 4 && parts.Length != 5)
        {
            return false;
        }

        if (ChangePasswordTestMutations.ActiveMutant == ChangePasswordTestMutations.RejectLegacy4Part && parts.Length == 4)
        {
            return false;
        }

        if (!Guid.TryParseExact(parts[0], "N", out var userId)
            || !long.TryParse(parts[1], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var expUnix))
        {
            return false;
        }

        uint epoch;
        Guid jti;
        string sigPart;
        string payload;
        if (parts.Length == 4)
        {
            epoch = 0;
            if (!Guid.TryParseExact(parts[2], "N", out jti))
            {
                return false;
            }

            sigPart = parts[3];
            payload = $"{parts[0]}.{parts[1]}.{parts[2]}";
        }
        else
        {
            if (!uint.TryParse(parts[2], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out epoch)
                || !Guid.TryParseExact(parts[3], "N", out jti))
            {
                return false;
            }

            sigPart = parts[4];
            payload = $"{parts[0]}.{parts[1]}.{parts[2]}.{parts[3]}";
        }

        var expected = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(payload)));
        var expectedBytes = Encoding.UTF8.GetBytes(expected);
        var actualBytes = Encoding.UTF8.GetBytes(sigPart);
        if (expectedBytes.Length != actualBytes.Length
            || !CryptographicOperations.FixedTimeEquals(expectedBytes, actualBytes))
        {
            return false;
        }

        ticket = new OperatorSessionTicket(userId, DateTimeOffset.FromUnixTimeSeconds(expUnix), jti, epoch);
        return true;
    }

    internal OperatorIssuedSession IssueSession(Guid userId, int authEpoch = 0)
    {
        var secret = ResolveSessionSecret(config);
        var lifetime = ResolveSessionLifetime(config["OperatorSessionLifetime"]);
        var now = clock.UtcNow;
        var token = CreateSessionToken(userId, secret, now, lifetime, (uint)authEpoch, Guid.NewGuid());
        return new OperatorIssuedSession(token, now.Add(lifetime), lifetime);
    }

    /// <summary>AuthEpoch vs ticket epoch is enforced in <see cref="OperatorSessionMiddleware"/> (OperatorMiddleware.cs:14-28).</summary>
    internal bool TryAuthenticate(string? token, out Guid userId)
    {
        userId = default;
        var secret = ResolveSessionSecret(config);
        if (!TryParseSessionToken(token, secret, clock.UtcNow, out var ticket))
        {
            return false;
        }

        if (revocation.IsRevoked(ticket.Jti, clock.UtcNow))
        {
            return false;
        }

        userId = ticket.UserId;
        return true;
    }

    internal bool TryReadAuthenticatedTicket(string? token, out OperatorSessionTicket ticket)
    {
        ticket = default;
        var secret = ResolveSessionSecret(config);
        if (!TryParseSessionToken(token, secret, clock.UtcNow, out ticket))
        {
            return false;
        }

        return !revocation.IsRevoked(ticket.Jti, clock.UtcNow);
    }

    internal void RevokePresentedToken(string? token)
    {
        var secret = ResolveSessionSecret(config);
        if (TryReadSessionTicket(token, secret, out var ticket))
        {
            revocation.Revoke(ticket.Jti, ticket.ExpiresAtUtc);
        }
    }
}

internal readonly record struct OperatorSessionTicket(Guid UserId, DateTimeOffset ExpiresAtUtc, Guid Jti, uint Epoch = 0);

internal readonly record struct OperatorIssuedSession(string Token, DateTimeOffset ExpiresAtUtc, TimeSpan Lifetime);

public sealed class OperatorUserService(
    AppDbContext db,
    AuditService audit,
    OperatorContext context,
    LoginAttemptTracker tracker,
    IClock clock)
{
    public async Task<IReadOnlyList<OperatorUserEntity>> ListAsync(CancellationToken ct)
    {
        RequireManager();
        return await db.OperatorUsers.AsNoTracking().OrderBy(u => u.Username).ToListAsync(ct);
    }

    public IReadOnlyList<OperatorUserListRow> ListWithLockState(IReadOnlyList<OperatorUserEntity> users)
    {
        var now = clock.UtcNow;
        return users.Select(u =>
        {
            var state = tracker.GetState(u.Username, now);
            return new OperatorUserListRow(
                u.Id,
                u.Username,
                u.Role,
                state.IsLocked,
                state.IsLocked && state.LockedUntilUtc is not null
                    ? state.LockedUntilUtc.Value.UtcDateTime.ToString("O")
                    : null);
        }).ToList();
    }

    public async Task<OperatorUserEntity> CreateAsync(string? username, string? pin, string? roleText, CancellationToken ct)
    {
        RequireManager();
        if (!DatabaseSeed.TryParseRoleName(roleText, out var role))
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "invalid_role", "Invalid role.");
        }

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(pin))
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "invalid_user", "Username and PIN are required.");
        }

        var normalizedPin = OperatorPinPolicy.Normalize(pin);
        if (!OperatorPinPolicy.TryValidateNormalized(normalizedPin, out var pinCode))
        {
            throw pinCode switch
            {
                "pin_required" => new ApiException(StatusCodes.Status400BadRequest, "pin_required", OperatorPinPolicy.PinRequiredMessage),
                "pin_too_short" or "pin_too_long" or "pin_invalid_chars" or "pin_length" =>
                    new ApiException(StatusCodes.Status400BadRequest, "pin_length", OperatorPinPolicy.PinLengthMessage),
                "pin_weak" => new ApiException(StatusCodes.Status400BadRequest, "pin_weak", OperatorPinPolicy.PinWeakMessage),
                _ => new ApiException(StatusCodes.Status400BadRequest, "pin_length", OperatorPinPolicy.PinLengthMessage),
            };
        }

        pin = normalizedPin;
        var trimmedUsername = username.Trim();
        if (await db.OperatorUsers.AnyAsync(u => u.Username == trimmedUsername, ct))
        {
            throw new ApiException(StatusCodes.Status409Conflict, "duplicate_username", "Username already exists.");
        }

        var user = new OperatorUserEntity { Id = Guid.NewGuid(), Username = trimmedUsername, Role = role };
        user.PinHash = OperatorAuthService.HashPin(user, pin);
        db.OperatorUsers.Add(user);
        try
        {
            await audit.AppendAsync("operator.user_create", new { userId = user.Id, username, role = role.ToString() }, ct);
        }
        catch (DbUpdateException ex) when (PostgresErrors.IsOperatorUsernameUniqueViolation(ex))
        {
            throw new ApiException(StatusCodes.Status409Conflict, "duplicate_username", "Username already exists.");
        }

        await db.SaveChangesAsync(ct);
        return user;
    }

    public async Task UnlockAsync(Guid targetUserId, CancellationToken ct)
    {
        RequireManager();

        if (context.UserId == targetUserId)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, "self_unlock_forbidden", "Cannot unlock your own account.");
        }

        var user = await db.OperatorUsers.AsNoTracking().FirstOrDefaultAsync(u => u.Id == targetUserId, ct)
            ?? throw new ApiException(StatusCodes.Status404NotFound, "not_found", "User not found.");

        var wasLocked = tracker.GetState(user.Username, clock.UtcNow).IsLocked;
        tracker.Clear(user.Username);

        if (wasLocked)
        {
            await audit.AppendAsync(
                "user.unlocked",
                new { actorUserId = context.UserId, targetUserId = user.Id, username = user.Username },
                ct);
        }
        else
        {
            await audit.AppendAsync(
                "user.unlock_noop",
                new { actorUserId = context.UserId, targetUserId = user.Id, username = user.Username },
                ct);
        }
    }

    private void RequireManager()
    {
        if (context.Role is not UserRole.Manager and not UserRole.Owner)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, "forbidden", "Manager role required.");
        }
    }
}

public sealed record OperatorUserListRow(
    Guid Id,
    string Username,
    UserRole Role,
    bool IsLocked,
    string? LockedUntilUtc);

public sealed class DestinationCardService(AppDbContext db, AuditService audit, OperatorContext context)
{
    public async Task<IReadOnlyList<DestinationCardEntity>> ListAsync(CancellationToken ct)
        => await db.DestinationCards.AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.Label).ToListAsync(ct);

    public async Task<DestinationCardEntity> UpsertAsync(string id, string label, CancellationToken ct)
    {
        RequireManager();
        var card = await db.DestinationCards.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? new DestinationCardEntity { Id = id };
        card.Label = label;
        card.IsActive = true;
        if (db.Entry(card).State == EntityState.Detached)
        {
            db.DestinationCards.Add(card);
        }

        await audit.AppendAsync("settings.destination_card", new { id, label }, ct);
        await db.SaveChangesAsync(ct);
        return card;
    }

    private void RequireManager()
    {
        if (context.Role is not UserRole.Manager and not UserRole.Owner)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, "forbidden", "Manager role required.");
        }
    }
}
