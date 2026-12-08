namespace GameClub.Kiosk.Core.Tests;

/// <summary>r5: production internet paths must not order epochs by <see cref="Guid"/> bytes.</summary>
public sealed class KraceEpochOrderingGuardTests
{
    private static IEnumerable<string> KioskCoreSources()
    {
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "..", "src", "GameClub.Kiosk.Core"));
        return Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories);
    }

    [Fact]
    public void KioskCore_internet_sources_do_not_compare_epochs_by_guid_byte_order()
    {
        var forbidden = new[]
        {
            "epoch1.CompareTo(epoch2)",
            "epoch2.CompareTo(epoch1)",
            ".Epoch.CompareTo(",
            "CompareTo(epoch",
        };
        foreach (var path in KioskCoreSources())
        {
            var text = File.ReadAllText(path);
            foreach (var needle in forbidden)
            {
                Assert.False(text.Contains(needle, StringComparison.Ordinal), $"Forbidden `{needle}` in {path}");
            }
        }
    }
}