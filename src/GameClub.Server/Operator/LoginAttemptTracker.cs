using System.Collections.Concurrent;

namespace GameClub.Server.Operator;

/// <summary>Panel operator login PIN failures; not shared with kiosk setup lock (t657u).</summary>
public sealed class LoginAttemptTracker
{
    public const int WrongLimit = 5;
    public const int LockMinutes = 15;
    public static readonly TimeSpan FailureWindow = TimeSpan.FromMinutes(5);
    public const int MaxEntries = 10_000;
    public const int MaxTrackableUsernameLength = 64;

    private sealed class Entry
    {
        public int FailureCount;
        public DateTimeOffset LastFailureAt;
        public DateTimeOffset? LockedUntilUtc;
    }

    private readonly ConcurrentDictionary<string, Entry> _byKey = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _keyGates = new(StringComparer.Ordinal);
    private readonly object _evictionGate = new();

    /// <summary>Serializes check, verify, and record for one username (D1/B1 atomicity).</summary>
    public async Task<IDisposable> EnterLoginDecisionAsync(string? username, CancellationToken ct = default)
    {
        var key = NormalizeKey(username);
        var gate = _keyGates.GetOrAdd(key, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct).ConfigureAwait(false);
        return new KeyGate(gate);
    }

    private sealed class KeyGate(SemaphoreSlim gate) : IDisposable
    {
        public void Dispose() => gate.Release();
    }

    public static string NormalizeKey(string? username) => username ?? string.Empty;

    public static bool IsTrackableKey(string? username)
    {
        var key = NormalizeKey(username);
        return key.Length <= MaxTrackableUsernameLength;
    }

    public LockState GetState(string? username, DateTimeOffset now)
    {
        if (!IsTrackableKey(username))
        {
            return new LockState(false, null, 0);
        }

        var key = NormalizeKey(username);
        if (!_byKey.TryGetValue(key, out var entry))
        {
            return new LockState(false, null, 0);
        }

        lock (entry)
        {
            ExpireLockIfNeeded(entry, now);
            var locked = IsActivelyLocked(entry, now);
            return new LockState(locked, EffectiveLockedUntil(entry, now), entry.FailureCount);
        }
    }

    /// <summary>Reservation before hash: at most <see cref="WrongLimit"/> verifies per lock cycle.</summary>
    public VerifyReservation ReservePinVerifySlot(string? username, DateTimeOffset now)
    {
        if (!IsTrackableKey(username))
        {
            return VerifyReservation.NotTrackable;
        }

        var key = NormalizeKey(username);
        if (!_byKey.TryGetValue(key, out var entry))
        {
            if (_byKey.Count >= MaxEntries && !TryEnsureCapacityForNewKey(key, now))
            {
                return VerifyReservation.NotTrackableCapacityFull;
            }

            return VerifyReservation.MayVerify;
        }

        lock (entry)
        {
            ExpireLockIfNeeded(entry, now);
            if (IsActivelyLocked(entry, now))
            {
                return VerifyReservation.AlreadyLocked;
            }

            if (entry.FailureCount >= WrongLimit)
            {
                return VerifyReservation.AlreadyLocked;
            }

            return VerifyReservation.MayVerify;
        }
    }

    public FailureResult RegisterFailure(string? username, DateTimeOffset now)
    {
        if (!IsTrackableKey(username))
        {
            return FailureResult.NotTrackedUntrackableName;
        }

        var key = NormalizeKey(username);
        if (!_byKey.ContainsKey(key) && !TryEnsureCapacityForNewKey(key, now))
        {
            return FailureResult.NotTrackedCapacityFull;
        }

        var entry = _byKey.GetOrAdd(key, _ => new Entry());
        lock (entry)
        {
            if (IsActivelyLocked(entry, now))
            {
                return FailureResult.IgnoredWhileLocked;
            }

            ExpireLockIfNeeded(entry, now);

            if (entry.LastFailureAt != default && now - entry.LastFailureAt >= FailureWindow)
            {
                entry.FailureCount = 0;
            }

            entry.FailureCount++;
            entry.LastFailureAt = now;

            if (entry.FailureCount >= WrongLimit)
            {
                entry.LockedUntilUtc = now.AddMinutes(LockMinutes);
                return FailureResult.NewlyLocked;
            }

            return FailureResult.Counted;
        }
    }

