namespace GameClub.Kiosk.Core.Tests.Krace;

public sealed class KraceFrameworkRulesTests
{
    [Theory]
    [InlineData(".NET Framework 4.8.9282.0", "net48", true)]
    [InlineData(".NET 10.0.0", "net10.0", true)]
    [InlineData(".NET 11.0.0", "net48", false)]
    [InlineData(".NET 9.0.0", "net10.0", false)]
    public void Krace_framework_checker_table(string description, string cellTfm, bool expected)
        => Assert.Equal(expected, KraceFrameworkRules.MatchesCell(description, cellTfm));
}
