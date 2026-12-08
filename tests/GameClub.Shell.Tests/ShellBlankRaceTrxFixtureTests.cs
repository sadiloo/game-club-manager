using System.IO;
using System.Xml;
using Xunit;

namespace GameClub.Shell.Tests;

public sealed class ShellBlankRaceTrxFixtureTests
{
    [Fact]
    public void trx_fixture_legacy_xpath_finds_zero_counters_modern_finds_three_executed()
    {
        var fixturePath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "three-executed.trx");
        Assert.True(File.Exists(fixturePath), $"fixture missing at {fixturePath}");

        var doc = new XmlDocument();
        doc.Load(fixturePath);

        var legacy = doc.SelectSingleNode("//Counters");
        Assert.True(legacy is null, "legacy //Counters must not match namespaced VSTest TRX");

        var modern = doc.SelectSingleNode("//*[local-name()='Counters']");
        Assert.NotNull(modern);
        Assert.Equal("3", modern!.Attributes?["executed"]?.Value);
        Assert.Equal("3", modern.Attributes?["total"]?.Value);
    }
}
