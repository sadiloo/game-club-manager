namespace GameClub.Server.Operator;

/// <summary>Pure operator-panel error display helper (C2/C3/C7). No HTTP.</summary>
public static class OperatorErrorDisplay
{
    /// <summary>
    /// OFF: message unchanged (C2). ON + non-empty code: message + " (کد: " + code + ")" (Q1).
    /// ON + missing/empty code: message only (C7).
    /// </summary>
    public static string Format(string message, string? code, bool settingOn)
    {
        if (!settingOn)
        {
            return message;
        }

        if (string.IsNullOrWhiteSpace(code))
        {
            return message;
        }

        return message + " (کد: " + code + ")";
    }
}
