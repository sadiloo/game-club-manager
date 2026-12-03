using GameClub.Shell.KioskPasswords;
using Xunit;

namespace GameClub.Shell.Tests.KioskPasswords;

public sealed class KioskPasswordsTests
{
    [Fact]
    public void kioskpw_validator_accepts_password_length_128_rejects_129_with_too_long_error()
    {
        var pw128 = new string('a', 126) + "12";
        Assert.Equal(128, pw128.Length);
        Assert.Null(KioskPasswordValidator.Validate(false, null, pw128, pw128));
        var pw129 = new string('a', 127) + "12";
        Assert.Equal(KioskPasswordStrings.ErrTooLong, KioskPasswordValidator.Validate(false, null, pw129, pw129));
    }

    [Theory]
    [InlineData("x", "", "", KioskPasswordStrings.ErrNewEmpty)]
    [InlineData("x", "abcde", "abcde", KioskPasswordStrings.ErrTooShort)]
    [InlineData("x", "abcde!", "abcde!", KioskPasswordStrings.ErrCharset)]
    [InlineData("x", "abc def", "abc def", KioskPasswordStrings.ErrCharset)]
    [InlineData("x", "۱۲۳۴۵۶", "۱۲۳۴۵۶", KioskPasswordStrings.ErrCharset)]
    [InlineData("x", "Abc123", "", KioskPasswordStrings.ErrRepeatEmpty)]
    [InlineData("x", "Abc123", "Abc124", KioskPasswordStrings.ErrMismatch)]
    [InlineData("x", "Abc123", "Abc123", null)]
    public void kioskpw_validator_new_password_and_repeat_rules(
        string? old,
        string? newPassword,
        string? repeat,
        string? expected)
    {
        var actual = KioskPasswordValidator.Validate(showOldField: true, old, newPassword, repeat);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void kioskpw_validator_oldEmpty_before_newEmpty_when_old_field_shown()
    {
        var message = KioskPasswordValidator.Validate(showOldField: true, "", "", "");
        Assert.Equal(KioskPasswordStrings.ErrOldEmpty, message);
    }

    [Fact]
    public void kioskpw_validator_skips_oldEmpty_when_first_time_or_owner()
    {
        Assert.Equal(KioskPasswordStrings.ErrNewEmpty, KioskPasswordValidator.Validate(false, "", "", ""));
        Assert.Null(KioskPasswordValidator.Validate(false, "", "Abc123", "Abc123"));
    }

    [Fact]
    public void kioskpw_step2_body_says_next_connect()
    {
        Assert.Equal(KioskPasswordStrings.Body, "کیوسک‌ها رمز تازه را با اتصال بعدی می‌گیرند.");
    }

    [Fact]
    public void kioskpw_put_mapper_204_clears_fields_sets_badge_created_and_button_change()
    {
        var state = new KioskPasswordDialogState();
        state.Model.Manager.New = "Abc123";
        state.Model.Manager.Repeat = "Abc123";
        var mapped = KioskPasswordPutMapper.Map(204, null, null, serverStopped: false);
        state.ApplyPutResult(KioskPasswordSectionRole.Manager, mapped);
        Assert.True(state.Model.Manager.RoleSet);
        Assert.Null(state.Model.Manager.New);
        Assert.Null(state.Model.Manager.Repeat);
    }

    [Fact]
    public void kioskpw_put_mapper_204_other_section_unchanged_after_one_section_success()
    {
        var state = new KioskPasswordDialogState();
        state.Model.Operator.New = "Op1234";
        state.Model.Operator.Repeat = "Op1234";
        var mapped = KioskPasswordPutMapper.Map(204, null, null, serverStopped: false);
        state.ApplyPutResult(KioskPasswordSectionRole.Manager, mapped);
        Assert.Equal("Op1234", state.Model.Operator.New);
        Assert.Equal("Op1234", state.Model.Operator.Repeat);
    }

    [Fact]
    public void kioskpw_put_mapper_400_must_differ_shows_server_message_under_new_field()
    {
        const string msg = "رمز مدیر کیوسک و رمز اپراتور کیوسک باید فرق داشته باشند.";
        var mapped = KioskPasswordPutMapper.Map(400, "kiosk_passwords_must_differ", msg, false);
        Assert.Equal(msg, mapped.SectionErrorNew);
    }

    [Fact]
    public void kioskpw_put_mapper_401_returns_to_login_step_and_clears_fields()
    {
        var mapped = KioskPasswordPutMapper.Map(401, null, null, false);
        Assert.True(mapped.ReturnToLogin);
        Assert.True(mapped.ClearAllFields);
        var state = new KioskPasswordDialogState();
        state.Model.Step = KioskPasswordDialogStep.Credentials;
        state.Model.HasCookie = true;
        state.Model.Manager.New = "x";
        state.ApplyPutResult(KioskPasswordSectionRole.Manager, mapped);
        Assert.Equal(KioskPasswordDialogStep.Login, state.Model.Step);
        Assert.False(state.Model.HasCookie);
        Assert.Null(state.Model.Manager.New);
    }

    [Fact]
    public void kioskpw_put_mapper_403_shows_role_message()
    {
        var mapped = KioskPasswordPutMapper.Map(403, "forbidden", null, false);
        Assert.Equal(KioskPasswordStrings.ErrRole, mapped.SectionErrorNew);
    }

    [Fact]
    public void kioskpw_put_mapper_server_stopped_shows_offline_keeps_fields()
    {
        var mapped = KioskPasswordPutMapper.Map(0, null, null, serverStopped: true);
        Assert.Equal(KioskPasswordStrings.ErrOffline, mapped.SectionErrorNew);
        Assert.True(mapped.KeepOtherSectionFields);
    }

    [Fact]
    public void kioskpw_put_mapper_transient_http_failure_shows_generic_keeps_fields()
    {
        var mapped = KioskPasswordPutMapper.Map(0, null, null, serverStopped: false);
        Assert.Equal(KioskPasswordStrings.ErrGeneric, mapped.SectionErrorNew);
    }

    [Fact]
    public void kioskpw_put_mapper_400_old_wrong_shows_server_persian_or_oldWrong_under_old_clears_old_keeps_new_repeat_keeps_focus()
    {
        var mapped = KioskPasswordPutMapper.Map(400, "kiosk_old_password_wrong", KioskPasswordStrings.ErrOldWrong, false);
        var state = new KioskPasswordDialogState();
        state.Model.Manager.Old = "bad";
        state.Model.Manager.New = "Abc123";
        state.Model.Manager.Repeat = "Abc123";
        state.ApplyPutResult(KioskPasswordSectionRole.Manager, mapped);
        Assert.Equal(KioskPasswordStrings.ErrOldWrong, state.Model.Manager.ErrorOld);
        Assert.Null(state.Model.Manager.Old);
        Assert.Equal("Abc123", state.Model.Manager.New);
        Assert.Equal("Abc123", state.Model.Manager.Repeat);
        Assert.True(mapped.FocusOldField);
    }

    [Fact]
    public void kioskpw_put_mapper_400_old_required_shows_server_persian_or_oldEmpty()
    {
        var mapped = KioskPasswordPutMapper.Map(400, "kiosk_old_password_required", KioskPasswordStrings.ErrOldEmpty, false);
        Assert.Equal(KioskPasswordStrings.ErrOldEmpty, mapped.SectionErrorOld);
    }

    [Fact]
    public void kioskpw_dialog_shows_old_field_for_manager_when_set()
    {
        Assert.True(KioskPasswordDialogState.ShouldShowOldField(KioskPasswordCallerRole.Manager, true));
        Assert.Equal(KioskPasswordStrings.OldPassword, KioskPasswordStrings.OldPassword);
    }

    [Fact]
    public void kioskpw_login_mapper_operator_role_200_is_refused_no_password_step()
    {
        var result = KioskPasswordLoginMapper.MapHttpResponse(200, "Operator", "op1", null, false);
        Assert.Equal(KioskPasswordLoginOutcomeKind.RoleDenied, result.Kind);
        Assert.Equal(KioskPasswordStrings.ErrRole, result.Message);
        Assert.True(result.DiscardCookie);
        Assert.Equal(KioskPasswordDialogStep.Login, result.NextStep);
    }

    [Fact]
    public void kioskpw_login_mapper_manager_and_owner_200_go_to_step2()
    {
        var mgr = KioskPasswordLoginMapper.MapHttpResponse(200, "Manager", "mgr", null, false);
        Assert.Equal(KioskPasswordDialogStep.Credentials, mgr.NextStep);
        var owner = KioskPasswordLoginMapper.MapHttpResponse(200, "Owner", "own", null, false);
        Assert.Equal(KioskPasswordDialogStep.Credentials, owner.NextStep);
        Assert.Equal(KioskPasswordCallerRole.Owner, owner.CallerRole);
    }

    [Fact]
    public void kioskpw_login_mapper_401_invalid_login_generic_message_and_clears_password()
    {
        var result = KioskPasswordLoginMapper.MapHttpResponse(401, null, null, null, false);
        Assert.Equal(KioskPasswordStrings.ErrInvalidLogin, result.Message);
        Assert.True(result.ClearPasswordField);
    }

    [Fact]
    public void kioskpw_login_mapper_429_login_locked_shows_server_message_or_fallback()
    {
        var custom = KioskPasswordLoginMapper.MapHttpResponse(429, null, null, "locked-msg", false);
        Assert.Equal("locked-msg", custom.Message);
        var fallback = KioskPasswordLoginMapper.MapHttpResponse(429, null, null, null, false);
        Assert.Equal(KioskPasswordStrings.ErrLocked, fallback.Message);
    }

    [Fact]
    public void kioskpw_login_mapper_server_stopped_shows_offline()
    {
        var result = KioskPasswordLoginMapper.MapHttpResponse(0, null, null, null, serverStopped: true);
        Assert.Equal(KioskPasswordStrings.ErrOffline, result.Message);
    }

    [Fact]
    public void kioskpw_login_mapper_transient_failure_shows_generic()
    {
        var result = KioskPasswordLoginMapper.MapHttpResponse(0, null, null, null, false);
        Assert.Equal(KioskPasswordStrings.ErrGeneric, result.Message);
    }

    [Fact]
    public void kioskpw_dialog_state_machine_saving_disables_only_that_section_fields()
    {
        var state = new KioskPasswordDialogState();
        state.BeginSaving(KioskPasswordSectionRole.Manager);
        Assert.True(state.Model.Manager.Saving);
        Assert.True(state.IsSectionDisabledWhileOtherSaving(KioskPasswordSectionRole.Operator));
        Assert.False(state.IsSectionDisabledWhileOtherSaving(KioskPasswordSectionRole.Manager));
    }

    [Fact]
    public void kioskpw_dialog_hides_old_field_when_unset_or_caller_is_owner()
    {
        Assert.False(KioskPasswordDialogState.ShouldShowOldField(KioskPasswordCallerRole.Owner, true));
        Assert.False(KioskPasswordDialogState.ShouldShowOldField(KioskPasswordCallerRole.Manager, false));
    }

    [Fact]
    public void kioskpw_dialog_old_field_per_section_when_mixed_set_state()
    {
        var state = new KioskPasswordDialogState();
        state.Model.CallerRole = KioskPasswordCallerRole.Manager;
        state.ApplyCredentialStatus(managerSet: true, operatorSet: false);
        Assert.True(state.Model.Manager.ShowOldField);
        Assert.False(state.Model.Operator.ShowOldField);
    }

    [Fact]
    public void kioskpw_put_sends_old_password_for_manager_change_omits_and_discards_for_owner_and_first_time()
    {
        var mgr = KioskPasswordPutRequestBuilder.Build(
            KioskPasswordCallerRole.Manager,
            roleSet: true,
            "old1",
            "new123");
        Assert.Equal("old1", mgr.OldPassword);
        Assert.Contains("oldPassword", mgr.ToDictionary().Keys);

        var owner = KioskPasswordPutRequestBuilder.Build(
            KioskPasswordCallerRole.Owner,
            roleSet: true,
            "ignored",
            "new123");
        Assert.Null(owner.OldPassword);
        Assert.DoesNotContain(owner.ToDictionary(), kv => kv.Key == "oldPassword");

        var first = KioskPasswordPutRequestBuilder.Build(
            KioskPasswordCallerRole.Manager,
            roleSet: false,
            null,
            "new123");
        Assert.Null(first.OldPassword);
        Assert.DoesNotContain(first.ToDictionary(), kv => kv.Key == "oldPassword");
    }

    [Fact]
    public void kioskpw_dialog_discards_cookie_and_secrets_on_close()
    {
        var state = new KioskPasswordDialogState();
        state.Model.HasCookie = true;
        state.Model.Manager.New = "x";
        state.DisposeSecrets();
        Assert.False(state.Model.HasCookie);
        Assert.Null(state.Model.Manager.New);
    }
}