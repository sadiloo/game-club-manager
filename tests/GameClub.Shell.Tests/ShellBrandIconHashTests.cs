using System.Security.Cryptography;
using Xunit;

namespace GameClub.Shell.Tests;

public sealed class ShellBrandIconHashTests
{
    private const string OfficialAppIcoSha256 = "00bc4f818760aa6f31fb73d70a516fdc45eada6aa724377961a205f77a4c7945";
    private const string TrayStoppedSha256 = "445ac9cce21f6ce7a318f137059c216ff7dfb98773f41fe52aca6874e6e2b9a2";
    private const string TrayGreenSha256 = "65ec231085fad1a3c8c75473421ad5631f4ae629f877906a2c673b5cb106f000";
    private const string TrayYellowSha256 = "3078dcd2d6fc2a8296db1e54fa287caae0525eb334e5ea90da56de33cdd12cef";
    private const string TrayRedSha256 = "ece24835c1978c22aceac256afad9069b6a092e07df815bdd3543a30be9a57e3";

    [Fact]
    public void shell_brand_ico_sha256_matches_official_checkpoint_app_ico()
    {
        var path = Path.Combine(FindRepoRoot(), "src", "GameClub.Shell", "Assets", "shell-brand.ico");
        Assert.True(File.Exists(path), path);
        Assert.Equal(OfficialAppIcoSha256, Sha256Hex(path));
    }

    [Theory]
    [InlineData("tray-stopped.ico", TrayStoppedSha256)]
    [InlineData("tray-green.ico", TrayGreenSha256)]
    [InlineData("tray-yellow.ico", TrayYellowSha256)]
    [InlineData("tray-red.ico", TrayRedSha256)]
    public void shell_tray_status_ico_sha256_is_unchanged(string fileName, string expected)
    {
        var path = Path.Combine(FindRepoRoot(), "src", "GameClub.Shell", "Assets", fileName);
        Assert.True(File.Exists(path), path);
        Assert.Equal(expected, Sha256Hex(path));
    }

    private static string Sha256Hex(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "GameClub.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("GameClub.slnx not found above " + AppContext.BaseDirectory);
    }
}