    public void RegisterSuccess(string? username, DateTimeOffset now)
    {
        if (!IsTrackableKey(username))
        {
            return;
        }

        var key = NormalizeKey(username);
        if (_byKey.TryGetValue(key, out var entry))
        {
            lock (entry)
            {
                ExpireLockIfNeeded(entry, now);
                if (IsActivelyLocked(entry, now))
                {
                    return;
                }

                entry.FailureCount = 0;
                entry.LastFailureAt = default;
                entry.LockedUntilUtc = null;
            }
        }
    }

    public void Clear(string? username)
    {
        if (!IsTrackableKey(username))
        {
            return;
        }

        var key = NormalizeKey(username);
        if (_byKey.TryGetValue(key, out var entry))
        {
            lock (entry)
            {
                entry.FailureCount = 0;
                entry.LastFailureAt = default;
                entry.LockedUntilUtc = null;
            }
        }
    }

    public static int RetryAfterSeconds(DateTimeOffset now, DateTimeOffset lockedUntilUtc)
        => Math.Max(1, (int)Math.Ceiling((lockedUntilUtc - now).TotalSeconds));

    private bool TryEnsureCapacityForNewKey(string key, DateTimeOffset now)
    {
        if (_byKey.ContainsKey(key))
        {
            return true;
        }

        lock (_evictionGate)
        {
            if (_byKey.ContainsKey(key))
            {
                return true;
            }

            while (_byKey.Count >= MaxEntries)
            {
                var oldestKey = FindOldestEvictableKey(now);
                if (oldestKey is null)
                {
                    return false;
                }

                if (!_byKey.TryRemove(oldestKey, out _))
                {
                    continue;
                }
            }

            return _byKey.Count < MaxEntries;
        }
    }

    private string? FindOldestEvictableKey(DateTimeOffset now)
    {
        string? oldestKey = null;
        DateTimeOffset oldestAt = DateTimeOffset.MaxValue;
        foreach (var (candidateKey, candidate) in _byKey)
        {
            lock (candidate)
            {
                ExpireLockIfNeeded(candidate, now);
                if (IsActivelyLocked(candidate, now))
                {
                    continue;
                }

                var at = candidate.LastFailureAt == default ? DateTimeOffset.MinValue : candidate.LastFailureAt;
                if (at < oldestAt
                    || (at == oldestAt
                        && oldestKey is not null
                        && string.CompareOrdinal(candidateKey, oldestKey) < 0)
                    || (at == oldestAt && oldestKey is null))
                {
                    oldestAt = at;
                    oldestKey = candidateKey;
                }
            }
        }

        return oldestKey;
    }

    private static DateTimeOffset? EffectiveLockedUntil(Entry entry, DateTimeOffset now)
    {
        if (entry.LockedUntilUtc is null)
        {
            return null;
        }

        return entry.LockedUntilUtc.Value <= now ? null : entry.LockedUntilUtc;
    }

    private static bool IsActivelyLocked(Entry entry, DateTimeOffset now)
        => entry.LockedUntilUtc is not null && now < entry.LockedUntilUtc.Value;

    private static void ExpireLockIfNeeded(Entry entry, DateTimeOffset now)
    {
        if (entry.LockedUntilUtc is not null && now >= entry.LockedUntilUtc.Value)
        {
            entry.LockedUntilUtc = null;
            entry.FailureCount = 0;
            entry.LastFailureAt = default;
        }
    }

    public readonly record struct LockState(bool IsLocked, DateTimeOffset? LockedUntilUtc, int FailureCount);

    public enum FailureResult
    {
        IgnoredWhileLocked,
        Counted,
        NewlyLocked,
        NotTrackedCapacityFull,
        NotTrackedUntrackableName,
    }

    public enum VerifyReservation
    {
        MayVerify,
        AlreadyLocked,
        NotTrackable,
        NotTrackableCapacityFull,
    }
}