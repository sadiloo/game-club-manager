using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Services;
using Microsoft.EntityFrameworkCore;

namespace GameClub.Server.Operator;

public sealed class PanelLoginIpLockSettingsService(
    AppDbContext db,
    PanelLoginClientIpPolicyState policyState,
    AuditService audit,
    OperatorContext context)
{
    public async Task<PanelLoginIpLockSettingsDto> GetAsync(CancellationToken ct)
    {
        var row = await EnsureRowAsync(ct);
        policyState.Apply(PanelLoginClientIpThresholds.FromEntity(row));
        return Map(row);
    }

    public async Task EnsureLoadedAsync(CancellationToken ct)
        => await GetAsync(ct);

    public async Task<PanelLoginIpLockSettingsDto> UpdateAsync(PanelLoginIpLockSettingsUpdate update, CancellationToken ct)
    {
        RequireManager();
        ValidateOrThrow(update);

        var row = await EnsureRowAsync(ct);
        var previous = Map(row);
        row.WrongLimit = update.WrongLimit;
        row.FailureWindowMinutes = update.FailureWindowMinutes;
        row.LockMinutes = update.LockMinutes;
        policyState.Apply(PanelLoginClientIpThresholds.FromEntity(row));

        await audit.AppendAsync(
            "panel_login_ip_lock.settings_changed",
            new
            {
                actorUserId = context.UserId,
                previous,
                current = Map(row),
            },
            ct);
        await db.SaveChangesAsync(ct);
        return Map(row);
    }

    internal static void ValidateOrThrow(PanelLoginIpLockSettingsUpdate update)
    {
        if (update.WrongLimit is < 1 or > PanelLoginLockPolicy.MaxClientIpWrongLimit)
        {
            throw new ApiException(
                StatusCodes.Status400BadRequest,
                "invalid_ip_lock_settings",
                $"WrongLimit must be between 1 and {PanelLoginLockPolicy.MaxClientIpWrongLimit}.");
        }

        if (update.FailureWindowMinutes is < 1 or > PanelLoginLockPolicy.MaxClientIpWindowOrLockMinutes)
        {
            throw new ApiException(
                StatusCodes.Status400BadRequest,
                "invalid_ip_lock_settings",
                $"FailureWindowMinutes must be between 1 and {PanelLoginLockPolicy.MaxClientIpWindowOrLockMinutes}.");
        }

        if (update.LockMinutes is < 1 or > PanelLoginLockPolicy.MaxClientIpWindowOrLockMinutes)
        {
            throw new ApiException(
                StatusCodes.Status400BadRequest,
                "invalid_ip_lock_settings",
                $"LockMinutes must be between 1 and {PanelLoginLockPolicy.MaxClientIpWindowOrLockMinutes}.");
        }
    }

    private async Task<PanelLoginIpLockSettingsEntity> EnsureRowAsync(CancellationToken ct)
    {
        var row = await db.PanelLoginIpLockSettings.FirstOrDefaultAsync(ct);
        if (row is not null)
        {
            return row;
        }

        row = new PanelLoginIpLockSettingsEntity();
        db.PanelLoginIpLockSettings.Add(row);
        await db.SaveChangesAsync(ct);
        return row;
    }

    private static PanelLoginIpLockSettingsDto Map(PanelLoginIpLockSettingsEntity row) => new(
        row.WrongLimit,
        row.FailureWindowMinutes,
        row.LockMinutes);

    private void RequireManager()
    {
        if (context.Role is not UserRole.Manager and not UserRole.Owner)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, "forbidden", "Manager role required.");
        }
    }
}

public sealed record PanelLoginIpLockSettingsDto(int WrongLimit, int FailureWindowMinutes, int LockMinutes);

public sealed record PanelLoginIpLockSettingsUpdate(int WrongLimit, int FailureWindowMinutes, int LockMinutes);