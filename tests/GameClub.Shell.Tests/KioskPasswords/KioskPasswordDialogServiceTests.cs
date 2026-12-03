using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using GameClub.Shell.KioskPasswords;
using Xunit;

namespace GameClub.Shell.Tests.KioskPasswords;

public sealed class KioskPasswordDialogServiceTests
{
    [Fact]
    public void kioskpw_login_validator_empty_username_shows_username_empty_before_http()
    {
        var service = CreateService(new OkStubHandler());
        var result = service.ValidateLoginFields("", "pin");
        Assert.Equal(KioskPasswordStrings.ErrUsernameEmpty, result.LoginError);
        Assert.False(result.ProceedToHttp);
        Assert.True(result.FocusUsername);
    }

    [Fact]
    public void kioskpw_login_validator_empty_password_shows_password_empty()
    {
        var service = CreateService(new OkStubHandler());
        var result = service.ValidateLoginFields("mgr", "");
        Assert.Equal(KioskPasswordStrings.ErrPasswordEmpty, result.LoginError);
        Assert.False(result.ProceedToHttp);
    }

    [Fact]
    public async Task kioskpw_dialog_service_operator_login_discards_cookie_and_stays_on_step1()
    {
        var handler = new OperatorLoginStubHandler();
        var client = new KioskPasswordApiClient(handler);
        client.DiscardCookie();
        var service = new KioskPasswordDialogService(new KioskPasswordDialogState(), client, () => true);
        var result = await service.LoginAsync("op", "1234", CancellationToken.None);
        Assert.False(result.GoToCredentials);
        Assert.Equal(KioskPasswordStrings.ErrRole, result.LoginError);
        Assert.Equal(KioskPasswordDialogStep.Login, service.State.Model.Step);
        Assert.False(service.State.Model.HasCookie);
        Assert.Equal(0, client.CookieCountForTests);
    }

    [Fact]
    public async Task kioskpw_dialog_service_step2_only_after_credentials_get_succeeds()
    {
        var handler = new LoginOkGetCredentialsFailsStubHandler();
        var service = CreateService(handler);
        var result = await service.LoginAsync("mgr", "1234", CancellationToken.None);
        Assert.False(result.GoToCredentials);
        Assert.Equal(KioskPasswordStrings.ErrGeneric, result.LoginError);
        Assert.Equal(KioskPasswordDialogStep.Login, service.State.Model.Step);
        Assert.False(service.State.Model.HasCookie);
    }

    [Fact]
    public async Task kioskpw_dialog_service_put_401_relogin_recreates_client_and_clears_state()
    {
        var handler = new UnauthorizedPutStubHandler();
        var service = CreateService(handler);
        service.State.Model.Step = KioskPasswordDialogStep.Credentials;
        service.State.Model.CallerRole = KioskPasswordCallerRole.Manager;
        service.State.Model.Manager.RoleSet = true;
        service.State.Model.Manager.ShowOldField = true;
        service.State.Model.HasCookie = true;
        service.State.Model.Manager.New = "sekret";

        var result = await service.SaveSectionAsync(
            KioskPasswordSectionRole.Manager,
            "old",
            "Abc123",
            "Abc123",
            CancellationToken.None);

        Assert.True(result.ReturnToLogin);
        Assert.Equal(KioskPasswordStrings.ErrRelogin, result.LoginError);
        Assert.Equal(KioskPasswordDialogStep.Login, service.State.Model.Step);
        Assert.False(service.State.Model.HasCookie);
        Assert.Null(service.State.Model.Manager.New);
    }

    [Fact]
    public void kioskpw_put_mapper_401_sets_relogin_on_dialog_state()
    {
        var state = new KioskPasswordDialogState();
        state.Model.Step = KioskPasswordDialogStep.Credentials;
        var mapped = KioskPasswordPutMapper.Map(401, null, null, false);
        state.ApplyPutResult(KioskPasswordSectionRole.Manager, mapped);
        Assert.Equal(KioskPasswordDialogStep.Login, state.Model.Step);
        Assert.Equal(KioskPasswordStrings.ErrRelogin, state.Model.LoginError);
    }

    [Fact]
    public void kioskpw_put_mapper_old_wrong_falls_back_when_server_message_is_english_only()
    {
        var mapped = KioskPasswordPutMapper.Map(400, "kiosk_old_password_wrong", "wrong password", false);
        Assert.Equal(KioskPasswordStrings.ErrOldWrong, mapped.SectionErrorOld);
    }

