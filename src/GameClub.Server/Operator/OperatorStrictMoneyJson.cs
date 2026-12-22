using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using GameClub.Server.Services;
using Microsoft.AspNetCore.Http;

namespace GameClub.Server.Operator;

/// <summary>Strict JSON money/count tokens (S51-03). Controllers pass JsonElement; services call these.</summary>
public static partial class OperatorStrictMoneyJson
{
    public const string InvalidMoneyMessage = "مبلغ را درست وارد کنید.";

    [GeneratedRegex("^-?[0-9]+$", RegexOptions.CultureInvariant)]
    private static partial Regex StrictIntegerRaw();

    public static long ParseMoney(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.String)
        {
            throw InvalidMoney();
        }

        if (value.ValueKind != JsonValueKind.Number)
        {
            throw InvalidMoney();
        }

        var raw = value.GetRawText();
        if (!StrictIntegerRaw().IsMatch(raw))
        {
            throw InvalidMoney();
        }

        if (!long.TryParse(raw, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var parsed))
        {
            throw InvalidMoney();
        }

        var digits = raw[0] == '-' ? raw.Length - 1 : raw.Length;
        if (digits > 15)
        {
            throw InvalidMoney();
        }

        if (parsed > OperatorMoneyValidation.MaxToman || parsed < -OperatorMoneyValidation.MaxToman)
        {
            throw InvalidMoney();
        }

        return parsed;
    }

    public static long? ParseOptionalMoney(JsonElement value)
    {
        if (value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        return ParseMoney(value);
    }

    public static int ParseCount(JsonElement value)
    {
        var n = ParseMoney(value);
        if (n is < int.MinValue or > int.MaxValue)
        {
            throw InvalidMoney();
        }

        return (int)n;
    }

    public static int? ParseOptionalCount(JsonElement value)
    {
        if (value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        return ParseCount(value);
    }

    public const string InvalidCapMessage = "سقف درصد درست نیست. عددی بین ۰ و ۱۰۰ وارد کنید.";
    public const string InvalidPolicyMessage = "تنظیم تولد درست نیست. درصد و نوع بازه را بررسی کنید.";
    public const string InvalidWindowDaysMessage = "تعداد روزهای بازه باید دست‌کم ۱ باشد.";

    public static int ParseBirthdayPercent(JsonElement value)
    {
        var n = ParsePlainIntForBirthday(value, InvalidCapMessage, "invalid_cap");
        if (n is < 0 or > 100)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "invalid_cap", InvalidCapMessage);
        }

        return n;
    }

    public static int ParseBirthdayWindowDays(JsonElement value)
    {
        var n = ParsePlainIntForBirthday(value, InvalidWindowDaysMessage, "invalid_window_days");
        if (n < 1)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "invalid_window_days", InvalidWindowDaysMessage);
        }

        return n;
    }

    public static string RequireBirthdayWindowKind(string? windowKind)
    {
        if (windowKind is "exact_day" or "birth_month" or "day_window")
        {
            return windowKind;
        }

        throw new ApiException(StatusCodes.Status400BadRequest, "invalid_policy", InvalidPolicyMessage);
    }

    public static long ParseRequiredPcRate(JsonElement value)
    {
        var toman = ParseMoney(value);
        if (toman <= 0)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "invalid_rate", "عدد معتبر وارد کنید.");
        }

        return toman;
    }

    public static long? ParseOptionalPcRate(JsonElement value)
    {
        if (value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        var toman = ParseMoney(value);
        if (toman <= 0)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "invalid_rate", "عدد معتبر وارد کنید.");
        }

        return toman;
    }

    private static int ParsePlainIntForBirthday(JsonElement value, string message, string code)
    {
        if (value.ValueKind == JsonValueKind.String || value.ValueKind != JsonValueKind.Number)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, code, message);
        }

        var raw = value.GetRawText();
        if (!StrictIntegerRaw().IsMatch(raw) || !int.TryParse(raw, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n))
        {
            throw new ApiException(StatusCodes.Status400BadRequest, code, message);
        }

        return n;
    }

    public static bool ParseStrictBool(JsonElement value)
    {
        if (value.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            return value.GetBoolean();
        }

        throw InvalidMoney();
    }

    private static ApiException InvalidMoney()
        => new(StatusCodes.Status400BadRequest, "invalid_money", InvalidMoneyMessage);
}
