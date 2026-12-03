using System;

namespace GameClub.Shell.KioskPasswords;

public static class KioskPasswordLoginMapper
{
    public static KioskPasswordLoginResult MapHttpResponse(
        int statusCode,
        string? role,
        string? username,
        string? serverMessage,
        bool serverStopped)
    {
        if (serverStopped)
        {
            return new KioskPasswordLoginResult
            {
                Kind = KioskPasswordLoginOutcomeKind.Offline,
                Message = KioskPasswordStrings.ErrOffline,
                NextStep = KioskPasswordDialogStep.Login,
            };
        }

        if (statusCode == 0)
        {
            return new KioskPasswordLoginResult
            {
                Kind = KioskPasswordLoginOutcomeKind.Generic,
                Message = KioskPasswordStrings.ErrGeneric,
                NextStep = KioskPasswordDialogStep.Login,
            };
        }

        if (statusCode == 429)
        {
            return new KioskPasswordLoginResult
            {
                Kind = KioskPasswordLoginOutcomeKind.Locked,
                Message = string.IsNullOrWhiteSpace(serverMessage) ? KioskPasswordStrings.ErrLocked : serverMessage,
                NextStep = KioskPasswordDialogStep.Login,
                ClearPasswordField = true,
            };
        }

        if (statusCode == 401)
        {
            return new KioskPasswordLoginResult
            {
                Kind = KioskPasswordLoginOutcomeKind.InvalidLogin,
                Message = KioskPasswordStrings.ErrInvalidLogin,
                NextStep = KioskPasswordDialogStep.Login,
                ClearPasswordField = true,
            };
        }

        if (statusCode == 200 && string.Equals(role, "Operator", StringComparison.OrdinalIgnoreCase))
        {
            return new KioskPasswordLoginResult
            {
                Kind = KioskPasswordLoginOutcomeKind.RoleDenied,
                Message = KioskPasswordStrings.ErrRole,
                CallerRole = KioskPasswordCallerRole.Operator,
                DiscardCookie = true,
                NextStep = KioskPasswordDialogStep.Login,
            };
        }

        if (statusCode == 200 && (string.Equals(role, "Manager", StringComparison.OrdinalIgnoreCase)
                                  || string.Equals(role, "Owner", StringComparison.OrdinalIgnoreCase)))
        {
            var caller = string.Equals(role, "Owner", StringComparison.OrdinalIgnoreCase)
                ? KioskPasswordCallerRole.Owner
                : KioskPasswordCallerRole.Manager;
            return new KioskPasswordLoginResult
            {
                Kind = KioskPasswordLoginOutcomeKind.SuccessManagerOrOwner,
                Username = username,
                CallerRole = caller,
                NextStep = KioskPasswordDialogStep.Credentials,
            };
        }

        return new KioskPasswordLoginResult
        {
            Kind = KioskPasswordLoginOutcomeKind.Generic,
            Message = KioskPasswordStrings.ErrGeneric,
            NextStep = KioskPasswordDialogStep.Login,
        };
    }
}