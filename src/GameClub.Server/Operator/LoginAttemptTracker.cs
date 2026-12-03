using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace GameClub.Server.Operator;

/// <summary>Panel operator login PIN failures; not shared with kiosk setup lock (t657u).</summary>
public sealed class LoginAttemptTracker
{
    public const int WrongLimit = 5;
    public const int LockMinutes = 15;
    public static readonly TimeSpan FailureWindow = TimeSpan.FromMinutes(5);
    public const int MaxEntries = 10_000;
    public const int MaxTrackableUsernameLength = 64;

    public const int ClientIpWrongLimit = WrongLimit;
    public const int ClientIpLockMinutes = LockMinutes;
    public static readonly TimeSpan ClientIpFailureWindow = FailureWindow;
    public const int MaxClientIpEntries = MaxEntries;


    private sealed class Entry
    {
        public int FailureCount;
        public DateTimeOffset LastFailureAt;
        public DateTimeOffset? LockedUntilUtc;
    }

    private sealed class GateRef
    {
        public SemaphoreSlim Semaphore { get; } = new(1, 1);
        public int HoldCount;
    }

    private readonly ConcurrentDictionary<string, Entry> _byKey = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, GateRef> _keyGates = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Entry> _byClientIp = new(StringComparer.Ordinal);
    private readonly object _evictionGate = new();
    private readonly object _clientIpEvictionGate = new();

    /// <summary>Serializes check, verify, and record for one username (D1/B1 atomicity).</summary>
    public async Task<IDisposable> EnterLoginDecisionAsync(string? username, DateTimeOffset now, CancellationToken ct = default)
    {
        if (!IsTrackableKey(username))
        {
            throw new InvalidOperationException("Untrackable usernames must not enter the login decision gate.");
        }

        var key = TrackingKey(username);
        if (!TryEnsureCapacityForNewKey(key, now))
        {
            throw new InvalidOperationException("Tracker capacity full.");
        }

        if (!TryEnsureGateCapacity(key, now))
        {
            throw new InvalidOperationException("Tracker gate capacity full.");
        }

        var gateRef = _keyGates.GetOrAdd(key, static _ => new GateRef());
        await gateRef.Semaphore.WaitAsync(ct).ConfigureAwait(false);
        Interlocked.Increment(ref gateRef.HoldCount);
        return new KeyGate(gateRef);
    }

    private sealed class KeyGate(GateRef gateRef) : IDisposable
    {
        public void Dispose()
        {
            Interlocked.Decrement(ref gateRef.HoldCount);
            gateRef.Semaphore.Release();
        }
    }

    public static string NormalizeKey(string? username) => username ?? string.Empty;

