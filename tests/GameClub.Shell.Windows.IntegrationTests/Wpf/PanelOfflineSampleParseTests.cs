#if NET48
using System.Text.Json;
using Xunit;

namespace GameClub.Shell.Windows.IntegrationTests.Wpf;

/// <summary>
/// Pure parse + ForceEmpty seam tests (no WebView2). Category WindowsShell so CI discovers them.
/// </summary>
[Trait("Category", "WindowsShell")]
public sealed class PanelOfflineSampleParseTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("null")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{\"protocol\":\"http:\",\"offline\":null,\"title\":\"x\"}")]
    [InlineData("{\"protocol\":\"data:\",\"offline\":\"0\",\"title\":\"پنل در دسترس نیست\"}")]
    [InlineData("{\"protocol\":\"data:\",\"offline\":\"1\",\"title\":\"other title\"}")]
    public void try_parse_offline_sample_not_ready(string? sample)
    {
        Assert.False(PanelOfflineSampleParse.TryParseOfflineSample(sample));
    }

    [Fact]
    public void try_parse_offline_sample_empty_is_not_ready_m02()
    {
        // M-02: empty must NOT be treated as offline observed.
        Assert.False(PanelOfflineSampleParse.TryParseOfflineSample(""));
        Assert.False(PanelOfflineSampleParse.TryParseOfflineSample("   "));
    }

    [Fact]
    public void try_parse_offline_sample_ready_when_data_offline_title_matches()
    {
        var sample =
            "{\"protocol\":\"data:\",\"offline\":\"1\",\"title\":\"وضعیت: پنل در دسترس نیست\"}";
        Assert.True(PanelOfflineSampleParse.TryParseOfflineSample(sample));
    }

    [Fact]
    public void unguarded_json_document_parse_of_empty_throws_json_reader_exception_m01_shape()
    {
        // Documents the RED shape ForceEmpty triggers on an unguarded Parse (M-01).
        var ex = Assert.ThrowsAny<JsonException>(() => JsonDocument.Parse(""));
        Assert.Contains("does not contain any JSON tokens", ex.Message, System.StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void force_empty_results_consumes_n_then_stops()
    {
        PanelWebViewScriptSample.Reset();
        try
        {
            PanelWebViewScriptSample.ForceEmptyResults(8);
            for (var i = 0; i < 8; i++)
            {
                Assert.True(PanelWebViewScriptSample.TryConsumeForcedEmpty(out var empty));
                Assert.Equal("", empty);
            }

            Assert.False(PanelWebViewScriptSample.TryConsumeForcedEmpty(out _));
        }
        finally
        {
            PanelWebViewScriptSample.Reset();
        }
    }
}
#endif
