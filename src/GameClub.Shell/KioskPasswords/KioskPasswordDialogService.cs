using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace GameClub.Shell.KioskPasswords;

public sealed class KioskPasswordDialogService : IDisposable
{
    private readonly KioskPasswordDialogState _state;
    private readonly KioskPasswordApiClient _client;
    private readonly Func<bool> _isServerRunning;

    public KioskPasswordDialogService(
        KioskPasswordDialogState state,
        KioskPasswordApiClient client,
        Func<bool>? isServerRunning = null)
    {
        _state = state;
        _client = client;
        _isServerRunning = isServerRunning ?? KioskPasswordSeams.IsServerRunning;
    }

    public KioskPasswordDialogState State => _state;

    public KioskPasswordLoginAttemptResult ValidateLoginFields(string? username, string? password)
    {
        var message = KioskPasswordLoginFieldValidator.Validate(username, password);
        if (message is null)
        {
            return new KioskPasswordLoginAttemptResult { ProceedToHttp = true };
        }

        return new KioskPasswordLoginAttemptResult
        {
            LoginError = message,
            FocusUsername = KioskPasswordLoginFieldValidator.ShouldFocusUsername(username, password),
        };
    }

    public async Task<KioskPasswordLoginAttemptResult> LoginAsync(
        string username,
        string password,
        CancellationToken ct)
    {
        var validation = ValidateLoginFields(username, password);
        if (!validation.ProceedToHttp)
        {
            return validation;
        }

        var stopped = !_isServerRunning();
        try
        {
            var response = await _client.PostLoginAsync(username, password, ct);
            string? role = null;
            string? uname = null;
            string? serverMessage = null;
            if (response.IsSuccessStatusCode)
            {
                var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                if (doc.RootElement.TryGetProperty("role", out var r))
                {
                    role = r.GetString();
                }

                if (doc.RootElement.TryGetProperty("username", out var u))
                {
                    uname = u.GetString();
                }
            }
            else if ((int)response.StatusCode == 429)
            {
                try
                {
                    var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                    if (doc.RootElement.TryGetProperty("message", out var m))
                    {
                        serverMessage = m.GetString();
                    }
                }
                catch
                {
                }
            }

            var mapped = KioskPasswordLoginMapper.MapHttpResponse(
                (int)response.StatusCode,
                role,
                uname,
                serverMessage,
                serverStopped: stopped);

            if (mapped.NextStep == KioskPasswordDialogStep.Credentials)
            {
                var status = await LoadCredentialStatusAsync(ct);
                if (status.Failed)
                {
                    _client.DiscardCookie();
                    return new KioskPasswordLoginAttemptResult
                    {
                        LoginError = status.ErrorMessage,
                        GoToCredentials = false,
                    };
                }

                _state.ApplyLogin(mapped);
                return new KioskPasswordLoginAttemptResult
                {
                    GoToCredentials = true,
                    SignedInUsername = mapped.Username,
                };
            }

            _state.ApplyLogin(mapped);
            if (mapped.DiscardCookie)
            {
                _client.DiscardCookie();
            }

            return new KioskPasswordLoginAttemptResult
            {
                LoginError = mapped.Message,
                ClearLoginPassword = mapped.ClearPasswordField,
                GoToCredentials = false,
                SignedInUsername = mapped.Username,
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch when (stopped)
        {
            var mapped = KioskPasswordLoginMapper.MapHttpResponse(0, null, null, null, serverStopped: true);
            _state.ApplyLogin(mapped);
            return new KioskPasswordLoginAttemptResult { LoginError = mapped.Message };
        }
        catch
        {
            var mapped = KioskPasswordLoginMapper.MapHttpResponse(0, null, null, null, serverStopped: false);
            _state.ApplyLogin(mapped);
            return new KioskPasswordLoginAttemptResult { LoginError = mapped.Message };
        }
    }

    public async Task<KioskPasswordLoadStatusResult> LoadCredentialStatusAsync(CancellationToken ct)
    {
        var stopped = !_isServerRunning();
        try
        {
            var response = await _client.GetCredentialsAsync(ct);
            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            {
                return HandleUnauthorizedLoad();
            }

            if (!response.IsSuccessStatusCode)
            {
                var message = stopped
                    ? KioskPasswordStrings.ErrOffline
                    : KioskPasswordStrings.ErrGeneric;
                return new KioskPasswordLoadStatusResult { Failed = true, ErrorMessage = message };
            }

            var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var managerSet = doc.RootElement.GetProperty("managerSet").GetBoolean();
            var operatorSet = doc.RootElement.GetProperty("operatorSet").GetBoolean();
            _state.ApplyCredentialStatus(managerSet, operatorSet);
            return new KioskPasswordLoadStatusResult
            {
                ManagerSet = managerSet,
                OperatorSet = operatorSet,
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch when (stopped)
        {
            return new KioskPasswordLoadStatusResult
            {
                Failed = true,
                ErrorMessage = KioskPasswordStrings.ErrOffline,
            };
        }
        catch
        {
            return new KioskPasswordLoadStatusResult
            {
                Failed = true,
                ErrorMessage = KioskPasswordStrings.ErrGeneric,
            };
        }
    }

    private KioskPasswordLoadStatusResult HandleUnauthorizedLoad()
    {
        var mapped = KioskPasswordPutMapper.Map(401, null, null, serverStopped: false);
        _state.ApplyPutResult(KioskPasswordSectionRole.Manager, mapped);
        _client.RecreateHttpClient();
        _state.DisposeSecrets();
        return new KioskPasswordLoadStatusResult
        {
            Failed = true,
            ReturnToLogin = true,
            ErrorMessage = KioskPasswordStrings.ErrRelogin,
        };
    }

    public async Task<KioskPasswordSaveSectionResult> SaveSectionAsync(
        KioskPasswordSectionRole sectionRole,
        string? oldPassword,
        string? newPassword,
        string? repeatPassword,
        CancellationToken ct)
    {
        if (_state.Model.Manager.Saving || _state.Model.Operator.Saving)
        {
            return new KioskPasswordSaveSectionResult { IgnoredBecauseSaving = true };
        }

        var section = sectionRole == KioskPasswordSectionRole.Manager
            ? _state.Model.Manager
            : _state.Model.Operator;
        var validation = KioskPasswordValidator.Validate(section.ShowOldField, oldPassword, newPassword, repeatPassword);
        if (validation is not null)
        {
            return new KioskPasswordSaveSectionResult { SectionError = validation, ErrorOnNewField = true };
        }

        _state.BeginSaving(sectionRole);
        var stopped = !_isServerRunning();
        try
        {
            var putBody = KioskPasswordPutRequestBuilder.Build(
                _state.Model.CallerRole,
                section.RoleSet,
                oldPassword,
                newPassword!);
            var json = System.Text.Json.JsonSerializer.Serialize(putBody.ToDictionary());
            var rolePath = sectionRole == KioskPasswordSectionRole.Manager ? "manager" : "operator";
            var response = await _client.PutCredentialAsync(rolePath, json, ct);
            string? code = null;
            string? message = null;
            if (!response.IsSuccessStatusCode)
            {
                try
                {
                    var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                    code = doc.RootElement.TryGetProperty("code", out var c) ? c.GetString() : null;
                    message = doc.RootElement.TryGetProperty("message", out var m) ? m.GetString() : null;
                }
                catch
                {
                }
            }

            var mapped = KioskPasswordPutMapper.Map((int)response.StatusCode, code, message, serverStopped: stopped);
            _state.ApplyPutResult(sectionRole, mapped);
            if (mapped.ReturnToLogin)
            {
                _client.RecreateHttpClient();
                _state.DisposeSecrets();
                return new KioskPasswordSaveSectionResult
                {
                    ReturnToLogin = true,
                    LoginError = KioskPasswordStrings.ErrRelogin,
                };
            }

            if (mapped.StatusCode == 204)
            {
                return new KioskPasswordSaveSectionResult
                {
                    Success = true,
                    SectionRole = sectionRole,
                    SectionSavedMessage = KioskPasswordStrings.Saved,
                };
            }

            if (!string.IsNullOrEmpty(mapped.SectionErrorOld))
            {
                return new KioskPasswordSaveSectionResult
                {
                    SectionError = mapped.SectionErrorOld,
                    ErrorOnOldField = true,
                    ClearOldField = mapped.ClearOldField,
                    FocusOldField = mapped.FocusOldField,
                };
            }

            return new KioskPasswordSaveSectionResult
            {
                SectionError = mapped.SectionErrorNew,
                ErrorOnNewField = true,
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch when (stopped)
        {
            var mapped = KioskPasswordPutMapper.Map(0, null, null, serverStopped: true);
            _state.ApplyPutResult(sectionRole, mapped);
            return new KioskPasswordSaveSectionResult
            {
                SectionError = mapped.SectionErrorNew,
                ErrorOnNewField = true,
            };
        }
        catch
        {
            var mapped = KioskPasswordPutMapper.Map(0, null, null, serverStopped: false);
            _state.ApplyPutResult(sectionRole, mapped);
            return new KioskPasswordSaveSectionResult
            {
                SectionError = mapped.SectionErrorNew,
                ErrorOnNewField = true,
            };
        }
        finally
        {
            _state.EndSaving(sectionRole);
        }
    }

    public void CloseAndDisposeSecrets()
    {
        _state.DisposeSecrets();
        _client.DiscardCookie();
    }

    public void Dispose()
    {
        CloseAndDisposeSecrets();
        _client.Dispose();
    }
}

public sealed class KioskPasswordLoginAttemptResult
{
    public bool ProceedToHttp { get; init; }
    public string? LoginError { get; init; }
    public bool FocusUsername { get; init; }
    public bool ClearLoginPassword { get; init; }
    public bool GoToCredentials { get; init; }
    public string? SignedInUsername { get; init; }
}

public sealed class KioskPasswordLoadStatusResult
{
    public bool Failed { get; init; }
    public bool ReturnToLogin { get; init; }
    public string? ErrorMessage { get; init; }
    public bool ManagerSet { get; init; }
    public bool OperatorSet { get; init; }
}

public sealed class KioskPasswordSaveSectionResult
{
    public bool IgnoredBecauseSaving { get; init; }
    public bool Success { get; init; }
    public bool ReturnToLogin { get; init; }
    public string? LoginError { get; init; }
    public KioskPasswordSectionRole SectionRole { get; init; }
    public string? SectionSavedMessage { get; init; }
    public string? SectionError { get; init; }
    public bool ErrorOnOldField { get; init; }
    public bool ErrorOnNewField { get; init; }
    public bool ClearOldField { get; init; }
    public bool FocusOldField { get; init; }
}