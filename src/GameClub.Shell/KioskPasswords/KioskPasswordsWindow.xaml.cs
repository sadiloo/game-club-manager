using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;

namespace GameClub.Shell.KioskPasswords;

public partial class KioskPasswordsWindow : Window
{
    private readonly KioskPasswordDialogState _state = new();
    private readonly HttpClient _http;

    public KioskPasswordsWindow()
    {
        InitializeComponent();
        var handler = new HttpClientHandler { UseCookies = true, CookieContainer = new System.Net.CookieContainer() };
        _http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        Title = KioskPasswordStrings.WindowTitle;
    }

    private async void OnLoginClick(object sender, RoutedEventArgs e)
    {
        LoginErrorText.Text = "";
        try
        {
            var body = JsonSerializer.Serialize(new { username = LoginUsernameBox.Text, pin = LoginPasswordBox.Password });
            var response = await _http.PostAsync(
                "api/operator/auth/login",
                new StringContent(body, Encoding.UTF8, "application/json"));
            var json = response.IsSuccessStatusCode
                ? JsonDocument.Parse(await response.Content.ReadAsStringAsync())
                : null;
            var role = json?.RootElement.TryGetProperty("role", out var r) == true ? r.GetString() : null;
            var username = json?.RootElement.TryGetProperty("username", out var u) == true ? u.GetString() : null;
            var mapped = KioskPasswordLoginMapper.MapHttpResponse((int)response.StatusCode, role, username, null, serverStopped: false);
            _state.ApplyLogin(mapped);
            LoginErrorText.Text = mapped.Message ?? "";
            if (mapped.NextStep == KioskPasswordDialogStep.Credentials)
            {
                Step1Panel.Visibility = Visibility.Collapsed;
                LoginUsernameBox.Visibility = Visibility.Collapsed;
                LoginPasswordBox.Visibility = Visibility.Collapsed;
                LoginButton.Visibility = Visibility.Collapsed;
                Step2Panel.Visibility = Visibility.Visible;
                SignedInText.Text = KioskPasswordStrings.FormatSignedIn(username ?? "");
                await LoadStatusAsync();
            }
        }
        catch
        {
            LoginErrorText.Text = KioskPasswordStrings.ErrOffline;
        }
    }

    private async Task LoadStatusAsync()
    {
        var response = await _http.GetAsync("api/operator/kiosk-credentials");
        if (!response.IsSuccessStatusCode)
        {
            return;
        }

        var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var managerSet = doc.RootElement.GetProperty("managerSet").GetBoolean();
        var operatorSet = doc.RootElement.GetProperty("operatorSet").GetBoolean();
        _state.ApplyCredentialStatus(managerSet, operatorSet);
        ManagerBadge.Text = managerSet ? KioskPasswordStrings.StateSet : KioskPasswordStrings.StateNotSet;
        OperatorBadge.Text = operatorSet ? KioskPasswordStrings.StateSet : KioskPasswordStrings.StateNotSet;
        ManagerOldPanel.Visibility = _state.Model.Manager.ShowOldField ? Visibility.Visible : Visibility.Collapsed;
        OperatorOldPanel.Visibility = _state.Model.Operator.ShowOldField ? Visibility.Visible : Visibility.Collapsed;
        ManagerSaveButton.Content = managerSet ? KioskPasswordStrings.BtnChange : KioskPasswordStrings.BtnCreate;
        OperatorSaveButton.Content = operatorSet ? KioskPasswordStrings.BtnChange : KioskPasswordStrings.BtnCreate;
    }

    private async void OnManagerSaveClick(object sender, RoutedEventArgs e) =>
        await SaveSectionAsync(KioskPasswordSectionRole.Manager, ManagerOldBox, ManagerNewBox, ManagerRepeatBox, ManagerErrorText);

    private async void OnOperatorSaveClick(object sender, RoutedEventArgs e) =>
        await SaveSectionAsync(KioskPasswordSectionRole.Operator, OperatorOldBox, OperatorNewBox, OperatorRepeatBox, OperatorErrorText);

    private async Task SaveSectionAsync(
        KioskPasswordSectionRole sectionRole,
        System.Windows.Controls.PasswordBox oldBox,
        System.Windows.Controls.PasswordBox newBox,
        System.Windows.Controls.PasswordBox repeatBox,
        System.Windows.Controls.TextBlock errorText)
    {
        errorText.Text = "";
        var section = sectionRole == KioskPasswordSectionRole.Manager ? _state.Model.Manager : _state.Model.Operator;
        var validation = KioskPasswordValidator.Validate(section.ShowOldField, oldBox.Password, newBox.Password, repeatBox.Password);
        if (validation is not null)
        {
            errorText.Text = validation;
            return;
        }

        var rolePath = sectionRole == KioskPasswordSectionRole.Manager ? "manager" : "operator";
        var putBody = KioskPasswordPutRequestBuilder.Build(
            sectionRole,
            _state.Model.CallerRole,
            section.RoleSet,
            oldBox.Password,
            newBox.Password);
        var json = JsonSerializer.Serialize(putBody.ToDictionary());
        var response = await _http.PutAsync(
            $"api/operator/kiosk-credentials/{rolePath}",
            new StringContent(json, Encoding.UTF8, "application/json"));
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

        var mapped = KioskPasswordPutMapper.Map((int)response.StatusCode, code, message, serverStopped: false);
        _state.ApplyPutResult(sectionRole, mapped);
        if (mapped.SectionErrorOld is not null)
        {
            if (mapped.ClearOldField)
            {
                oldBox.Password = "";
            }

            errorText.Text = mapped.SectionErrorOld;
            return;
        }

        errorText.Text = mapped.SectionErrorNew ?? "";
        if (response.IsSuccessStatusCode)
        {
            newBox.Password = "";
            repeatBox.Password = "";
            oldBox.Password = "";
            SavedText.Text = KioskPasswordStrings.Saved;
            await LoadStatusAsync();
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        _state.DisposeSecrets();
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        _state.DisposeSecrets();
        _http.Dispose();
        base.OnClosed(e);
    }
}