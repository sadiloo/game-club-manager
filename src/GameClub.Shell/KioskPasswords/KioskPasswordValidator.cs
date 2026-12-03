namespace GameClub.Shell.KioskPasswords;

public static class KioskPasswordValidator
{
    public static string? Validate(
        bool showOldField,
        string? oldPassword,
        string? newPassword,
        string? repeatPassword)
    {
        if (showOldField && string.IsNullOrEmpty(oldPassword))
        {
            return KioskPasswordStrings.ErrOldEmpty;
        }

        if (string.IsNullOrEmpty(newPassword))
        {
            return KioskPasswordStrings.ErrNewEmpty;
        }

        if (newPassword!.Length < 6)
        {
            return KioskPasswordStrings.ErrTooShort;
        }

        if (newPassword.Length > KioskPasswordRules.MaxLength)
        {
            return KioskPasswordStrings.ErrCharset;
        }

        if (!IsLatinLettersAndDigitsOnly(newPassword))
        {
            return KioskPasswordStrings.ErrCharset;
        }

        if (string.IsNullOrEmpty(repeatPassword))
        {
            return KioskPasswordStrings.ErrRepeatEmpty;
        }

        if (!string.Equals(newPassword, repeatPassword, StringComparison.Ordinal))
        {
            return KioskPasswordStrings.ErrMismatch;
        }

        return null;
    }

    internal static bool IsLatinLettersAndDigitsOnly(string value)
    {
        foreach (var ch in value)
        {
            if (!IsLatinLetterOrDigit(ch))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsLatinLetterOrDigit(char ch)
        => (ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9');
}