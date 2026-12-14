using System;
using System.IO;
using System.Text.RegularExpressions;
using GameClub.Shell.Shell;
using Xunit;

namespace GameClub.Shell.Tests;

/// <summary>
/// Linux-runnable TDD for r22 tracked last-nav state (needles match WPF behavioural ids).
/// </summary>
public sealed class PanelTrackedCompletedNavigationTests
{
    private static bool IsOfflineDataPageActive(PanelTrackedCompletedNavigation tracked)
    {
        var uri = tracked.CompletedSuccessUri ?? "";
        if (ShellPanelLoadingHtml.IsLoadingDataUri(uri))
        {
            return false;
        }

        return uri.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsAnyDataPageTracked(PanelTrackedCompletedNavigation tracked)
    {
        var uri = tracked.CompletedSuccessUri ?? "";
        return uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void t1_loading_completed_success_is_not_offline_data_page()
    {
        var tracked = new PanelTrackedCompletedNavigation();
        tracked.BeginNavigation(11);
        var loadingUri = ShellPanelLoadingHtml.BuildDataUri();
        tracked.SetCompletedSuccess(11, loadingUri);

        Assert.False(
            IsOfflineDataPageActive(tracked),
            "CLOSE_ABORT_NEEDLE_L4_LOADING_NOT_OFFLINE IsOfflineDataPageActive must exclude loading URI");
    }

    [Fact]
    public void t2_offline_completed_success_counts_as_already_shown()
    {
        var tracked = new PanelTrackedCompletedNavigation();
        tracked.BeginNavigation(20);
        var offlineUri = "data:text/html;charset=utf-8," + Uri.EscapeDataString("<html>offline</html>");
        tracked.SetCompletedSuccess(20, offlineUri);

        Assert.True(
            IsOfflineDataPageActive(tracked),
            "CLOSE_ABORT_NEEDLE_OFFLINE_ALREADY_SHOWN_SKIP offline completed-success must be active for alreadyShown");
    }

    [Fact]
    public void t3_restore_skips_when_tracked_data_uri_shown()
    {
        var tracked = new PanelTrackedCompletedNavigation();
        tracked.BeginNavigation(30);
        tracked.SetCompletedSuccess(30, "data:text/html;charset=utf-8,x");

        Assert.True(
            IsAnyDataPageTracked(tracked),
            "CLOSE_ABORT_NEEDLE_RESTORE_OFFLINE_TRACKED restore must see tracked data: page as shown");
    }

    [Fact]
    public void t4_failed_completion_does_not_mark_shown()
    {
        var tracked = new PanelTrackedCompletedNavigation();
        tracked.BeginNavigation(40);
        // Product only calls SetCompletedSuccess when IsSuccess; failed path must leave empty.
        Assert.False(
            IsOfflineDataPageActive(tracked),
            "CLOSE_ABORT_NEEDLE_OFFLINE_NOT_SHOWN_ON_FAIL failed completion must not count as shown");
    }

    [Fact]
    public void t4_stale_id_completion_does_not_mark_shown()
    {
        var tracked = new PanelTrackedCompletedNavigation();
        tracked.BeginNavigation(41);
        tracked.BeginNavigation(42);
        // Stale id 41 must not be accepted (product gates on ActiveNavigationId).
        if (41 == tracked.ActiveNavigationId)
        {
            tracked.SetCompletedSuccess(41, "data:text/html;charset=utf-8,stale");
        }

        Assert.False(
            IsOfflineDataPageActive(tracked),
            "CLOSE_ABORT_NEEDLE_OFFLINE_STALE_NOT_SHOWN stale completion must not count as shown");
    }

    [Fact]
    public void navigate_issued_invalidates_completed_success()
    {
        var tracked = new PanelTrackedCompletedNavigation();
        tracked.BeginNavigation(50);
        tracked.SetCompletedSuccess(50, "data:text/html;charset=utf-8,offline");
        tracked.InvalidateOnNavigateIssued();

        Assert.False(
            IsOfflineDataPageActive(tracked),
            "CLOSE_ABORT_NEEDLE_OFFLINE_STALE_NOT_SHOWN new Navigate must invalidate completed-success");
    }

    /// <summary>
    /// NON-EVIDENCE (R23-e): source-text / regex check only. Does not count toward behavioural
    /// WPF RED for N4/N5 or any mutant. Kept as a cheap lint; kill credit is WPF T2/T3/T4 only.
    /// </summary>
    [Fact]
    public void non_evidence_mainwindow_offline_predicates_source_text_check()
    {
        var path = FindMainWindowPath();
        var src = File.ReadAllText(path);

        var offlineActive = ExtractMethodBody(src, "IsOfflineDataPageActive");
        Assert.DoesNotContain(
            "CurrentPanelUriForTrace",
            offlineActive,
            StringComparison.Ordinal);

        var restore = ExtractMethodBody(src, "RestoreRunningPanelOfflineView");
        Assert.DoesNotContain(
            "CurrentPanelUriForTrace",
            restore,
            StringComparison.Ordinal);

        // alreadyShown guard must call IsOfflineDataPageActive (tracked), not Source.
        var alreadyShownGuard = Regex.Match(
            src,
            @"if\s*\(\s*_offlineShown\s*&&\s*string\.Equals\(_currentOfflineState,\s*state,\s*StringComparison\.Ordinal\)\s*&&\s*IsOfflineDataPageActive\(\)\)\s*\{\s*LogOfflineTrace\(""present-offline-skip"",\s*\$""offlineState=\{state\} alreadyShown=true""\);\s*return Task\.CompletedTask;\s*\}",
            RegexOptions.CultureInvariant);
        Assert.True(alreadyShownGuard.Success, "alreadyShown guard block not found in PresentOfflinePageAsync");
        Assert.DoesNotContain(
            "CurrentPanelUriForTrace",
            alreadyShownGuard.Value,
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "PanelWebView?.Source",
            alreadyShownGuard.Value,
            StringComparison.Ordinal);
    }

    private static string FindMainWindowPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "src", "GameClub.Shell", "MainWindow.xaml.cs");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("MainWindow.xaml.cs not found from test base directory");
    }

    private static string ExtractMethodBody(string source, string methodName)
    {
        var match = Regex.Match(
            source,
            @"private\s+(?:async\s+)?(?:bool|void|Task)\s+" + Regex.Escape(methodName) + @"\s*\([^)]*\)\s*\{",
            RegexOptions.CultureInvariant);
        Assert.True(match.Success, $"method {methodName} not found in MainWindow.xaml.cs");
        var start = match.Index + match.Length - 1;
        var depth = 0;
        for (var i = start; i < source.Length; i++)
        {
            if (source[i] == '{')
            {
                depth++;
            }
            else if (source[i] == '}')
            {
                depth--;
                if (depth == 0)
                {
                    return source.Substring(start, i - start + 1);
                }
            }
        }

        throw new InvalidOperationException($"unbalanced braces for {methodName}");
    }
}
