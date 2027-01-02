#if NET48
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using GameClub.Shell;
using GameClub.Shell.Shell;
using GameClub.Shell.Windows.IntegrationTests.Fakes;
using GameClub.Shell.Windows.IntegrationTests.Seams;
using Xunit;

namespace GameClub.Shell.Windows.IntegrationTests.Wpf;

[Collection("windows-shell-sta")]
[Trait("Category", "WindowsShell")]
public sealed class ShellAutostartFailureTests
{
    private readonly WpfStaApplicationFixture _fixture;

    public ShellAutostartFailureTests(WpfStaApplicationFixture fixture) => _fixture = fixture;

    [Fact]
    public void shell_load_continues_when_autostart_set_value_unauthorized()
    {
        RunLoadSurvives(new ThrowingAutostartStore(onSet: () => ThrowingAutostartStore.Uae()));
    }

    [Fact]
    public void shell_load_continues_when_autostart_get_run_value_unauthorized()
    {
        RunLoadSurvives(new ThrowingAutostartStore(onGet: () => ThrowingAutostartStore.Uae()));
    }

    [Fact]
    public void shell_autostart_real_registry_deny_write_survives_load()
    {
        var logs = CaptureLogs();
        using var scope = new CheckpointTestRegistryAclScope(denyWrite: true, denyRead: false);
        AutostartRegistry.Store = new AutostartRegistry.RegistryAutostartStore();
        AutostartRegistry.RegistryAutostartStore.RunSubKeyPath = scope.RunSubKeyPath;
        try
        {
            RunLoadAsserts(logs, expectAutostartFailureLog: true);
        }
        finally
        {
            RestoreSeams(logs);
        }
    }

    [Fact]
    public void shell_autostart_real_registry_deny_read_unchecks_and_loads()
    {
        var logs = CaptureLogs();
        using var scope = new CheckpointTestRegistryAclScope(denyWrite: false, denyRead: true);
        AutostartRegistry.Store = new AutostartRegistry.RegistryAutostartStore();
        AutostartRegistry.RegistryAutostartStore.RunSubKeyPath = scope.RunSubKeyPath;
        try
        {
            _fixture.RunAsync(async () =>
            {
                FakeShellSeams.Install();
                var window = new MainWindow();
                window.Show();
                await WaitWebViewReadyAsync(window);
                Assert.Contains(logs.Lines, l => l.Contains("autostart-read-failed"));
                Assert.False(window.TrayHostForTests!.AutostartMenuItemForTests.Checked);
            }, TimeSpan.FromSeconds(90));
        }
        finally
        {
            RestoreSeams(logs);
        }
    }

    [Fact]
    public void shell_autostart_toggle_enable_failure_case_a_balloon_and_unchecked()
    {
        RunToggleCase(
            setup: item => Assert.False(item.Checked),
            store: new ThrowingAutostartStore(onSet: () => ThrowingAutostartStore.Uae()),
            expectChecked: false,
            expectBalloon: true);
    }

    [Fact]
    public void shell_autostart_toggle_disable_failure_case_b_balloon_stays_checked()
    {
        RunToggleCase(
            setup: item =>
            {
                AutostartRegistry.Store.SetRunValue("\"C:\\Checkpoint\\Shell\\GameClub.Shell.exe\"");
                item.Checked = true;
            },
            store: new ThrowingAutostartStore(
                onDelete: () => ThrowingAutostartStore.Uae(),
                onSetOptedOut: () => ThrowingAutostartStore.Uae()),
            expectChecked: true,
            expectBalloon: true);
    }

    [Fact]
    public void shell_autostart_toggle_enable_fail_reread_fail_case_c_stays_unchecked()
    {
        RunToggleCase(
            setup: item => Assert.False(item.Checked),
            store: new FailSetThenRereadStore(),
            expectChecked: false,
            expectBalloon: true);
    }

    [Fact]
    public void shell_autostart_toggle_success_case_d_no_balloon()
    {
        (string, string, ToolTipIcon)? captured = null;
        ShellSeams.BalloonShownForTests = (t, x, i) => captured = (t, x, i);
        AutostartRegistry.Store = new AutostartRegistry.MemoryAutostartStore();
        try
        {
            _fixture.RunAsync(async () =>
            {
                FakeShellSeams.Install();
                var window = new MainWindow();
                window.Show();
                await WaitWebViewReadyAsync(window);
                var item = window.TrayHostForTests!.AutostartMenuItemForTests;
                Assert.False(item.Checked);
                item.PerformClick();
                Assert.True(item.Checked);
            }, TimeSpan.FromSeconds(90));
            Assert.Null(captured);
        }
        finally
        {
            AutostartRegistry.ResetStoreForTests();
            ShellSeams.BalloonShownForTests = null;
        }
    }

