#if NET48
using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using GameClub.Shell.KioskPasswords;
using GameClub.Shell.Shell;
using Xunit;

namespace GameClub.Shell.Windows.IntegrationTests.Wpf;

[Collection("windows-shell-sta")]
[Trait("Category", "WindowsShell")]
public sealed class ShellKioskPasswordsDialogTests
{
    private readonly WpfStaApplicationFixture _fixture;

    public ShellKioskPasswordsDialogTests(WpfStaApplicationFixture fixture) => _fixture = fixture;

    [Fact]
    public void kioskpw_tray_kiosk_item_preceded_by_separator()
    {
        _fixture.RunAsync(async () =>
        {
            await Task.Yield();
            var host = new ShellTrayHost(new MainWindow());
            Assert.True(host.KioskPasswordsItemPrecededBySeparatorForTests);
            host.Dispose();
        }, TimeSpan.FromSeconds(15));
    }

    [Fact]
    public void kioskpw_tray_item_present_disabled_when_stopped_enabled_when_running()
    {
        _fixture.RunAsync(async () =>
        {
            await Task.Yield();
            var host = new ShellTrayHost(new MainWindow());
            var item = host.KioskPasswordsMenuItemForTests;
            Assert.Equal(KioskPasswordStrings.TrayMenuKioskPw, item.Text);
            Assert.False(item.Enabled);
            host.UpdateSnapshot(new ServerStateSnapshot
            {
                VisualState = ShellServerVisualState.Running,
                MenuStatusLine = "سرور: روشن",
                TooltipLine1 = "سرور: روشن",
                IconState = TrayIconState.Green,
            });
            Assert.True(item.Enabled);
            host.Dispose();
        }, TimeSpan.FromSeconds(20));
    }

    [Fact]
    public void kioskpw_second_click_brings_same_window_front_single_instance()
    {
        _fixture.RunAsync(async () =>
        {
            await Task.Yield();
            KioskPasswordWindowHost.ShowOrActivate();
            var first = KioskPasswordWindowHost.CurrentForTests;
            Assert.NotNull(first);
            KioskPasswordWindowHost.ShowOrActivate();
            Assert.Same(first, KioskPasswordWindowHost.CurrentForTests);
            first!.Close();
        }, TimeSpan.FromSeconds(20));
    }

    [Fact]
    public void kioskpw_dialog_operator_login_shows_role_error_and_no_password_fields()
    {
        _fixture.RunAsync(async () =>
        {
            await Task.Yield();
            var window = new KioskPasswordsWindow(new OperatorLoginStubHandler());
            window.Show();
            window.LoginUsernameBox.Text = "operator";
            window.LoginPasswordBox.Password = "1234";
            await window.LoginForTestAsync();
            Assert.Equal(KioskPasswordStrings.ErrRole, window.LoginErrorForTests);
            Assert.False(window.IsStep2VisibleForTests);
            window.Close();
        }, TimeSpan.FromSeconds(20));
    }

    [Fact]
    public void kioskpw_dialog_manager_login_and_save_succeeds()
    {
        _fixture.RunAsync(async () =>
        {
            await Task.Yield();
            var window = new KioskPasswordsWindow(new ManagerLoginSaveStubHandler());
            window.Show();
            window.LoginUsernameBox.Text = "manager";
            window.LoginPasswordBox.Password = "1234";
            await window.LoginForTestAsync();
            Assert.True(window.IsStep2VisibleForTests);
            window.ManagerNewBox.Password = "Abc123";
            window.ManagerRepeatBox.Password = "Abc123";
            await window.SaveManagerForTestAsync();
            Assert.Equal("", window.ManagerErrorForTests);
            window.Close();
        }, TimeSpan.FromSeconds(30));
    }

    [Fact]
    public void kioskpw_dialog_server_stopped_save_shows_offline()
    {
        _fixture.RunAsync(async () =>
        {
            await Task.Yield();
            KioskPasswordSeams.IsServerRunning = () => false;
            try
            {
                var window = new KioskPasswordsWindow(new UnreachablePutStubHandler());
                window.Show();
                window.PrepareCredentialsStepForTests("manager");
                await window.SaveManagerForTestAsync();
                Assert.Equal(KioskPasswordStrings.ErrOffline, window.ManagerErrorForTests);
                window.Close();
            }
            finally
            {
                KioskPasswordSeams.IsServerRunning = () => true;
            }
        }, TimeSpan.FromSeconds(30));
    }

