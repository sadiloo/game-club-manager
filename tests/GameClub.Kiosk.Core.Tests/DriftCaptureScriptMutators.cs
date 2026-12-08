using System;

namespace GameClub.Kiosk.Core.Tests;

internal static class DriftCaptureScriptMutators
{
    internal static string ApplyB6Sneaky(string script)
        => script.Replace(
            "CmdletizationQuery_NotFound*') {",
            "CmdletizationQuery_NotFound*' -or $true) {",
            StringComparison.Ordinal);

    internal static string ApplyGroupSilentlyContinue(string script)
        => script.Replace(
            "Get-NetFirewallRule -Group $group -ErrorAction Stop",
            "Get-NetFirewallRule -Group $group -ErrorAction SilentlyContinue",
            StringComparison.Ordinal);

    internal static string ApplyFilterSilentlyContinue(string script, string cmdlet)
        => script.Replace(
            $"{cmdlet} -AssociatedNetFirewallRule $r -ErrorAction Stop",
            $"{cmdlet} -AssociatedNetFirewallRule $r -ErrorAction SilentlyContinue",
            StringComparison.Ordinal);

    internal static string ApplyFilterSwallowAddress(string script)
        => script.Replace(
            "  $addr = Get-NetFirewallAddressFilter -AssociatedNetFirewallRule $r -ErrorAction Stop",
            "  try { $addr = Get-NetFirewallAddressFilter -AssociatedNetFirewallRule $r -ErrorAction Stop } catch { $addr = $null }",
            StringComparison.Ordinal);

    internal static string ApplyFilterSwallowPort(string script)
        => script.Replace(
            "  $port = Get-NetFirewallPortFilter -AssociatedNetFirewallRule $r -ErrorAction Stop",
            "  try { $port = Get-NetFirewallPortFilter -AssociatedNetFirewallRule $r -ErrorAction Stop } catch { $port = $null }",
            StringComparison.Ordinal);

    internal static string ApplyFilterSwallowApp(string script)
        => script.Replace(
            "  $app = Get-NetFirewallApplicationFilter -AssociatedNetFirewallRule $r -ErrorAction Stop",
            "  try { $app = Get-NetFirewallApplicationFilter -AssociatedNetFirewallRule $r -ErrorAction Stop } catch { $app = $null }",
            StringComparison.Ordinal);
}
