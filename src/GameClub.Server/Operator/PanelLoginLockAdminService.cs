using System.Net;
using GameClub.Server.Data.Entities;
using GameClub.Server.Services;
using GameClub.Server.Time;

namespace GameClub.Server.Operator;

public sealed class PanelLoginLockAdminService(
    LoginAttemptTracker tracker,
    PanelLoginIpLockSettingsService settings,
    AuditService audit,
    OperatorContext context,
    IClock clock)
{
    public async Task<IReadOnlyList<PanelClientIpLockRow>> ListLockedClientIpsAsync(
        IPAddress? callerRemoteIp,
        CancellationToken ct)
    {
        RequireManager();
        await settings.EnsureLoadedAsync(ct);
        var rows = tracker.ListLockedClientIps(clock.UtcNow);
        var callerKey = LoginAttemptTracker.NormalizeClientIp(callerRemoteIp);
        return rows
            .Select(r => r with
            {
                IsCurrentClient = callerKey.Length > 0
                    && string.Equals(r.ClientIp, callerKey, StringComparison.Ordinal),
            })
            .ToList();
    }

    public async Task UnlockClientIpAsync(string clientIpText, CancellationToken ct)
    {
        RequireManager();
        await settings.EnsureLoadedAsync(ct);

        if (!IPAddress.TryParse(clientIpText, out var clientIp))
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "invalid_client_ip", "Invalid client IP.");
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
    int RetryAfterSeconds,
    bool IsCurrentClient = false);
