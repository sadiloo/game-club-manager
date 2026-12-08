using System.Security.Cryptography;
using System.Text;

namespace GameClub.Server.Operator;

/// <summary>Username normalization shared by login lookup and failure-tracker keys.</summary>
public static class OperatorLoginUsername
{
    /// <summary>Same value used for <c>OperatorUsers.Username</c> equality in <see cref="OperatorAuthService.LoginAsync"/>.</summary>
    public static string NormalizeForLoginLookup(string? username) => username ?? string.Empty;

    /// <summary>Fixed-length tracker map key; SHA-256 hex of UTF-8 <see cref="NormalizeForLoginLookup"/>.</summary>
    public static string FailureTrackerKey(string? username)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(NormalizeForLoginLookup(username))));
}
