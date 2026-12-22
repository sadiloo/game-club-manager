#if NET48
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.ServiceProcess;
using System.Threading;
using System.Threading.Tasks;
using GameClub.Shell;
using GameClub.Shell.Shell;
using GameClub.Shell.Windows.IntegrationTests.Seams;
using GameClub.Shell.Windows.IntegrationTests.Shell;
using Xunit;

namespace GameClub.Shell.Windows.IntegrationTests.Wpf;

/// <summary>
/// F14/DEV-29: close during <c>RecreatePanelWebViewAsync</c> awaits must abort before Wire/ready/nav.
/// Trigger: reflection invoke of private <c>RecreatePanelWebViewAsync</c> on the STA dispatcher (ADJ-3).
/// Observables: ensure-seam entry after Close (ADJ-1), <c>AfterWirePanelWebViewForTests</c> post-Close
/// wire count (ADJ-2), <c>WebViewReadyForTests</c>.
/// </summary>
[Collection("windows-shell-sta")]
[Trait("Category", "WindowsShell")]
public sealed class ShellRecreateCloseAbortTests
{
    private readonly WpfStaApplicationFixture _fixture;

    public ShellRecreateCloseAbortTests(WpfStaApplicationFixture fixture) => _fixture = fixture;

    [Fact]
    public void shell_recreate_panel_webview_aborts_when_closed_during_awaits()
    {
        // ADJ-3: Trigger=reflection-invoke RecreatePanelWebViewAsync on STA dispatcher (not browser-kill).
        const string triggerChoice =
            "Trigger=reflection-invoke MainWindow.RecreatePanelWebViewAsync on STA dispatcher (ADJ-3)";

        var recreateMethod = typeof(MainWindow).GetMethod(
            "RecreatePanelWebViewAsync",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.True(
            recreateMethod is not null,
            "CLOSE_ABORT_PRECONDITION_RECREATE_METHOD private RecreatePanelWebViewAsync must exist for reflection trigger");

        try
        {
            _fixture.RunAsync(async () =>
            {
                FakeShellSeams.Install();
                FakeShellSeams.Service.Status = ServiceControllerStatus.Running;
                FakeShellSeams.Http.Answers = true;
                FakeShellSeams.Http.OperatorPageOk = true;

                var window = new MainWindow();
                window.Show();
                window.Hide();

                var readyDeadline = DateTime.UtcNow.AddSeconds(45);
                while (DateTime.UtcNow < readyDeadline && !window.WebViewReadyForTests)
                {
                    await window.Dispatcher.InvokeAsync(
                        () => { },
                        System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                }

                Assert.True(
                    window.WebViewReadyForTests,
                    "CLOSE_ABORT_PRECONDITION_RECREATE_READY WebView must be ready before recreate trigger "
                    + $"({triggerChoice})");

                // --- Phase 1: create-seam hold (kills F14-M1 ensure-entry / F14-M3 wire+ready) ---
                await RunCreateSeamPhaseAsync(window, recreateMethod!);

                // Re-arm ready for phase 2: window may still be open if clean abort left environment
                // partially set; force a fresh window for ensure-seam phase.
                ShellEnvironment.ForceExit = true;
                window.Close();
                ShellEnvironment.ForceExit = false;
                FakeShellSeams.RestoreProduction();
                FakeShellSeams.Install();
                FakeShellSeams.Service.Status = ServiceControllerStatus.Running;
                FakeShellSeams.Http.Answers = true;
                FakeShellSeams.Http.OperatorPageOk = true;

                window = new MainWindow();
                window.Show();
                window.Hide();
                readyDeadline = DateTime.UtcNow.AddSeconds(45);
                while (DateTime.UtcNow < readyDeadline && !window.WebViewReadyForTests)
                {
                    await window.Dispatcher.InvokeAsync(
                        () => { },
                        System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                }

                Assert.True(
                    window.WebViewReadyForTests,
                    "CLOSE_ABORT_PRECONDITION_RECREATE_READY_PHASE2 WebView ready before ensure-seam phase");

                // --- Phase 2: ensure-seam hold (kills F14-M2 wire+ready) ---
                await RunEnsureSeamPhaseAsync(window, recreateMethod!);

                ShellEnvironment.ForceExit = true;
                window.Close();
                ShellEnvironment.ForceExit = false;
            }, TimeSpan.FromSeconds(180));
        }
        finally
        {
            ShellSeams.AfterRecreateCreateEnvironmentAsync = null;
            ShellSeams.AfterRecreateEnsureCoreWebView2Async = null;
            FakeShellSeams.RestoreProduction();
        }
    }

    private static async Task RunCreateSeamPhaseAsync(MainWindow window, MethodInfo recreateMethod)
    {
        var createGate = new ManualResetEventSlim(false);
        var createEntered = new ManualResetEventSlim(false);
        var ensureEntries = 0;
        var wiresAfterClose = 0;
        var closed = 0;

        ShellSeams.AfterRecreateCreateEnvironmentAsync = () =>
        {
            createEntered.Set();
            return Task.Run(() => createGate.Wait(TimeSpan.FromSeconds(45)));
        };
        ShellSeams.AfterRecreateEnsureCoreWebView2Async = () =>
        {
            Interlocked.Increment(ref ensureEntries);
            return Task.CompletedTask;
        };
        window.AfterWirePanelWebViewForTests = _ =>
        {
            if (Volatile.Read(ref closed) != 0)
            {
                Interlocked.Increment(ref wiresAfterClose);
            }
        };

        var recreateTask = (Task)recreateMethod.Invoke(window, null)!;

        await Task.Run(() =>
        {
            if (!createEntered.Wait(TimeSpan.FromSeconds(45)))
            {
                throw new Xunit.Sdk.XunitException(
                    "CLOSE_ABORT_PRECONDITION_RECREATE_CREATE_SEAM create seam was not entered");
            }
        });

        var logBefore = ReadShellLogTail();
        ShellEnvironment.ForceExit = true;
        window.Close();
        ShellEnvironment.ForceExit = false;
        Volatile.Write(ref closed, 1);

        createGate.Set();
        try
        {
            await AwaitCompletedOrTimeoutAsync(
                recreateTask,
                TimeSpan.FromSeconds(45),
                "RECREATE_CREATE_PHASE",
                "RecreatePanelWebViewAsync did not complete after create-seam release");
        }
        catch (Exception ex) when (ex is not Xunit.Sdk.XunitException)
        {
            // Dispose/close races may fault the recreate task; product abort still observed below.
        }

        // Bounded wait for late wire/ensure activity under mutants.
        var settleDeadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < settleDeadline)
        {
            await window.Dispatcher.InvokeAsync(
                () => { },
                System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }

        var logAfter = ReadShellLogTail();
        var logDelta = logAfter.Length >= logBefore.Length
            ? logAfter.Substring(logBefore.Length)
            : logAfter;

        Assert.True(
            Volatile.Read(ref ensureEntries) == 0,
            "CLOSE_ABORT_NEEDLE_F14_ENSURE_NOT_ENTERED ensure seam must not run after Close during create-seam phase "
            + $"(ensureEntries={ensureEntries})");
        Assert.True(
            Volatile.Read(ref wiresAfterClose) == 0,
            "CLOSE_ABORT_NEEDLE_F14_CREATE_NO_WIRE AfterWirePanelWebViewForTests must not fire after Close "
            + $"(wiresAfterClose={wiresAfterClose})");
        Assert.False(
            window.WebViewReadyForTests,
            "CLOSE_ABORT_NEEDLE_F14_CREATE_NOT_READY WebViewReadyForTests must stay false after Close "
            + "during create-seam phase");
        Assert.True(
            !logDelta.Contains("navigate-panel-async-enter", StringComparison.Ordinal),
            "CLOSE_ABORT_NEEDLE_F14_CREATE_NO_NAV_ASYNC no navigate-panel-async-enter after Close "
            + $"(delta={logDelta})");

        ShellSeams.AfterRecreateCreateEnvironmentAsync = null;
        ShellSeams.AfterRecreateEnsureCoreWebView2Async = null;
        window.AfterWirePanelWebViewForTests = null;
    }

    private static async Task RunEnsureSeamPhaseAsync(MainWindow window, MethodInfo recreateMethod)
    {
        var ensureGate = new ManualResetEventSlim(false);
        var ensureEntered = new ManualResetEventSlim(false);
        var wiresAfterClose = 0;
        var closed = 0;

        ShellSeams.AfterRecreateCreateEnvironmentAsync = null;
        ShellSeams.AfterRecreateEnsureCoreWebView2Async = () =>
        {
            ensureEntered.Set();
            return Task.Run(() => ensureGate.Wait(TimeSpan.FromSeconds(45)));
        };
        window.AfterWirePanelWebViewForTests = _ =>
        {
            if (Volatile.Read(ref closed) != 0)
            {
                Interlocked.Increment(ref wiresAfterClose);
            }
        };

        var recreateTask = (Task)recreateMethod.Invoke(window, null)!;

        await Task.Run(() =>
        {
            if (!ensureEntered.Wait(TimeSpan.FromSeconds(45)))
            {
                throw new Xunit.Sdk.XunitException(
                    "CLOSE_ABORT_PRECONDITION_RECREATE_ENSURE_SEAM ensure seam was not entered "
                    + "(must be awaited after null-core check per ADJ-4)");
            }
        });

        var logBefore = ReadShellLogTail();
        ShellEnvironment.ForceExit = true;
        window.Close();
        ShellEnvironment.ForceExit = false;
        Volatile.Write(ref closed, 1);

        ensureGate.Set();
        try
        {
            await AwaitCompletedOrTimeoutAsync(
                recreateTask,
                TimeSpan.FromSeconds(45),
                "RECREATE_ENSURE_PHASE",
                "RecreatePanelWebViewAsync did not complete after ensure-seam release");
        }
        catch (Exception ex) when (ex is not Xunit.Sdk.XunitException)
        {
        }

        var settleDeadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < settleDeadline)
        {
            await window.Dispatcher.InvokeAsync(
                () => { },
                System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }

        var logAfter = ReadShellLogTail();
        var logDelta = logAfter.Length >= logBefore.Length
            ? logAfter.Substring(logBefore.Length)
            : logAfter;

        Assert.True(
            Volatile.Read(ref wiresAfterClose) == 0,
            "CLOSE_ABORT_NEEDLE_F14_ENSURE_NO_WIRE AfterWirePanelWebViewForTests must not fire after Close "
            + $"(wiresAfterClose={wiresAfterClose})");
        Assert.False(
            window.WebViewReadyForTests,
            "CLOSE_ABORT_NEEDLE_F14_ENSURE_NOT_READY WebViewReadyForTests must stay false after Close "
            + "during ensure-seam phase");
        Assert.True(
            !logDelta.Contains("navigate-panel-async-enter", StringComparison.Ordinal),
            "CLOSE_ABORT_NEEDLE_F14_ENSURE_NO_NAV_ASYNC no navigate-panel-async-enter after Close "
            + $"(delta={logDelta})");

        ShellSeams.AfterRecreateCreateEnvironmentAsync = null;
        ShellSeams.AfterRecreateEnsureCoreWebView2Async = null;
        window.AfterWirePanelWebViewForTests = null;
    }

    private static async Task AwaitCompletedOrTimeoutAsync(
        Task task,
        TimeSpan timeout,
        string timeoutId,
        string detail)
    {
        var finished = await Task.WhenAny(task, Task.Delay(timeout));
        if (finished != task)
        {
            throw new Xunit.Sdk.XunitException($"CLOSE_ABORT_TIMEOUT_{timeoutId} {detail}");
        }

        await task;
    }

    private static string ReadShellLogTail()
    {
        try
        {
            var dir = ShellPaths.ShellLogsDir;
            if (!Directory.Exists(dir))
            {
                return string.Empty;
            }

            var latest = Directory.GetFiles(dir, "shell-*.log")
                .Select(p => new FileInfo(p))
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .FirstOrDefault();
            return latest is null ? string.Empty : File.ReadAllText(latest.FullName);
        }
        catch
        {
            return string.Empty;
        }
    }
}
#endif
