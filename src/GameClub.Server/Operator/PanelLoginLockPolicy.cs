using System.Globalization;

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

    public static DateTimeOffset? MaxActiveLockUntil(
        DateTimeOffset? accountLockedUntilUtc,
        DateTimeOffset? clientIpLockedUntilUtc)
    {
        if (accountLockedUntilUtc is null)
        {
            return clientIpLockedUntilUtc;
        }

        if (clientIpLockedUntilUtc is null)
        {
            return accountLockedUntilUtc;
        }

        return accountLockedUntilUtc.Value >= clientIpLockedUntilUtc.Value
            ? accountLockedUntilUtc
            : clientIpLockedUntilUtc;
    }

    public static int RemainingLockMinutes(DateTimeOffset now, DateTimeOffset lockedUntilUtc)
        => Math.Max(1, (int)Math.Ceiling((lockedUntilUtc - now).TotalMinutes));

    public static string ToPersianDigits(int value)
    {
        var ascii = value.ToString(CultureInfo.InvariantCulture);
        var chars = new char[ascii.Length];
        for (var i = 0; i < ascii.Length; i++)
        {
            chars[i] = ascii[i] is >= '0' and <= '9' ? (char)('\u06F0' + (ascii[i] - '0')) : ascii[i];
        }

        return new string(chars);
    }

    public static string FormatLockMessage(DateTimeOffset now, DateTimeOffset lockedUntilUtc)
    {
        var minutes = RemainingLockMinutes(now, lockedUntilUtc);
        return $"ورود موقتاً امکان‌پذیر نیست. لطفاً {ToPersianDigits(minutes)} دقیقهٔ دیگر دوباره تلاش کنید یا با مدیر تماس بگیرید.";
    }
}
