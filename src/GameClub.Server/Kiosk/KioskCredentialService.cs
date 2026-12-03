using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Operator;
using GameClub.Server.Services;
using GameClub.Server.Time;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GameClub.Server.Kiosk;

public sealed class KioskCredentialService(AppDbContext db, IClock clock, AuditService audit, OperatorContext op)
{
    private static readonly PasswordHasher<KioskCredentialEntity> Hasher = new();

    public const string ManagerRole = "manager";
    public const string OperatorRole = "operator";
    public const int MaxPasswordLength = 128;

    public async Task<int> GetCredentialsVersionAsync(CancellationToken ct)
        => await db.AuditLog.CountAsync(a => a.Action == "kiosk.credential_set", ct);

    public async Task<KioskCredentialStatus> GetStatusAsync(CancellationToken ct)
    {
        var rows = await db.KioskCredentials.AsNoTracking().ToListAsync(ct);
        var manager = rows.Find(r => r.Role == ManagerRole);
        var kioskOperator = rows.Find(r => r.Role == OperatorRole);
        return new KioskCredentialStatus(
            manager is not null,
            kioskOperator is not null,
            manager?.UpdatedAtUtc,
            kioskOperator?.UpdatedAtUtc,
            await GetCredentialsVersionAsync(ct));
    }

    private static class OldPasswordMessages
    {
        internal const string Required = "رمز فعلی را وارد کنید.";
        internal const string Wrong = "رمز فعلی اشتباه است.";
    }

