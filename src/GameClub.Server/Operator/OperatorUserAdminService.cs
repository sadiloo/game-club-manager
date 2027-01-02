using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace GameClub.Server.Operator;

public sealed class OperatorUserAdminService(
    AppDbContext db,
    AuditService audit,
    OperatorContext context)
{
    public const string LastActiveManagerMessage = "دست‌کم یک مدیر فعال باید بماند.";

    public async Task DeactivateAsync(Guid targetUserId, CancellationToken ct)
    {
        RequireManager();
        if (context.UserId == targetUserId)
        {
            throw new ApiException(StatusCodes.Status409Conflict, "last_active_manager", LastActiveManagerMessage);
        }

        await InManagerLockTransactionAsync(async () =>
        {
            var user = await LoadTargetUserAsync(targetUserId, ct);
            if (!user.IsActive)
            {
                return;
            }

            if (user.Role is UserRole.Manager or UserRole.Owner)
            {
                EnsureAnotherActiveManagerAfterDeactivate(user.Id);
            }

            user.IsActive = false;
            await audit.AppendAsync("operator.user_deactivate", new { userId = user.Id, username = user.Username }, ct);
            await db.SaveChangesAsync(ct);
        }, ct);
    }

    public async Task ActivateAsync(Guid targetUserId, CancellationToken ct)
    {
        RequireManager();
        await InManagerLockTransactionAsync(async () =>
        {
            var user = await LoadTargetUserAsync(targetUserId, ct);
            if (user.IsActive)
            {
                return;
            }

            user.IsActive = true;
            await audit.AppendAsync("operator.user_activate", new { userId = user.Id, username = user.Username }, ct);
            await db.SaveChangesAsync(ct);
        }, ct);
    }

    public async Task UpdateRoleAsync(Guid targetUserId, string? roleText, CancellationToken ct)
    {
        RequireManager();
        if (context.UserId == targetUserId)
        {
            throw new ApiException(StatusCodes.Status409Conflict, "last_active_manager", LastActiveManagerMessage);
        }

        if (!DatabaseSeed.TryParseRoleName(roleText, out var role) || role is UserRole.Owner)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "invalid_role", "Invalid role.");
        }

        if (role is not (UserRole.Manager or UserRole.Operator))
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "invalid_role", "Invalid role.");
        }

        await InManagerLockTransactionAsync(async () =>
        {
            var user = await LoadTargetUserAsync(targetUserId, ct);
            if (user.Role == UserRole.Owner || user.Role == role)
            {
                return;
            }

            var demoting = user is { IsActive: true, Role: UserRole.Manager } && role == UserRole.Operator;
            if (demoting)
            {
                EnsureAnotherActiveManagerAfterDeactivate(user.Id);
            }

            user.Role = role;
            await audit.AppendAsync(
                "operator.user_role",
                new { userId = user.Id, username = user.Username, role = role.ToString() },
                ct);
            await db.SaveChangesAsync(ct);
        }, ct);
    }

    public async Task<object> GetUserAsync(Guid targetUserId, CancellationToken ct)
    {
        RequireManager();
        var user = await db.OperatorUsers.AsNoTracking().FirstOrDefaultAsync(u => u.Id == targetUserId, ct)
            ?? throw new ApiException(StatusCodes.Status404NotFound, "not_found", "User not found.");
        return new
        {
            user.Id,
            user.Username,
            role = user.Role.ToString(),
            isActive = user.IsActive,
        };
    }

    public async Task ChangePinAsync(Guid targetUserId, string? pin, CancellationToken ct)
    {
        RequireManager();
        if (context.UserId == targetUserId)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, "self_pin_change_forbidden", "Use change-password to update your own PIN.");
        }

        if (string.IsNullOrWhiteSpace(pin))
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "pin_required", OperatorPinPolicy.PinRequiredMessage);
        }

        var normalized = OperatorPinPolicy.Normalize(pin);
        if (!OperatorPinPolicy.TryValidateNormalized(normalized, out var pinCode))
        {
            throw pinCode switch
            {
                "pin_too_short" or "pin_too_long" or "pin_invalid_chars" or "pin_length" =>
                    new ApiException(StatusCodes.Status400BadRequest, "pin_length", OperatorPinPolicy.PinLengthMessage),
                "pin_weak" => new ApiException(StatusCodes.Status400BadRequest, "pin_weak", OperatorPinPolicy.PinWeakMessage),
                _ => new ApiException(StatusCodes.Status400BadRequest, "pin_required", OperatorPinPolicy.PinRequiredMessage),
            };
        }

        var user = await db.OperatorUsers.FirstOrDefaultAsync(u => u.Id == targetUserId, ct)
            ?? throw new ApiException(StatusCodes.Status404NotFound, "not_found", "User not found.");
        user.PinHash = OperatorAuthService.HashPin(user, normalized);
        await audit.AppendAsync("operator.user_pin", new { targetUserId = user.Id, username = user.Username }, ct);
        await db.SaveChangesAsync(ct);
    }

    private async Task InManagerLockTransactionAsync(Func<Task> work, CancellationToken ct)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await db.Database.ExecuteSqlRawAsync(
                """
                SELECT "Id" FROM operator_users
                WHERE "IsActive" AND "Role" IN ('Manager', 'Owner')
                ORDER BY "Id" FOR UPDATE
                """);
            await work();
            await tx.CommitAsync(ct);
        });
    }

    private async Task<OperatorUserEntity> LoadTargetUserAsync(Guid targetUserId, CancellationToken ct)
        => await db.OperatorUsers.FirstOrDefaultAsync(u => u.Id == targetUserId, ct)
            ?? throw new ApiException(StatusCodes.Status404NotFound, "not_found", "User not found.");

    private void EnsureAnotherActiveManagerAfterDeactivate(Guid excludingUserId)
    {
        var others = db.OperatorUsers.Count(u =>
            u.IsActive
            && u.Id != excludingUserId
            && (u.Role == UserRole.Manager || u.Role == UserRole.Owner));
        if (others < 1)
        {
            throw new ApiException(StatusCodes.Status409Conflict, "last_active_manager", LastActiveManagerMessage);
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
