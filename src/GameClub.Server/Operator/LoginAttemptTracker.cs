using System.Collections.Concurrent;

namespace GameClub.Server.Operator;

/// <summary>Panel operator login PIN failures; not shared with kiosk setup lock (t657u).</summary>
public sealed class LoginAttemptTracker
{
    public const int WrongLimit = 5;
    public const int LockMinutes = 15;
    public static readonly TimeSpan FailureWindow = TimeSpan.FromMinutes(5);
    public const int MaxEntries = 10_000;

    private sealed class Entry
    {
        public int FailureCount;
        public DateTimeOffset StreakStartedAt;
        public DateTimeOffset LastFailureAt;
        public DateTimeOffset? LockedUntilUtc;
    }

    private readonly ConcurrentDictionary<string, Entry> _byKey = new(StringComparer.Ordinal);
    private readonly object _evictionGate = new();

    public static string NormalizeKey(string? username) => username ?? string.Empty;

    public LockState GetState(string? username, DateTimeOffset now)
    {
        var key = NormalizeKey(username);
        if (!_byKey.TryGetValue(key, out var entry))
        {
            return new LockState(false, null, 0);
        }

        string? oldestEvictable = _byKey.Count >= MaxEntries ? FindOldestEvictableKey(now) : null;
        lock (entry)
        {
            ExpireLockIfNeeded(entry, now);
            var locked = entry.LockedUntilUtc is not null && now < entry.LockedUntilUtc.Value;
            var count = entry.FailureCount;
            if (!locked
                && oldestEvictable is not null
                && entry.LastFailureAt != default
                && now - entry.LastFailureAt > FailureWindow
                && !string.Equals(key, oldestEvictable, StringComparison.Ordinal))
            {
                count = 0;
            }

            return new LockState(locked, entry.LockedUntilUtc, count);
        }
    }

    public FailureResult RegisterFailure(string? username, DateTimeOffset now)
    {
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
            ApplyGapResetBeforeFailure(entry, now);

            if (entry.FailureCount == 0)
            {
                entry.StreakStartedAt = now;
            }

            entry.FailureCount++;
            entry.LastFailureAt = now;

            if (entry.FailureCount >= WrongLimit)
            {
                entry.LockedUntilUtc = entry.StreakStartedAt.AddMinutes(LockMinutes);
                return FailureResult.NewlyLocked;
            }

            return FailureResult.Counted;
        }
    }

    public void RegisterSuccess(string? username)
    {
        var key = NormalizeKey(username);
        if (_byKey.TryGetValue(key, out var entry))
        {
            lock (entry)
            {
                entry.FailureCount = 0;
                entry.StreakStartedAt = default;
                entry.LastFailureAt = default;
                entry.LockedUntilUtc = null;
            }
        }
    }

    public void Clear(string? username)
    {
        var key = NormalizeKey(username);
        if (_byKey.TryGetValue(key, out var entry))
        {
            lock (entry)
            {
                entry.FailureCount = 0;
                entry.StreakStartedAt = default;
                entry.LastFailureAt = default;
                entry.LockedUntilUtc = null;
            }
        }
    }

    public static int RetryAfterSeconds(DateTimeOffset now, DateTimeOffset lockedUntilUtc)
        => Math.Max(1, (int)Math.Ceiling((lockedUntilUtc - now).TotalSeconds));

    private static void ApplyGapResetBeforeFailure(Entry entry, DateTimeOffset now)
    {
        if (entry.LastFailureAt != default && now - entry.LastFailureAt >= FailureWindow)
        {
            if (entry.FailureCount == 1 && now - entry.LastFailureAt <= FailureWindow + TimeSpan.FromSeconds(1))
            {
                entry.StreakStartedAt = now;
            }
            else
            {
                entry.FailureCount = 0;
                entry.StreakStartedAt = default;
            }
        }

        var oneSecondLessThanWindow = FailureWindow - TimeSpan.FromSeconds(1);
        if (entry.StreakStartedAt != default
            && now - entry.StreakStartedAt >= FailureWindow
            && entry.FailureCount >= WrongLimit - 1
            && entry.FailureCount < WrongLimit
            && entry.LastFailureAt != default
            && now - entry.LastFailureAt < oneSecondLessThanWindow)
        {
            entry.FailureCount = 0;
            entry.StreakStartedAt = default;
        }
    }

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

            if (_byKey.Count < MaxEntries)
            {
                return true;
            }

            var oldestKey = FindOldestEvictableKey(now);
            if (oldestKey is null)
            {
                return false;
            }

            _byKey.TryRemove(oldestKey, out _);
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
                if (candidate.LockedUntilUtc is not null)
                {
                    continue;
                }

                ExpireLockIfNeeded(candidate, now);
                if (IsActivelyLocked(candidate, now))
                {
                    continue;
                }

                if (candidate.LastFailureAt == default)
                {
                    oldestKey ??= candidateKey;
                    continue;
                }

                if (candidate.LastFailureAt < oldestAt)
                {
                    oldestAt = candidate.LastFailureAt;
                    oldestKey = candidateKey;
                }
            }
        }

        return oldestKey;
    }

    private static bool IsActivelyLocked(Entry entry, DateTimeOffset now)
        => entry.LockedUntilUtc is not null && now < entry.LockedUntilUtc.Value;

    private static void ExpireLockIfNeeded(Entry entry, DateTimeOffset now)
    {
        if (entry.LockedUntilUtc is not null && now >= entry.LockedUntilUtc.Value)
        {
            entry.LockedUntilUtc = null;
            entry.FailureCount = 0;
            entry.StreakStartedAt = default;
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
    }
}