namespace GameClub.Server.Operator;

/// <summary>Panel operator login lock thresholds (per-account and per-client-IP).</summary>
public static class PanelLoginLockPolicy
{
    public const int AccountWrongLimit = 5;
    public static readonly TimeSpan AccountFailureWindow = TimeSpan.FromMinutes(5);
    public const int AccountLockMinutes = 15;

    public const int ClientIpWrongLimit = 20;
    public static readonly TimeSpan ClientIpFailureWindow = TimeSpan.FromMinutes(15);
    public const int ClientIpLockMinutes = 15;

    /// <summary>Validated upper bound for operator-configured IP failure count (inclusive).</summary>
    public const int MaxClientIpWrongLimit = 500;

    /// <summary>Validated upper bound for IP failure-window and lock duration in minutes (inclusive).</summary>
    public const int MaxClientIpWindowOrLockMinutes = 24 * 60;

    public const int MaxTrackerEntries = 10_000;

    public const string InterimLockMessage =
        "این حساب به‌خاطر ۵ رمز اشتباه، ۱۵ دقیقه قفل شده است. مدیر می‌تواند قفل IP را در پنل باز کند.";
}