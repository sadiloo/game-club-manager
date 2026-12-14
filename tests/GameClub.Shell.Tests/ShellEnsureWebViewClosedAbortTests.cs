using System;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace GameClub.Shell.Tests;

public sealed class ShellEnsureWebViewClosedAbortTests
{
    [Fact]
    public void ensure_webview_must_abort_when_closed_after_core_and_placeholder_awaits()
    {
        var body = SliceMethod(ReadMainWindowSource(), "private async Task EnsureWebViewCoreAsync(");

        Assert.True(
            HasClosedReturnAfterAwait(body, "await PanelWebView.EnsureCoreWebView2Async"),
            "NavigationStarting can fire after Close() when EnsureCoreWebView2Async completes post-close; "
            + "add if (_closed) return; immediately after await PanelWebView.EnsureCoreWebView2Async(...)");

        Assert.True(
            HasClosedReturnAfterAwait(body, "await ShowInitialLoadingPlaceholderAsync()"),
            "NavigationStarting can fire after Close() when ShowInitialLoadingPlaceholderAsync completes post-close; "
            + "add if (_closed) return; immediately after await ShowInitialLoadingPlaceholderAsync()");
    }

    [Fact]
    public void navigation_starting_must_cancel_count_and_return_when_window_is_closed()
    {
        var body = SliceMethod(ReadMainWindowSource(), "private void OnPanelNavigationStarting(");
        Assert.True(
            Regex.IsMatch(
                body,
                @"if\s*\(\s*_closed\s*\)\s*\{\s*_postCloseCancelledNavigationCount\+\+\s*;\s*args\.Cancel\s*=\s*true\s*;",
                RegexOptions.Singleline),
            "OnPanelNavigationStarting _closed branch must increment PostCloseCancelledNavigationCount and set Cancel=true");
        Assert.True(
            Regex.IsMatch(
                body,
                @"args\.Cancel\s*=\s*true\s*;(?:\s*//[^\n]*)?\s*if\s*\(\s*args\.Cancel\s*\)\s*\{\s*_postCloseNavigationStartingCancelTrueCount\+\+\s*;",
                RegexOptions.Singleline),
            "OnPanelNavigationStarting must record Cancel==true via PostCloseNavigationStartingCancelTrueCount (P7 observable)");
        Assert.True(
            Regex.IsMatch(
                body,
                @"_postCloseNavigationStartingCancelTrueCount\+\+[\s\S]*?LogOfflineTrace\(\s*""nav-starting-closed-cancel""[\s\S]*?\);\s*return\s*;",
                RegexOptions.Singleline),
            "OnPanelNavigationStarting _closed branch must log cancel then return before nav count/pending/timer");
        Assert.True(
            Regex.IsMatch(
                body,
                @"LogOfflineTrace\(\s*""nav-starting-closed-cancel""",
                RegexOptions.Singleline),
            "OnPanelNavigationStarting _closed branch must log nav-starting-closed-cancel (id/uri/issuedWhileClosed)");
    }

    [Fact]
    public void mark_closed_must_not_call_corewebview2_stop()
    {
        // r17: Stop() at close was timing-dependent (4f19d1a); late NavigationCompleted is a no-op via _closed.
        var src = ReadMainWindowSource();
        Assert.False(
            Regex.IsMatch(
                SliceMethod(src, "internal void MarkClosedForTests("),
                @"\.Stop\s*\(\s*\)",
                RegexOptions.Singleline),
            "MarkClosedForTests must not call CoreWebView2.Stop()");
        Assert.False(
            Regex.IsMatch(
                SliceMethod(src, "protected override void OnClosed("),
                @"\.Stop\s*\(\s*\)",
                RegexOptions.Singleline),
            "OnClosed must not call CoreWebView2.Stop()");
        Assert.False(
            Regex.IsMatch(src, @"StopInFlightPanelNavigation", RegexOptions.Singleline),
            "StopInFlightPanelNavigation must be removed (r17)");
    }

    [Fact]
    public void on_navigation_completed_must_abort_when_closed()
    {
        var body = SliceMethod(ReadMainWindowSource(), "private void OnNavigationCompleted(");
        Assert.True(
            Regex.IsMatch(
                body,
                @"if\s*\(\s*_closed\s*\)\s*\{\s*LogOfflineTrace\(\s*""nav-completed-closed""",
                RegexOptions.Singleline),
            "OnNavigationCompleted must return on _closed before TryTake/handled++/offline");
    }

