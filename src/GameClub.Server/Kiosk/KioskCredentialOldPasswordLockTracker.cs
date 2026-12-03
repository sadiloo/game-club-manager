using System.Collections.Concurrent;
using GameClub.Server.Services;
using Microsoft.AspNetCore.Http;

namespace GameClub.Server.Kiosk;

/// <summary>
/// Temporary lock after repeated wrong kiosk old-password attempts, keyed by credential role (not caller).
/// Constants match panel-login lock defaults (<c>WrongLimit</c> 5 / <c>LockMinutes</c> 15 — see Shell
/// <c>KioskPasswordStrings.ErrLocked</c> for product copy; panel lock tracker uses the same shape in topic C).
/// </summary>
public sealed class KioskCredentialOldPasswordLockTracker
{
    public const int WrongLimit = 5;
    public const int LockMinutes = 15;
    public const int MaxEntries = 256;

    internal const string LockedMessagePersian =
        "به‌خاطر ۵ رمز فعلی اشتباه، تا ۱۵ دقیقه تغییر این رمز کیوسک قفل است.";

    private sealed class RoleState
    {
        public int WrongCount;
        public DateTime? LockedUntilUtc;
        public DateTime LastFailureUtc;
    }

    private readonly ConcurrentDictionary<string, RoleState> _byRole = new(StringComparer.Ordinal);

    public void ThrowIfLocked(string normalizedRole, DateTime utcNow)
    {
        if (!IsLocked(normalizedRole, utcNow, out var until) || until is null)
        {
            return;
        }

        var seconds = KioskSetupLockTracker.RetryAfterSeconds(utcNow, until.Value);
        throw new ApiException(
            StatusCodes.Status429TooManyRequests,
            "kiosk_old_password_locked",
            LockedMessagePersian)
        {
            Extras = new Dictionary<string, object> { ["retryAfterSeconds"] = seconds },
        };
    }

    public bool IsLocked(string normalizedRole, DateTime utcNow, out DateTime? lockedUntilUtc)
    {
        if (!_byRole.TryGetValue(normalizedRole, out var state))
        {
            lockedUntilUtc = null;
            return false;
        }

        lockedUntilUtc = state.LockedUntilUtc;
        if (lockedUntilUtc is null)
        {
            return false;
        }

        if (utcNow >= lockedUntilUtc.Value)
        {
            state.LockedUntilUtc = null;
            state.WrongCount = 0;
            lockedUntilUtc = null;
            return false;
        }

        return true;
    }

  /// <summary>Registers a wrong old-password attempt; returns true when this attempt crossed into lock (5th failure).</summary>
    public bool RegisterWrongOld(string normalizedRole, DateTime utcNow)
    {
        EnsureRoleSlot(normalizedRole, utcNow);
        var state = _byRole[normalizedRole];
        if (state.LockedUntilUtc is not null && utcNow < state.LockedUntilUtc.Value)
        {
            return true;
        }

        state.WrongCount++;
        state.LastFailureUtc = utcNow;
        if (state.WrongCount >= WrongLimit)
        {
            state.LockedUntilUtc = utcNow.AddMinutes(LockMinutes);
            return true;
        }

        return false;
    }

    public void RegisterSuccess(string normalizedRole)
    {
        if (_byRole.TryGetValue(normalizedRole, out var state))
        {
            state.WrongCount = 0;
            state.LockedUntilUtc = null;
        }
    }

    /// <summary>Clears all in-memory state (test harness and process singleton hygiene).</summary>
    public void ResetAll()
    {
        _byRole.Clear();
    }

    public int EntryCount => _byRole.Count;

    private void EnsureRoleSlot(string normalizedRole, DateTime utcNow)
    {
        if (_byRole.ContainsKey(normalizedRole))
        {
            return;
        }

        if (_byRole.Count >= MaxEntries)
        {
            EvictOldestNonLocked();
        }

        _ = _byRole.GetOrAdd(normalizedRole, _ => new RoleState { LastFailureUtc = utcNow });
    }

    private void EvictOldestNonLocked()
    {
        string? evictKey = null;
        DateTime? oldest = null;
        foreach (var (key, state) in _byRole)
        {
            if (state.LockedUntilUtc is not null)
            {
                continue;
            }

            if (oldest is null || state.LastFailureUtc < oldest)
            {
                oldest = state.LastFailureUtc;
                evictKey = key;
            }
        }

        if (evictKey is not null)
        {
            _byRole.TryRemove(evictKey, out _);
        }
    }
}