    [Theory]
    [InlineData(nameof(System.UnauthorizedAccessException))]
    [InlineData(nameof(System.Security.SecurityException))]
    [InlineData(nameof(System.IO.IOException))]
    public void shell_autostart_toggle_disable_survives_store_fault(string kind)
    {
        RunToggleCase(
            setup: item =>
            {
                AutostartRegistry.Store.SetRunValue("\"C:\\Checkpoint\\Shell\\GameClub.Shell.exe\"");
                item.Checked = true;
            },
            store: new ThrowingAutostartStore(
                onDelete: Ex(kind),
                onSetOptedOut: Ex(kind)),
            expectChecked: true,
            expectBalloon: true);
    }

    [Fact]
    public void shell_window_placement_save_failed_logs_on_close()
    {
        var logs = CaptureLogs();
        var tempRoot = Path.Combine(Path.GetTempPath(), "gcm-shell-placement-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        var jsonPath = Path.Combine(tempRoot, "window.json");
        File.WriteAllText(jsonPath, "{}");
        File.SetAttributes(jsonPath, FileAttributes.ReadOnly);
        Environment.SetEnvironmentVariable("CHECKPOINT_SHELL_DATA", tempRoot);
        try
        {
            _fixture.RunAsync(async () =>
            {
                FakeShellSeams.Install();
                var window = new MainWindow();
                window.Show();
                await Task.Delay(500);
                window.Close();
                await Task.Delay(200);
            }, TimeSpan.FromSeconds(60));
            Assert.Contains(logs.Lines, l => l.Contains("window-placement-save-failed"));
            Assert.DoesNotContain(logs.Lines, l => l.Contains("UNHANDLED_EXCEPTION"));
        }
        finally
        {
            Environment.SetEnvironmentVariable("CHECKPOINT_SHELL_DATA", null);
            try
            {
                File.SetAttributes(jsonPath, FileAttributes.Normal);
                Directory.Delete(tempRoot, true);
            }
            catch
            {
            }

            RestoreSeams(logs);
        }
    }

    private void RunLoadSurvives(IAutostartStore store)
    {
        var logs = CaptureLogs();
        AutostartRegistry.Store = store;
        try
        {
            RunLoadAsserts(logs, expectAutostartFailureLog: true);
        }
        finally
        {
            RestoreSeams(logs);
        }
    }

    private void RunLoadAsserts(LogCapture logs, bool expectAutostartFailureLog)
    {
        _fixture.RunAsync(async () =>
        {
            FakeShellSeams.Install();
            var window = new MainWindow();
            window.Show();
            await WaitWebViewReadyAsync(window);
            Assert.True(window.WebViewReadyForTests);
            if (expectAutostartFailureLog)
            {
                Assert.True(
                    logs.Lines.Exists(l => l.Contains("autostart-register-failed")
                                           || l.Contains("autostart-read-failed")));
            }
        }, TimeSpan.FromSeconds(90));
    }

    private void RunToggleCase(
        Action<ToolStripMenuItem> setup,
        IAutostartStore store,
        bool expectChecked,
        bool expectBalloon)
    {
        (string, string, ToolTipIcon)? captured = null;
        ShellSeams.BalloonShownForTests = (t, x, i) => captured = (t, x, i);
        AutostartRegistry.Store = new AutostartRegistry.MemoryAutostartStore();
        try
        {
            _fixture.RunAsync(async () =>
            {
                FakeShellSeams.Install();
                var window = new MainWindow();
                window.Show();
                await WaitWebViewReadyAsync(window);
                AutostartRegistry.Store = store;
                var item = window.TrayHostForTests!.AutostartMenuItemForTests;
                setup(item);
                item.PerformClick();
                Assert.Equal(expectChecked, item.Checked);
                await Task.Delay(50);
            }, TimeSpan.FromSeconds(90));

            if (expectBalloon)
            {
                Assert.NotNull(captured);
                ShellAutostartBalloonAssert.EqualQ3(captured.Value.Item1, captured.Value.Item2, captured.Value.Item3);
            }
        }
        finally
        {
            AutostartRegistry.ResetStoreForTests();
            ShellSeams.BalloonShownForTests = null;
        }
    }

    private static async Task WaitWebViewReadyAsync(MainWindow window)
    {
        var deadline = DateTime.UtcNow.AddSeconds(60);
        while (DateTime.UtcNow < deadline && !window.WebViewReadyForTests)
        {
            await Task.Delay(200);
        }
    }

    private sealed class LogCapture
    {
        public List<string> Lines { get; } = new();
    }

    private static LogCapture CaptureLogs()
    {
        var cap = new LogCapture();
        ShellSeams.ShellLogWrite = cap.Lines.Add;
        return cap;
    }

    private static Func<Exception> Ex(string kind) =>
        kind switch
        {
            nameof(System.Security.SecurityException) => () => ThrowingAutostartStore.Sec(),
            nameof(System.IO.IOException) => () => ThrowingAutostartStore.Io(),
            _ => () => ThrowingAutostartStore.Uae(),
        };

    private static void RestoreSeams(LogCapture cap)
    {
        AutostartRegistry.ResetStoreForTests();
        ShellSeams.ShellLogWrite = null;
        ShellSeams.BalloonShownForTests = null;
        cap.Lines.Clear();
        FakeShellSeams.RestoreProduction();
    }
}
#endif
