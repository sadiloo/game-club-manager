namespace GameClub.Shell.KioskPasswords;

public static class KioskPasswordLoginFieldValidator
{
    public static string? Validate(string? username, string? password)
    {
        if (string.IsNullOrWhiteSpace(username))
        {
            return KioskPasswordStrings.ErrUsernameEmpty;
        }

        if (string.IsNullOrEmpty(password))
        {
            return KioskPasswordStrings.ErrPasswordEmpty;
        }

        return null;
    }

    public static bool ShouldFocusUsername(string? username, string? password)
        => string.IsNullOrWhiteSpace(username);
}