    [Fact]
    public void kioskpw_dialog_put_401_returns_to_login()
    {
        _fixture.RunAsync(async () =>
        {
            await Task.Yield();
            var window = new KioskPasswordsWindow(new UnauthorizedPutStubHandler());
            window.Show();
            window.PrepareCredentialsStepForTests("manager");
            await window.SaveManagerForTestAsync();
            Assert.True(window.IsStep1VisibleForTests);
            Assert.Equal(KioskPasswordStrings.ErrRelogin, window.LoginErrorForTests);
            window.Close();
        }, TimeSpan.FromSeconds(30));
    }

    [Fact]
    public void kioskpw_dialog_escape_closes_window()
    {
        _fixture.RunAsync(async () =>
        {
            await Task.Yield();
            var window = new KioskPasswordsWindow(new ManagerLoginSaveStubHandler());
            window.Show();
            var closed = false;
            window.Closed += (_, _) => closed = true;
            var esc = new KeyEventArgs(
                Keyboard.PrimaryDevice,
                PresentationSource.FromVisual(window),
                0,
                Key.Escape)
            {
                RoutedEvent = UIElement.KeyDownEvent,
            };
            window.RaiseEvent(esc);
            Assert.True(closed);
        }, TimeSpan.FromSeconds(15));
    }

    [Fact]
    public void kioskpw_dialog_enter_on_login_submits()
    {
        _fixture.RunAsync(async () =>
        {
            await Task.Yield();
            var window = new KioskPasswordsWindow(new ManagerLoginSaveStubHandler());
            window.Show();
            window.LoginUsernameBox.Text = "manager";
            window.LoginPasswordBox.Password = "1234";
            var enter = new KeyEventArgs(
                Keyboard.PrimaryDevice,
                PresentationSource.FromVisual(window),
                0,
                Key.Enter)
            {
                RoutedEvent = UIElement.KeyDownEvent,
            };
            window.LoginPasswordBox.RaiseEvent(enter);
            Assert.True(window.IsStep2VisibleForTests);
            window.Close();
        }, TimeSpan.FromSeconds(20));
    }

    [Fact]
    public void kioskpw_dialog_login_eye_toggle_reveals_password()
    {
        _fixture.RunAsync(async () =>
        {
            await Task.Yield();
            var window = new KioskPasswordsWindow(new ManagerLoginSaveStubHandler());
            window.Show();
            window.LoginPasswordBox.Password = "Secret1";
            window.LoginPasswordEye.IsChecked = true;
            window.LoginPasswordEye.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Assert.True(window.LoginPasswordPlainVisibleForTests);
            Assert.Equal("Secret1", window.LoginPasswordPlainForTests);
            window.Close();
        }, TimeSpan.FromSeconds(15));
    }

    [Fact]
    public void kioskpw_dialog_double_click_save_sends_single_put()
    {
        _fixture.RunAsync(async () =>
        {
            await Task.Yield();
            var handler = new CountingPutStubHandler();
            var window = new KioskPasswordsWindow(handler);
            window.Show();
            window.PrepareCredentialsStepForTests("manager");
            var first = window.SaveManagerForTestAsync();
            var second = window.SaveManagerForTestAsync();
            await Task.WhenAll(first, second);
            Assert.Equal(1, handler.PutCount);
            window.Close();
        }, TimeSpan.FromSeconds(30));
    }

    private sealed class OperatorLoginStubHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"role":"Operator","username":"operator"}""", Encoding.UTF8, "application/json"),
            });
    }

    private sealed class ManagerLoginSaveStubHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Put)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
            }

            if (request.RequestUri?.AbsolutePath.Contains("kiosk-credentials", StringComparison.Ordinal) == true)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"managerSet":false,"operatorSet":false}""", Encoding.UTF8, "application/json"),
                });
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"role":"Manager","username":"manager"}""", Encoding.UTF8, "application/json"),
            });
        }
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
                Content = new StringContent("""{"managerSet":false,"operatorSet":false}""", Encoding.UTF8, "application/json"),
            });
        }
    }

    private sealed class UnreachablePutStubHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Put)
            {
                throw new HttpRequestException("connection refused");
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"managerSet":false,"operatorSet":false}""", Encoding.UTF8, "application/json"),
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
                System.Threading.Interlocked.Increment(ref _putCount);
                await Task.Delay(40, cancellationToken);
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"managerSet":false,"operatorSet":false}""", Encoding.UTF8, "application/json"),
            };
        }
    }
}
#endif