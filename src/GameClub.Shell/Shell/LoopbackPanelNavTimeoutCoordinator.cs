using System;
using System.Collections.Generic;

namespace GameClub.Shell.Shell;

/// <summary>
/// Pure coordinator for loopback panel-navigation deadline arm / survivor re-arm / confirm / per-nav consumed /
/// closed. Linked into <c>GameClub.Shell.Tests</c> on net10.0; MainWindow only delegates.
/// </summary>
internal sealed class LoopbackPanelNavTimeoutCoordinator
{
    private readonly IMonotonicClock _clock;
    private readonly PanelNavigationPendingRegistry _registry;
    private readonly Func<string, bool> _isLoopbackPanelTarget;
    private readonly Action<ulong, TimeSpan, bool> _onTimedOutFailure;
    private readonly Action<string, string> _log;
    private readonly HashSet<ulong> _timedOutIds = new();
    private readonly LoopbackPanelNavTimeoutTimer _timer;
    private bool _closed;

    public LoopbackPanelNavTimeoutCoordinator(
        IMonotonicClock clock,
        PanelNavigationPendingRegistry registry,
        IPanelNavTimeoutScheduler scheduler,
        Func<string, bool> isLoopbackPanelTarget,
        Action<ulong, TimeSpan, bool> onTimedOutFailure,
        Action<string, string> log)
    {
        _clock = clock;
        _registry = registry;
        _isLoopbackPanelTarget = isLoopbackPanelTarget;
        _onTimedOutFailure = onTimedOutFailure;
        _log = log;
        _timer = new LoopbackPanelNavTimeoutTimer(
            scheduler,
            () => _clock.GetTimestamp(),
            () => _closed,
            id => _timedOutIds.Contains(id),
            now => TryConfirmDue(now, fromTimer: true),
            (long now, out TimeSpan age, out ulong navigationId) =>
                _registry.TryGetOldestPendingLoopbackPanelNavigation(
                    _isLoopbackPanelTarget,
                    _clock,
                    now,
                    out age,
                    out navigationId),
            log);
    }

    public bool IsArmed => _timer.IsArmed;

    public bool WasTimedOut(ulong navigationId) => _timedOutIds.Contains(navigationId);

    public void ClearTimedOutIds() => _timedOutIds.Clear();

    /// <summary>Record any panel navigation start with a monotonic timestamp (deadline math only).</summary>
    public void RecordNavigationStarting(ulong navigationId, string uri) =>
        _registry.RecordNavigationStarting(navigationId, uri, _clock.GetTimestamp());

    /// <summary>Arm for a loopback NavigationStarting. Non-loopback / closed are no-ops for the timer.</summary>
    public void OnLoopbackNavigationStarting(ulong navigationId, string uri)
    {
        if (_closed)
        {
            return;
        }

        if (!_isLoopbackPanelTarget(uri))
        {
            return;
        }

        ArmForOldestPending(rearm: false);
    }

    /// <summary>
    /// After a tracked loopback completion removed the id from the registry: re-arm remaining of the oldest
    /// survivor, or cancel when none remain.
    /// </summary>
    public void OnTrackedLoopbackCompleted(ulong navigationId, string startUri)
    {
        if (_closed)
        {
            return;
        }

        if (!_isLoopbackPanelTarget(startUri))
        {
            return;
        }

        ArmForOldestPending(rearm: true);
    }

    /// <summary>Late/orphan completion: must not cancel or re-arm the live timer.</summary>
    public void OnOrphanCompletion(ulong navigationId)
    {
        // Intentionally no timer operations (AC-6).
    }

    public bool TryConfirmDue(bool fromTimer) => TryConfirmDue(_clock.GetTimestamp(), fromTimer);

    public bool TryGetOldestPendingLoopback(out TimeSpan age, out ulong navigationId) =>
        _registry.TryGetOldestPendingLoopbackPanelNavigation(
            _isLoopbackPanelTarget,
            _clock,
            _clock.GetTimestamp(),
            out age,
            out navigationId);

    public void MarkClosed()
    {
        _closed = true;
        _timer.Cancel("closed");
    }

    public void Cancel(string reason = "cancel") => _timer.Cancel(reason);

    private bool TryConfirmDue(long nowTimestamp, bool fromTimer)
    {
        if (_closed)
        {
            return false;
        }

        var deadline = PendingLoopbackPanelNavigationTimeoutPolicy.Deadline;
        if (!_registry.TryGetOldestPendingLoopbackPanelNavigation(
                _isLoopbackPanelTarget,
                _clock,
                nowTimestamp,
                out var age,
                out var navigationId))
        {
            return false;
        }

        if (!PendingLoopbackPanelNavigationExpiryPolicy.HasReachedDeadline(age, deadline))
        {
            return false;
        }

        if (!_timedOutIds.Add(navigationId))
        {
            _registry.TryRemovePendingLoopbackNavigation(navigationId);
            _log(
                "panel-nav-timeout-skip",
                $"reason=already-confirmed pendingId={navigationId}");
            return fromTimer;
        }

        _registry.TryRemovePendingLoopbackNavigation(navigationId);
        _onTimedOutFailure(navigationId, age, fromTimer);
        AfterConfirmIfSurvivors();
        return true;
    }

    private void AfterConfirmIfSurvivors() => ArmForOldestPending(rearm: true);

    private void ArmForOldestPending(bool rearm)
    {
        if (_closed)
        {
            return;
        }

        var now = _clock.GetTimestamp();
        if (!_registry.TryGetOldestPendingLoopbackPanelNavigation(
                _isLoopbackPanelTarget,
                _clock,
                now,
                out var age,
                out var navigationId))
        {
            _timer.Cancel(rearm ? "no-pending" : "cancel");
            return;
        }

        var remaining = LoopbackPanelNavTimeoutTimer.RemainingUntilDeadline(
            age,
            PendingLoopbackPanelNavigationTimeoutPolicy.Deadline);
        if (!rearm && age == TimeSpan.Zero)
        {
            _timer.Arm(navigationId);
            return;
        }

        _timer.ArmDue(navigationId, remaining, rearm: true);
    }
}
