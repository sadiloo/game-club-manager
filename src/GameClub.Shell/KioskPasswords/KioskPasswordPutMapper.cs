namespace GameClub.Shell.KioskPasswords;

public static class KioskPasswordPutMapper
{
    public static KioskPasswordPutResult Map(
        int statusCode,
        string? errorCode,
        string? serverMessage,
        bool serverStopped)
    {
        if (serverStopped)
        {
            return new KioskPasswordPutResult
            {
                StatusCode = statusCode,
                ServerMessage = KioskPasswordStrings.ErrOffline,
                SectionErrorNew = KioskPasswordStrings.ErrOffline,
                KeepOtherSectionFields = true,
            };
        }

        if (statusCode == 0)
        {
            return new KioskPasswordPutResult
            {
                StatusCode = 0,
                SectionErrorNew = KioskPasswordStrings.ErrGeneric,
                KeepOtherSectionFields = true,
            };
        }

        if (statusCode == 401)
        {
            return new KioskPasswordPutResult
            {
                StatusCode = 401,
                ReturnToLogin = true,
                ClearAllFields = true,
            };
        }

        if (statusCode == 403)
        {
            return new KioskPasswordPutResult
            {
                StatusCode = 403,
                SectionErrorNew = KioskPasswordStrings.ErrRole,
            };
        }

        if (statusCode == 204)
        {
            return new KioskPasswordPutResult
            {
                StatusCode = 204,
                MarkSectionSet = true,
                UseChangeButton = true,
                ClearAllFields = false,
            };
        }

        if (statusCode == 400 && errorCode == "kiosk_passwords_must_differ")
        {
            return new KioskPasswordPutResult
            {
                StatusCode = 400,
                ErrorCode = errorCode,
                SectionErrorNew = string.IsNullOrWhiteSpace(serverMessage)
                    ? KioskPasswordStrings.ErrMustDiffer
                    : serverMessage,
            };
        }

        if (statusCode == 400 && errorCode == "kiosk_old_password_wrong")
        {
            return new KioskPasswordPutResult
            {
                StatusCode = 400,
                ErrorCode = errorCode,
                SectionErrorOld = PickPersianOrFallback(serverMessage, KioskPasswordStrings.ErrOldWrong),
                ClearOldField = true,
                FocusOldField = true,
                KeepOtherSectionFields = true,
            };
        }

        if (statusCode == 400 && errorCode == "kiosk_old_password_required")
        {
            return new KioskPasswordPutResult
            {
                StatusCode = 400,
                ErrorCode = errorCode,
                SectionErrorOld = PickPersianOrFallback(serverMessage, KioskPasswordStrings.ErrOldEmpty),
                FocusOldField = true,
                KeepOtherSectionFields = true,
            };
        }

        return new KioskPasswordPutResult
        {
            StatusCode = statusCode,
            ErrorCode = errorCode,
            ServerMessage = serverMessage,
            SectionErrorNew = serverMessage ?? KioskPasswordStrings.ErrGeneric,
            KeepOtherSectionFields = true,
        };
    }

    private static string PickPersianOrFallback(string? serverMessage, string fallback)
    {
        if (string.IsNullOrWhiteSpace(serverMessage))
        {
            return fallback;
        }

        var text = serverMessage!;
        var hasPersian = false;
        foreach (var ch in text)
        {
            if (ch >= '\u0600' && ch <= '\u06FF')
            {
                hasPersian = true;
                break;
            }
        }

        return hasPersian ? text : fallback;
    }
}