using System;
using System.IO;
using Xunit;

namespace GameClub.Shell.Tests;

public sealed class ShellInitialPlaceholderReadyOrderTests
{
    [Fact]
    public void ensure_webview_must_not_arm_ready_before_loading_placeholder_completes()
    {
        var body = ReadEnsureWebViewCoreAsyncBody();
        var placeholder = IndexOfStatement(body, "await ShowInitialLoadingPlaceholderAsync()");
        var ready = IndexOfStatement(body, "_webViewReady = true");

        Assert.True(
            placeholder >= 0,
            "EnsureWebViewCoreAsync must await ShowInitialLoadingPlaceholderAsync before first /operator/ navigation");
        Assert.True(
            ready >= 0,
            "EnsureWebViewCoreAsync must set _webViewReady after the loading placeholder wait");
        Assert.True(
            ready > placeholder,
            "poller tick during placeholder await starts NavigatePanel before nav-completed-loading-data; "
            + "set _webViewReady = true only after ShowInitialLoadingPlaceholderAsync completes");
    }

    [Fact]
    public void poller_running_branch_must_not_navigate_while_placeholder_wait_is_in_flight()
    {
        var src = ReadMainWindowSource();
        var poller = SliceMethod(src, "private void OnPollerSnapshotChanged(");
        Assert.Contains("snap.VisualState == ShellServerVisualState.Running && _webViewReady", poller, StringComparison.Ordinal);

        var fromProbe = SliceMethod(src, "private void NavigatePanelFromProbe(");
        Assert.Contains("if (_closed || !_webViewReady)", fromProbe, StringComparison.Ordinal);

        var startLoopback = SliceMethod(src, "private bool TryStartLoopbackPanelNavigation(");
        // Ready is enforced at loopback entry; _closed is owned by callers and re-checked
        // after LogPanelNavigate so call-site closed guards stay load-bearing for mutants.
        Assert.Contains("if (!_webViewReady)", startLoopback, StringComparison.Ordinal);
        Assert.Contains("if (_closed)", startLoopback, StringComparison.Ordinal);
        Assert.True(
            startLoopback.IndexOf("LogPanelNavigate", StringComparison.Ordinal)
            < startLoopback.LastIndexOf("if (_closed)", StringComparison.Ordinal),
            "TryStartLoopbackPanelNavigation must re-check _closed after LogPanelNavigate before Navigate");
    }

    private static string ReadEnsureWebViewCoreAsyncBody()
    {
        return SliceMethod(ReadMainWindowSource(), "private async Task EnsureWebViewCoreAsync(");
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

    private static int IndexOfStatement(string body, string statement)
    {
        return body.IndexOf(statement, StringComparison.Ordinal);
    }
}
