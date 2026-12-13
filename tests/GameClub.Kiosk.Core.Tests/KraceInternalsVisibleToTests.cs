using System.IO;
using System.Linq;
using Xunit;

namespace GameClub.Kiosk.Core.Tests;

/// <summary>r9 B1: Kiosk and Guard must see Core internals (IsExternalInit + merged script builder).</summary>
public sealed class KraceInternalsVisibleToTests
{
    private static string CoreCsprojPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "src", "GameClub.Kiosk.Core", "GameClub.Kiosk.Core.csproj");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new FileNotFoundException("GameClub.Kiosk.Core.csproj not found from " + AppContext.BaseDirectory);
    }

    [Fact]
    public void core_csproj_exposes_internals_to_kiosk_and_guard()
    {
        Console.WriteLine("KRACE_R9_B1_MARKER_BODY_RAN");
        var text = File.ReadAllText(CoreCsprojPath());
        Assert.True(
            text.Contains("<InternalsVisibleTo Include=\"GameClub.Kiosk\" />", StringComparison.Ordinal),
            "KRACE_R9_B1_MISSING_IVT_KIOSK: GameClub.Kiosk.Core.csproj must InternalsVisibleTo GameClub.Kiosk");
        Assert.True(
            text.Contains("<InternalsVisibleTo Include=\"GameClub.Kiosk.Guard\" />", StringComparison.Ordinal),
            "KRACE_R9_B1_MISSING_IVT_GUARD: GameClub.Kiosk.Core.csproj must InternalsVisibleTo GameClub.Kiosk.Guard");
    }
}
