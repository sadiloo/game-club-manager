using System.Runtime.InteropServices;

namespace GameClub.Kiosk.Core.Tests.Krace;

internal static class KraceFrameworkProbe
{
    public static void LogAndAssertForCell()
    {
        var description = RuntimeInformation.FrameworkDescription;
        Console.WriteLine($"KRACE_TEST_FRAMEWORK {description}");
        if (!KraceFrameworkRules.MatchesCell(description, KraceFrameworkRules.CellTargetFramework))
        {
            throw new InvalidOperationException(
                $"KRACE framework mismatch for cell TFM {KraceFrameworkRules.CellTargetFramework}: {description}");
        }
    }
}

internal static class KraceFrameworkRules
{
#if NET48
    public const string CellTargetFramework = "net48";
#else
    public const string CellTargetFramework = "net10.0";
#endif

    public static bool MatchesCell(string frameworkDescription, string cellTfm)
    {
        if (string.Equals(cellTfm, "net48", StringComparison.Ordinal))
        {
            return frameworkDescription.StartsWith(".NET Framework 4.8", StringComparison.Ordinal);
        }

        if (string.Equals(cellTfm, "net10.0", StringComparison.Ordinal))
        {
            return frameworkDescription.StartsWith(".NET 10", StringComparison.Ordinal);
        }

        return false;
    }
}