    public async Task SetCredentialAsync(string role, string newPassword, string? oldPassword, CancellationToken ct)
    {
        RequireManagerOrOwner();
        ValidatePasswordFormat(newPassword);
        var normalized = role.Trim().ToLowerInvariant();
        if (normalized is not (ManagerRole or OperatorRole))
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "invalid_role", "نقش نامعتبر است.");
        }

        var roleExistedAtStart = await db.KioskCredentials.AnyAsync(r => r.Role == normalized, ct);

        if (string.IsNullOrEmpty(oldPassword) && !roleExistedAtStart)
        {
            await using var createTx = await db.Database.BeginTransactionAsync(ct);
            await db.Database.ExecuteSqlRawAsync(
                "SELECT pg_advisory_xact_lock({0})",
                RoleAdvisoryLockId(normalized));
            var existsNow = await db.KioskCredentials.AnyAsync(r => r.Role == normalized, ct);
            if (!existsNow)
            {
                var otherRoleForInsert = normalized == ManagerRole ? OperatorRole : ManagerRole;
                var otherForInsert = await db.KioskCredentials.AsNoTracking()
                    .FirstOrDefaultAsync(r => r.Role == otherRoleForInsert, ct);
                if (otherForInsert is not null && PasswordMatches(otherForInsert, newPassword))
                {
                    await createTx.RollbackAsync(ct);
                    throw new ApiException(
                        StatusCodes.Status400BadRequest,
                        "kiosk_passwords_must_differ",
                        "رمز مدیر کیوسک و رمز اپراتور کیوسک باید فرق داشته باشند.");
                }

                var insertNow = clock.UtcNow.UtcDateTime;
                var stub = new KioskCredentialEntity { Role = normalized };
                var insertHash = HashPassword(stub, newPassword);
                if (await TryInsertCredentialOnConflictDoNothingAsync(normalized, insertHash, insertNow, op.UserId, ct))
                {
                    await audit.AppendAsync("kiosk.credential_set", new { role = normalized }, ct);
                    await db.SaveChangesAsync(ct);
                    await createTx.CommitAsync(ct);
                    return;
                }
            }

            await createTx.RollbackAsync(ct);
            throw new ApiException(
                StatusCodes.Status409Conflict,
                "kiosk_credential_conflict",
                "همزمان با ایجاد رمز کیوسک تداخل رخ داد. دوباره تلاش کنید.");
        }

        var entity = await db.KioskCredentials.FirstOrDefaultAsync(r => r.Role == normalized, ct);
        if (op.Role == UserRole.Manager && entity is not null)
        {
            if (string.IsNullOrEmpty(oldPassword))
            {
                if (!roleExistedAtStart)
                {
                    throw new ApiException(
                        StatusCodes.Status409Conflict,
                        "kiosk_credential_conflict",
                        "همزمان با ایجاد رمز کیوسک تداخل رخ داد. دوباره تلاش کنید.");
                }

                await audit.AppendAsync("kiosk.credential_old_password_failed", new { role = normalized }, ct);
                await db.SaveChangesAsync(ct);
                throw new ApiException(
                    StatusCodes.Status400BadRequest,
                    "kiosk_old_password_required",
                    OldPasswordMessages.Required);
            }

            if (!PasswordMatches(entity, oldPassword))
            {
                await audit.AppendAsync("kiosk.credential_old_password_failed", new { role = normalized }, ct);
                await db.SaveChangesAsync(ct);
                throw new ApiException(
                    StatusCodes.Status400BadRequest,
                    "kiosk_old_password_wrong",
                    OldPasswordMessages.Wrong);
            }
        }

        var otherRole = normalized == ManagerRole ? OperatorRole : ManagerRole;
        var other = await db.KioskCredentials.AsNoTracking().FirstOrDefaultAsync(r => r.Role == otherRole, ct);
        if (other is not null && PasswordMatches(other, newPassword))
        {
            throw new ApiException(
                StatusCodes.Status400BadRequest,
                "kiosk_passwords_must_differ",
                "رمز مدیر کیوسک و رمز اپراتور کیوسک باید فرق داشته باشند.");
        }

        if (entity is null)
        {
            var insertNow = clock.UtcNow.UtcDateTime;
            var stub = new KioskCredentialEntity { Role = normalized };
            var hash = HashPassword(stub, newPassword);
            if (await TryInsertCredentialOnConflictDoNothingAsync(normalized, hash, insertNow, op.UserId, ct))
            {
                await audit.AppendAsync("kiosk.credential_set", new { role = normalized }, ct);
                await db.SaveChangesAsync(ct);
                return;
            }

            throw new ApiException(
                StatusCodes.Status409Conflict,
                "kiosk_credential_conflict",
                "همزمان با ایجاد رمز کیوسک تداخل رخ داد. دوباره تلاش کنید.");
        }

        var expectedHash = entity.PasswordHash;
        var newHash = HashPassword(entity, newPassword);
        var now = clock.UtcNow.UtcDateTime;
        var rows = await db.KioskCredentials
            .Where(r => r.Role == normalized && r.PasswordHash == expectedHash)
            .ExecuteUpdateAsync(
                s => s
                    .SetProperty(r => r.PasswordHash, newHash)
                    .SetProperty(r => r.UpdatedAtUtc, now)
                    .SetProperty(r => r.UpdatedByUserId, op.UserId),
                ct);
        if (rows == 0)
        {
            await audit.AppendAsync("kiosk.credential_old_password_failed", new { role = normalized }, ct);
            await db.SaveChangesAsync(ct);
            throw new ApiException(
                StatusCodes.Status400BadRequest,
                "kiosk_old_password_wrong",
                OldPasswordMessages.Wrong);
        }

        await audit.AppendAsync("kiosk.credential_set", new { role = normalized }, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task<(string ManagerHash, string OperatorHash)?> TryGetHashesAsync(CancellationToken ct)
    {
        var rows = await db.KioskCredentials.AsNoTracking().ToListAsync(ct);
        var manager = rows.Find(r => r.Role == ManagerRole);
        var kioskOperator = rows.Find(r => r.Role == OperatorRole);
        if (manager is null || kioskOperator is null)
        {
            return null;
        }

        return (manager.PasswordHash, kioskOperator.PasswordHash);
    }

    public async Task<bool> VerifyManagerPasswordAsync(string password, CancellationToken ct)
    {
        var row = await db.KioskCredentials.AsNoTracking().FirstOrDefaultAsync(r => r.Role == ManagerRole, ct);
        if (row is null)
        {
            return false;
        }

        return PasswordMatches(row, password);
    }

    private void RequireManagerOrOwner()
    {
        if (op.Role is not (UserRole.Manager or UserRole.Owner))
        {
            throw new ApiException(StatusCodes.Status403Forbidden, "forbidden", "فقط مدیر یا مالک مجاز است.");
        }
    }

    public static void ValidatePasswordFormat(string password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < 6)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "invalid_password", "رمز باید دست‌کم ۶ نویسه باشد.");
        }

        if (password.Length > MaxPasswordLength)
        {
            throw new ApiException(
                StatusCodes.Status400BadRequest,
                "invalid_password",
                "رمز نباید بیش از ۱۲۸ نویسه باشد.");
        }

        foreach (var ch in password)
        {
            if (!(char.IsAsciiLetterOrDigit(ch)))
            {
                throw new ApiException(
                    StatusCodes.Status400BadRequest,
                    "invalid_password",
                    "رمز فقط حرف لاتین و رقم می‌پذیرد.");
            }
        }
    }

    private async Task<bool> TryInsertCredentialOnConflictDoNothingAsync(
        string role,
        string passwordHash,
        DateTime updatedAtUtc,
        Guid? updatedByUserId,
        CancellationToken ct)
    {
        var rows = await db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO kiosk_credentials ("Role", "PasswordHash", "UpdatedAtUtc", "UpdatedByUserId")
            VALUES ({0}, {1}, {2}, {3})
            ON CONFLICT ("Role") DO NOTHING
            """,
            new object[] { role, passwordHash, updatedAtUtc, (object?)updatedByUserId ?? DBNull.Value },
            ct);
        return rows > 0;
    }

    private static string HashPassword(KioskCredentialEntity row, string password)
        => Hasher.HashPassword(row, password);

    private static bool PasswordMatches(KioskCredentialEntity row, string password)
    {
        var result = Hasher.VerifyHashedPassword(row, row.PasswordHash, password);
        return result is not PasswordVerificationResult.Failed;
    }

    private static long RoleAdvisoryLockId(string normalizedRole)
        => HashCode.Combine(nameof(KioskCredentialService), normalizedRole);
}

public sealed record KioskCredentialStatus(
    bool ManagerSet,
    bool OperatorSet,
    DateTime? ManagerUpdatedAtUtc,
    DateTime? OperatorUpdatedAtUtc,
    int CredentialsVersion);