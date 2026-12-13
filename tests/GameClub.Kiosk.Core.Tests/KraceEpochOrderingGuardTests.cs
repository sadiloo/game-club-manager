namespace GameClub.Kiosk.Core.Tests;

/// <summary>r5: production internet paths must not order epochs by <see cref="Guid"/> bytes.</summary>
public sealed class KraceEpochOrderingGuardTests
{
    private static string KioskCoreRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "GameClub.slnx")))
            {
                return Path.Combine(dir.FullName, "src", "GameClub.Kiosk.Core");
            }

            dir = dir.Parent;
        }

        Assert.Fail("repo root (GameClub.slnx) not found above " + AppContext.BaseDirectory);
        return string.Empty;
    }

    [Fact]
    public void KioskCore_internet_sources_do_not_compare_epochs_by_guid_byte_order()
    {
        var root = KioskCoreRoot();
        var forbidden = new[]
        {
            "epoch1.CompareTo(epoch2)",
            "epoch2.CompareTo(epoch1)",
            ".Epoch.CompareTo(",
            "InternetVerdictOrder",
        };
        foreach (var path in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(path);
            foreach (var needle in forbidden)
            {
                Assert.False(text.Contains(needle, StringComparison.Ordinal), $"Forbidden `{needle}` in {path}");
            }
        }
    }
}
