#if NET48
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.ServiceProcess;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Forms;
using GameClub.Shell;
using GameClub.Shell.Shell;
using GameClub.Shell.Windows.IntegrationTests.Seams;
using GameClub.Shell.Windows.IntegrationTests.Shell;
using Xunit;

namespace GameClub.Shell.Windows.IntegrationTests.Wpf;

[Collection("windows-shell-sta")]
[Trait("Category", "WindowsShell")]
public sealed class ShellPollerCloseRaceTests
{
    private readonly WpfStaApplicationFixture _fixture;

    public ShellPollerCloseRaceTests(WpfStaApplicationFixture fixture) => _fixture = fixture;

    [Fact]
    public void shell_poller_tick_completing_after_main_window_close_does_not_touch_tray_or_panel()
    {
        var buildGate = new ManualResetEventSlim(false);
        var buildEntered = new ManualResetEventSlim(false);
        var domainUnhandled = 0;
        var dispatcherUnhandled = 0;
        var updateSnapshotAfterClose = 0;
        var closedFlag = 0;

        void OnDomainUnhandled(object sender, UnhandledExceptionEventArgs e)
        {
            if (e.ExceptionObject is Exception ex)
            {
                LogShellRace(
                    "domain-unhandled",
                    $"type={ex.GetType().FullName} message={ex.Message} stack={ex.StackTrace}");
            }

            Interlocked.Increment(ref domainUnhandled);
        }

        void OnDispatcherUnhandled(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
        {
            LogShellRace(
                "dispatcher-unhandled",
                $"type={e.Exception.GetType().FullName} message={e.Exception.Message} stack={e.Exception.StackTrace}");
            Interlocked.Increment(ref dispatcherUnhandled);
        }

        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandled;
        System.Windows.Application.Current.DispatcherUnhandledException += OnDispatcherUnhandled;

        try
        {
            _fixture.RunAsync(async () =>
            {
                FakeShellSeams.Install();
                FakeShellSeams.Service.Status = ServiceControllerStatus.Running;
                FakeShellSeams.Http.Answers = true;
                ShellSeams.BeforeBuildSnapshot = () =>
                {
                    buildEntered.Set();
                    buildGate.Wait(TimeSpan.FromSeconds(30));
                };

                var window = new MainWindow();
                window.Show();
                window.Hide();

                AttachPollerChangedProbe(
                    window,
                    snap => LogShellRace(
                        "poller-changed",
                        $"visual={snap.VisualState} operatorAnswers={snap.OperatorAnswers}"));

                await Task.Run(() =>
                {
                    if (!buildEntered.Wait(TimeSpan.FromSeconds(30)))
                    {
                        throw new System.TimeoutException("Timed out waiting for poller tick to enter BuildSnapshot.");
                    }
                });

                var trayHost = GetTrayHost(window);
                ToolStripMenuItem? statusLine = null;
                if (trayHost is not null)
                {
                    statusLine = GetStatusLine(trayHost);
                    HookStatusLineForPostCloseUpdates(statusLine, () => Volatile.Read(ref closedFlag), () => Interlocked.Increment(ref updateSnapshotAfterClose));
                }

                await WaitForNavigationStartingCountStableAsync(
                    window,
                    quietPeriod: TimeSpan.FromMilliseconds(400),
                    timeout: TimeSpan.FromSeconds(20));
                var navBeforeClose = window.NavigationStartingCount;
                var logBeforeClose = ReadShellLogTail();

                window.Closed += (_, _) => LogShellRace("window-closed-event", "");

                Volatile.Write(ref closedFlag, 1);
                ShellEnvironment.ForceExit = true;
                LogShellRace("before-window-close", $"navBeforeClose={navBeforeClose}");
                window.Close();
                LogShellRace("after-window-close", "");
                ShellEnvironment.ForceExit = false;

                LogPollerCloseFlags("after-close-immediate", window);

                LogShellRace("before-buildGate-set", "");
                buildGate.Set();
                LogShellRace("after-buildGate-set", "");

                await Task.Delay(TimeSpan.FromSeconds(3));
                LogPollerCloseFlags("after-close-plus-3s", window);

                var lastLoggedNav = navBeforeClose;
                for (var i = 0; i < 30; i++)
                {
                    await Task.Delay(100);
                    var navNow = window.NavigationStartingCount;
                    if (navNow > lastLoggedNav)
                    {
                        LogShellRace(
                            "navigation-after-close",
                            $"navCount={navNow} delta={navNow - navBeforeClose} stack={Environment.StackTrace}");
                        lastLoggedNav = navNow;
                    }
                }

                var logAfterClose = ReadShellLogTail();
                var navDelta = window.NavigationStartingCount - navBeforeClose;
                var panelNavigateAfterClose = logAfterClose
                    .Replace(logBeforeClose, "")
                    .Contains("panel-navigate", StringComparison.Ordinal);
                if (panelNavigateAfterClose)
                {
                    LogShellRace("panel-navigate-after-close", $"stack={Environment.StackTrace}");
                }

                var du = Volatile.Read(ref domainUnhandled);
                var disp = Volatile.Read(ref dispatcherUnhandled);
                var trayUpdates = Volatile.Read(ref updateSnapshotAfterClose);
                Console.WriteLine(
                    $"SHELL-RACE counters-pre-assert UTC={DateTime.UtcNow:O} thread={Thread.CurrentThread.ManagedThreadId} "
                    + $"dispatcher={OnDispatcherThread()} domainUnhandled={du} dispatcherUnhandled={disp} "
                    + $"updateSnapshotAfterClose={trayUpdates} navDelta={navDelta} panelNavigateAfterClose={panelNavigateAfterClose}");

                AssertZero(du, "AppDomain.UnhandledException fired during poller-close race");
                AssertZero(disp, "Dispatcher.UnhandledException fired during poller-close race");
                AssertZero(trayUpdates, "Tray status line updated after MainWindow close");
                AssertZero(navDelta, "NavigationStarting fired after MainWindow close");
                Assert.False(panelNavigateAfterClose, "panel-navigate log line appeared after window close");
            }, TimeSpan.FromSeconds(60));
        }
        finally
        {
            System.Windows.Application.Current.DispatcherUnhandledException -= OnDispatcherUnhandled;
            AppDomain.CurrentDomain.UnhandledException -= OnDomainUnhandled;
            ShellSeams.BeforeBuildSnapshot = null;
            buildGate.Set();
        }
    }

    [Fact]
    public void shell_close_during_ensure_webview_does_not_reach_panel_or_post_close_cancel_counter()
    {
        // Close while parked immediately after EnsureCoreWebView2Async so the post-await
        // _closed abort is load-bearing for P1. WirePanel runs only after that abort, so
        // PanelWebViewWireCount must stay 0 (ShowInitialLoadingPlaceholderAsync also bails
        // on _closed, so counter/nav alone cannot kill P1).
        RunCloseDuringEnsureAwaitRace(
            installGate: (entered, gate) =>
            {
                ShellSeams.AfterEnsureCoreWebView2Async = () =>
                {
                    entered.Set();
                    return Task.Run(() => gate.Wait(TimeSpan.FromSeconds(30)));
                };
            },
            clearGate: () => ShellSeams.AfterEnsureCoreWebView2Async = null,
            timeoutMessage: "Timed out waiting for EnsureCoreWebView2Async completion seam.",
            assertWireCountUnchanged: true,
            assertWebViewReadyStaysFalse: false);
    }

    [Fact]
    public void shell_close_after_loading_placeholder_does_not_arm_ready_or_reach_panel()
    {
        // P2/P9: deeper nav guards still abort panel-navigate after close, so the load-bearing
        // signal for the post-placeholder _closed abort is that _webViewReady must stay false.
        RunCloseDuringEnsureAwaitRace(
            installGate: (entered, gate) =>
            {
                ShellSeams.AfterShowInitialLoadingPlaceholderAsync = () =>
                {
                    entered.Set();
                    return Task.Run(() => gate.Wait(TimeSpan.FromSeconds(30)));
                };
            },
            clearGate: () => ShellSeams.AfterShowInitialLoadingPlaceholderAsync = null,
            timeoutMessage: "Timed out waiting for ShowInitialLoadingPlaceholderAsync completion seam.",
            assertWireCountUnchanged: false,
            assertWebViewReadyStaysFalse: true);
    }

    private void RunCloseDuringEnsureAwaitRace(
        Action<ManualResetEventSlim, ManualResetEventSlim> installGate,
        Action clearGate,
        string timeoutMessage,
        bool assertWireCountUnchanged,
        bool assertWebViewReadyStaysFalse)
    {
        var gate = new ManualResetEventSlim(false);
        var entered = new ManualResetEventSlim(false);

        try
        {
            _fixture.RunAsync(async () =>
            {
                FakeShellSeams.Install();
                FakeShellSeams.Service.Status = ServiceControllerStatus.Running;
                FakeShellSeams.Http.Answers = true;
                // installGate registers an async seam that Wait()s on a thread-pool thread so
                // the STA dispatcher stays free to run Close while EnsureWebView is parked.
                installGate(entered, gate);

                var window = new MainWindow();
                window.Show();
                window.Hide();

                await Task.Run(() =>
                {
                    if (!entered.Wait(TimeSpan.FromSeconds(45)))
                    {
                        throw new System.TimeoutException(timeoutMessage);
                    }
                });

                var navBeforeClose = window.NavigationStartingCount;
                var pendingBeforeClose = window.PanelNavigationPendingCountForTests;
                var wireBeforeClose = window.PanelWebViewWireCountForTests;
                var logBeforeClose = ReadShellLogTail();
                var postCloseCancelsBefore = window.PostCloseCancelledNavigationCount;

                ShellEnvironment.ForceExit = true;
                window.Close();
                ShellEnvironment.ForceExit = false;

                gate.Set();

                await WaitForNavigationStartingCountStableAsync(
                    window,
                    quietPeriod: TimeSpan.FromMilliseconds(800),
                    timeout: TimeSpan.FromSeconds(15));
                for (var i = 0; i < 20; i++)
                {
                    await Task.Delay(100);
                    if (window.PostCloseCancelledNavigationCount != postCloseCancelsBefore
                        || window.NavigationStartingCount != navBeforeClose
                        || window.PanelNavigationPendingCountForTests > pendingBeforeClose
                        || window.LoopbackPanelNavTimeoutArmedForTests
                        || (assertWireCountUnchanged
                            && window.PanelWebViewWireCountForTests != wireBeforeClose)
                        || (assertWebViewReadyStaysFalse && window.WebViewReadyForTests))
                    {
                        break;
                    }
                }

                var logAfterClose = ReadShellLogTail();
                var logDelta = logAfterClose.Length >= logBeforeClose.Length
                    ? logAfterClose.Substring(logBeforeClose.Length)
                    : logAfterClose;
                var navDelta = window.NavigationStartingCount - navBeforeClose;
                var pendingDelta = window.PanelNavigationPendingCountForTests - pendingBeforeClose;
                var postCloseCancelDelta = window.PostCloseCancelledNavigationCount - postCloseCancelsBefore;
                var navigatePanelAfterClose = logDelta.Contains("panel-navigate caller=NavigatePanel", StringComparison.Ordinal);
                var presentOfflineAfterClose = logDelta.Contains("panel-navigate caller=PresentOffline", StringComparison.Ordinal)
                    || logDelta.Contains("present-offline-navigated", StringComparison.Ordinal)
                    || logDelta.Contains("present-offline-enter", StringComparison.Ordinal);

                Assert.True(
                    postCloseCancelDelta == 0 && window.PostCloseCancelledNavigationCount == 0,
                    "CLOSE_ABORT_NEEDLE_COUNTER_ZERO post-close cancelled navigation counter must stay 0 after close during ensure-webview race "
                    + $"(actualDelta={postCloseCancelDelta} absolute={window.PostCloseCancelledNavigationCount})");
                Assert.True(
                    navDelta == 0 && !navigatePanelAfterClose && !presentOfflineAfterClose,
                    "CLOSE_ABORT_NEEDLE_NO_NAV no NavigatePanel or PresentOffline call happens after close "
                    + $"(navDelta={navDelta} navigatePanel={navigatePanelAfterClose} presentOffline={presentOfflineAfterClose})");
                Assert.True(
                    pendingDelta <= 0,
                    "CLOSE_ABORT_NEEDLE_NO_PENDING no pending navigation is recorded after close "
                    + $"(pendingBefore={pendingBeforeClose} pendingAfter={window.PanelNavigationPendingCountForTests} delta={pendingDelta})");
                Assert.False(
                    window.LoopbackPanelNavTimeoutArmedForTests,
                    "CLOSE_ABORT_NEEDLE_NO_LOOPBACK no loopback timer is armed after close");
                if (assertWireCountUnchanged)
                {
                    Assert.True(
                        window.PanelWebViewWireCountForTests == wireBeforeClose,
                        "CLOSE_ABORT_NEEDLE_P1_WIRE post-EnsureCore _closed abort must prevent WirePanel after close "
                        + $"(wireBefore={wireBeforeClose} wireAfter={window.PanelWebViewWireCountForTests})");
                }

                if (assertWebViewReadyStaysFalse)
                {
                    Assert.False(
                        window.WebViewReadyForTests,
                        "CLOSE_ABORT_NEEDLE_P2_READY post-placeholder _closed abort must not set _webViewReady after close");
                }
            }, TimeSpan.FromSeconds(90));
        }
        finally
        {
            clearGate();
            gate.Set();
        }
    }

    /// <summary>
    /// Distinct post-close Navigate target used only by the closed-core P7 test (r17).
    /// Must not match /operator/ or any pre-close panel URL.
    /// </summary>
    internal const string ClosedCoreNavigateSentinelUrl =
        "http://127.0.0.1:5000/shell-blank-r17-p7-sentinel/";

    [Fact]
    public void shell_closed_core_navigate_is_cancelled_without_pending_or_loopback()
    {
        // Behavioural kill for OnPanelNavigationStarting cancel mutants (P3/P4/P6/P7):
        // force a sentinel CoreWebView2.Navigate after MarkClosed; Cancel must be true and Source
        // must never become the sentinel (independent of whether a pre-close /operator/ was in flight).
        try
        {
            _fixture.RunAsync(async () =>
            {
                FakeShellSeams.Install();
                FakeShellSeams.Service.Status = ServiceControllerStatus.Running;
                FakeShellSeams.Http.Answers = true;

                var window = new MainWindow();
                window.Show();
                window.Hide();

                var readyDeadline = DateTime.UtcNow.AddSeconds(45);
                while (DateTime.UtcNow < readyDeadline)
                {
                    if (window.PanelWebViewWireCountForTests >= 1
                        && window.WebViewReadyForTests)
                    {
                        break;
                    }

                    await Task.Delay(100);
                }

                Assert.True(
                    window.PanelWebViewWireCountForTests >= 1,
                    "CoreWebView2 must be wired before forced post-close navigate");
                Assert.True(
                    window.WebViewReadyForTests,
                    "WebView must be ready before forced post-close navigate");

                var pendingBefore = window.PanelNavigationPendingCountForTests;
                var cancelsBefore = window.PostCloseCancelledNavigationCount;
                var cancelTrueBefore = window.PostCloseNavigationStartingCancelTrueCount;
                var navBefore = window.NavigationStartingCount;
                var handledBefore = window.NavigationCompletedHandledCountForTests;
                var logBefore = ReadShellLogTail();

                // Wait for NavigationCompleted signals after close (pre-close in-flight + sentinel).
                // Never sleep for settle — NavigationCompletedObservedForTests is the only wait.
                var completionsNeeded = pendingBefore + 1;
                var completionsSeen = 0;
                var settled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                window.NavigationCompletedObservedForTests = (_, _, _, _) =>
                {
                    if (Interlocked.Increment(ref completionsSeen) >= completionsNeeded)
                    {
                        settled.TrySetResult(true);
                    }
                };

                var cancelObserved = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                window.PostCloseNavigationStartingObservedForTests = () => cancelObserved.TrySetResult(true);

                window.MarkClosedForTests();
                Assert.True(
                    window.TryForceCoreWebView2NavigateForTests(ClosedCoreNavigateSentinelUrl),
                    "forced CoreWebView2.Navigate must run so OnPanelNavigationStarting is exercised");

                await AwaitCompletedOrTimeoutAsync(
                    cancelObserved.Task,
                    TimeSpan.FromSeconds(15),
                    "post-close NavigationStarting cancel was not observed");

                var sourceAfterForced = window.PanelSourceForTests;
                Assert.True(
                    sourceAfterForced.IndexOf("shell-blank-r17-p7-sentinel", StringComparison.OrdinalIgnoreCase) < 0,
                    "CLOSE_ABORT_NEEDLE_P7_SOURCE panel Source must not become the post-close sentinel after forced Navigate "
                    + $"(source={sourceAfterForced})");

                await AwaitCompletedOrTimeoutAsync(
                    settled.Task,
                    TimeSpan.FromSeconds(30),
                    "expected NavigationCompleted for pre-close pending and/or cancelled sentinel after MarkClosed");

                var sourceAfterSettled = window.PanelSourceForTests;
                Assert.True(
                    sourceAfterSettled.IndexOf("shell-blank-r17-p7-sentinel", StringComparison.OrdinalIgnoreCase) < 0,
                    "CLOSE_ABORT_NEEDLE_P7_SOURCE panel Source must not become the post-close sentinel after pre-close nav settled "
                    + $"(source={sourceAfterSettled})");

                var cancelDelta = window.PostCloseCancelledNavigationCount - cancelsBefore;
                var cancelTrueDelta = window.PostCloseNavigationStartingCancelTrueCount - cancelTrueBefore;
                var pendingDelta = window.PanelNavigationPendingCountForTests - pendingBefore;
                var navBodyDelta = window.NavigationStartingCount - navBefore;
                var logAfter = ReadShellLogTail();
                var logDelta = logAfter.Length >= logBefore.Length
                    ? logAfter.Substring(logBefore.Length)
                    : logAfter;
                Assert.True(
                    cancelDelta >= 1,
                    "CLOSE_ABORT_NEEDLE_CANCEL_INC post-close cancelled navigation counter must increment when NavigationStarting fires after close "
                    + $"(cancelDelta={cancelDelta} absolute={window.PostCloseCancelledNavigationCount})");
                Assert.True(
                    pendingDelta <= 0,
                    "CLOSE_ABORT_NEEDLE_CLOSED_NAV_PENDING no pending navigation is recorded after closed-core navigate "
                    + $"(pendingBefore={pendingBefore} pendingAfter={window.PanelNavigationPendingCountForTests} delta={pendingDelta})");
                Assert.False(
                    window.LoopbackPanelNavTimeoutArmedForTests,
                    "CLOSE_ABORT_NEEDLE_CLOSED_NAV_LOOPBACK no loopback timer is armed after closed-core navigate");
                Assert.True(
                    window.NavigationCompletedHandledCountForTests == handledBefore,
                    "CLOSE_ABORT_NEEDLE_CLOSED_NAV_HANDLED closed-core navigate must Cancel so NavigationCompleted is not handled as a panel nav "
                    + $"(handledBefore={handledBefore} handledAfter={window.NavigationCompletedHandledCountForTests})");
                Assert.True(
                    cancelTrueDelta >= 1 && window.PostCloseNavigationStartingCancelTrueCount >= 1,
                    "CLOSE_ABORT_NEEDLE_P7_CANCEL post-close NavigationStarting must record args.Cancel==true "
                    + $"(cancelTrueDelta={cancelTrueDelta} absolute={window.PostCloseNavigationStartingCancelTrueCount})");
                Assert.True(
                    navBodyDelta == 0,
                    "CLOSE_ABORT_NEEDLE_P7_BODY_ZERO post-close navigations must not reach the open NavigationStarting body "
                    + $"(navBodyDelta={navBodyDelta})");
                Assert.True(
                    !logDelta.Contains("panel-navigate caller=NavigatePanel", StringComparison.Ordinal)
                    && !logDelta.Contains("panel-navigate caller=PresentOffline", StringComparison.Ordinal)
                    && !logDelta.Contains("present-offline-enter", StringComparison.Ordinal),
                    "no NavigatePanel or PresentOffline after closed-core navigate");
            }, TimeSpan.FromSeconds(90));
        }
        finally
        {
            FakeShellSeams.RestoreProduction();
        }
    }

    [Fact]
    public void shell_held_operator_navigation_completed_after_close_is_noop()
    {
        // r17 item 3: start /operator/ before close, hold the HTTP response, close, release —
        // NavigationCompleted after close must not handle/offline/pending/loopback/NavigatePanel.
        // Kills OnNavCompleted-_closed when the early return is deleted.
        ShellPanelHttpSplitStub? stub = null;
        try
        {
            _fixture.RunAsync(async () =>
            {
                stub = new ShellPanelHttpSplitStub(ShellPanelHttpSplitStub.AllocateLoopbackPort())
                {
                    OperatorStatusCode = 200,
                    OperatorDelayMilliseconds = 0,
                };
                stub.Start();
                stub.HoldNextPanelOperatorProbe();
                var operatorEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                stub.OperatorHandlerEnteredForTests = operatorEntered;

                FakeShellSeams.Install();
                FakeShellSeams.Service.Status = ServiceControllerStatus.Running;
                FakeShellSeams.Http.Answers = true;
                FakeShellSeams.Http.OperatorPageOk = true;
                ShellSeams.PanelOriginOverride = stub.PanelOrigin;
                ShellSeams.PanelNavigationUrlOverride = stub.OperatorUrl;
                ShellSeams.HttpProbeUrlOverride = stub.ProbeUrl;

                var window = new MainWindow();
                window.Show();
                window.Hide();

                var readyDeadline = DateTime.UtcNow.AddSeconds(45);
                while (DateTime.UtcNow < readyDeadline)
                {
                    if (window.PanelWebViewWireCountForTests >= 1 && window.WebViewReadyForTests)
                    {
                        break;
                    }

                    await Task.Delay(100);
                }

                Assert.True(window.WebViewReadyForTests, "WebView must be ready before held operator nav");

                // Ensure a panel navigate is in flight and held at the stub.
                await AwaitCompletedOrTimeoutAsync(
                    operatorEntered.Task,
                    TimeSpan.FromSeconds(45),
                    "held /operator/ handler did not start before close");

                Assert.True(
                    window.PanelNavigationPendingCountForTests >= 1,
                    "CLOSE_ABORT_NEEDLE_HELD_PENDING_BEFORE expected pending /operator/ before MarkClosed");

                var handledBefore = window.NavigationCompletedHandledCountForTests;
                var pendingBefore = window.PanelNavigationPendingCountForTests;
                var navBefore = window.NavigationStartingCount;
                var logBefore = ReadShellLogTail();

                var completedAfterClose = new TaskCompletionSource<(ulong Id, bool Ok)>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                window.NavigationCompletedObservedForTests = (id, ok, _, _) =>
                {
                    completedAfterClose.TrySetResult((id, ok));
                };

                window.MarkClosedForTests();
                stub.ReleasePanelOperatorProbeHold();

                var completed = await AwaitCompletedOrTimeoutAsync(
                    completedAfterClose.Task,
                    TimeSpan.FromSeconds(30),
                    "held /operator/ NavigationCompleted did not arrive after MarkClosed");

                var logAfter = ReadShellLogTail();
                var logDelta = logAfter.Length >= logBefore.Length
                    ? logAfter.Substring(logBefore.Length)
                    : logAfter;

                Assert.True(
                    window.NavigationCompletedHandledCountForTests == handledBefore,
                    "CLOSE_ABORT_NEEDLE_HELD_NAV_HANDLED held NavigationCompleted after close must not increment handled counter "
                    + $"(handledBefore={handledBefore} handledAfter={window.NavigationCompletedHandledCountForTests} "
                    + $"completedId={completed.Id} ok={completed.Ok})");
                Assert.True(
                    window.PanelNavigationPendingCountForTests == pendingBefore
                    || window.PanelNavigationPendingCountForTests <= pendingBefore,
                    "CLOSE_ABORT_NEEDLE_HELD_NO_PENDING held completion after close must not record new pending "
                    + $"(pendingBefore={pendingBefore} pendingAfter={window.PanelNavigationPendingCountForTests})");
                Assert.False(
                    window.LoopbackPanelNavTimeoutArmedForTests,
                    "CLOSE_ABORT_NEEDLE_HELD_NO_LOOPBACK no loopback timer after held completion post-close");
                Assert.True(
                    window.NavigationStartingCount == navBefore,
                    "CLOSE_ABORT_NEEDLE_HELD_NO_NAV_BODY no new NavigationStarting body after close "
                    + $"(navBefore={navBefore} navAfter={window.NavigationStartingCount})");
                Assert.True(
                    !logDelta.Contains("panel-navigate caller=NavigatePanel", StringComparison.Ordinal)
                    && !logDelta.Contains("panel-navigate caller=PresentOffline", StringComparison.Ordinal)
                    && !logDelta.Contains("present-offline-enter", StringComparison.Ordinal)
                    && !logDelta.Contains("present-offline-navigated", StringComparison.Ordinal),
                    "CLOSE_ABORT_NEEDLE_HELD_NO_OFFLINE no NavigatePanel/PresentOffline after held completion post-close");
            }, TimeSpan.FromSeconds(120));
        }
        finally
        {
            stub?.ReleasePanelOperatorProbeHold();
            stub?.Dispose();
            ShellSeams.PanelOriginOverride = null;
            ShellSeams.PanelNavigationUrlOverride = null;
            ShellSeams.HttpProbeUrlOverride = null;
            FakeShellSeams.RestoreProduction();
        }
    }

    private static async Task AwaitCompletedOrTimeoutAsync(Task task, TimeSpan timeout, string timeoutMessage)
    {
        var finished = await Task.WhenAny(task, Task.Delay(timeout)).ConfigureAwait(false);
        if (finished != task)
        {
            throw new System.TimeoutException(timeoutMessage);
        }

        await task.ConfigureAwait(false);
    }

    private static async Task<T> AwaitCompletedOrTimeoutAsync<T>(Task<T> task, TimeSpan timeout, string timeoutMessage)
    {
        var finished = await Task.WhenAny(task, Task.Delay(timeout)).ConfigureAwait(false);
        if (finished != task)
        {
            throw new System.TimeoutException(timeoutMessage);
        }

        return await task.ConfigureAwait(false);
    }

    [Fact]
    public void shell_post_close_api_calls_do_not_navigate_present_offline_or_arm_loopback()
    {
        try
        {
            _fixture.RunAsync(async () =>
            {
                FakeShellSeams.Install();
                FakeShellSeams.Service.Status = ServiceControllerStatus.Running;
                FakeShellSeams.Http.Answers = true;

                var window = new MainWindow();
                window.Show();
                window.Hide();

                await WaitForNavigationStartingCountStableAsync(
                    window,
                    quietPeriod: TimeSpan.FromMilliseconds(500),
                    timeout: TimeSpan.FromSeconds(45));

                // Wait until the loading placeholder path has committed ready (poller may still be quiet).
                var readyDeadline = DateTime.UtcNow.AddSeconds(30);
                while (DateTime.UtcNow < readyDeadline)
                {
                    if (window.PollerVisualStateForTests == ShellServerVisualState.Running
                        && window.NavigationStartingCount >= 1)
                    {
                        break;
                    }

                    await Task.Delay(100);
                }

                var navBeforeClose = window.NavigationStartingCount;
                var pendingBeforeClose = window.PanelNavigationPendingCountForTests;
                var logBeforeClose = ReadShellLogTail();
                var postCloseCancelsBefore = window.PostCloseCancelledNavigationCount;

                ShellEnvironment.ForceExit = true;
                window.Close();
                ShellEnvironment.ForceExit = false;

                await window.NavigatePanelAsync();
                // FakeHttpSeam probes key off OperatorPageOk (not Answers).
                FakeShellSeams.Http.OperatorPageOk = true;
                window.TriggerProbeThenNavigatePanelForTests();
                await Task.Delay(800);

                var logAfterOkProbe = ReadShellLogTail();
                var logDeltaOkProbe = logAfterOkProbe.Length >= logBeforeClose.Length
                    ? logAfterOkProbe.Substring(logBeforeClose.Length)
                    : logAfterOkProbe;
                Assert.True(
                    !logDeltaOkProbe.Contains("navigate-panel-async-enter", StringComparison.Ordinal),
                    "CLOSE_ABORT_NEEDLE_NAV_ASYNC_ENTER navigate-panel-async-enter must not log after close");
                Assert.True(
                    !logDeltaOkProbe.Contains("panel-navigate caller=NavigatePanel", StringComparison.Ordinal),
                    "CLOSE_ABORT_NEEDLE_FROM_PROBE_NAV panel-navigate caller=NavigatePanel must not log after close");

                var logBeforeFailProbe = ReadShellLogTail();
                FakeShellSeams.Http.OperatorPageOk = false;
                window.TriggerProbeThenNavigatePanelForTests();
                await Task.Delay(800);

                var logAfterFailProbe = ReadShellLogTail();
                var logDeltaFailProbe = logAfterFailProbe.Length >= logBeforeFailProbe.Length
                    ? logAfterFailProbe.Substring(logBeforeFailProbe.Length)
                    : logAfterFailProbe;
                // TryProbeThenNavigatePanelAsync must abort on _closed before EnterRunningPanelLoadFailingMode
                // (which would log panel-nav-retry fail + present-offline-skip via PresentOffline).
                Assert.True(
                    !logDeltaFailProbe.Contains("action=probe outcome=fail", StringComparison.Ordinal),
                    "CLOSE_ABORT_NEEDLE_TRYPROBE_FAIL action=probe outcome=fail must not log after close");
                Assert.True(
                    !logDeltaFailProbe.Contains("present-offline-skip", StringComparison.Ordinal)
                    && !logDeltaFailProbe.Contains("present-offline-enter", StringComparison.Ordinal),
                    "CLOSE_ABORT_NEEDLE_TRYPROBE_OFFLINE present-offline must not run after closed fail probe");

                var logBeforeOffline = ReadShellLogTail();
                await window.ShowOfflineForTestsAsync(new ServerStateSnapshot
                {
                    VisualState = ShellServerVisualState.Stopped,
                    OperatorAnswers = false,
                });
                await window.PresentOfflineForTestsAsync("stopped");
                await Task.Delay(300);

                var logAfterClose = ReadShellLogTail();
                var logDeltaOffline = logAfterClose.Length >= logBeforeOffline.Length
                    ? logAfterClose.Substring(logBeforeOffline.Length)
                    : logAfterClose;
                var navDelta = window.NavigationStartingCount - navBeforeClose;
                var pendingDelta = window.PanelNavigationPendingCountForTests - pendingBeforeClose;
                var postCloseCancelDelta = window.PostCloseCancelledNavigationCount - postCloseCancelsBefore;

                // PRESENT_OFFLINE before API_COUNTER_ZERO so P5 (PresentOffline _closed removed) kills on its own needle first.
                Assert.True(
                    !logDeltaOffline.Contains("show-offline-enter", StringComparison.Ordinal)
                    && !logDeltaOffline.Contains("show-offline-throttle-skip", StringComparison.Ordinal)
                    && !logDeltaOffline.Contains("show-offline-deferred", StringComparison.Ordinal),
                    "CLOSE_ABORT_NEEDLE_SHOW_OFFLINE show-offline-* must not log after close");
                Assert.True(
                    !logDeltaOffline.Contains("panel-navigate caller=PresentOffline", StringComparison.Ordinal)
                    && !logDeltaOffline.Contains("present-offline-enter", StringComparison.Ordinal)
                    && !logDeltaOffline.Contains("present-offline-navigated", StringComparison.Ordinal),
                    "CLOSE_ABORT_NEEDLE_PRESENT_OFFLINE present-offline must not run after close");
                Assert.True(
                    postCloseCancelDelta == 0 && window.PostCloseCancelledNavigationCount == 0,
                    "CLOSE_ABORT_NEEDLE_API_COUNTER_ZERO post-close cancelled navigation counter must stay 0 after post-close API calls "
                    + $"(actualDelta={postCloseCancelDelta} absolute={window.PostCloseCancelledNavigationCount})");
                Assert.True(
                    navDelta == 0,
                    "no NavigationStarting after post-close API calls " + $"(navDelta={navDelta})");
                Assert.True(
                    pendingDelta <= 0,
                    "no pending navigation is recorded after post-close API calls "
                    + $"(pendingBefore={pendingBeforeClose} pendingAfter={window.PanelNavigationPendingCountForTests} delta={pendingDelta})");
                Assert.False(
                    window.LoopbackPanelNavTimeoutArmedForTests,
                    "no loopback timer is armed after post-close API calls");
            }, TimeSpan.FromSeconds(90));
        }
        finally
        {
            FakeShellSeams.RestoreProduction();
        }
    }

    private static async Task WaitForNavigationStartingCountStableAsync(
        MainWindow window,
        TimeSpan quietPeriod,
        TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow.Add(timeout);
        var last = window.NavigationStartingCount;
        var lastChangeUtc = DateTime.UtcNow;
        while (DateTime.UtcNow < deadline)
        {
            await Task.Delay(50);
            var now = window.NavigationStartingCount;
            if (now != last)
            {
                last = now;
                lastChangeUtc = DateTime.UtcNow;
                continue;
            }

            if (DateTime.UtcNow - lastChangeUtc >= quietPeriod)
            {
                return;
            }
        }

        throw new System.TimeoutException(
            $"NavigationStartingCount did not stay stable for {quietPeriod.TotalMilliseconds:F0}ms "
            + $"(last={last}) within {timeout.TotalSeconds:F0}s");
    }

    private static void AssertZero(int actual, string message)
    {
        if (actual != 0)
        {
            throw new Xunit.Sdk.XunitException($"{message} (actual={actual}).");
        }

        Assert.Equal(0, actual);
    }

    private static void LogPollerCloseFlags(string phase, MainWindow window)
    {
        var mainClosed = ReadMainWindowClosed(window);
        var pollerDisposed = ReadPollerDisposed(window);
        LogShellRace(
            $"flags-{phase}",
            $"MainWindow._closed={mainClosed} ServerStatePoller._disposed={pollerDisposed}");
    }

    private static bool ReadMainWindowClosed(MainWindow window)
    {
        var field = typeof(MainWindow).GetField("_closed", BindingFlags.Instance | BindingFlags.NonPublic);
        return field is not null && (bool)field.GetValue(window)!;
    }

    private static bool ReadPollerDisposed(MainWindow window)
    {
        var poller = GetPoller(window);
        if (poller is null)
        {
            return false;
        }

        var field = typeof(ServerStatePoller).GetField("_disposed", BindingFlags.Instance | BindingFlags.NonPublic);
        return field is not null && (bool)field.GetValue(poller)!;
    }

    private static ServerStatePoller? GetPoller(MainWindow window)
    {
        var field = typeof(MainWindow).GetField("_poller", BindingFlags.Instance | BindingFlags.NonPublic);
        return field?.GetValue(window) as ServerStatePoller;
    }

    private static void AttachPollerChangedProbe(MainWindow window, Action<ServerStateSnapshot> handler)
    {
        var poller = GetPoller(window);
        if (poller is null)
        {
            return;
        }

        var add = typeof(ServerStatePoller).GetEvent("Changed", BindingFlags.Instance | BindingFlags.Public)!
            .GetAddMethod(nonPublic: true)!;
        add.Invoke(poller, new object[] { handler });
    }

    private static bool OnDispatcherThread() =>
        System.Windows.Application.Current?.Dispatcher?.CheckAccess() == true;

    private static void LogShellRace(string tag, string detail)
    {
        Console.WriteLine(
            $"SHELL-RACE tag={tag} UTC={DateTime.UtcNow:O} thread={Thread.CurrentThread.ManagedThreadId} "
            + $"dispatcher={OnDispatcherThread()} {detail}");
    }

    private static object? GetTrayHost(MainWindow window)
    {
        var field = typeof(MainWindow).GetField("_tray", BindingFlags.Instance | BindingFlags.NonPublic);
        return field?.GetValue(window);
    }

    private static ToolStripMenuItem GetStatusLine(object trayHost)
    {
        var field = trayHost.GetType().GetField("_statusLine", BindingFlags.Instance | BindingFlags.NonPublic);
        return (ToolStripMenuItem)field!.GetValue(trayHost)!;
    }

    private static void HookStatusLineForPostCloseUpdates(
        ToolStripMenuItem statusLine,
        Func<int> closedFlagReader,
        Action recordUpdateAfterClose)
    {
        statusLine.TextChanged += (_, _) =>
        {
            if (closedFlagReader() != 0)
            {
                LogShellRace("tray-status-line-after-close", $"stack={Environment.StackTrace}");
                recordUpdateAfterClose();
            }
        };
    }

    private static string ReadShellLogTail()
    {
        try
        {
            if (!Directory.Exists(ShellPaths.ShellLogsDir))
            {
                return "";
            }

            return Directory.GetFiles(ShellPaths.ShellLogsDir, "shell-*.log")
                .Select(File.ReadAllText)
                .Aggregate("", string.Concat);
        }
        catch
        {
            return "";
        }
    }
}
#endif