    [Fact]
    public void post_close_call_sites_must_guard_on_closed()
    {
        var src = ReadMainWindowSource();
        Assert.True(
            Regex.IsMatch(
                SliceMethod(src, "private async Task TryProbeThenNavigatePanelAsync("),
                @"if\s*\(\s*_closed\s*\)\s*\{\s*return\s*;",
                RegexOptions.Singleline),
            "TryProbeThenNavigatePanelAsync must return early when _closed after probe await");
        Assert.True(
            Regex.IsMatch(
                SliceMethod(src, "private async Task ShowOfflineAsync("),
                @"if\s*\(\s*_closed\s*\)\s*\{\s*return\s*;",
                RegexOptions.Singleline),
            "ShowOfflineAsync must return early when _closed");
        Assert.True(
            Regex.IsMatch(
                SliceMethod(src, "public Task NavigatePanelAsync("),
                @"if\s*\(\s*_closed\s*\)\s*\{\s*return\s+Task\.CompletedTask\s*;",
                RegexOptions.Singleline),
            "NavigatePanelAsync must return early when _closed");
        Assert.True(
            Regex.IsMatch(
                SliceMethod(src, "private void NavigatePanelFromProbe("),
                @"if\s*\(\s*_closed\s*\|\|\s*!_webViewReady\s*\)",
                RegexOptions.Singleline),
            "NavigatePanelFromProbe must guard on _closed");
    }

    [Fact]
    public void present_offline_must_return_early_when_window_is_closed()
    {
        var body = SliceMethod(ReadMainWindowSource(), "private Task PresentOfflinePageAsync(");
        Assert.True(
            Regex.IsMatch(
                body,
                @"if\s*\(\s*_closed\s*\)\s*\{[\s\S]{0,200}?return\s+Task\.CompletedTask",
                RegexOptions.Singleline),
            "PresentOfflinePageAsync must return early when _closed to avoid post-close offline data navigation");
    }

    [Fact]
    public void navigation_completed_must_return_early_when_window_is_closed()
    {
        // r15: in-flight / superseded NavigationCompleted after MarkClosed/OnClosed must not
        // increment handled count or call PresentOffline (CLOSED_NAV_HANDLED / TRYPROBE_OFFLINE).
        var body = SliceMethod(ReadMainWindowSource(), "private void OnNavigationCompleted(");
        Assert.True(
            Regex.IsMatch(
                body,
                @"if\s*\(\s*_closed\s*\)\s*\{[\s\S]{0,240}?return\s*;",
                RegexOptions.Singleline),
            "OnNavigationCompleted must return early when _closed before TryTake/handled++/PresentOffline");
        var closedIdx = body.IndexOf("if (_closed)", StringComparison.Ordinal);
        var tryTakeIdx = body.IndexOf("TryTakeNavigationCompleted", StringComparison.Ordinal);
        Assert.True(
            closedIdx >= 0 && tryTakeIdx > closedIdx,
            "OnNavigationCompleted _closed abort must precede TryTakeNavigationCompleted");
    }

    private static bool HasClosedReturnAfterAwait(string body, string awaitNeedle)
    {
        var awaitIndex = body.IndexOf(awaitNeedle, StringComparison.Ordinal);
        if (awaitIndex < 0)
        {
            return false;
        }

        var afterAwait = body.Substring(awaitIndex);
        var semicolon = afterAwait.IndexOf(';');
        if (semicolon < 0)
        {
            return false;
        }

        var window = afterAwait.Substring(semicolon, Math.Min(280, afterAwait.Length - semicolon));
        return Regex.IsMatch(window, @"if\s*\(\s*_closed\s*\)\s*(?:\{?\s*return|return\b)", RegexOptions.Singleline);
    }

    private static string ReadMainWindowSource()
    {
        var relative = Path.Combine("src", "GameClub.Shell", "MainWindow.xaml.cs");
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, relative);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }
        }

        throw new InvalidOperationException($"missing production source {relative}");
    }

    private static string SliceMethod(string src, string signature)
    {
        var start = src.IndexOf(signature, StringComparison.Ordinal);
        Assert.True(start >= 0, $"missing method {signature}");
        var brace = src.IndexOf('{', start);
        Assert.True(brace >= 0, $"missing opening brace for {signature}");
        var depth = 0;
        for (var i = brace; i < src.Length; i++)
        {
            if (src[i] == '{')
            {
                depth++;
            }
            else if (src[i] == '}')
            {
                depth--;
                if (depth == 0)
                {
                    return src.Substring(start, i - start + 1);
                }
            }
        }

        throw new InvalidOperationException($"unbalanced braces for {signature}");
    }
}
