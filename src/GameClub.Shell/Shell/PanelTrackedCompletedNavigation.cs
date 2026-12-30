using System;

namespace GameClub.Shell.Shell;

/// <summary>
/// Shell-owned last completed-success panel navigation (URI + id).
/// WPF <c>Source</c> is not updated for <c>data:</c> navigations; product offline
/// predicates read this instead.
/// </summary>
internal sealed class PanelTrackedCompletedNavigation
{
    public ulong ActiveNavigationId { get; private set; }

    public string? CompletedSuccessUri { get; private set; }

    public ulong CompletedSuccessNavigationId { get; private set; }

    /// <summary>New Navigate/Reload issued — drop prior completed-success (no id match until Starting).</summary>
    public void InvalidateOnNavigateIssued()
    {
        CompletedSuccessUri = null;
        CompletedSuccessNavigationId = 0;
        ActiveNavigationId = 0;
    }

    /// <summary>Open-path NavigationStarting — become the only id that may mark completed-success.</summary>
    public void BeginNavigation(ulong navigationId)
    {
        CompletedSuccessUri = null;
        CompletedSuccessNavigationId = 0;
        ActiveNavigationId = navigationId;
    }

    /// <summary>
    /// Advance active id without clearing completed-success (N6 mutant target only — product uses
    /// <see cref="BeginNavigation"/>).
    /// </summary>
    public void AdvanceActiveNavigationKeepingCompleted(ulong navigationId)
    {
        ActiveNavigationId = navigationId;
    }

    public void SetCompletedSuccess(ulong navigationId, string startUri)
    {
        CompletedSuccessUri = startUri ?? "";
        CompletedSuccessNavigationId = navigationId;
    }
}
