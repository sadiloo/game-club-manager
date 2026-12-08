using System.Collections.Concurrent;
using System.Net;
namespace GameClub.Server.Operator;

/// <summary>Panel operator login PIN failures; not shared with kiosk setup lock (t657u).</summary>
public sealed class LoginAttemptTracker
{
    private readonly PanelLoginClientIpPolicyState _clientIpPolicy;

    public LoginAttemptTracker(PanelLoginClientIpPolicyState clientIpPolicy)
    {
        _clientIpPolicy = clientIpPolicy;
    }

    public const int WrongLimit = PanelLoginLockPolicy.AccountWrongLimit;
    public const int LockMinutes = PanelLoginLockPolicy.AccountLockMinutes;
    public static readonly TimeSpan FailureWindow = PanelLoginLockPolicy.AccountFailureWindow;
    public const int MaxEntries = PanelLoginLockPolicy.MaxTrackerEntries;
    public const int MaxTrackableUsernameLength = 64;

    public const int ClientIpWrongLimit = PanelLoginLockPolicy.ClientIpWrongLimit;
    public const int ClientIpLockMinutes = PanelLoginLockPolicy.ClientIpLockMinutes;
    public static readonly TimeSpan ClientIpFailureWindow = PanelLoginLockPolicy.ClientIpFailureWindow;
    public const int MaxClientIpEntries = PanelLoginLockPolicy.MaxTrackerEntries;


    private sealed class Entry
    {
        public int FailureCount;
        public DateTimeOffset LastFailureAt;
        public DateTimeOffset? LockedUntilUtc;
        /// <summary>Per-IP sliding window timestamps; unused for username gap entries.</summary>
        public List<DateTimeOffset>? FailureTimes;
    }

    private sealed class GateRef
    {
        public SemaphoreSlim Semaphore { get; } = new(1, 1);
        public int HoldCount;
    }

    private readonly ConcurrentDictionary<string, Entry> _byKey = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, GateRef> _keyGates = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Entry> _byClientIp = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, GateRef> _clientIpGates = new(StringComparer.Ordinal);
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
        EnsureUsernameMapCapacity(key, now);
        EnsureUsernameGateCapacity(key, now);

        var gateRef = _keyGates.GetOrAdd(key, static _ => new GateRef());
        try
        {
            await gateRef.Semaphore.WaitAsync(ct).ConfigureAwait(false);
        }
        catch
        {
            TryRemoveIdleUsernameGate(key);
            throw;
        }