    [Fact]
    public async Task kioskpw_dialog_service_after_first_create_shows_old_field_without_relogin()
    {
        var handler = new FirstCreateStubHandler();
        var service = CreateService(handler);
        service.State.Model.Step = KioskPasswordDialogStep.Credentials;
        service.State.Model.CallerRole = KioskPasswordCallerRole.Manager;
        service.State.Model.Manager.RoleSet = false;
        service.State.Model.Manager.ShowOldField = false;
        var save = await service.SaveSectionAsync(
            KioskPasswordSectionRole.Manager,
            null,
            "Abc123",
            "Abc123",
            CancellationToken.None);
        Assert.True(save.Success);
        Assert.True(service.State.Model.Manager.ShowOldField);
    }

    [Fact]
    public async Task kioskpw_dialog_service_login_when_server_stopped_shows_offline_without_throw()
    {
        var handler = new ThrowingStubHandler();
        var service = new KioskPasswordDialogService(new KioskPasswordDialogState(), new KioskPasswordApiClient(handler), () => false);
        var result = await service.LoginAsync("mgr", "1234", CancellationToken.None);
        Assert.Equal(KioskPasswordStrings.ErrOffline, result.LoginError);
        Assert.False(result.GoToCredentials);
    }

    [Fact]
    public async Task kioskpw_dialog_service_save_when_server_stopped_shows_offline_without_throw()
    {
        var service = new KioskPasswordDialogService(
            new KioskPasswordDialogState(),
            new KioskPasswordApiClient(new ThrowingStubHandler()),
            () => false);
        service.State.Model.Step = KioskPasswordDialogStep.Credentials;
        service.State.Model.CallerRole = KioskPasswordCallerRole.Manager;
        service.State.Model.Manager.RoleSet = false;
        var result = await service.SaveSectionAsync(
            KioskPasswordSectionRole.Manager,
            null,
            "Abc123",
            "Abc123",
            CancellationToken.None);
        Assert.Equal(KioskPasswordStrings.ErrOffline, result.SectionError);
        Assert.True(result.ErrorOnNewField);
    }

    [Fact]
    public async Task kioskpw_dialog_service_server_persian_old_wrong_message_shown_in_dialog()
    {
        const string persian = "رمز فعلی کیوسک نادرست است.";
        var handler = new PersianOldWrongPutStubHandler(persian);
        var service = CreateService(handler);
        service.State.Model.Step = KioskPasswordDialogStep.Credentials;
        service.State.Model.CallerRole = KioskPasswordCallerRole.Manager;
        service.State.Model.Manager.RoleSet = true;
        service.State.Model.Manager.ShowOldField = true;
        var result = await service.SaveSectionAsync(
            KioskPasswordSectionRole.Manager,
            "bad",
            "Abc123",
            "Abc123",
            CancellationToken.None);
        Assert.Equal(persian, result.SectionError);
        Assert.True(result.ErrorOnOldField);
    }

    [Fact]
    public async Task kioskpw_dialog_service_login_transient_failure_sets_generic_error_without_throw()
    {
        var service = CreateService(new ThrowingStubHandler());
        var result = await service.LoginAsync("mgr", "1234", CancellationToken.None);
        Assert.Equal(KioskPasswordStrings.ErrGeneric, result.LoginError);
    }

    [Fact]
    public async Task kioskpw_dialog_service_save_transient_failure_sets_generic_under_section_without_throw()
    {
        var service = CreateService(new ThrowingStubHandler());
        service.State.Model.Step = KioskPasswordDialogStep.Credentials;
        service.State.Model.CallerRole = KioskPasswordCallerRole.Manager;
        service.State.Model.Manager.RoleSet = false;
        var result = await service.SaveSectionAsync(
            KioskPasswordSectionRole.Manager,
            null,
            "Abc123",
            "Abc123",
            CancellationToken.None);
        Assert.Equal(KioskPasswordStrings.ErrGeneric, result.SectionError);
        Assert.True(result.ErrorOnNewField);
    }

    [Fact]
    public async Task kioskpw_dialog_service_old_wrong_focuses_old_field()
    {
        var handler = new OldWrongPutStubHandler();
        var service = CreateService(handler);
        service.State.Model.Step = KioskPasswordDialogStep.Credentials;
        service.State.Model.CallerRole = KioskPasswordCallerRole.Manager;
        service.State.Model.Manager.RoleSet = true;
        service.State.Model.Manager.ShowOldField = true;
        var result = await service.SaveSectionAsync(
            KioskPasswordSectionRole.Manager,
            "bad",
            "Abc123",
            "Abc123",
            CancellationToken.None);
        Assert.Equal(KioskPasswordStrings.ErrOldWrong, result.SectionError);
        Assert.True(result.FocusOldField);
        Assert.True(result.ErrorOnOldField);
    }

