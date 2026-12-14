using System;

namespace GameClub.Kiosk.Core.Guard;

/// <summary>
/// Pure Core: detect InternetPowerShellRunner failure tokens in step stdout
/// (timeout / cancellation / error).
/// </summary>
public static class InternetFirewallDriftStepOutcome
{
    public static bool IsRunnerFailure(string? stdout)
    {
        if (stdout is null || stdout.Length == 0)
        {
            return false;
        }

        return stdout.StartsWith("apply_failed:powershell_", StringComparison.Ordinal);
    }
}
