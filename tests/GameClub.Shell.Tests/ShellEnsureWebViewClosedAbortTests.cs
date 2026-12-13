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
    public void navigation_starting_must_cancel_when_window_is_closed()
    {
        var body = SliceMethod(ReadMainWindowSource(), "private void OnPanelNavigationStarting(");
        Assert.True(
            Regex.IsMatch(
                body,
                @"if\s*\(\s*_closed\s*\)\s*\{[^}]*args\.Cancel\s*=\s*true",
                RegexOptions.Singleline),
            "OnPanelNavigationStarting must set args.Cancel = true when _closed so post-close navigations are dropped");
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
