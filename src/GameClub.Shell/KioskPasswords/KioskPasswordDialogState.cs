using System;
using System.Collections.Generic;

namespace GameClub.Shell.KioskPasswords;

public sealed class KioskPasswordDialogState
{
    private readonly Dictionary<string, string> _secretBuffers = new(StringComparer.Ordinal);

    public KioskPasswordDialogModel Model { get; } = new();

    public void ApplyLogin(KioskPasswordLoginResult result)
    {
        Model.Step = result.NextStep;
        Model.LoginError = result.Message;
        Model.SignedInUsername = result.Username;
        Model.CallerRole = result.CallerRole;

        if (result.DiscardCookie)
        {
            Model.HasCookie = false;
        }
        else if (result.Kind == KioskPasswordLoginOutcomeKind.SuccessManagerOrOwner)
        {
            Model.HasCookie = true;
        }

        if (result.ClearPasswordField)
        {
            ClearBuffer("login.password");
        }
    }

    public void ApplyCredentialStatus(bool managerSet, bool operatorSet)
    {
        Model.Manager.RoleSet = managerSet;
        Model.Operator.RoleSet = operatorSet;
        RefreshOldFieldVisibility();
    }

    public void RefreshOldFieldVisibility()
    {
        var showForManager = Model.CallerRole == KioskPasswordCallerRole.Manager && Model.Manager.RoleSet;
        var showForOperator = Model.CallerRole == KioskPasswordCallerRole.Manager && Model.Operator.RoleSet;
        Model.Manager.ShowOldField = showForManager;
        Model.Operator.ShowOldField = showForOperator;
    }

    public static bool ShouldShowOldField(KioskPasswordCallerRole callerRole, bool roleSet)
        => callerRole == KioskPasswordCallerRole.Manager && roleSet;

    public void BeginSaving(KioskPasswordSectionRole role)
    {
        var section = GetSection(role);
        section.Saving = true;
    }

    public void EndSaving(KioskPasswordSectionRole role)
    {
        GetSection(role).Saving = false;
    }

    public bool IsSectionDisabledWhileOtherSaving(KioskPasswordSectionRole role)
    {
        var managerSaving = Model.Manager.Saving;
        var operatorSaving = Model.Operator.Saving;
        return role switch
        {
            KioskPasswordSectionRole.Manager => operatorSaving,
            KioskPasswordSectionRole.Operator => managerSaving,
            _ => false,
        };
    }

    public void ApplyPutResult(KioskPasswordSectionRole role, KioskPasswordPutResult result)
    {
        var section = GetSection(role);
        if (result.ReturnToLogin)
        {
            Model.Step = KioskPasswordDialogStep.Login;
            Model.HasCookie = false;
            Model.LoginError = KioskPasswordStrings.ErrRelogin;
            Model.CallerRole = KioskPasswordCallerRole.Unknown;
            Model.SignedInUsername = null;
            ClearAllSecrets();
            return;
        }

        if (result.StatusCode == 204)
        {
            section.RoleSet = true;
            section.ErrorNew = null;
            section.ErrorOld = null;
            section.Old = null;
            section.New = null;
            section.Repeat = null;
            ClearBuffer(OldKey(role));
            ClearBuffer(NewKey(role));
            ClearBuffer(RepeatKey(role));
            RefreshOldFieldVisibility();
            return;
        }

        if (!string.IsNullOrEmpty(result.SectionErrorOld))
        {
            section.ErrorOld = result.SectionErrorOld;
            section.ErrorNew = null;
            if (result.ClearOldField)
            {
                section.Old = null;
                ClearBuffer(OldKey(role));
            }
        }
        else if (!string.IsNullOrEmpty(result.SectionErrorNew))
        {
            section.ErrorNew = result.SectionErrorNew;
        }
    }

    public void DisposeSecrets()
    {
        ClearAllSecrets();
        Model.HasCookie = false;
    }

    private void ClearAllSecrets()
    {
        Model.Manager.Old = null;
        Model.Manager.New = null;
        Model.Manager.Repeat = null;
        Model.Operator.Old = null;
        Model.Operator.New = null;
        Model.Operator.Repeat = null;
        _secretBuffers.Clear();
    }

    private KioskPasswordSectionUiState GetSection(KioskPasswordSectionRole role)
        => role == KioskPasswordSectionRole.Manager ? Model.Manager : Model.Operator;

    public void RememberSecret(string key, string value) => _secretBuffers[key] = value;

    private void ClearBuffer(string key) => _secretBuffers.Remove(key);

    private static string OldKey(KioskPasswordSectionRole role)
        => role == KioskPasswordSectionRole.Manager ? "manager.old" : "operator.old";

    private static string NewKey(KioskPasswordSectionRole role)
        => role == KioskPasswordSectionRole.Manager ? "manager.new" : "operator.new";

    private static string RepeatKey(KioskPasswordSectionRole role)
        => role == KioskPasswordSectionRole.Manager ? "manager.repeat" : "operator.repeat";
}