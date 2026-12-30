using System.IO;
using System.Xml;
using Xunit;

namespace GameClub.Shell.Tests;

public sealed class ShellBlankRaceTrxFixtureTests
{
    [Fact]
    public void trx_fixture_legacy_xpath_finds_zero_counters_modern_finds_vstest_executed()
    {
        var fixturePath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "vstest-shell-blank-race.trx");
        Assert.True(File.Exists(fixturePath), $"fixture missing at {fixturePath}");

        var doc = new XmlDocument();
        doc.Load(fixturePath);

        var legacy = doc.SelectSingleNode("//Counters");
        Assert.True(legacy is null, "legacy //Counters must not match namespaced VSTest TRX");

        var modern = doc.SelectSingleNode("//*[local-name()='Counters']");
        Assert.NotNull(modern);
        var executed = modern!.Attributes?["executed"]?.Value;
        Assert.NotNull(executed);
        Assert.True(int.Parse(executed!) >= 1, "real vstest trx must report at least one executed test");
        Assert.NotNull(modern.Attributes?["total"]?.Value);
    }
}
