namespace GameClub.Kiosk.Core.Guard;

/// <summary>R7: maps pass results to watchdog log tokens (Core, tested without Guard).</summary>
public static class InternetFirewallDriftPassLogTokens
{
    public static string MapPassResult(InternetFirewallDriftPassResult result)
        => MapPassResultKind(result.Kind);

    public static string MapPassResultKind(InternetFirewallDriftPassResultKind kind)
        => kind switch
        {
            InternetFirewallDriftPassResultKind.Noop => "noop",
            InternetFirewallDriftPassResultKind.Repaired => "repaired",
            InternetFirewallDriftPassResultKind.CommandTooLong => "command_too_long",
            InternetFirewallDriftPassResultKind.FirewallNotConfigured => "failed",
            InternetFirewallDriftPassResultKind.Failed => "failed",
            _ => "failed",
        };

    public static string FormatPassEndLine(long elapsedMs, InternetFirewallDriftPassResult result)
        => $"drift_pass_end elapsed_ms={elapsedMs} result={MapPassResult(result)}";
}