    /// <summary>Dictionary key for per-username lock state (bounded for long names).</summary>
    public static string TrackingKey(string? username)
    {
        var key = NormalizeKey(username);
        if (key.Length <= MaxTrackableUsernameLength)
        {
            return key;
        }

        var upper = key.ToUpperInvariant();
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(upper)));
    }

    public static bool IsTrackableKey(string? username) => username is not null;

    public static string NormalizeClientIp(IPAddress? address)
        => address?.ToString() ?? string.Empty;

    public static bool IsTrackableClientIp(IPAddress? address)
    {
        if (address is null)
        {
            return false;
        }

        return !IPAddress.IsLoopback(address);
    }

    public static string FormatClientIp(IPAddress? address) => NormalizeClientIp(address);

    internal int KeyGateCountForTests => _keyGates.Count;

    internal int ClientIpEntryCountForTests => _byClientIp.Count;

    internal bool HasGateForKey(string? username)
        => _keyGates.ContainsKey(TrackingKey(username));

    public LockState GetState(string? username, DateTimeOffset now)
    {
        if (!IsTrackableKey(username))
        {
            return new LockState(false, null, 0);
        }

        var key = TrackingKey(username);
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

        var key = TrackingKey(username);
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

        var key = TrackingKey(username);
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

        var key = TrackingKey(username);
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

        var key = TrackingKey(username);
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

    public LockState GetClientIpState(IPAddress? clientIp, DateTimeOffset now)
    {
        if (!IsTrackableClientIp(clientIp))
        {
            return new LockState(false, null, 0);
        }

        var key = NormalizeClientIp(clientIp);
        if (!_byClientIp.TryGetValue(key, out var entry))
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

    public FailureResult RegisterClientIpFailure(IPAddress? clientIp, DateTimeOffset now)
    {
        if (!IsTrackableClientIp(clientIp))
        {
            return FailureResult.NotTrackedUntrackableName;
        }

        var key = NormalizeClientIp(clientIp);
        if (!_byClientIp.ContainsKey(key) && !TryEnsureClientIpCapacityForNewKey(key, now))
        {
            return FailureResult.NotTrackedCapacityFull;
        }

        var entry = _byClientIp.GetOrAdd(key, _ => new Entry());
        lock (entry)
        {
            if (IsActivelyLocked(entry, now))
            {
                return FailureResult.IgnoredWhileLocked;
            }

            ExpireLockIfNeeded(entry, now);

            if (entry.LastFailureAt != default && now - entry.LastFailureAt >= ClientIpFailureWindow)
            {
                entry.FailureCount = 0;
            }

            entry.FailureCount++;
            entry.LastFailureAt = now;

            if (entry.FailureCount >= ClientIpWrongLimit)
            {
                entry.LockedUntilUtc = now.AddMinutes(ClientIpLockMinutes);
                return FailureResult.NewlyLocked;
            }

            return FailureResult.Counted;
        }
    }

    public void RegisterClientIpSuccess(IPAddress? clientIp, DateTimeOffset now)
    {
        if (!IsTrackableClientIp(clientIp))
        {
            return;
        }

        var key = NormalizeClientIp(clientIp);
        if (_byClientIp.TryGetValue(key, out var entry))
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

    public static int RetryAfterSeconds(DateTimeOffset now, DateTimeOffset lockedUntilUtc)
        => Math.Max(1, (int)Math.Ceiling((lockedUntilUtc - now).TotalSeconds));

    private bool TryEnsureGateCapacity(string key, DateTimeOffset now)
    {
        if (_keyGates.ContainsKey(key))
        {
            return true;
        }

        lock (_evictionGate)
        {
            if (_keyGates.ContainsKey(key))
            {
                return true;
            }

            while (_keyGates.Count >= MaxEntries)
            {
                var oldestKey = FindOldestEvictableKey(now);
                if (oldestKey is null)
                {
                    return false;
                }

                if (!TryEvictEntryAndIdleGate(oldestKey, now))
                {
                    continue;
                }
            }

            return _keyGates.Count < MaxEntries;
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

            while (_byKey.Count >= MaxEntries)
            {
                var oldestKey = FindOldestEvictableKey(now);
                if (oldestKey is null)
                {
                    return false;
                }

                if (!TryEvictEntryAndIdleGate(oldestKey, now))
                {
                    continue;
                }
            }

            return _byKey.Count < MaxEntries;
        }
    }

    private bool TryEvictEntryAndIdleGate(string oldestKey, DateTimeOffset now)
    {
        if (_keyGates.TryGetValue(oldestKey, out var gateRef))
        {
            if (gateRef.HoldCount > 0 || gateRef.Semaphore.CurrentCount == 0)
            {
                return false;
            }
        }

        if (_byKey.TryGetValue(oldestKey, out var candidate))
        {
            lock (candidate)
            {
                if (IsActivelyLocked(candidate, now))
                {
                    return false;
                }
            }
        }

        var removedEntry = _byKey.TryRemove(oldestKey, out _);
        if (_keyGates.TryGetValue(oldestKey, out gateRef)
            && gateRef.HoldCount == 0
            && gateRef.Semaphore.CurrentCount >= 1)
        {
            _keyGates.TryRemove(oldestKey, out _);
        }

        return removedEntry || !_byKey.ContainsKey(oldestKey);
    }

    private string? FindOldestEvictableKey(DateTimeOffset now)
    {
        string? oldestKey = null;
        DateTimeOffset oldestAt = DateTimeOffset.MaxValue;
        foreach (var (candidateKey, candidate) in _byKey)
        {
            if (_keyGates.TryGetValue(candidateKey, out var gateRef)
                && (gateRef.HoldCount > 0 || gateRef.Semaphore.CurrentCount == 0))
            {
                continue;
            }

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

    private bool TryEnsureClientIpCapacityForNewKey(string key, DateTimeOffset now)
    {
        if (_byClientIp.ContainsKey(key))
        {
            return true;
        }

        lock (_clientIpEvictionGate)
        {
            if (_byClientIp.ContainsKey(key))
            {
                return true;
            }

            while (_byClientIp.Count >= MaxClientIpEntries)
            {
                var oldestKey = FindOldestEvictableClientIp(now);
                if (oldestKey is null)
                {
                    return false;
                }

                if (!TryEvictClientIpEntry(oldestKey, now))
                {
                    continue;
                }
            }

            return _byClientIp.Count < MaxClientIpEntries;
        }
    }

    private bool TryEvictClientIpEntry(string oldestKey, DateTimeOffset now)
    {
        if (_byClientIp.TryGetValue(oldestKey, out var candidate))
        {
            lock (candidate)
            {
                if (IsActivelyLocked(candidate, now))
                {
                    return false;
                }
            }
        }

        return _byClientIp.TryRemove(oldestKey, out _);
    }

    private string? FindOldestEvictableClientIp(DateTimeOffset now)
    {
        string? oldestKey = null;
        DateTimeOffset oldestAt = DateTimeOffset.MaxValue;
        foreach (var (candidateKey, candidate) in _byClientIp)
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