using System.Net;
using GameClub.Server.Data.Entities;
using GameClub.Server.Services;
using GameClub.Server.Time;
using Microsoft.AspNetCore.Http;

namespace GameClub.Server.Operator;

public sealed class PanelLoginLockAdminService(
    LoginAttemptTracker tracker,
    PanelLoginIpLockSettingsService settings,
    AuditService audit,
    OperatorContext context,
    IClock clock,
    IHttpContextAccessor httpContextAccessor)
{
    public async Task<IReadOnlyList<PanelClientIpLockRow>> ListLockedClientIpsAsync(CancellationToken ct)
    {
        RequireManager();
        await settings.EnsureLoadedAsync(ct);
        return tracker.ListLockedClientIps(clock.UtcNow);
    }

    public async Task UnlockClientIpAsync(string clientIpText, CancellationToken ct)
    {
        RequireManager();
        await settings.EnsureLoadedAsync(ct);

        if (!IPAddress.TryParse(clientIpText, out var clientIp))
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "invalid_client_ip", "Invalid client IP.");
        }

        var callerIp = httpContextAccessor.HttpContext?.Connection.RemoteIpAddress;
        if (callerIp is not null
            && LoginAttemptTracker.IsTrackableClientIp(callerIp)
            && LoginAttemptTracker.NormalizeClientIp(callerIp)
                == LoginAttemptTracker.NormalizeClientIp(clientIp))
        {
            throw new ApiException(
                StatusCodes.Status403Forbidden,
                "self_ip_unlock_forbidden",
                "Cannot unlock the client IP you are connecting from.");
        }

        var now = clock.UtcNow;
        var before = tracker.GetClientIpState(clientIp, now);

        if (before.IsLocked)
        {
            await audit.AppendAsync(
                "panel_login_ip_lock.client_ip_unlocked",
                new
                {
                    actorUserId = context.UserId,
                    clientIp = LoginAttemptTracker.FormatClientIp(clientIp),
                },
                ct);
        }
        else
        {
            await audit.AppendAsync(
                "panel_login_ip_lock.client_ip_unlock_noop",
                new
                {
                    actorUserId = context.UserId,
                    clientIp = LoginAttemptTracker.FormatClientIp(clientIp),
                },
                ct);
        }

        tracker.ClearClientIp(clientIp, now);
    }

    public Task<PanelLoginIpLockSettingsDto> GetIpLockSettingsAsync(CancellationToken ct)
    {
        RequireManager();
        return settings.GetAsync(ct);
    }

    public Task<PanelLoginIpLockSettingsDto> UpdateIpLockSettingsAsync(
        PanelLoginIpLockSettingsUpdate update,
        CancellationToken ct)
        => settings.UpdateAsync(update, ct);

    private void RequireManager()
    {
        if (context.Role is not UserRole.Manager and not UserRole.Owner)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, "forbidden", "Manager role required.");
        }
    }
}

public sealed record PanelClientIpLockRow(
    string ClientIp,
    int FailureCount,
    string LockedUntilUtc,
    int RetryAfterSeconds);