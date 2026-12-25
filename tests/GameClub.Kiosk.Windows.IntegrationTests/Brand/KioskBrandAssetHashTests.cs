using System;
using System.IO;
using System.Security.Cryptography;
using Xunit;

namespace GameClub.Kiosk.Windows.IntegrationTests.Brand;

public sealed class KioskBrandAssetHashTests
{
    private const string AppIcoSha256 = "00bc4f818760aa6f31fb73d70a516fdc45eada6aa724377961a205f77a4c7945";
    private const string DarkMarkSha256 = "b4e48ca49dee00394b362fb68880b3e1c853c4c21a958d831c504892d350b2a7";
    private const string LightMarkSha256 = "9b09185c985b2736dd87c50e3316f9cc3fa9664f9b92001ebaea632cf0175275";

    [Fact]
    public void kiosk_checkpoint_app_ico_sha256_matches_official_export()
    {
        var path = AssetPath("checkpoint-app.ico");
        Assert.True(File.Exists(path), path);
        Assert.Equal(AppIcoSha256, Sha256Hex(path));
    }

    [Theory]
    [InlineData("checkpoint-mark-dark-128.png", DarkMarkSha256)]
    [InlineData("checkpoint-mark-light-128.png", LightMarkSha256)]
    public void kiosk_theme_mark_png_sha256_and_128_square(string fileName, string expectedSha)
    {
        var path = AssetPath(fileName);
        Assert.True(File.Exists(path), path);
        Assert.Equal(expectedSha, Sha256Hex(path));
        var (width, height) = ReadPngSize(path);
        Assert.Equal(128, width);
        Assert.Equal(128, height);
    }

    [Fact]
    public void kiosk_csproj_has_no_svg_or_winforms_brand_dependency()
    {
        var csproj = File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "GameClub.Kiosk", "GameClub.Kiosk.csproj"));
        Assert.DoesNotContain("SharpVectors", csproj, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Svg.Skia", csproj, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("UseWindowsForms", csproj, StringComparison.Ordinal);
        Assert.Contains("<ApplicationIcon>Assets\\checkpoint-app.ico</ApplicationIcon>", csproj, StringComparison.Ordinal);
    }

    private static string AssetPath(string fileName)
        => Path.Combine(FindRepoRoot(), "src", "GameClub.Kiosk", "Assets", fileName);

    private static string Sha256Hex(string path)
    {
        using var stream = File.OpenRead(path);
        using var sha = SHA256.Create();
        return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
    }

    private static (int Width, int Height) ReadPngSize(string path)
    {
        var bytes = File.ReadAllBytes(path);
        Assert.True(bytes.Length >= 24, path);
        Assert.Equal(0x89, bytes[0]);
        Assert.Equal((byte)'P', bytes[1]);
        Assert.Equal((byte)'N', bytes[2]);
        Assert.Equal((byte)'G', bytes[3]);
        var width = (bytes[16] << 24) | (bytes[17] << 16) | (bytes[18] << 8) | bytes[19];
        var height = (bytes[20] << 24) | (bytes[21] << 16) | (bytes[22] << 8) | bytes[23];
        return (width, height);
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
