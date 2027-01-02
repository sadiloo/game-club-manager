namespace GameClub.Server.Operator;

/// <summary>Shared operator/manager panel PIN rules (first-run setup and user create).</summary>
public static class OperatorPinPolicy
{
    public const int MinLength = 4;
    public const int MaxLength = 32;

    public const string PinLengthMessage =
        "رمز باید ۴ تا ۳۲ نویسه و فقط حرف انگلیسی و رقم باشد.";

    public const string PinWeakMessage = "این رمز ساده است و پذیرفته نمی‌شود.";

    public const string PinRequiredMessage = "رمز را وارد کنید.";

    /// <summary>Maps Persian/Arabic digits to Latin; keeps letters; does not strip invalid characters.</summary>
    public static string Normalize(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var chars = new char[value.Length];
        var n = 0;
        foreach (var c in value)
        {
            if (c is >= '0' and <= '9' or >= 'A' and <= 'Z' or >= 'a' and <= 'z')
            {
                chars[n++] = c;
            }
            else if (c is >= '\u06F0' and <= '\u06F9')
            {
                chars[n++] = (char)('0' + (c - '\u06F0'));
            }
            else if (c is >= '\u0660' and <= '\u0669')
            {
                chars[n++] = (char)('0' + (c - '\u0660'));
            }
            else
            {
                chars[n++] = c;
            }
        }

        return new string(chars, 0, n);
    }

    public static bool IsAllowedCharset(string pin)
    {
        foreach (var c in pin)
        {
            var ok = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9');
            if (!ok) return false;
        }

        return true;
    }

    public static bool IsWeakPin(string pin)
    {
        if (pin is "1234" or "1111" or "0000") return true;
        if (pin.Length == 0) return false;
        return pin.All(c => c == pin[0]);
    }

    public static bool TryValidateNormalized(string pin, out string? errorCode)
    {
        errorCode = null;
        if (pin.Length == 0)
        {
            errorCode = "pin_required";
            return false;
        }

        if (!IsAllowedCharset(pin))
        {
            errorCode = "pin_invalid_chars";
            return false;
        }

        if (pin.Length < MinLength)
        {
            errorCode = "pin_too_short";
            return false;
        }

        if (pin.Length > MaxLength)
        {
            errorCode = "pin_too_long";
            return false;
        }

        if (IsWeakPin(pin))
        {
            errorCode = "pin_weak";
            return false;
        }

        return true;
    }
}