    [Fact]
    public async Task kioskpw_dialog_service_parallel_save_sends_exactly_one_put()
    {
        var handler = new CountingPutStubHandler();
        var service = CreateService(handler);
        service.State.Model.Step = KioskPasswordDialogStep.Credentials;
        service.State.Model.CallerRole = KioskPasswordCallerRole.Manager;
        service.State.Model.Manager.RoleSet = false;
        var first = service.SaveSectionAsync(
            KioskPasswordSectionRole.Manager,
            null,
            "Abc123",
            "Abc123",
            CancellationToken.None);
        var second = service.SaveSectionAsync(
            KioskPasswordSectionRole.Manager,
            null,
            "Abc123",
            "Abc123",
            CancellationToken.None);
        await Task.WhenAll(first, second);
        Assert.Equal(1, handler.PutCount);
    }

    [Fact]
    public async Task kioskpw_dialog_service_saving_guard_ignores_second_parallel_save()
    {
        var handler = new SlowPutStubHandler();
        var service = CreateService(handler);
        service.State.Model.Step = KioskPasswordDialogStep.Credentials;
        service.State.Model.CallerRole = KioskPasswordCallerRole.Manager;
        service.State.Model.Manager.RoleSet = false;
        service.State.Model.Manager.ShowOldField = false;
        service.State.BeginSaving(KioskPasswordSectionRole.Manager);
        var second = await service.SaveSectionAsync(
            KioskPasswordSectionRole.Manager,
            null,
            "Abc123",
            "Abc123",
            CancellationToken.None);
        Assert.True(second.IgnoredBecauseSaving);
    }

    private static KioskPasswordDialogService CreateService(HttpMessageHandler handler)
    {
        var client = new KioskPasswordApiClient(handler);
        return new KioskPasswordDialogService(new KioskPasswordDialogState(), client, () => true);
    }

    private sealed class OkStubHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"role":"Manager","username":"mgr"}""", Encoding.UTF8, "application/json"),
            });
    }

    private sealed class LoginOkGetCredentialsFailsStubHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Get
                && request.RequestUri?.AbsolutePath.Contains("kiosk-credentials", StringComparison.Ordinal) == true)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"role":"Manager","username":"mgr"}""", Encoding.UTF8, "application/json"),
            });
        }
    }

    private sealed class OperatorLoginStubHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"role":"Operator","username":"op"}""", Encoding.UTF8, "application/json"),
            });
    }

    private sealed class UnauthorizedPutStubHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Put)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"managerSet":true,"operatorSet":false}""", Encoding.UTF8, "application/json"),
            });
        }
    }

    private sealed class FirstCreateStubHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Put)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"managerSet":true,"operatorSet":false}""", Encoding.UTF8, "application/json"),
            });
        }
    }

    private sealed class SlowPutStubHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(50, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }
    }

    private sealed class ThrowingStubHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => throw new HttpRequestException("simulated unreachable");
    }

    private sealed class PersianOldWrongPutStubHandler(string persianMessage) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Put)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)
                {
                    Content = new StringContent(
                        $$"""{"code":"kiosk_old_password_wrong","message":{{JsonSerializer.Serialize(persianMessage)}}}""",
                        Encoding.UTF8,
                        "application/json"),
                });
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"managerSet":true,"operatorSet":false}""", Encoding.UTF8, "application/json"),
            });
        }
    }

    private sealed class OldWrongPutStubHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Put)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)
                {
                    Content = new StringContent(
                        """{"code":"kiosk_old_password_wrong","message":"رمز فعلی اشتباه است."}""",
                        Encoding.UTF8,
                        "application/json"),
                });
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"managerSet":true,"operatorSet":false}""", Encoding.UTF8, "application/json"),
            });
        }
    }

    private sealed class CountingPutStubHandler : HttpMessageHandler
    {
        private int _putCount;

        public int PutCount => _putCount;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Put)
            {
                Interlocked.Increment(ref _putCount);
                await Task.Delay(30, cancellationToken);
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"managerSet":false,"operatorSet":false}""", Encoding.UTF8, "application/json"),
            };
        }
    }
}