using GameClub.Kiosk.Core.Guard;
using Xunit;

namespace GameClub.Kiosk.Core.Tests;

[Trait("Category", "PcInternetFirewall")]
public sealed class InternetFirewallProgramPathTests
{
    public static TheoryData<string, string> NormalizeCases => new()
    {
        { @"C:\Program Files\Game\app.exe", @"C:\Program Files\Game\app.exe" },
        { @"C:/Program Files/Game/app.exe", @"C:\Program Files\Game\app.exe" },
        { @"c:\program files\game\app.exe", @"c:\program files\game\app.exe" },
        { @"C:\Game\sub\..\app.exe", @"C:\Game\app.exe" },
        { @"C:\Game\folder   \", @"C:\Game\folder" },
        { @"C:\Game\file.exe.  ", @"C:\Game\file.exe" },
        { @"  ", "" },
        { "", "" },
    };

    [Theory]
    [MemberData(nameof(NormalizeCases))]
    public void program_path_normalize_is_pure_string_cross_platform(string input, string expected)
    {
        Assert.Equal(expected, InternetFirewallProgramPath.Normalize(input));
    }

    [Fact]
    public void program_path_normalize_expands_percent_systemroot_when_set()
    {
        // Never mutate process-wide SystemRoot: on net48 that breaks CNG/crypto
        // (FileLoadException System.ValueTuple / provider 0x8009001D) for parallel tests.
        var root = Environment.GetEnvironmentVariable("SystemRoot");
        if (root is null)
        {
            Assert.Equal(
                @"C:\Windows\System32\cmd.exe",
                InternetFirewallProgramPath.Normalize(@"%SystemRoot%\System32\cmd.exe"));
            return;
        }

        Assert.Equal(
            InternetFirewallProgramPath.Normalize(root + @"\System32\cmd.exe"),
            InternetFirewallProgramPath.Normalize(@"%SystemRoot%\System32\cmd.exe"));
    }
}