        Interlocked.Increment(ref gateRef.HoldCount);
        return new KeyGate(this, key, gateRef);
    }

    /// <summary>Serializes check, verify, and record for one client IP (D3/IP atomicity).</summary>
    public async Task<IDisposable> EnterClientIpDecisionAsync(IPAddress? clientIp, DateTimeOffset now, CancellationToken ct = default)
    {
        if (!IsTrackableClientIp(clientIp))
        {
            return NullGate.Instance;
        }

        var key = NormalizeClientIp(clientIp);
        EnsureClientIpMapCapacity(key, now);
        EnsureClientIpGateCapacity(key, now);

        var gateRef = _clientIpGates.GetOrAdd(key, static _ => new GateRef());
        try
        {
            await gateRef.Semaphore.WaitAsync(ct).ConfigureAwait(false);
        }
        catch
        {
            TryRemoveIdleClientIpGate(key);
            throw;
        }

        Interlocked.Increment(ref gateRef.HoldCount);
        return new ClientIpGate(this, key, gateRef);
    }

    private sealed class NullGate : IDisposable
    {
        public static readonly NullGate Instance = new();
        public void Dispose() { }
    }

    private sealed class KeyGate(LoginAttemptTracker tracker, string key, GateRef gateRef) : IDisposable
    {
        public void Dispose()
        {
            Interlocked.Decrement(ref gateRef.HoldCount);
            gateRef.Semaphore.Release();
            tracker.TryRemoveIdleUsernameGate(key);
        }
    }

    private sealed class ClientIpGate(LoginAttemptTracker tracker, string key, GateRef gateRef) : IDisposable
    {
        public void Dispose()
        {
            Interlocked.Decrement(ref gateRef.HoldCount);
            gateRef.Semaphore.Release();
            tracker.TryRemoveIdleClientIpGate(key);
        }
    }

    public static string NormalizeKey(string? username) => OperatorLoginUsername.NormalizeForLoginLookup(username);

    /// <summary>Dictionary key for per-username lock state (SHA-256 hex, uniform for all names).</summary>
    public static string TrackingKey(string? username) => OperatorLoginUsername.FailureTrackerKey(username);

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
            EnsureUsernameMapCapacity(key, now);
            if (_byKey.Count >= MaxEntries && !_byKey.ContainsKey(key))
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
        if (!_byKey.ContainsKey(key))
        {
            EnsureUsernameMapCapacity(key, now);
            if (_byKey.Count >= MaxEntries && !_byKey.ContainsKey(key))
            {
                return FailureResult.NotTrackedCapacityFull;
            }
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
        if (!_byClientIp.ContainsKey(key))
        {
            EnsureClientIpMapCapacity(key, now);
            if (_byClientIp.Count >= MaxClientIpEntries && !_byClientIp.ContainsKey(key))
            {
                return FailureResult.NotTrackedCapacityFull;
            }
        }

        var entry = _byClientIp.GetOrAdd(key, _ => new Entry { FailureTimes = new List<DateTimeOffset>() });
        lock (entry)
        {
            if (IsActivelyLocked(entry, now))
            {
                return FailureResult.IgnoredWhileLocked;
            }

            ExpireLockIfNeeded(entry, now);

            var policy = _clientIpPolicy.Current;
            entry.FailureTimes ??= new List<DateTimeOffset>();
            TrimClientIpFailureTimes(entry, now, policy);

            entry.FailureTimes.Add(now);
            entry.FailureCount = entry.FailureTimes.Count;
            entry.LastFailureAt = entry.FailureTimes[entry.FailureTimes.Count - 1];
            for (var i = 0; i < entry.FailureTimes.Count; i++)
            {
                if (entry.FailureTimes[i] > entry.LastFailureAt)
                {
                    entry.LastFailureAt = entry.FailureTimes[i];
                }
            }

            if (entry.FailureCount >= policy.WrongLimit)
            {
                entry.LockedUntilUtc = now.Add(policy.LockDuration);
                entry.FailureCount = policy.WrongLimit;
                entry.FailureTimes.Clear();
                return FailureResult.NewlyLocked;
            }

            // Bound memory: at most WrongLimit-1 timestamps while unlocked.
            var maxKeep = Math.Max(0, policy.WrongLimit - 1);
            if (entry.FailureTimes.Count > maxKeep)
            {
                entry.FailureTimes.RemoveRange(0, entry.FailureTimes.Count - maxKeep);
                entry.FailureCount = entry.FailureTimes.Count;
            }

            return FailureResult.Counted;
        }
    }

    private static void TrimClientIpFailureTimes(Entry entry, DateTimeOffset now, PanelLoginClientIpThresholds policy)
    {
        if (entry.FailureTimes is null || entry.FailureTimes.Count == 0)
        {
            entry.FailureCount = 0;
            return;
        }

        var window = policy.FailureWindow;
        var kept = 0;
        for (var i = 0; i < entry.FailureTimes.Count; i++)
        {
            // Age exactly equal to the window no longer counts (Clarification 11).
            if (now - entry.FailureTimes[i] >= window)
            {
                continue;
            }

            entry.FailureTimes[kept++] = entry.FailureTimes[i];
        }

        if (kept < entry.FailureTimes.Count)
        {
            entry.FailureTimes.RemoveRange(kept, entry.FailureTimes.Count - kept);
        }

        var maxKeep = Math.Max(0, policy.WrongLimit - 1);
        if (entry.FailureTimes.Count > maxKeep)
        {
            entry.FailureTimes.RemoveRange(0, entry.FailureTimes.Count - maxKeep);
        }

        entry.FailureCount = entry.FailureTimes.Count;
        if (entry.FailureTimes.Count == 0)
        {
            entry.LastFailureAt = default;
        }
    }

    public IReadOnlyList<PanelClientIpLockRow> ListLockedClientIps(DateTimeOffset now)
    {
        var rows = new List<PanelClientIpLockRow>();
        foreach (var (key, entry) in _byClientIp)
        {
            lock (entry)
            {
                ExpireLockIfNeeded(entry, now);
                if (!IsActivelyLocked(entry, now))
                {
                    continue;
                }

                var until = EffectiveLockedUntil(entry, now);
                if (until is null)
                {
                    continue;
                }

                var retryAfter = Math.Max(1, (int)Math.Ceiling((until.Value - now).TotalSeconds));
                rows.Add(new PanelClientIpLockRow(
                    key,
                    entry.FailureCount,
                    until.Value.UtcDateTime.ToString("O"),
                    retryAfter));
            }
        }

        return rows.OrderBy(r => r.ClientIp, StringComparer.Ordinal).ToList();
    }

    public void ClearClientIp(IPAddress? clientIp, DateTimeOffset now)
    {
        if (!IsTrackableClientIp(clientIp))
        {
            return;
        }

        var key = NormalizeClientIp(clientIp);
        if (!_byClientIp.TryGetValue(key, out var entry))
        {
            return;
        }

        lock (entry)
        {
            ExpireLockIfNeeded(entry, now);
            _byClientIp.TryRemove(key, out _);
        }

        TryRemoveIdleClientIpGate(key);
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

    private void EnsureUsernameMapCapacity(string key, DateTimeOffset now)
    {
        if (_byKey.ContainsKey(key))
        {
            return;
        }

        lock (_evictionGate)
        {
            var guard = 0;
            while (_byKey.Count >= MaxEntries && !_byKey.ContainsKey(key))
            {
                if (guard++ > MaxEntries + 50)
                {
                    break;
                }

                if (TryEvictIdleUsernameGateOnly(now) || TryEvictOldestUsernameEntry(now))
                {
                    continue;
                }

                break;
            }
        }
    }

    private void EnsureUsernameGateCapacity(string key, DateTimeOffset now)
    {
        if (_keyGates.ContainsKey(key))
        {
            return;
        }

        lock (_evictionGate)
        {
            var guard = 0;
            while (_keyGates.Count >= MaxEntries && !_keyGates.ContainsKey(key))
            {
                if (guard++ > MaxEntries + 50)
                {
                    break;
                }

                if (TryEvictIdleUsernameGateOnly(now) || TryEvictOldestUsernameEntry(now))
                {
                    continue;
                }

                break;
            }
        }
    }

    private bool TryEvictOldestUsernameEntry(DateTimeOffset now)
    {
        var oldestKey = FindOldestEvictableKey(now);
        return oldestKey is not null && TryEvictEntryAndIdleGate(oldestKey, now);
    }

    private bool TryEvictIdleUsernameGateOnly(DateTimeOffset now)
    {
        foreach (var (candidateKey, gateRef) in _keyGates)
        {
            if (gateRef.HoldCount > 0 || gateRef.Semaphore.CurrentCount == 0)
            {
                continue;
            }

            if (_byKey.TryGetValue(candidateKey, out var entry))
            {
                lock (entry)
                {
                    ExpireLockIfNeeded(entry, now);
                    if (IsActivelyLocked(entry, now))
                    {
                        continue;
                    }
                }
            }

            if (!_byKey.ContainsKey(candidateKey))
            {
                return _keyGates.TryRemove(candidateKey, out _);
            }
        }

        return false;
    }

    internal void TryRemoveIdleUsernameGate(string key)
    {
        if (_keyGates.TryGetValue(key, out var gateRef)
            && gateRef.HoldCount <= 0
            && gateRef.Semaphore.CurrentCount >= 1
            && !_byKey.ContainsKey(key))
        {
            _keyGates.TryRemove(key, out _);
        }
    }

    private void EnsureClientIpMapCapacity(string key, DateTimeOffset now)
    {
        if (_byClientIp.ContainsKey(key))
        {
            return;
        }

        lock (_clientIpEvictionGate)
        {
            var guard = 0;
            while (_byClientIp.Count >= MaxClientIpEntries && !_byClientIp.ContainsKey(key))
            {
                if (guard++ > MaxClientIpEntries + 50)
                {
                    break;
                }

                if (TryEvictIdleClientIpGateOnly(now) || TryEvictOldestClientIpEntry(now))
                {
                    continue;
                }

                break;
            }
        }
    }

    private void EnsureClientIpGateCapacity(string key, DateTimeOffset now)
    {
        if (_clientIpGates.ContainsKey(key))
        {
            return;
        }

        lock (_clientIpEvictionGate)
        {
            var guard = 0;
            while (_clientIpGates.Count >= MaxClientIpEntries && !_clientIpGates.ContainsKey(key))
            {
                if (guard++ > MaxClientIpEntries + 50)
                {
                    break;
                }

                if (TryEvictIdleClientIpGateOnly(now) || TryEvictOldestClientIpEntry(now))
                {
                    continue;
                }

                break;
            }
        }
    }

    private bool TryEvictOldestClientIpEntry(DateTimeOffset now)
    {
        var oldestKey = FindOldestEvictableClientIp(now);
        return oldestKey is not null && TryEvictClientIpEntry(oldestKey, now);
    }

    private bool TryEvictIdleClientIpGateOnly(DateTimeOffset now)
    {
        foreach (var (candidateKey, gateRef) in _clientIpGates)
        {
            if (gateRef.HoldCount > 0 || gateRef.Semaphore.CurrentCount == 0)
            {
                continue;
            }

            if (_byClientIp.TryGetValue(candidateKey, out var entry))
            {
                lock (entry)
                {
                    ExpireLockIfNeeded(entry, now);
                    if (IsActivelyLocked(entry, now))
                    {
                        continue;
                    }
                }
            }

            if (!_byClientIp.ContainsKey(candidateKey))
            {
                return _clientIpGates.TryRemove(candidateKey, out _);
            }
        }

        return false;
    }

    private void TryRemoveIdleClientIpGate(string key)
    {
        if (_clientIpGates.TryGetValue(key, out var gateRef)
            && gateRef.HoldCount <= 0
            && gateRef.Semaphore.CurrentCount >= 1
            && !_byClientIp.ContainsKey(key))
        {
            _clientIpGates.TryRemove(key, out _);
        }
    }

    internal int ClientIpGateCountForTests => _clientIpGates.Count;

    internal void ClearAllForTests()
    {
        _byKey.Clear();
        _keyGates.Clear();
        _byClientIp.Clear();
        _clientIpGates.Clear();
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

        var removed = _byClientIp.TryRemove(oldestKey, out _);
        if (removed)
        {
            TryRemoveIdleClientIpGate(oldestKey);
        }

        return removed;
    }

    private string? FindOldestEvictableClientIp(DateTimeOffset now)
    {
        string? oldestKey = null;
        DateTimeOffset oldestAt = DateTimeOffset.MaxValue;
        foreach (var (candidateKey, candidate) in _byClientIp)
        {
            if (_clientIpGates.TryGetValue(candidateKey, out var gateRef)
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
            entry.FailureTimes?.Clear();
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
