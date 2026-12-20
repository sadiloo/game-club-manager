using System;
using System.Collections.Generic;

namespace GameClub.Shell.Shell;

internal sealed class PanelNavigationPendingRegistry
{
    private readonly Dictionary<ulong, (string Uri, long StartedTimestamp)> _pendingStartUris = new();

    public int PendingCount => _pendingStartUris.Count;

    public void RecordNavigationStarting(ulong navigationId, string uri, long startedTimestamp)
    {
        _pendingStartUris[navigationId] = (uri, startedTimestamp);
    }

    public bool TryTakeNavigationCompleted(ulong navigationId, out string startUri)
    {
        if (_pendingStartUris.TryGetValue(navigationId, out var entry))
        {
            _pendingStartUris.Remove(navigationId);
            startUri = entry.Uri;
            return true;
        }

        startUri = "";
        return false;
    }

    public bool TryGetOldestPendingLoopbackPanelNavigation(
        Func<string, bool> isLoopbackPanelTarget,
        IMonotonicClock clock,
        long nowTimestamp,
        out TimeSpan age,
        out ulong navigationId)
    {
        age = TimeSpan.Zero;
        navigationId = 0;
        var found = false;
        long oldestStart = long.MaxValue;
        foreach (var pending in _pendingStartUris)
        {
            var uri = pending.Value.Uri;
            var startedTimestamp = pending.Value.StartedTimestamp;
            if (!isLoopbackPanelTarget(uri))
            {
                continue;
            }

            if (startedTimestamp < oldestStart)
            {
                oldestStart = startedTimestamp;
                navigationId = pending.Key;
                found = true;
            }
        }

        if (!found)
        {
            return false;
        }

        age = clock.GetElapsed(oldestStart, nowTimestamp);
        return true;
    }

    public bool TryRemovePendingLoopbackNavigation(ulong navigationId)
    {
        return _pendingStartUris.Remove(navigationId);
    }
}
