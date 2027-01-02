using System.Net;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Services;
using GameClub.Server.Time;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GameClub.Server.Operator;

public sealed class OperatorChangePasswordService(
    AppDbContext db,
    OperatorContext context,
    LoginAttemptTracker tracker,
    OperatorAuthService auth,
    IClock clock,
    AuditService audit,
    IHttpContextAccessor httpContextAccessor)
{
    private static readonly PasswordHasher<OperatorUserEntity> Hasher = new();
    private readonly Dictionary<string, int> _privateWrongCounts = new(StringComparer.Ordinal);

    internal async Task<OperatorIssuedSession> ChangeOwnPinAsync(string? currentPin, string? newPin, CancellationToken ct)
    {
        var http = httpContextAccessor.HttpContext ?? throw new InvalidOperationException("HttpContext required.");
        OperatorChangePasswordCsrf.EnsureAllowed(http.Request);

        if (context.Role is not UserRole.Manager and not UserRole.Owner)
        {
            if (ChangePasswordTestMutations.ActiveMutant != ChangePasswordTestMutations.SkipRoleCheck)
            {
                throw new ApiException(StatusCodes.Status403Forbidden, "forbidden", "Manager role required.");
            }
        }

        var userId = context.UserId ?? throw new InvalidOperationException("UserId required.");
        var remoteIp = http.Connection.RemoteIpAddress;
        var now = clock.UtcNow;

        var user = await db.OperatorUsers.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId && u.IsActive, ct)
            ?? throw new ApiException(StatusCodes.Status401Unauthorized, "invalid_login", "Operator login required.");

        string normalizedNew;
        using (await tracker.EnterLoginDecisionAsync(user.Username, now, ct).ConfigureAwait(false))
        {
            using var _ = await tracker.EnterClientIpDecisionAsync(remoteIp, now, ct).ConfigureAwait(false);
            if (ChangePasswordTestMutations.ActiveMutant == ChangePasswordTestMutations.VerifyBeforeLock)
            {
                await VerifyCurrentPinCoreAsync(user, currentPin, user.Username, remoteIp, now, ct).ConfigureAwait(false);
                EnsureNotLockedOrThrow(user.Username, remoteIp, now);
            }
            else
            {
                EnsureNotLockedOrThrow(user.Username, remoteIp, now);
                await VerifyCurrentPinCoreAsync(user, currentPin, user.Username, remoteIp, now, ct).ConfigureAwait(false);
            }

            normalizedNew = ValidateNewPin(currentPin, newPin);
            tracker.RegisterSuccess(user.Username, now);
        }

        return await PersistPinChangeAsync(userId, user.PinHash, user.AuthEpoch, normalizedNew, ct).ConfigureAwait(false);
    }

    private async Task VerifyCurrentPinCoreAsync(
        OperatorUserEntity userSnapshot,
        string? currentPin,
        string username,
        IPAddress? remoteIp,
        DateTimeOffset now,
        CancellationToken ct)
    {
        if (string.IsNullOrEmpty(currentPin))
        {
            throw FieldError("currentPin", "pin_required", "رمز فعلی را وارد کنید.");
        }

        var verifyUser = new OperatorUserEntity { Id = userSnapshot.Id, Username = userSnapshot.Username };
        var result = Hasher.VerifyHashedPassword(verifyUser, userSnapshot.PinHash, OperatorPinPolicy.Normalize(currentPin));
        if (result == PasswordVerificationResult.Failed)
        {
            if (ChangePasswordTestMutations.ActiveMutant == ChangePasswordTestMutations.WrongCurrent401)
            {
                throw new ApiException(StatusCodes.Status401Unauthorized, "invalid_login", "Invalid.");
            }

            await RecordWrongCurrentAsync(userSnapshot, username, remoteIp, now, ct).ConfigureAwait(false);
            ThrowCurrentInvalid();
        }
    }

    private async Task RecordWrongCurrentAsync(
        OperatorUserEntity? user,
        string username,
        IPAddress? remoteIp,
        DateTimeOffset now,
        CancellationToken ct)
    {
        if (ChangePasswordTestMutations.ActiveMutant == ChangePasswordTestMutations.PrivateRateTracker)
        {
            _privateWrongCounts.TryGetValue(username, out var count);
            _privateWrongCounts[username] = count + 1;
            if (_privateWrongCounts[username] >= PanelLoginLockPolicy.AccountWrongLimit)
            {
                ThrowPasswordChangeLocked(now, now.AddMinutes(LoginAttemptTracker.LockMinutes));
            }

            return;
        }

        var userOutcome = tracker.RegisterFailure(username, now);
        var ipOutcome = tracker.RegisterClientIpFailure(remoteIp, now);
        if (userOutcome == LoginAttemptTracker.FailureResult.NewlyLocked
            || ipOutcome == LoginAttemptTracker.FailureResult.NewlyLocked)
        {
            var until = PanelLoginLockPolicy.MaxActiveLockUntil(
                tracker.GetState(username, now).LockedUntilUtc,
                tracker.GetClientIpState(remoteIp, now).LockedUntilUtc) ?? now.AddMinutes(LoginAttemptTracker.LockMinutes);
            ThrowPasswordChangeLocked(now, until);
        }
    }

    private static string ValidateNewPin(string? currentPin, string? newPin)
    {
        if (string.IsNullOrEmpty(newPin))
        {
            throw FieldError("newPin", "pin_required", "رمز جدید را وارد کنید.");
        }

        var normalized = OperatorPinPolicy.Normalize(newPin);
        if (!OperatorPinPolicy.TryValidateNormalized(normalized, out var code))
        {
            throw MapPinCode(code ?? "pin_length", "newPin");
        }

        var normalizedCurrent = OperatorPinPolicy.Normalize(currentPin ?? "");
        if (string.Equals(normalized, normalizedCurrent, StringComparison.Ordinal))
        {
            throw FieldError("newPin", "pin_same_as_current", "رمز جدید باید با رمز فعلی متفاوت باشد.");
        }

        return normalized;
    }

    private async Task<OperatorIssuedSession> PersistPinChangeAsync(
        Guid userId,
        string expectedPinHash,
        int expectedEpoch,
        string normalizedNewPin,
        CancellationToken ct)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"""SELECT "Id" FROM operator_users WHERE "Id" = {userId} FOR UPDATE""",
                ct).ConfigureAwait(false);
            var user = await db.OperatorUsers.FirstAsync(u => u.Id == userId, ct).ConfigureAwait(false);

            if (!string.Equals(user.PinHash, expectedPinHash, StringComparison.Ordinal)
                || user.AuthEpoch != expectedEpoch)
            {
                if (ChangePasswordTestMutations.ActiveMutant != ChangePasswordTestMutations.SkipConflict409)
                {
                    throw new ApiException(
                        StatusCodes.Status409Conflict,
                        "password_change_conflict",
                        "رمز این حساب هم‌زمان تغییر کرده است و این درخواست انجام نشد. رمز فعلی را دوباره وارد کنید.");
                }
            }

            user.PinHash = OperatorAuthService.HashPin(user, normalizedNewPin);
            if (ChangePasswordTestMutations.ActiveMutant != ChangePasswordTestMutations.SkipEpochBump)
            {
                user.AuthEpoch++;
            }

            await audit.AppendAsync("operator.change_password", BuildAuditPayload(user), ct).ConfigureAwait(false);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            await tx.CommitAsync(ct).ConfigureAwait(false);
            return auth.IssueSession(user.Id, user.AuthEpoch);
        }).ConfigureAwait(false);

    }

    private static object BuildAuditPayload(OperatorUserEntity user)
    {
        if (ChangePasswordTestMutations.ActiveMutant == ChangePasswordTestMutations.PinInAudit)
        {
            return new { userId = user.Id, username = user.Username, pin = "leaked" };
        }

        return new { userId = user.Id, username = user.Username };
    }

    private void EnsureNotLockedOrThrow(string username, IPAddress? remoteIp, DateTimeOffset now)
    {
        var userState = tracker.GetState(username, now);
        var ipState = tracker.GetClientIpState(remoteIp, now);
        var until = PanelLoginLockPolicy.MaxActiveLockUntil(
            userState.IsLocked ? userState.LockedUntilUtc : null,
            ipState.IsLocked ? ipState.LockedUntilUtc : null);
        if (until is not null)
        {
            ThrowPasswordChangeLocked(now, until.Value);
        }
    }

    [System.Diagnostics.CodeAnalysis.DoesNotReturn]
    private static void ThrowCurrentInvalid()
        => throw FieldError("currentPin", "current_pin_invalid", "رمز فعلی درست نیست.");

    private static void ThrowPasswordChangeLocked(DateTimeOffset now, DateTimeOffset lockedUntilUtc)
    {
        var seconds = LoginAttemptTracker.RetryAfterSeconds(now, lockedUntilUtc);
        throw new ApiException(StatusCodes.Status429TooManyRequests, "password_change_locked", "تعداد تلاش‌ها بیش از حد مجاز است. کمی بعد دوباره تلاش کنید.")
        {
            Extras = new Dictionary<string, object>
            {
                ["retryAfterSeconds"] = seconds,
                ["lockedUntilUtc"] = lockedUntilUtc.UtcDateTime.ToString("O"),
            },
        };
    }

    private static ApiException FieldError(string field, string code, string message)
        => new(StatusCodes.Status400BadRequest, code, message)
        {
            Extras = new Dictionary<string, object> { ["field"] = field },
        };

    private static ApiException MapPinCode(string code, string field)
        => code switch
        {
            "pin_required" when field == "currentPin" => FieldError(field, code, "رمز فعلی را وارد کنید."),
            "pin_required" when field == "newPin" => FieldError(field, code, "رمز جدید را وارد کنید."),
            "pin_too_short" => FieldError(field, code, "رمز جدید باید دست‌کم ۴ نویسه باشد."),
            "pin_too_long" => FieldError(field, code, "رمز جدید نباید بیشتر از ۳۲ نویسه باشد."),
            "pin_invalid_chars" => FieldError(
                field,
                code,
                "رمز جدید فقط می‌تواند شامل حروف انگلیسی و اعداد باشد. حرف فارسی، فاصله و علامت‌ها مجاز نیستند."),
            "pin_weak" => FieldError(field, code, "این رمز ساده است و پذیرفته نمی‌شود."),
            _ => FieldError(field, code, OperatorPinPolicy.PinLengthMessage),
        };
}
