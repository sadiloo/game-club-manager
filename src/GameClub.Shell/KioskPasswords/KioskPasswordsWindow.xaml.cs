using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using WpfTextBox = System.Windows.Controls.TextBox;

namespace GameClub.Shell.KioskPasswords;

public partial class KioskPasswordsWindow : Window
{
    private readonly KioskPasswordDialogService _service;
    private readonly CancellationTokenSource _closeCts = new();

    public KioskPasswordsWindow()
        : this((HttpMessageHandler?)null)
    {
    }

    internal KioskPasswordsWindow(HttpMessageHandler? testHandler)
    {
        InitializeComponent();
        var client = testHandler is null ? new KioskPasswordApiClient() : new KioskPasswordApiClient(testHandler);
        _service = new KioskPasswordDialogService(
            new KioskPasswordDialogState(),
            client,
            () => KioskPasswordSeams.IsServerRunning());
        AfterInitialize();
    }

    private void AfterInitialize()
    {
        LoginUsernameBox.Focus();
        ManagerSaveButton.Content = KioskPasswordStrings.BtnCreate;
        OperatorSaveButton.Content = KioskPasswordStrings.BtnCreate;
        WirePasswordChangeClearsSaved();
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Close();
                e.Handled = true;
            }
        };
        LoginPasswordBox.KeyDown += async (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                await LoginForTestAsync();
            }
        };
        ManagerRepeatBox.KeyDown += async (_, e) =>
        {
            if (e.Key != Key.Enter || Step2Panel.Visibility != Visibility.Visible)
            {
                return;
            }

            e.Handled = true;
            await SaveManagerForTestAsync();
        };
        OperatorRepeatBox.KeyDown += async (_, e) =>
        {
            if (e.Key != Key.Enter || Step2Panel.Visibility != Visibility.Visible)
            {
                return;
            }

            e.Handled = true;
            await SaveSectionUiAsync(KioskPasswordSectionRole.Operator);
        };
    }

    internal async Task SaveOperatorForTestAsync() => await SaveSectionUiAsync(KioskPasswordSectionRole.Operator);

    private void WirePasswordChangeClearsSaved()
    {
        void ClearManagerSaved()
        {
            ManagerSavedText.Text = "";
        }

        void ClearOperatorSaved()
        {
            OperatorSavedText.Text = "";
        }

        ManagerNewBox.PasswordChanged += (_, _) => ClearManagerSaved();
        ManagerRepeatBox.PasswordChanged += (_, _) => ClearManagerSaved();
        ManagerOldBox.PasswordChanged += (_, _) => ClearManagerSaved();
        OperatorNewBox.PasswordChanged += (_, _) => ClearOperatorSaved();
        OperatorRepeatBox.PasswordChanged += (_, _) => ClearOperatorSaved();
        OperatorOldBox.PasswordChanged += (_, _) => ClearOperatorSaved();
    }

    private CancellationToken CloseToken => _closeCts.Token;

    private async void OnLoginClick(object sender, RoutedEventArgs e) => await LoginForTestAsync();

    internal async Task LoginForTestAsync()
    {
        ClearLoginErrors();
        SetLoginBusy(true);
        try
        {
            var password = GetPassword(LoginPasswordBox, LoginPasswordVisibleBox);
            var result = await _service.LoginAsync(LoginUsernameBox.Text, password, CloseToken);
            ApplyLoginResult(result);
        }
        catch (OperationCanceledException)
        {
        }
        catch
        {
            LoginErrorText.Text = KioskPasswordStrings.ErrGeneric;
        }
        finally
        {
            SetLoginBusy(false);
        }
    }

    internal bool IsStep2VisibleForTests => Step2Panel.Visibility == Visibility.Visible;

    internal bool IsStep1VisibleForTests => Step1Panel.Visibility == Visibility.Visible;

    internal string LoginErrorForTests => LoginErrorText.Text;

    internal string ManagerErrorForTests => ManagerErrorText.Text;

    internal bool LoginPasswordPlainVisibleForTests => LoginPasswordVisibleBox.Visibility == Visibility.Visible;

    internal string LoginPasswordPlainForTests => GetPassword(LoginPasswordBox, LoginPasswordVisibleBox);

    internal async Task SaveManagerForTestAsync() => await SaveSectionUiAsync(KioskPasswordSectionRole.Manager);

    internal void PrepareCredentialsStepForTests(string username)
    {
        _service.State.Model.Step = KioskPasswordDialogStep.Credentials;
        _service.State.Model.CallerRole = KioskPasswordCallerRole.Manager;
        _service.State.Model.SignedInUsername = username;
        ManagerNewBox.Password = "Abc123";
        ManagerRepeatBox.Password = "Abc123";
        ShowStep2(username);
        RefreshStep2FromState();
    }

    private void ApplyLoginResult(KioskPasswordLoginAttemptResult result)
    {
        if (result.ClearLoginPassword)
        {
            LoginPasswordBox.Password = "";
            LoginPasswordVisibleBox.Text = "";
            LoginPasswordBox.Focus();
        }

        if (result.GoToCredentials)
        {
            ShowStep2(result.SignedInUsername ?? "");
            RefreshStep2FromState();
            return;
        }

        if (!string.IsNullOrEmpty(result.LoginError))
        {
            LoginErrorText.Text = result.LoginError;
        }

        if (result.FocusUsername)
        {
            LoginUsernameErrorText.Text = result.LoginError;
            LoginUsernameErrorText.Visibility = Visibility.Visible;
            LoginUsernameBox.Focus();
        }
        else if (result.LoginError == KioskPasswordStrings.ErrPasswordEmpty)
        {
            LoginPasswordErrorText.Text = result.LoginError;
            LoginPasswordErrorText.Visibility = Visibility.Visible;
            LoginPasswordBox.Focus();
        }
    }

    private void ShowStep2(string username)
    {
        Step1Panel.Visibility = Visibility.Collapsed;
        Step2Panel.Visibility = Visibility.Visible;
        Step2CloseButton.Visibility = Visibility.Visible;
        SignedInText.Text = KioskPasswordStrings.FormatSignedIn(username);
    }

    private void ShowStep1(string? error = null)
    {
        Step1Panel.Visibility = Visibility.Visible;
        Step2Panel.Visibility = Visibility.Collapsed;
        Step2CloseButton.Visibility = Visibility.Collapsed;
        ClearStep2Fields();
        LoginPasswordBox.Password = "";
        LoginPasswordVisibleBox.Text = "";
        if (!string.IsNullOrEmpty(error))
        {
            LoginErrorText.Text = error;
        }
    }

    private void RefreshStep2FromState()
    {
        var model = _service.State.Model;
        ManagerBadge.Text = model.Manager.RoleSet ? KioskPasswordStrings.StateSet : KioskPasswordStrings.StateNotSet;
        OperatorBadge.Text = model.Operator.RoleSet ? KioskPasswordStrings.StateSet : KioskPasswordStrings.StateNotSet;
        ManagerOldPanel.Visibility = model.Manager.ShowOldField ? Visibility.Visible : Visibility.Collapsed;
        OperatorOldPanel.Visibility = model.Operator.ShowOldField ? Visibility.Visible : Visibility.Collapsed;
        ManagerSaveButton.Content = model.Manager.RoleSet ? KioskPasswordStrings.BtnChange : KioskPasswordStrings.BtnCreate;
        OperatorSaveButton.Content = model.Operator.RoleSet ? KioskPasswordStrings.BtnChange : KioskPasswordStrings.BtnCreate;
        ManagerSaveButton.IsEnabled = !model.Manager.Saving && !model.Operator.Saving;
        OperatorSaveButton.IsEnabled = !model.Operator.Saving && !model.Manager.Saving;
        SetSectionFieldsEnabled(KioskPasswordSectionRole.Manager, !model.Manager.Saving);
        SetSectionFieldsEnabled(KioskPasswordSectionRole.Operator, !model.Operator.Saving);
    }

    private void SetSectionFieldsEnabled(KioskPasswordSectionRole role, bool enabled)
    {
        if (role == KioskPasswordSectionRole.Manager)
        {
            ManagerOldBox.IsEnabled = enabled;
            ManagerNewBox.IsEnabled = enabled;
            ManagerRepeatBox.IsEnabled = enabled;
            ManagerSaveButton.IsEnabled = enabled && !_service.State.Model.Operator.Saving;
            return;
        }

        OperatorOldBox.IsEnabled = enabled;
        OperatorNewBox.IsEnabled = enabled;
        OperatorRepeatBox.IsEnabled = enabled;
        OperatorSaveButton.IsEnabled = enabled && !_service.State.Model.Manager.Saving;
    }

    private async void OnManagerSaveClick(object sender, RoutedEventArgs e) =>
        await SaveSectionUiAsync(KioskPasswordSectionRole.Manager);

    private async void OnOperatorSaveClick(object sender, RoutedEventArgs e) =>
        await SaveSectionUiAsync(KioskPasswordSectionRole.Operator);

    private async Task SaveSectionUiAsync(KioskPasswordSectionRole role)
    {
        var oldBox = role == KioskPasswordSectionRole.Manager ? ManagerOldBox : OperatorOldBox;
        var newBox = role == KioskPasswordSectionRole.Manager ? ManagerNewBox : OperatorNewBox;
        var repeatBox = role == KioskPasswordSectionRole.Manager ? ManagerRepeatBox : OperatorRepeatBox;
        var errorText = role == KioskPasswordSectionRole.Manager ? ManagerErrorText : OperatorErrorText;
        var savedText = role == KioskPasswordSectionRole.Manager ? ManagerSavedText : OperatorSavedText;
        errorText.Text = "";
        try
        {
            if (role == KioskPasswordSectionRole.Manager)
            {
                ManagerSaveButton.Content = KioskPasswordStrings.BtnSaving;
            }
            else
            {
                OperatorSaveButton.Content = KioskPasswordStrings.BtnSaving;
            }

            RefreshStep2FromState();
            var result = await _service.SaveSectionAsync(
                role,
                GetPassword(oldBox, role == KioskPasswordSectionRole.Manager ? ManagerOldVisibleBox : OperatorOldVisibleBox),
                GetPassword(newBox, role == KioskPasswordSectionRole.Manager ? ManagerNewVisibleBox : OperatorNewVisibleBox),
                GetPassword(repeatBox, role == KioskPasswordSectionRole.Manager ? ManagerRepeatVisibleBox : OperatorRepeatVisibleBox),
                CloseToken);
            if (result.ReturnToLogin)
            {
                ShowStep1(result.LoginError);
                return;
            }

            if (result.IgnoredBecauseSaving)
            {
                return;
            }

            if (result.Success)
            {
                oldBox.Password = "";
                newBox.Password = "";
                repeatBox.Password = "";
                savedText.Text = result.SectionSavedMessage ?? "";
                await ReloadStatusUiAsync();
                return;
            }

            errorText.Text = result.SectionError ?? "";
            if (result.ClearOldField)
            {
                oldBox.Password = "";
            }

            if (result.FocusOldField)
            {
                oldBox.Focus();
            }
            else if (result.ErrorOnNewField)
            {
                newBox.Focus();
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch
        {
            errorText.Text = KioskPasswordStrings.ErrGeneric;
        }
        finally
        {
            RefreshStep2FromState();
            var model = _service.State.Model;
            ManagerSaveButton.Content = model.Manager.RoleSet ? KioskPasswordStrings.BtnChange : KioskPasswordStrings.BtnCreate;
            OperatorSaveButton.Content = model.Operator.RoleSet ? KioskPasswordStrings.BtnChange : KioskPasswordStrings.BtnCreate;
        }
    }

    private async Task ReloadStatusUiAsync()
    {
        Step2LoadingText.Visibility = Visibility.Visible;
        try
        {
            var status = await _service.LoadCredentialStatusAsync(CloseToken);
            if (status.ReturnToLogin)
            {
                ShowStep1(status.ErrorMessage);
                return;
            }

            if (status.Failed)
            {
                return;
            }

            RefreshStep2FromState();
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            Step2LoadingText.Visibility = Visibility.Collapsed;
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosed(EventArgs e)
    {
        _closeCts.Cancel();
        _closeCts.Dispose();
        _service.Dispose();
        base.OnClosed(e);
    }

    private void ClearLoginErrors()
    {
        LoginErrorText.Text = "";
        LoginUsernameErrorText.Text = "";
        LoginUsernameErrorText.Visibility = Visibility.Collapsed;
        LoginPasswordErrorText.Text = "";
        LoginPasswordErrorText.Visibility = Visibility.Collapsed;
    }

    private void SetLoginBusy(bool busy)
    {
        LoginButton.IsEnabled = !busy;
        LoginButton.Content = busy ? KioskPasswordStrings.LoginChecking : KioskPasswordStrings.LoginSubmit;
        LoginUsernameBox.IsEnabled = !busy;
        LoginPasswordBox.IsEnabled = !busy;
        LoginPasswordVisibleBox.IsEnabled = !busy;
    }

    private void ClearStep2Fields()
    {
        ManagerOldBox.Password = "";
        ManagerNewBox.Password = "";
        ManagerRepeatBox.Password = "";
        OperatorOldBox.Password = "";
        OperatorNewBox.Password = "";
        OperatorRepeatBox.Password = "";
        ManagerErrorText.Text = "";
        OperatorErrorText.Text = "";
        ManagerSavedText.Text = "";
        OperatorSavedText.Text = "";
    }

    private void OnLoginPasswordEyeToggle(object sender, RoutedEventArgs e) =>
        TogglePasswordVisibility(LoginPasswordBox, LoginPasswordVisibleBox, LoginPasswordEye);

    private void OnManagerOldEyeToggle(object sender, RoutedEventArgs e) =>
        TogglePasswordVisibility(ManagerOldBox, ManagerOldVisibleBox, ManagerOldEye);

    private void OnManagerNewEyeToggle(object sender, RoutedEventArgs e) =>
        TogglePasswordVisibility(ManagerNewBox, ManagerNewVisibleBox, ManagerNewEye);

    private void OnManagerRepeatEyeToggle(object sender, RoutedEventArgs e) =>
        TogglePasswordVisibility(ManagerRepeatBox, ManagerRepeatVisibleBox, ManagerRepeatEye);

    private void OnOperatorOldEyeToggle(object sender, RoutedEventArgs e) =>
        TogglePasswordVisibility(OperatorOldBox, OperatorOldVisibleBox, OperatorOldEye);

    private void OnOperatorNewEyeToggle(object sender, RoutedEventArgs e) =>
        TogglePasswordVisibility(OperatorNewBox, OperatorNewVisibleBox, OperatorNewEye);

    private void OnOperatorRepeatEyeToggle(object sender, RoutedEventArgs e) =>
        TogglePasswordVisibility(OperatorRepeatBox, OperatorRepeatVisibleBox, OperatorRepeatEye);

    private static string GetPassword(PasswordBox hidden, WpfTextBox visible)
        => visible.Visibility == Visibility.Visible ? visible.Text : hidden.Password;

    private static void TogglePasswordVisibility(PasswordBox hidden, WpfTextBox visible, ToggleButton eye)
    {
        if (eye.IsChecked == true)
        {
            visible.Text = hidden.Password;
            hidden.Visibility = Visibility.Collapsed;
            visible.Visibility = Visibility.Visible;
            eye.ToolTip = KioskPasswordStrings.EyeHide;
            visible.Focus();
            return;
        }

        hidden.Password = visible.Text;
        visible.Visibility = Visibility.Collapsed;
        hidden.Visibility = Visibility.Visible;
        eye.ToolTip = KioskPasswordStrings.EyeShow;
        hidden.Focus();
    }
}