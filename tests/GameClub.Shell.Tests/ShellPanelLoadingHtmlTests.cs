using GameClub.Shell.Shell;
using Xunit;

namespace GameClub.Shell.Tests;

public sealed class ShellPanelLoadingHtmlTests
{
    [Fact]
    public void build_data_uri_is_non_blank_data_html_document()
    {
        var uri = ShellPanelLoadingHtml.BuildDataUri();
        Assert.False(string.IsNullOrWhiteSpace(uri));
        Assert.StartsWith("data:text/html", uri, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("about:blank", uri, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(ShellPanelLoadingHtml.DocumentMarker, uri, StringComparison.Ordinal);
    }

    [Fact]
    public void build_html_contains_loading_marker_and_is_non_empty()
    {
        var html = ShellPanelLoadingHtml.BuildHtml();
        Assert.False(string.IsNullOrWhiteSpace(html));
        Assert.Contains(ShellPanelLoadingHtml.DocumentMarker, html, StringComparison.Ordinal);
        Assert.Contains("<html", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void is_loading_data_uri_recognizes_built_uri_only()
    {
        var loading = ShellPanelLoadingHtml.BuildDataUri();
        Assert.True(ShellPanelLoadingHtml.IsLoadingDataUri(loading));
        Assert.False(ShellPanelLoadingHtml.IsLoadingDataUri("about:blank"));
        Assert.False(ShellPanelLoadingHtml.IsLoadingDataUri(null));
        Assert.False(ShellPanelLoadingHtml.IsLoadingDataUri(""));
        Assert.False(ShellPanelLoadingHtml.IsLoadingDataUri("http://127.0.0.1:5000/operator/"));
        Assert.False(
            ShellPanelLoadingHtml.IsLoadingDataUri(
                "data:text/html;charset=utf-8," + Uri.EscapeDataString("<html><body>offline</body></html>")));
    }

    [Fact]
    public void build_data_uri_matches_escaped_build_html()
    {
        var expected = "data:text/html;charset=utf-8," + Uri.EscapeDataString(ShellPanelLoadingHtml.BuildHtml());
        Assert.Equal(expected, ShellPanelLoadingHtml.BuildDataUri());
    }
}
