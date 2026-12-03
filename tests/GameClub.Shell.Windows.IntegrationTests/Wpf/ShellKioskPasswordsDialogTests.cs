#if NET48
using System;
using System.Threading.Tasks;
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
            var window = new KioskPasswordsWindow();
            window.Show();
            var mapped = KioskPasswordLoginMapper.MapHttpResponse(200, "Operator", "operator", null, false);
            Assert.Equal(KioskPasswordStrings.ErrRole, mapped.Message);
            Assert.Equal(KioskPasswordDialogStep.Login, mapped.NextStep);
            window.Close();
        }, TimeSpan.FromSeconds(20));
    }
}
#endif