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
using Microsoft.Web.WebView2.Core;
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

                var postCloseActivity = new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                var window = new MainWindow();
                // Test-owned: observe WirePanel after the ensure seam resumes (P1/P8 activity).
                window.AfterWirePanelWebViewForTests = _ => postCloseActivity.TrySetResult(true);

                window.Show();
                window.Hide();

                await Task.Run(() =>
                {
                    if (!entered.Wait(TimeSpan.FromSeconds(45)))
                    {
                        throw new Xunit.Sdk.XunitException(
                            $"CLOSE_ABORT_TIMEOUT_ENSURE_SEAM {timeoutMessage}");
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

                // Bounded optional wait for post-close wire/ready activity (no 15s quiet hang under P8).
                _ = await TryAwaitSignalAsync(postCloseActivity.Task, TimeSpan.FromSeconds(5));
                if (assertWebViewReadyStaysFalse)
                {
                    var readyDeadline = DateTime.UtcNow.AddSeconds(5);
                    while (DateTime.UtcNow < readyDeadline && !window.WebViewReadyForTests)
                    {
                        await window.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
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
        // force a sentinel CoreWebView2.Navigate after MarkClosed. Cancel/URI observed via a
        // test-owned NavigationStarting handler registered after WirePanelWebView (not product hooks).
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
                while (DateTime.UtcNow < readyDeadline
                       && (window.PanelWebViewWireCountForTests < 1 || !window.WebViewReadyForTests))
                {
                    await window.Dispatcher.InvokeAsync(
                        () => { },
                        System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                }

                Assert.True(
                    window.PanelWebViewWireCountForTests >= 1,
                    "CLOSE_ABORT_PRECONDITION_WIRE CoreWebView2 must be wired before forced post-close navigate");
                Assert.True(
                    window.WebViewReadyForTests,
                    "CLOSE_ABORT_PRECONDITION_READY WebView must be ready before forced post-close navigate");

                var core = window.PanelCoreWebView2ForTests;
                Assert.True(core is not null, "CLOSE_ABORT_PRECONDITION_CORE Panel CoreWebView2 required");

                var pendingBefore = window.PanelNavigationPendingCountForTests;
                var cancelsBefore = window.PostCloseCancelledNavigationCount;
                var cancelTrueBefore = window.PostCloseNavigationStartingCancelTrueCount;
                var navBefore = window.NavigationStartingCount;
                var handledBefore = window.NavigationCompletedHandledCountForTests;
                var logBefore = ReadShellLogTail();

                var markClosed = false;
                var postCloseNavStarting = new TaskCompletionSource<(string Uri, bool Cancel)>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                // Subscribe AFTER product WirePanel handler so Cancel reflects product mutations.
                core!.NavigationStarting += (_, args) =>
                {
                    if (!markClosed)
                    {
                        return;
                    }

                    postCloseNavStarting.TrySetResult((args.Uri ?? "", args.Cancel));
                };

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

                markClosed = true;
                window.MarkClosedForTests();
                Assert.True(
                    window.TryForceCoreWebView2NavigateForTests(ClosedCoreNavigateSentinelUrl),
                    "forced CoreWebView2.Navigate must run so OnPanelNavigationStarting is exercised");

                var starting = await AwaitCompletedOrTimeoutAsync(
                    postCloseNavStarting.Task,
                    TimeSpan.FromSeconds(15),
                    "POST_CLOSE_NAV_STARTING",
                    $"post-close NavigationStarting was not observed (cancels={window.PostCloseCancelledNavigationCount} source={window.PanelSourceForTests})");

                var sourceAfterForced = window.PanelSourceForTests;
                Assert.True(
                    sourceAfterForced.IndexOf("shell-blank-r17-p7-sentinel", StringComparison.OrdinalIgnoreCase) < 0,
                    "CLOSE_ABORT_NEEDLE_P7_SOURCE_FORCE panel Source must not become the post-close sentinel after forced Navigate "
                    + $"(source={sourceAfterForced} startingUri={starting.Uri} cancel={starting.Cancel})");

                await AwaitCompletedOrTimeoutAsync(
                    settled.Task,
                    TimeSpan.FromSeconds(30),
                    "POST_CLOSE_NAV_COMPLETED",
                    $"expected NavigationCompleted after MarkClosed (pendingBefore={pendingBefore} seen={completionsSeen} source={window.PanelSourceForTests})");

                var sourceAfterSettled = window.PanelSourceForTests;
                Assert.True(
                    sourceAfterSettled.IndexOf("shell-blank-r17-p7-sentinel", StringComparison.OrdinalIgnoreCase) < 0,
                    "CLOSE_ABORT_NEEDLE_P7_SOURCE_SETTLED panel Source must not become the post-close sentinel after pre-close nav settled "
                    + $"(source={sourceAfterSettled})");

                var cancelDelta = window.PostCloseCancelledNavigationCount - cancelsBefore;
                var cancelTrueDelta = window.PostCloseNavigationStartingCancelTrueCount - cancelTrueBefore;
                var pendingDelta = window.PanelNavigationPendingCountForTests - pendingBefore;
                var navBodyDelta = window.NavigationStartingCount - navBefore;
                var logAfter = ReadShellLogTail();
                var logDelta = logAfter.Length >= logBefore.Length
                    ? logAfter.Substring(logBefore.Length)
                    : logAfter;

                // P7 declared needle set includes P7_CANCEL and P7_SOURCE (SOURCE asserted above).
                Assert.True(
                    starting.Cancel
                    && cancelTrueDelta >= 1
                    && window.PostCloseNavigationStartingCancelTrueCount >= 1,
                    "CLOSE_ABORT_NEEDLE_P7_CANCEL post-close NavigationStarting must record args.Cancel==true "
                    + $"(starting.Cancel={starting.Cancel} cancelTrueDelta={cancelTrueDelta} absolute={window.PostCloseNavigationStartingCancelTrueCount})");
                Assert.True(
                    cancelDelta >= 1,
                    "CLOSE_ABORT_NEEDLE_CANCEL_INC post-close cancelled navigation counter must increment when NavigationStarting fires after close "
                    + $"(cancelDelta={cancelDelta} absolute={window.PostCloseCancelledNavigationCount})");
                // P4 may fail CLOSED_NAV_PENDING and/or BODY_ZERO / HANDLED — all declared for P4.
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
                while (DateTime.UtcNow < readyDeadline
                       && (window.PanelWebViewWireCountForTests < 1 || !window.WebViewReadyForTests))
                {
                    await window.Dispatcher.InvokeAsync(
                        () => { },
                        System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                }

                Assert.True(
                    window.WebViewReadyForTests,
                    "CLOSE_ABORT_PRECONDITION_READY WebView must be ready before held operator nav");

                // Ensure a panel navigate is in flight and held at the stub.
                await AwaitCompletedOrTimeoutAsync(
                    operatorEntered.Task,
                    TimeSpan.FromSeconds(45),
                    "HELD_OPERATOR_ENTERED",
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
                    "HELD_NAV_COMPLETED",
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

    [Fact]
    public void shell_first_panel_navigation_is_loading_placeholder_not_about_blank()
    {
        // Kills L1–L4 (+ never about:blank). Observes NavigationStarting via AfterWirePanelWebViewForTests.
        // Parks AfterShowInitialLoadingPlaceholderAsync so L3/L4 assert while Source is still the loading URI.
        var enteredPlaceholder = new ManualResetEventSlim(false);
        var releasePlaceholder = new ManualResetEventSlim(false);
        try
        {
            _fixture.RunAsync(async () =>
            {
                FakeShellSeams.Install();
                FakeShellSeams.Service.Status = ServiceControllerStatus.Running;
                FakeShellSeams.Http.Answers = true;

                // Capture URI + ready flag inside NavigationStarting (not after await) so L1
                // ordering is observed before EnsureWebView continues past the placeholder.
                var firstNav = new TaskCompletionSource<(string Uri, bool ReadyAtStart)>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

                ShellSeams.AfterShowInitialLoadingPlaceholderAsync = () =>
                {
                    enteredPlaceholder.Set();
                    return Task.Run(() => releasePlaceholder.Wait(TimeSpan.FromSeconds(45)));
                };

                var window = new MainWindow();
                window.AfterWirePanelWebViewForTests = core =>
                {
                    core.NavigationStarting += (_, args) =>
                    {
                        firstNav.TrySetResult((args.Uri ?? "", window.WebViewReadyForTests));
                    };
                };

                window.Show();
                window.Hide();

                var first = await AwaitCompletedOrTimeoutAsync(
                    firstNav.Task,
                    TimeSpan.FromSeconds(45),
                    "FIRST_NAV_STARTING",
                    "first NavigationStarting was not observed after WirePanel");
                var firstUri = first.Uri;

                // URI first so L2 (no placeholder) kills on L_FIRST_* before the L1 ready ordering assert.
                Assert.True(
                    firstUri.IndexOf("about:blank", StringComparison.OrdinalIgnoreCase) < 0,
                    "CLOSE_ABORT_NEEDLE_L_FIRST_NOT_BLANK first panel NavigationStarting must not be about:blank "
                    + $"(uri={firstUri})");
                Assert.True(
                    ShellPanelLoadingHtml.IsLoadingDataUri(firstUri),
                    "CLOSE_ABORT_NEEDLE_L_FIRST_LOADING first panel NavigationStarting must be the loading placeholder "
                    + $"(uri={firstUri})");
                // L1 sets _webViewReady before the placeholder await; loading NavigationStarting must see ready=false.
                Assert.False(
                    first.ReadyAtStart,
                    "CLOSE_ABORT_NEEDLE_L1_READY_TOO_EARLY _webViewReady must stay false until after the loading placeholder "
                    + $"(uri={firstUri} readyAtStart={first.ReadyAtStart})");

                await Task.Run(() =>
                {
                    if (!enteredPlaceholder.Wait(TimeSpan.FromSeconds(45)))
                    {
                        throw new Xunit.Sdk.XunitException(
                            "CLOSE_ABORT_TIMEOUT_FIRST_NAV_PLACEHOLDER_SEAM placeholder completion seam was not entered");
                    }
                });

                Assert.False(
                    window.OfflineShownForTests,
                    "CLOSE_ABORT_NEEDLE_L3_OFFLINE_NOT_FROM_LOADING loading placeholder completion must not set offline-shown");

                // r22: AfterShow park runs after loading NavigationCompleted — tracked last-nav is
                // the loading URI. Do NOT wait on WPF Source/SourceChanged (data: never raises it).
                Assert.True(
                    ShellPanelLoadingHtml.IsLoadingDataUri(window.TrackedCompletedSuccessUriForTests),
                    "CLOSE_ABORT_PRECONDITION_L4_LOADING_TRACKED tracked completed-success must be loading URI "
                    + $"(tracked={window.TrackedCompletedSuccessUriForTests} source={window.PanelSourceForTests})");

                // Drive the same offline-page predicate PresentOffline uses while loading is tracked.
                Assert.False(
                    window.IsOfflineDataPageActiveForTests,
                    "CLOSE_ABORT_NEEDLE_L4_LOADING_NOT_OFFLINE IsOfflineDataPageActive must exclude loading URI "
                    + $"(tracked={window.TrackedCompletedSuccessUriForTests} source={window.PanelSourceForTests})");

                releasePlaceholder.Set();

                var readyDeadline = DateTime.UtcNow.AddSeconds(45);
                while (DateTime.UtcNow < readyDeadline && !window.WebViewReadyForTests)
                {
                    await window.Dispatcher.InvokeAsync(
                        () => { },
                        System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                }

                Assert.True(
                    window.WebViewReadyForTests,
                    "CLOSE_ABORT_PRECONDITION_READY WebView must become ready after loading placeholder");
            }, TimeSpan.FromSeconds(90));
        }
        finally
        {
            releasePlaceholder.Set();
            ShellSeams.AfterShowInitialLoadingPlaceholderAsync = null;
            FakeShellSeams.RestoreProduction();
        }
    }

    [Fact]
    public void shell_poller_running_branch_does_not_navigate_before_webview_ready()
    {
        // Kills L5: removing `&& _webViewReady` lets Running poller start TryProbeThenNavigatePanelAsync
        // before ready (deeper :1167/:1749 still block Navigate). Behavioural proof = no pre-ready
        // HttpProbe seam entry and no /operator NavigationStarting while !_webViewReady.
        var enteredPlaceholder = new ManualResetEventSlim(false);
        var releasePlaceholder = new ManualResetEventSlim(false);
        var probeGate = new ManualResetEventSlim(false);
        BlockingCountingHttpProbeSeam? blockingProbe = null;
        try
        {
            _fixture.RunAsync(async () =>
            {
                FakeShellSeams.Install();
                FakeShellSeams.Service.Status = ServiceControllerStatus.Running;
                FakeShellSeams.Http.Answers = true;
                FakeShellSeams.Http.OperatorPageOk = true;

                var operatorNavBeforeReady = 0;
                MainWindow? windowRef = null;
                blockingProbe = new BlockingCountingHttpProbeSeam(
                    FakeShellSeams.Http,
                    probeGate,
                    () => windowRef is { WebViewReadyForTests: false });
                ShellSeams.HttpProbe = blockingProbe;

                var window = new MainWindow();
                windowRef = window;
                window.AfterWirePanelWebViewForTests = core =>
                {
                    core.NavigationStarting += (_, args) =>
                    {
                        var uri = args.Uri ?? "";
                        if (!window.WebViewReadyForTests
                            && uri.IndexOf("/operator", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            Interlocked.Increment(ref operatorNavBeforeReady);
                        }
                    };
                };

                // Park after Wire+placeholder start but before ready: hold AfterShowInitialLoadingPlaceholderAsync.
                ShellSeams.AfterShowInitialLoadingPlaceholderAsync = () =>
                {
                    enteredPlaceholder.Set();
                    return Task.Run(() => releasePlaceholder.Wait(TimeSpan.FromSeconds(45)));
                };

                window.Show();
                window.Hide();

                await Task.Run(() =>
                {
                    if (!enteredPlaceholder.Wait(TimeSpan.FromSeconds(45)))
                    {
                        throw new Xunit.Sdk.XunitException(
                            "CLOSE_ABORT_TIMEOUT_L5_PLACEHOLDER_SEAM placeholder completion seam was not entered");
                    }
                });

                Assert.False(
                    window.WebViewReadyForTests,
                    "CLOSE_ABORT_PRECONDITION_NOT_READY ready must stay false while parked after placeholder");

                // Count+block only during the forced pre-ready tick window (not during TriggerProbe).
                blockingProbe.CaptureAndBlockPreReadyProbes = true;

                // Arm AFTER park so the next tick is while !_webViewReady (not a pre-park tick).
                var tickWhileNotReady = new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                ShellSeams.OnPollerTickTrace = _ =>
                {
                    if (!window.WebViewReadyForTests)
                    {
                        tickWhileNotReady.TrySetResult(true);
                    }
                };

                await AwaitCompletedOrTimeoutAsync(
                    tickWhileNotReady.Task,
                    TimeSpan.FromSeconds(45),
                    "L5_POLLER_TICK_WHILE_NOT_READY",
                    "no poller tick observed while _webViewReady was still false");

                // Drain dispatcher so OnPollerSnapshotChanged (Dispatcher.Invoke from Tick) has run.
                // Under L5, TryProbeThenNavigatePanelAsync enters HttpProbe on a threadpool thread and
                // waits on probeGate — poll until entry, idle budget, or deadline (product stays at 0).
                var probeEntryDeadline = DateTime.UtcNow.AddSeconds(10);
                var idleCount = 0;
                while (DateTime.UtcNow < probeEntryDeadline
                       && blockingProbe.PreReadyOperatorProbeEntries == 0
                       && idleCount < 40)
                {
                    await window.Dispatcher.InvokeAsync(
                        () => { },
                        System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                    idleCount++;
                }

                Assert.True(
                    window.PollerVisualStateForTests == ShellServerVisualState.Running,
                    "CLOSE_ABORT_PRECONDITION_L5_RUNNING_TICK poller must report Running after the forced tick "
                    + $"(visual={window.PollerVisualStateForTests})");
                Assert.False(
                    window.WebViewReadyForTests,
                    "CLOSE_ABORT_PRECONDITION_L5_STILL_NOT_READY ready must stay false through the Running tick");

                var preReadyProbeEntriesAfterTick = blockingProbe.PreReadyOperatorProbeEntries;
                Assert.True(
                    preReadyProbeEntriesAfterTick == 0
                    && Volatile.Read(ref operatorNavBeforeReady) == 0,
                    "CLOSE_ABORT_NEEDLE_L5_NO_PRE_READY_ACTIVITY no pre-ready HttpProbe entry and no /operator nav "
                    + $"while !_webViewReady (probeEntries={preReadyProbeEntriesAfterTick} operatorNav={operatorNavBeforeReady})");

                // Stop capturing so TriggerProbe does not hang on the gate; L5's already-blocked tick
                // probe keeps _panelProbeInFlight until finally releases probeGate.
                blockingProbe.CaptureAndBlockPreReadyProbes = false;

                var logBeforeTrigger = ReadShellLogTail();
                await window.TriggerProbeThenNavigatePanelForTestsAsync();
                var logAfterTrigger = ReadShellLogTail();
                var triggerDelta = logAfterTrigger.Length >= logBeforeTrigger.Length
                    ? logAfterTrigger.Substring(logBeforeTrigger.Length)
                    : logAfterTrigger;
                Assert.True(
                    !triggerDelta.Contains("reason=probe-in-flight", StringComparison.Ordinal),
                    "CLOSE_ABORT_OBS_L5_NO_PROBE_IN_FLIGHT TriggerProbe must not see probe-in-flight on baseline "
                    + $"(delta={triggerDelta})");

                probeGate.Set();
                releasePlaceholder.Set();

                var readyDeadline = DateTime.UtcNow.AddSeconds(45);
                while (DateTime.UtcNow < readyDeadline && !window.WebViewReadyForTests)
                {
                    await window.Dispatcher.InvokeAsync(
                        () => { },
                        System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                }

                Assert.True(
                    window.WebViewReadyForTests,
                    "CLOSE_ABORT_PRECONDITION_READY ready after releasing placeholder seam");
            }, TimeSpan.FromSeconds(120));
        }
        finally
        {
            probeGate.Set();
            releasePlaceholder.Set();
            ShellSeams.OnPollerTickTrace = null;
            ShellSeams.AfterShowInitialLoadingPlaceholderAsync = null;
            FakeShellSeams.RestoreProduction();
        }
    }

    [Fact]
    public void shell_offline_already_shown_skips_second_present()
    {
        // T2 / N3: completed-success offline tracked → second PresentOffline alreadyShown skip, no second Navigate.
        try
        {
            _fixture.RunAsync(async () =>
            {
                FakeShellSeams.Install();
                FakeShellSeams.Service.Status = ServiceControllerStatus.Stopped;
                FakeShellSeams.Http.Answers = false;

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
                    "CLOSE_ABORT_PRECONDITION_READY WebView must be ready before PresentOffline");

                await window.PresentOfflineForTestsAsync("stopped");

                // Wait on tracked completed-success URI — not IsOfflineDataPageActiveForTests (N4 mutates that).
                var trackedDeadline = DateTime.UtcNow.AddSeconds(45);
                while (DateTime.UtcNow < trackedDeadline
                       && !IsNonLoadingOfflineDataUri(window.TrackedCompletedSuccessUriForTests))
                {
                    await window.Dispatcher.InvokeAsync(
                        () => { },
                        System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                }

                Assert.True(
                    IsNonLoadingOfflineDataUri(window.TrackedCompletedSuccessUriForTests),
                    "CLOSE_ABORT_PRECONDITION_OFFLINE_TRACKED offline completed-success must be tracked "
                    + $"(tracked={window.TrackedCompletedSuccessUriForTests})");
                Assert.True(
                    window.OfflineShownForTests,
                    "CLOSE_ABORT_PRECONDITION_OFFLINE_SHOWN _offlineShown must be true after offline success");

                var logBefore = ReadShellLogTail();
                await window.PresentOfflineForTestsAsync("stopped");
                var logAfter = ReadShellLogTail();
                var logDelta = logAfter.Length >= logBefore.Length
                    ? logAfter.Substring(logBefore.Length)
                    : logAfter;

                Assert.True(
                    logDelta.Contains("alreadyShown=true", StringComparison.Ordinal),
                    "CLOSE_ABORT_NEEDLE_OFFLINE_ALREADY_SHOWN_SKIP second PresentOffline must skip with alreadyShown=true "
                    + $"(delta={logDelta})");
                Assert.True(
                    !logDelta.Contains("present-offline-enter", StringComparison.Ordinal)
                    && !logDelta.Contains("panel-navigate caller=PresentOffline", StringComparison.Ordinal),
                    "CLOSE_ABORT_OBS_OFFLINE_ALREADY_SHOWN_NO_NAV second PresentOffline must not Navigate again "
                    + $"(delta={logDelta})");
            }, TimeSpan.FromSeconds(90));
        }
        finally
        {
            FakeShellSeams.RestoreProduction();
        }
    }

    [Fact]
    public void shell_restore_running_panel_offline_uses_tracked_nav()
    {
        // T3 / N5: RestoreRunningPanelOfflineView skips when tracked data: is shown; navigates when not.
        try
        {
            _fixture.RunAsync(async () =>
            {
                FakeShellSeams.Install();
                FakeShellSeams.Service.Status = ServiceControllerStatus.Stopped;
                FakeShellSeams.Http.Answers = false;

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
                    "CLOSE_ABORT_PRECONDITION_READY WebView must be ready before restore test");

                await window.PresentOfflineForTestsAsync("panel-unavailable");
                // Wait on tracked URI — not IsOfflineDataPageActiveForTests (N4 mutates that predicate).
                var trackedDeadline = DateTime.UtcNow.AddSeconds(45);
                while (DateTime.UtcNow < trackedDeadline
                       && !IsNonLoadingOfflineDataUri(window.TrackedCompletedSuccessUriForTests))
                {
                    await window.Dispatcher.InvokeAsync(
                        () => { },
                        System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                }

                Assert.True(
                    IsNonLoadingOfflineDataUri(window.TrackedCompletedSuccessUriForTests)
                    && window.OfflineShownForTests,
                    "CLOSE_ABORT_PRECONDITION_OFFLINE_TRACKED offline must be tracked before restore "
                    + $"(tracked={window.TrackedCompletedSuccessUriForTests})");

                window.SetRunningPanelLoadFailingForTests(true);

                var logBeforeSkip = ReadShellLogTail();
                window.RestoreRunningPanelOfflineViewForTests();
                var logAfterSkip = ReadShellLogTail();
                var deltaSkip = logAfterSkip.Length >= logBeforeSkip.Length
                    ? logAfterSkip.Substring(logBeforeSkip.Length)
                    : logAfterSkip;

                Assert.True(
                    !deltaSkip.Contains("panel-navigate caller=RestoreRunningPanelOffline", StringComparison.Ordinal),
                    "CLOSE_ABORT_NEEDLE_RESTORE_OFFLINE_TRACKED restore must not Navigate when tracked data: is shown "
                    + $"(delta={deltaSkip} tracked={window.TrackedCompletedSuccessUriForTests} source={window.PanelSourceForTests})");

                // Invalidate tracked (new Navigate) so restore must re-present offline html.
                Assert.True(
                    window.TryForceCoreWebView2NavigateForTests("http://127.0.0.1:9/operator/"),
                    "CLOSE_ABORT_PRECONDITION_RESTORE_INVALIDATE force Navigate must issue to clear tracked");

                var startingAfter = new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                var core = window.PanelCoreWebView2ForTests
                    ?? throw new Xunit.Sdk.XunitException("CLOSE_ABORT_PRECONDITION_CORE CoreWebView2 required");
                void OnStarting(object? sender, CoreWebView2NavigationStartingEventArgs args)
                {
                    startingAfter.TrySetResult(true);
                }

                core.NavigationStarting += OnStarting;
                try
                {
                    // If Starting already fired for the force Navigate, tracked is cleared.
                    if (!string.IsNullOrEmpty(window.TrackedCompletedSuccessUriForTests))
                    {
                        await AwaitCompletedOrTimeoutAsync(
                            startingAfter.Task,
                            TimeSpan.FromSeconds(15),
                            "RESTORE_INVALIDATE_STARTING",
                            "forced Navigate did not raise NavigationStarting to invalidate tracked");
                    }
                }
                finally
                {
                    core.NavigationStarting -= OnStarting;
                }

                // Drain so BeginNavigation has cleared tracked.
                for (var i = 0; i < 5; i++)
                {
                    await window.Dispatcher.InvokeAsync(
                        () => { },
                        System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                }

                Assert.True(
                    string.IsNullOrEmpty(window.TrackedCompletedSuccessUriForTests)
                    || !window.TrackedCompletedSuccessUriForTests!.StartsWith("data:", StringComparison.OrdinalIgnoreCase),
                    "CLOSE_ABORT_PRECONDITION_RESTORE_TRACKED_CLEARED tracked data: must be cleared before re-restore "
                    + $"(tracked={window.TrackedCompletedSuccessUriForTests})");

                // Offline still "shown" flag but tracked is not data: — restore must Navigate.
                window.SetRunningPanelLoadFailingForTests(true);
                var logBeforeNav = ReadShellLogTail();
                window.RestoreRunningPanelOfflineViewForTests();
                var logAfterNav = ReadShellLogTail();
                var deltaNav = logAfterNav.Length >= logBeforeNav.Length
                    ? logAfterNav.Substring(logBeforeNav.Length)
                    : logAfterNav;

                Assert.True(
                    deltaNav.Contains("panel-navigate caller=RestoreRunningPanelOffline", StringComparison.Ordinal),
                    "CLOSE_ABORT_OBS_RESTORE_OFFLINE_MUST_NAV restore must Navigate when tracked data: is not shown "
                    + $"(delta={deltaNav})");
            }, TimeSpan.FromSeconds(90));
        }
        finally
        {
            FakeShellSeams.RestoreProduction();
        }
    }

    [Fact]
    public void shell_failed_or_stale_completion_does_not_count_as_offline_shown()
    {
        // T4 / N1 / N2 / N6:
        // Phase A — cancel offline once (IsSuccess=false) must not mark shown (N1 / OFFLINE_NOT_SHOWN_ON_FAIL).
        // Phase B — supersede in-flight offline so completion is stale (N2/N6 / OFFLINE_STALE_NOT_SHOWN).
        try
        {
            _fixture.RunAsync(async () =>
            {
                FakeShellSeams.Install();
                FakeShellSeams.Service.Status = ServiceControllerStatus.Running;
                FakeShellSeams.Http.Answers = false;

                var cancelFirstOffline = 1;
                var failedOfflineCompleted = new TaskCompletionSource<(ulong Id, bool Ok)>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                var offlineStarting = new TaskCompletionSource<ulong>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                var offlineCompleted = new TaskCompletionSource<(ulong Id, bool Ok)>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                var supersedeStarting = new TaskCompletionSource<ulong>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                var phase = 0; // 0=fail-cancel, 1=stale-supersede
                MainWindow? windowRef = null;

                var window = new MainWindow();
                windowRef = window;
                window.AfterWirePanelWebViewForTests = core =>
                {
                    core.NavigationStarting += (_, args) =>
                    {
                        var uri = args.Uri ?? "";
                        if (uri.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase)
                            && !ShellPanelLoadingHtml.IsLoadingDataUri(uri))
                        {
                            if (phase == 0 && Interlocked.Exchange(ref cancelFirstOffline, 0) == 1)
                            {
                                args.Cancel = true;
                                return;
                            }

                            if (phase == 1)
                            {
                                offlineStarting.TrySetResult(args.NavigationId);
                                windowRef!.Dispatcher.BeginInvoke(
                                    new Action(() =>
                                    {
                                        windowRef.TryForceCoreWebView2NavigateForTests(
                                            "http://127.0.0.1:9/operator/");
                                    }),
                                    System.Windows.Threading.DispatcherPriority.Send);
                            }
                        }
                        else if (phase == 1
                                 && uri.IndexOf("/operator", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            supersedeStarting.TrySetResult(args.NavigationId);
                        }
                    };
                };

                window.NavigationCompletedObservedForTests = (id, ok, _, _) =>
                {
                    if (phase == 0 && !ok)
                    {
                        failedOfflineCompleted.TrySetResult((id, ok));
                    }

                    if (phase == 1
                        && offlineStarting.Task.Status == TaskStatus.RanToCompletion
                        && offlineStarting.Task.Result == id)
                    {
                        offlineCompleted.TrySetResult((id, ok));
                    }
                };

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
                    "CLOSE_ABORT_PRECONDITION_READY WebView must be ready before fail/stale test");

                // --- Phase A: failed offline completion must not mark shown (N1) ---
                phase = 0;
                await window.PresentOfflineForTestsAsync("stopped");
                var failed = await AwaitCompletedOrTimeoutAsync(
                    failedOfflineCompleted.Task,
                    TimeSpan.FromSeconds(45),
                    "OFFLINE_FAILED_COMPLETED",
                    "cancelled offline NavigationCompleted (IsSuccess=false) was not observed");

                for (var i = 0; i < 5; i++)
                {
                    await window.Dispatcher.InvokeAsync(
                        () => { },
                        System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                }

                Assert.False(
                    failed.Ok,
                    "CLOSE_ABORT_PRECONDITION_FAIL_OK cancelled offline completion must report IsSuccess=false");
                Assert.False(
                    window.IsOfflineDataPageActiveForTests,
                    "CLOSE_ABORT_NEEDLE_OFFLINE_NOT_SHOWN_ON_FAIL failed completion must not count as offline shown "
                    + $"(tracked={window.TrackedCompletedSuccessUriForTests} ok={failed.Ok})");

                // --- Phase B: N6 needs a real offline completed-success before invalidate;
                // N2 needs a superseded in-flight offline completion (stale id). Same needle.
                // Use a different offline state so alreadyShown cannot skip under N6.
                phase = 0; // no cancel / no supersede while establishing success
                await window.PresentOfflineForTestsAsync("stopped");
                var establishedDeadline = DateTime.UtcNow.AddSeconds(45);
                while (DateTime.UtcNow < establishedDeadline
                       && !IsNonLoadingOfflineDataUri(window.TrackedCompletedSuccessUriForTests))
                {
                    await window.Dispatcher.InvokeAsync(
                        () => { },
                        System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                }

                Assert.True(
                    IsNonLoadingOfflineDataUri(window.TrackedCompletedSuccessUriForTests),
                    "CLOSE_ABORT_PRECONDITION_OFFLINE_ESTABLISHED offline completed-success must be tracked before stale race "
                    + $"(tracked={window.TrackedCompletedSuccessUriForTests})");

                phase = 1;
                // Different state => alreadyShown guard cannot skip (state mismatch).
                await window.PresentOfflineForTestsAsync("panel-unavailable");

                var offlineId = await AwaitCompletedOrTimeoutAsync(
                    offlineStarting.Task,
                    TimeSpan.FromSeconds(45),
                    "OFFLINE_STARTING",
                    "offline NavigationStarting was not observed");

                await AwaitCompletedOrTimeoutAsync(
                    supersedeStarting.Task,
                    TimeSpan.FromSeconds(30),
                    "SUPERSEDE_STARTING",
                    "superseding /operator/ NavigationStarting was not observed");

                var completed = await AwaitCompletedOrTimeoutAsync(
                    offlineCompleted.Task,
                    TimeSpan.FromSeconds(45),
                    "OFFLINE_COMPLETED_STALE",
                    "offline NavigationCompleted (stale vs supersede) was not observed");

                Assert.True(
                    completed.Id == offlineId,
                    "CLOSE_ABORT_PRECONDITION_STALE_ID offline completion id must match Starting id "
                    + $"(start={offlineId} completed={completed.Id})");

                for (var i = 0; i < 5; i++)
                {
                    await window.Dispatcher.InvokeAsync(
                        () => { },
                        System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                }

                // Product: Invalidate+BeginNavigation cleared established offline; stale id ignored.
                // N6: Invalidate removed + Advance keeps established offline data: → RED.
                // N2: stale IsSuccess completion accepted without id match → RED.
                Assert.False(
                    window.IsOfflineDataPageActiveForTests,
                    "CLOSE_ABORT_NEEDLE_OFFLINE_STALE_NOT_SHOWN stale completion must not count as offline shown "
                    + $"(tracked={window.TrackedCompletedSuccessUriForTests} ok={completed.Ok})");

                var logBefore = ReadShellLogTail();
                await window.PresentOfflineForTestsAsync("stopped");
                var logAfter = ReadShellLogTail();
                var logDelta = logAfter.Length >= logBefore.Length
                    ? logAfter.Substring(logBefore.Length)
                    : logAfter;

                Assert.True(
                    logDelta.Contains("present-offline-enter", StringComparison.Ordinal)
                    && !logDelta.Contains("alreadyShown=true", StringComparison.Ordinal),
                    "CLOSE_ABORT_OBS_OFFLINE_PRESENT_WHEN_NOT_SHOWN PresentOffline must Navigate when not shown "
                    + $"(delta={logDelta})");
            }, TimeSpan.FromSeconds(120));
        }
        finally
        {
            FakeShellSeams.RestoreProduction();
        }
    }

    [Fact]
    public void shell_success_completion_after_new_navigate_issue_is_not_tracked()
    {
        // N2: `if (e.IsSuccess)` without Active id match — successful completion of nav A after a
        // newer Navigate issued (Invalidate/Active=0) must not mark offline shown.
        try
        {
            _fixture.RunAsync(async () =>
            {
                FakeShellSeams.Install();
                FakeShellSeams.Service.Status = ServiceControllerStatus.Stopped;
                FakeShellSeams.Http.Answers = false;

                ulong offlineNavId = 0;
                var offlineStarting = new TaskCompletionSource<ulong>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                var offlineCompletedOk = new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                var awaitingAfterForce = 0;
                var snapshotReady = new TaskCompletionSource<(
                    bool OfflineActive,
                    string? TrackedUri,
                    int AwaitingStarting)>(TaskCreationOptions.RunContinuationsAsynchronously);
                MainWindow? windowRef = null;

                var window = new MainWindow();
                windowRef = window;
                window.AfterWirePanelWebViewForTests = core =>
                {
                    core.NavigationStarting += (_, args) =>
                    {
                        var uri = args.Uri ?? "";
                        if (uri.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase)
                            && !ShellPanelLoadingHtml.IsLoadingDataUri(uri))
                        {
                            offlineNavId = args.NavigationId;
                            offlineStarting.TrySetResult(args.NavigationId);
                        }
                    };

                    // Subscribed after product OnNavigationCompleted (:448) — records post-product state.
                    core.NavigationCompleted += (_, args) =>
                    {
                        if (offlineNavId != 0 && args.NavigationId == offlineNavId)
                        {
                            snapshotReady.TrySetResult((
                                windowRef!.IsOfflineDataPageActiveForTests,
                                windowRef.TrackedCompletedSuccessUriForTests,
                                windowRef.NavigateIssueAwaitingStartingCountForTests));
                        }
                    };
                };

                window.NavigationCompletedObservedForTests = (id, ok, _, _) =>
                {
                    if (offlineNavId != 0 && id == offlineNavId && ok)
                    {
                        // Runs before product :632 — issue superseding Navigate (Invalidate, Active=0).
                        windowRef!.TryForceCoreWebView2NavigateForTests("http://127.0.0.1:9/operator/");
                        Volatile.Write(
                            ref awaitingAfterForce,
                            windowRef.NavigateIssueAwaitingStartingCountForTests);
                        offlineCompletedOk.TrySetResult(true);
                    }
                };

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
                    "CLOSE_ABORT_PRECONDITION_READY WebView must be ready before N2 stale-success test");

                await window.PresentOfflineForTestsAsync("stopped");

                await AwaitCompletedOrTimeoutAsync(
                    offlineStarting.Task,
                    TimeSpan.FromSeconds(45),
                    "N2_OFFLINE_STARTING",
                    "offline NavigationStarting was not observed");

                var completedOk = await AwaitCompletedOrTimeoutAsync(
                    offlineCompletedOk.Task,
                    TimeSpan.FromSeconds(45),
                    "N2_OFFLINE_COMPLETED_OK",
                    "offline NavigationCompleted Observed (ok=true) was not observed");

                Assert.True(
                    completedOk,
                    "CLOSE_ABORT_PRECONDITION_N2_COMPLETED_OK offline completion Observed must report ok=true");
                Assert.True(
                    Volatile.Read(ref awaitingAfterForce) >= 1,
                    "CLOSE_ABORT_PRECONDITION_N2_AWAITING_STARTING force Navigate must leave awaitingStarting>=1 "
                    + $"(awaiting={Volatile.Read(ref awaitingAfterForce)})");

                var snapshot = await AwaitCompletedOrTimeoutAsync(
                    snapshotReady.Task,
                    TimeSpan.FromSeconds(45),
                    "N2_SNAPSHOT_AFTER_PRODUCT",
                    "post-product NavigationCompleted snapshot for offline nav A was not observed");

                Assert.False(
                    snapshot.OfflineActive,
                    "CLOSE_ABORT_NEEDLE_N2_STALE_SUCCESS_NOT_TRACKED successful completion after new Navigate "
                    + "issue must not count as offline shown "
                    + $"(tracked={snapshot.TrackedUri} awaitingAtSnapshot={snapshot.AwaitingStarting})");
            }, TimeSpan.FromSeconds(120));
        }
        finally
        {
            FakeShellSeams.RestoreProduction();
        }
    }

    /// <summary>
    /// Tracked completed-success offline data: URI (not loading). Used by T2/T3 waits/preconditions
    /// so N1–N6 mutants that change <c>IsOfflineDataPageActive</c> cannot abort reachability.
    /// </summary>
    private static bool IsNonLoadingOfflineDataUri(string? uri)
    {
        if (uri is null || uri.Length == 0)
        {
            return false;
        }

        return uri.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase)
            && !ShellPanelLoadingHtml.IsLoadingDataUri(uri);
    }

    private static async Task AwaitCompletedOrTimeoutAsync(Task task, TimeSpan timeout, string timeoutId, string detail)
    {
        var finished = await Task.WhenAny(task, Task.Delay(timeout));
        if (finished != task)
        {
            throw new Xunit.Sdk.XunitException($"CLOSE_ABORT_TIMEOUT_{timeoutId} {detail}");
        }

        await task;
    }

    private static async Task<T> AwaitCompletedOrTimeoutAsync<T>(Task<T> task, TimeSpan timeout, string timeoutId, string detail)
    {
        var finished = await Task.WhenAny(task, Task.Delay(timeout));
        if (finished != task)
        {
            throw new Xunit.Sdk.XunitException($"CLOSE_ABORT_TIMEOUT_{timeoutId} {detail}");
        }

        return await task;
    }

    /// <summary>Bounded optional wait: returns true if <paramref name="signal"/> completed, false if bound elapsed (no throw).</summary>
    private static async Task<bool> TryAwaitSignalAsync(Task signal, TimeSpan bound)
    {
        var finished = await Task.WhenAny(signal, Task.Delay(bound));
        return ReferenceEquals(finished, signal) && signal.IsCompleted;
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
                while (DateTime.UtcNow < readyDeadline
                       && !(window.PollerVisualStateForTests == ShellServerVisualState.Running
                            && window.NavigationStartingCount >= 1
                            && window.WebViewReadyForTests))
                {
                    await window.Dispatcher.InvokeAsync(
                        () => { },
                        System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                }

                Assert.True(
                    window.WebViewReadyForTests,
                    "CLOSE_ABORT_PRECONDITION_READY WebView must be ready before post-close API calls");
                Assert.True(
                    window.PollerVisualStateForTests == ShellServerVisualState.Running
                    && window.NavigationStartingCount >= 1,
                    "CLOSE_ABORT_PRECONDITION_RUNNING_NAV poller Running with at least one NavigationStarting before close");

                // r24: clear in-flight pending before Close so :1766-1781 deferral cannot mask
                // FromProbe+RunningGate (pending survives Close via :585-591). PendingCount is not
                // written by either FromProbe mutant.
                var pendingClearDeadline = DateTime.UtcNow.AddSeconds(45);
                while (DateTime.UtcNow < pendingClearDeadline
                       && window.PanelNavigationPendingCountForTests != 0)
                {
                    await window.Dispatcher.InvokeAsync(
                        () => { },
                        System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                }

                Assert.True(
                    window.PanelNavigationPendingCountForTests == 0,
                    "CLOSE_ABORT_PRECONDITION_POST_CLOSE_NO_PENDING PanelNavigationPendingCount must be 0 before Close "
                    + $"(pending={window.PanelNavigationPendingCountForTests})");

                var pendingBeforeClose = window.PanelNavigationPendingCountForTests;
                var logBeforeClose = ReadShellLogTail();

                // r19 order: Close → settle pre-close navs → baseline → post-close APIs.
                ShellEnvironment.ForceExit = true;
                window.Close();
                ShellEnvironment.ForceExit = false;

                await WaitUntilPreCloseNavigationsSettledAsync(
                    window,
                    quietPeriod: TimeSpan.FromMilliseconds(400),
                    timeout: TimeSpan.FromSeconds(30),
                    preconditionId: "POST_CLOSE_PRE_CLOSE_SETTLE");

                Assert.True(
                    window.NavigateIssueAwaitingStartingCountForTests == 0,
                    "CLOSE_ABORT_PRECONDITION_POST_CLOSE_SETTLED all pre-close Navigate calls must have delivered NavigationStarting "
                    + $"(awaitingStarting={window.NavigateIssueAwaitingStartingCountForTests})");

                var cancelRecordsBaseline = window.PostCloseCancelRecordsForTests.Count;
                var navAfterSettle = window.NavigationStartingCount;
                var pendingAfterSettle = window.PanelNavigationPendingCountForTests;

                await window.NavigatePanelAsync();
                // FakeHttpSeam probes key off OperatorPageOk (not Answers).
                FakeShellSeams.Http.OperatorPageOk = true;
                await window.TriggerProbeThenNavigatePanelForTestsAsync();

                var logAfterOkProbe = ReadShellLogTail();
                var logDeltaOkProbe = logAfterOkProbe.Length >= logBeforeClose.Length
                    ? logAfterOkProbe.Substring(logBeforeClose.Length)
                    : logAfterOkProbe;
                // NAV_ASYNC_ENTER kill lives in shell_post_close_navigate_panel_async_while_first_probe_held_does_not_enter
                // (r25; pending==0 here lets deeper NavigatePanelAsync guards mask :1971).
                Assert.True(
                    !logDeltaOkProbe.Contains("panel-navigate caller=NavigatePanel", StringComparison.Ordinal),
                    "CLOSE_ABORT_NEEDLE_FROM_PROBE_NAV panel-navigate caller=NavigatePanel must not log after close");

                var logBeforeFailProbe = ReadShellLogTail();
                FakeShellSeams.Http.OperatorPageOk = false;
                await window.TriggerProbeThenNavigatePanelForTestsAsync();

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

                var logAfterClose = ReadShellLogTail();
                var logDeltaOffline = logAfterClose.Length >= logBeforeOffline.Length
                    ? logAfterClose.Substring(logBeforeOffline.Length)
                    : logAfterClose;
                var navDelta = window.NavigationStartingCount - navAfterSettle;
                var pendingDelta = window.PanelNavigationPendingCountForTests - pendingAfterSettle;
                var cancelsSinceBaseline = window.PostCloseCancelRecordsForTests
                    .Skip(cancelRecordsBaseline)
                    .ToList();
                var issuedAfterCloseCancels = cancelsSinceBaseline
                    .Where(r => r.IssuedWhileClosed)
                    .ToList();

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
                // Late cancel of a pre-close-issued nav is allowed; cancel of a Navigate issued after Close is a defect.
                Assert.True(
                    issuedAfterCloseCancels.Count == 0,
                    "CLOSE_ABORT_NEEDLE_API_COUNTER_ZERO zero cancels whose Navigate was issued after Close "
                    + $"(issuedAfterClose={issuedAfterCloseCancels.Count} sinceBaseline={cancelsSinceBaseline.Count} "
                    + $"ids=[{string.Join(",", issuedAfterCloseCancels.Select(r => r.Id.ToString()))}] "
                    + $"pendingBeforeClose={pendingBeforeClose})");
                Assert.True(
                    navDelta == 0,
                    "no open-path NavigationStarting after post-settle baseline "
                    + $"(navDelta={navDelta} navAfterSettle={navAfterSettle})");
                Assert.True(
                    pendingDelta <= 0,
                    "no pending navigation is recorded after post-close API calls "
                    + $"(pendingAfterSettle={pendingAfterSettle} pendingAfter={window.PanelNavigationPendingCountForTests} delta={pendingDelta})");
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

    /// <summary>
    /// r25: NavigatePanelAsync-_closed kill. r23 arrangement (no pending==0 before Close).
    /// Hold the first Running probe via test-owned blocking HttpProbe so _panelNavigated stays
    /// false and deeper :1981/:1991/:1996 cannot mask :1971. Close, then only NavigatePanelAsync;
    /// assert no navigate-panel-async-enter. Positive control: PRECONDITION proves the seam armed
    /// and reachability past deeper guards so a clean-build miss cannot be "seam never armed".
    /// </summary>
    [Fact]
    public void shell_post_close_navigate_panel_async_while_first_probe_held_does_not_enter()
    {
        var probeGate = new ManualResetEventSlim(false);
        HoldingCountingHttpProbeSeam? holdingProbe = null;
        try
        {
            _fixture.RunAsync(async () =>
            {
                FakeShellSeams.Install();
                FakeShellSeams.Service.Status = ServiceControllerStatus.Running;
                FakeShellSeams.Http.Answers = true;
                FakeShellSeams.Http.OperatorPageOk = true;

                holdingProbe = new HoldingCountingHttpProbeSeam(FakeShellSeams.Http, probeGate);
                holdingProbe.HoldOperatorProbes = true;
                ShellSeams.HttpProbe = holdingProbe;

                var window = new MainWindow();
                window.Show();
                window.Hide();

                var readyDeadline = DateTime.UtcNow.AddSeconds(45);
                while (DateTime.UtcNow < readyDeadline
                       && !(window.WebViewReadyForTests
                            && window.PollerVisualStateForTests == ShellServerVisualState.Running))
                {
                    await window.Dispatcher.InvokeAsync(
                        () => { },
                        System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                }

                Assert.True(
                    window.WebViewReadyForTests,
                    "CLOSE_ABORT_PRECONDITION_NAV_ASYNC_READY WebView must be ready before holding first probe");
                Assert.True(
                    window.PollerVisualStateForTests == ShellServerVisualState.Running,
                    "CLOSE_ABORT_PRECONDITION_NAV_ASYNC_RUNNING poller Running before Close "
                    + $"(visual={window.PollerVisualStateForTests})");

                // Bounded wait on seam entry (not a sleep): first Running probe must enter HttpProbe
                // and stay held so NavigatePanelFromProbe never sets _panelNavigated.
                var probeHoldDeadline = DateTime.UtcNow.AddSeconds(45);
                while (DateTime.UtcNow < probeHoldDeadline && holdingProbe.OperatorProbeEntries == 0)
                {
                    await window.Dispatcher.InvokeAsync(
                        () => { },
                        System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                }

                Assert.True(
                    holdingProbe.OperatorProbeEntries >= 1,
                    "CLOSE_ABORT_PRECONDITION_NAV_ASYNC_PROBE_HELD blocking HttpProbe must have entered "
                    + $"(entries={holdingProbe.OperatorProbeEntries})");
                Assert.False(
                    ReadPanelNavigated(window),
                    "CLOSE_ABORT_PRECONDITION_NAV_ASYNC_PANEL_NOT_NAVIGATED _panelNavigated must stay false "
                    + "while first probe is held (deeper :1991 must not mask :1971)");
                Assert.False(
                    window.OfflineShownForTests,
                    "CLOSE_ABORT_PRECONDITION_NAV_ASYNC_NOT_OFFLINE _offlineShown must be false "
                    + "so :1981 does not stop before :2003 under the mutant");

                // No pending==0 wait (r23 arrangement): Close while first probe still held.
                ShellEnvironment.ForceExit = true;
                window.Close();
                ShellEnvironment.ForceExit = false;
                // ADJ-8 / AC-4: start post-close counting at Close (entry-time counters already ran
                // for the pre-close held probe before Close, so that entry is not miscounted).
                holdingProbe.MarkClosed();

                Assert.True(
                    ReadMainWindowClosed(window),
                    "CLOSE_ABORT_PRECONDITION_NAV_ASYNC_CLOSED window must be closed before NavigatePanelAsync");
                Assert.True(
                    holdingProbe.OperatorProbeEntries >= 1 && !probeGate.IsSet,
                    "CLOSE_ABORT_PRECONDITION_NAV_ASYNC_REACHABLE_1971 first probe still held after Close "
                    + "so clean-build abort is :1971 (not :1981/:1991/:1996; seam armed) "
                    + $"(entries={holdingProbe.OperatorProbeEntries} gateSet={probeGate.IsSet} "
                    + $"panelNavigated={ReadPanelNavigated(window)} offline={window.OfflineShownForTests})");
                Assert.False(
                    ReadPanelNavigated(window),
                    "CLOSE_ABORT_PRECONDITION_NAV_ASYNC_STILL_NOT_NAVIGATED _panelNavigated still false "
                    + "right before post-close NavigatePanelAsync");
                Assert.False(
                    window.RunningPanelLoadFailingForTests,
                    "CLOSE_ABORT_PRECONDITION_NAV_ASYNC_NOT_LOAD_FAILING _runningPanelLoadFailing must be false "
                    + "right before post-close NavigatePanelAsync");

                var logBefore = ReadShellLogTail();
                await window.NavigatePanelAsync();
                var logAfter = ReadShellLogTail();
                var logDelta = logAfter.Length >= logBefore.Length
                    ? logAfter.Substring(logBefore.Length)
                    : logAfter;

                Assert.True(
                    !logDelta.Contains("navigate-panel-async-enter", StringComparison.Ordinal),
                    "CLOSE_ABORT_NEEDLE_NAV_ASYNC_ENTER navigate-panel-async-enter must not log after close "
                    + $"(delta={logDelta})");
                Assert.True(
                    holdingProbe.PostCloseOperatorProbeEntries == 0
                    && holdingProbe.PostClosePanelProbeEntries == 0,
                    "CLOSE_ABORT_OBS_NAV_ASYNC_NO_HTTP_PROBE_AFTER_CLOSE zero HttpProbe seam entries after Close "
                    + $"(postCloseOperator={holdingProbe.PostCloseOperatorProbeEntries} "
                    + $"postClosePanel={holdingProbe.PostClosePanelProbeEntries})");
            }, TimeSpan.FromSeconds(90));
        }
        finally
        {
            probeGate.Set();
            FakeShellSeams.RestoreProduction();
        }
    }

    /// <summary>
    /// After Close: wait until every Navigate issued before Close has delivered NavigationStarting
    /// (cancel or open), then quiet on cancel-records + NavigationCompletedObserved.
    /// Pending may stay &gt;0 after close (OnNavigationCompleted does not TryTake when _closed) — do not require 0.
    /// Timeout → CLOSE_ABORT_PRECONDITION_* (no fall-through to kill asserts).
    /// </summary>
    private static async Task WaitUntilPreCloseNavigationsSettledAsync(
        MainWindow window,
        TimeSpan quietPeriod,
        TimeSpan timeout,
        string preconditionId)
    {
        var completions = 0;
        window.NavigationCompletedObservedForTests = (_, _, _, _) =>
        {
            Interlocked.Increment(ref completions);
        };

        var deadline = DateTime.UtcNow.Add(timeout);
        var lastChangeUtc = DateTime.UtcNow;
        var lastAwaiting = -1;
        var lastCancels = -1;
        var lastCompletions = -1;
        while (DateTime.UtcNow < deadline)
        {
            var awaiting = window.NavigateIssueAwaitingStartingCountForTests;
            var cancels = window.PostCloseCancelRecordsForTests.Count;
            var comps = Volatile.Read(ref completions);
            if (awaiting != lastAwaiting || cancels != lastCancels || comps != lastCompletions)
            {
                lastAwaiting = awaiting;
                lastCancels = cancels;
                lastCompletions = comps;
                lastChangeUtc = DateTime.UtcNow;
            }
            else if (awaiting == 0 && DateTime.UtcNow - lastChangeUtc >= quietPeriod)
            {
                return;
            }

            await window.Dispatcher.InvokeAsync(
                () => { },
                System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }

        throw new Xunit.Sdk.XunitException(
            $"CLOSE_ABORT_PRECONDITION_{preconditionId} pre-close navigations did not settle "
            + $"(awaitingStarting={window.NavigateIssueAwaitingStartingCountForTests} "
            + $"cancelRecords={window.PostCloseCancelRecordsForTests.Count} completionsSeen={Volatile.Read(ref completions)})");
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

        throw new Xunit.Sdk.XunitException(
            $"CLOSE_ABORT_TIMEOUT_NAV_STARTING_STABLE NavigationStartingCount did not stay stable for {quietPeriod.TotalMilliseconds:F0}ms "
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

    private static bool ReadMainWindowClosed(MainWindow window) =>
        ReadBoolInstanceField(
            typeof(MainWindow),
            window,
            "_closed",
            "CLOSE_ABORT_PRECONDITION_REFLECT_MAIN_CLOSED");

    private static bool ReadPanelNavigated(MainWindow window) =>
        ReadBoolInstanceField(
            typeof(MainWindow),
            window,
            "_panelNavigated",
            "CLOSE_ABORT_PRECONDITION_REFLECT_PANEL_NAVIGATED");

    private static bool ReadPollerDisposed(MainWindow window)
    {
        var poller = GetPoller(window);
        if (poller is null)
        {
            // Poller absent is a real state; only a missing reflection field throws (ADJ-6).
            return false;
        }

        return ReadBoolInstanceField(
            typeof(ServerStatePoller),
            poller,
            "_disposed",
            "CLOSE_ABORT_PRECONDITION_REFLECT_POLLER_DISPOSED");
    }

    /// <summary>
    /// ADJ-6: type-parameterized field lookup so a runtime demo can pass a type lacking the field
    /// and observe the named precondition throw (public readers pass the real type).
    /// </summary>
    internal static bool ReadBoolInstanceField(Type type, object instance, string fieldName, string preconditionId)
    {
        var field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        if (field is null)
        {
            throw new Xunit.Sdk.XunitException(
                $"{preconditionId} missing field '{fieldName}' on type '{type.FullName}'");
        }

        return (bool)field.GetValue(instance)!;
    }

    [Fact]
    public void shell_close_abort_reflection_readers_throw_named_precondition_when_field_missing()
    {
        // ADJ-6 / AC-2 / R-2: demo against a type that lacks the product fields.
        var probe = new object();
        var missingPanel = Assert.Throws<Xunit.Sdk.XunitException>(
            () => ReadBoolInstanceField(
                typeof(object),
                probe,
                "_panelNavigated",
                "CLOSE_ABORT_PRECONDITION_REFLECT_PANEL_NAVIGATED"));
        Assert.Contains("CLOSE_ABORT_PRECONDITION_REFLECT_PANEL_NAVIGATED", missingPanel.Message, StringComparison.Ordinal);

        var missingClosed = Assert.Throws<Xunit.Sdk.XunitException>(
            () => ReadBoolInstanceField(
                typeof(object),
                probe,
                "_closed",
                "CLOSE_ABORT_PRECONDITION_REFLECT_MAIN_CLOSED"));
        Assert.Contains("CLOSE_ABORT_PRECONDITION_REFLECT_MAIN_CLOSED", missingClosed.Message, StringComparison.Ordinal);

        var missingDisposed = Assert.Throws<Xunit.Sdk.XunitException>(
            () => ReadBoolInstanceField(
                typeof(object),
                probe,
                "_disposed",
                "CLOSE_ABORT_PRECONDITION_REFLECT_POLLER_DISPOSED"));
        Assert.Contains("CLOSE_ABORT_PRECONDITION_REFLECT_POLLER_DISPOSED", missingDisposed.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void shell_running_panel_load_failing_for_tests_tracks_field()
    {
        // ADJ-7 / MI-6: constant observable would fail this check.
        FakeShellSeams.Install();
        try
        {
            _fixture.RunAsync(async () =>
            {
                var window = new MainWindow();
                window.Show();
                window.Hide();
                Assert.False(window.RunningPanelLoadFailingForTests);
                window.SetRunningPanelLoadFailingForTests(true);
                Assert.True(window.RunningPanelLoadFailingForTests);
                window.SetRunningPanelLoadFailingForTests(false);
                Assert.False(window.RunningPanelLoadFailingForTests);
                ShellEnvironment.ForceExit = true;
                window.Close();
                ShellEnvironment.ForceExit = false;
                await Task.CompletedTask;
            }, TimeSpan.FromSeconds(30));
        }
        finally
        {
            FakeShellSeams.RestoreProduction();
        }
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

/// <summary>
/// Test-owned HttpProbe wrapper for L5: while CaptureAndBlockPreReadyProbes is true and the
/// panel is not ready, counts TryGetOperatorOk entries and blocks on <paramref name="holdGate"/>
/// so a poller-started probe keeps _panelProbeInFlight until the test releases the gate.
/// </summary>
internal sealed class BlockingCountingHttpProbeSeam : IHttpProbeSeam
{
    private readonly IHttpProbeSeam _inner;
    private readonly ManualResetEventSlim _holdGate;
    private readonly Func<bool> _isPreReady;
    private int _preReadyOperatorProbeEntries;

    public BlockingCountingHttpProbeSeam(
        IHttpProbeSeam inner,
        ManualResetEventSlim holdGate,
        Func<bool> isPreReady)
    {
        _inner = inner;
        _holdGate = holdGate;
        _isPreReady = isPreReady;
    }

    public bool CaptureAndBlockPreReadyProbes { get; set; }

    public int PreReadyOperatorProbeEntries => Volatile.Read(ref _preReadyOperatorProbeEntries);

    public bool TryGetOperatorOk(out int statusCode) =>
        TryGetOperatorOk(out statusCode, timeoutMilliseconds: 3000);

    public bool TryGetPanelOk(out int statusCode) =>
        TryGetPanelOk(out statusCode, timeoutMilliseconds: 3000);

    public bool TryGetOperatorOk(out int statusCode, int timeoutMilliseconds)
    {
        if (CaptureAndBlockPreReadyProbes && _isPreReady())
        {
            Interlocked.Increment(ref _preReadyOperatorProbeEntries);
            // Bound wait: test finally always Sets the gate; never sleep as sync.
            _holdGate.Wait(TimeSpan.FromSeconds(45));
        }

        return _inner.TryGetOperatorOk(out statusCode, timeoutMilliseconds);
    }

    public bool TryGetPanelOk(out int statusCode, int timeoutMilliseconds) =>
        _inner.TryGetPanelOk(out statusCode, timeoutMilliseconds);
}

/// <summary>
/// r25 test-owned HttpProbe: optionally holds every TryGetOperatorOk on <paramref name="holdGate"/>
/// so the first Running probe keeps _panelProbeInFlight and _panelNavigated stays false.
/// Counts on <b>entry</b> (before any hold wait) so a pre-close held probe is not miscounted
/// as post-close (ADJ-8). After <see cref="MarkClosed"/>, counts further operator and panel entries.
/// </summary>
internal sealed class HoldingCountingHttpProbeSeam : IHttpProbeSeam
{
    private readonly IHttpProbeSeam _inner;
    private readonly ManualResetEventSlim _holdGate;
    private int _operatorProbeEntries;
    private int _panelProbeEntries;
    private int _postCloseOperatorProbeEntries;
    private int _postClosePanelProbeEntries;
    private volatile bool _closedMarked;

    public HoldingCountingHttpProbeSeam(IHttpProbeSeam inner, ManualResetEventSlim holdGate)
    {
        _inner = inner;
        _holdGate = holdGate;
    }

    public bool HoldOperatorProbes { get; set; }

    public int OperatorProbeEntries => Volatile.Read(ref _operatorProbeEntries);

    public int PanelProbeEntries => Volatile.Read(ref _panelProbeEntries);

    public int PostCloseOperatorProbeEntries => Volatile.Read(ref _postCloseOperatorProbeEntries);

    public int PostClosePanelProbeEntries => Volatile.Read(ref _postClosePanelProbeEntries);

    public void MarkClosed() => _closedMarked = true;

    public bool TryGetOperatorOk(out int statusCode) =>
        TryGetOperatorOk(out statusCode, timeoutMilliseconds: 3000);

    public bool TryGetPanelOk(out int statusCode) =>
        TryGetPanelOk(out statusCode, timeoutMilliseconds: 3000);

    public bool TryGetOperatorOk(out int statusCode, int timeoutMilliseconds)
    {
        Interlocked.Increment(ref _operatorProbeEntries);
        if (_closedMarked)
        {
            Interlocked.Increment(ref _postCloseOperatorProbeEntries);
        }

        if (HoldOperatorProbes)
        {
            _holdGate.Wait(TimeSpan.FromSeconds(45));
        }

        return _inner.TryGetOperatorOk(out statusCode, timeoutMilliseconds);
    }

    public bool TryGetPanelOk(out int statusCode, int timeoutMilliseconds)
    {
        Interlocked.Increment(ref _panelProbeEntries);
        if (_closedMarked)
        {
            Interlocked.Increment(ref _postClosePanelProbeEntries);
        }

        return _inner.TryGetPanelOk(out statusCode, timeoutMilliseconds);
    }
}
#endif
