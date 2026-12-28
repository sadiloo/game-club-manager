using System.Text.RegularExpressions;

namespace GameClub.Server.Tests;

/// <summary>W1-T05 — operator static assets must not contain non-token colour literals (spec 00 §5 allowlist).</summary>
public sealed class VariantCWave1ColourAuditTests
{
    private static readonly HashSet<string> AllowedHex = new(StringComparer.OrdinalIgnoreCase)
    {
        "F4F6F7", "FFFFFF", "EAEFF1", "F9FAFB", "10171B", "4A565D", "5C6970", "D8E0E4", "78868E",
        "0B5E70", "084B59", "E0F4F7", "283740", "1B272E", "E8EEF0", "6144D1", "F0ECFF", "4D33B5",
        "E9EEF0", "69767D", "CFD8DC", "14723C", "E4F6EC", "1A914D", "2250CC", "E8EFFF", "3164EB",
        "8C5500", "FCF3DA", "B57100", "BD1A40", "FDEBF0", "D9234D", "52575C", "ECEEF0", "757B82",
        "0B0F12", "12181C", "192127", "212B32", "0E1317", "F0F4F6", "A2B0B8", "87969F", "26323A",
        "6D7E89", "36C5D6", "58D4E3", "10313A", "7CE2EE", "041418", "C4D0D7", "DAE3E8", "1B242A",
        "A692FF", "221D42", "C9BCFF", "0D0921", "171F24", "6D7C85", "4ADE80", "0D2B1B", "22C55E",
        "78ACFF", "122544", "4F91FF", "F7C443", "2E250C", "E5AF22", "FB7185", "34141E", "F43F5E",
        "9BA2A8", "1C2429", "7F8890",
    };

    private static string OperatorDir() => Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory,
        "..", "..", "..", "..", "..",
        "src", "GameClub.Server", "wwwroot", "operator"));

    [Fact]
    public void index_html_links_tokens_stylesheet()
    {
        var html = File.ReadAllText(Path.Combine(OperatorDir(), "index.html"));
        Assert.Contains("/operator/tokens.css", html, StringComparison.Ordinal);
        Assert.Contains("data-theme", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("app.js")]
    [InlineData("cp-layer.js")]
    [InlineData("tokens.css")]
    [InlineData("index.html")]
    public void operator_file_has_no_disallowed_colour_literals(string fileName)
    {
        var text = File.ReadAllText(Path.Combine(OperatorDir(), fileName));
        text = Uri.UnescapeDataString(text);
        foreach (Match m in Regex.Matches(text, @"#([0-9A-Fa-f]{3,8})\b"))
        {
            var hex = m.Groups[1].Value;
            if (hex.Length == 3 || hex.Length == 4)
            {
                hex = string.Concat(hex.Select(c => new string(c, 2)));
            }

            Assert.True(AllowedHex.Contains(hex), $"{fileName}: disallowed colour #{hex}");
        }

        if (fileName == "app.js")
        {
            Assert.DoesNotMatch(new Regex(@"\bwindow\.(alert|confirm)\s*\(", RegexOptions.None), text);
        }

        if (fileName is "index.html" or "app.js" or "cp-layer.js")
        {
            Assert.DoesNotContain("%23", text, StringComparison.Ordinal);
        }
    }
}
