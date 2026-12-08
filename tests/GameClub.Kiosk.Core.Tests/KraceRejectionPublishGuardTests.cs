namespace GameClub.Kiosk.Core.Tests;

/// <summary>r6: admission rejections must not write <c>LastInternetReport</c> (بن ruling).</summary>
public sealed class KraceRejectionPublishGuardTests
{
    private static string ReadKioskRuntimeSource()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "GameClub.slnx")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return File.ReadAllText(Path.Combine(dir.FullName, "src", "GameClub.Kiosk.Core", "Runtime", "KioskRuntime.cs"));
    }

    [Fact]
    public void KioskRuntime_does_not_publish_synthetic_stale_on_admission_reject()
    {
        var text = ReadKioskRuntimeSource();
        Assert.DoesNotContain("PublishSyntheticStaleReport(admission.SyntheticStaleReport)", text, StringComparison.Ordinal);
        Assert.DoesNotContain("PublishSyntheticStaleReport(skipReport)", text, StringComparison.Ordinal);
    }
}