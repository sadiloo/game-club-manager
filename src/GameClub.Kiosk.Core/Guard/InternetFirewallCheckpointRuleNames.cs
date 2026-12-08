using System.Security.Cryptography;
using System.Text;

namespace GameClub.Kiosk.Core.Guard;

/// <summary>Stable PowerShell rule <c>-Name</c> values (identity only; rule content unchanged).</summary>
public static class InternetFirewallCheckpointRuleNames
{
    internal const string Server = "gcm.CheckpointInternetOff.Server";
    internal const string Dhcp = "gcm.CheckpointInternetOff.Dhcp";

    public static string Program(string programPath)
    {
        using var sha = SHA256.Create();
        var hashBytes = sha.ComputeHash(Encoding.UTF8.GetBytes(programPath));
        var hash = System.BitConverter.ToString(hashBytes).Replace("-", string.Empty);
        return "gcm.CheckpointInternetOff.Program." + hash.Substring(0, 32);
    }
}
