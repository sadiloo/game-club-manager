using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Reflection;
using Microsoft.Web.WebView2.Wpf;
using System.Windows.Controls;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using GameClub.Shell.Shell;

namespace GameClub.Shell;

public partial class MainWindow : Window
{
    private ShellTrayHost? _tray;
    private ServerStatePoller? _poller;
    private FlagFileWatcher? _flags;
    private bool _trayHintShown;
    private int _navigationStartingCount;
    private bool _webViewReady;
    private DateTime _lastReconnectAttempt = DateTime.MinValue;
    private bool _pendingOffline;
    private string _pendingOfflineState = "stopped";
    private string? _lastNavigationUri;
    private bool _offlineShown;
    private string? _currentOfflineState;
    private bool _allowOfflineDataNav;
    private string? _offlinePresentInFlightState;
    private bool _panelNavigated;
    private bool _closed;
    private Task? _ensureWebViewTask;
    private Action<ServerStateSnapshot>? _onPollerChanged;
    private CoreWebView2Environment? _webViewEnvironment;
    private readonly WebViewProcessRecoveryPolicy _processRecoveryPolicy = new();
    private readonly PanelNavigationRetryPolicy _panelNavRetryPolicy = new();
    private readonly RunningStabilityTracker _runningStabilityTracker = new();
    private int _panelProbeInFlight;
    private ShellServerVisualState _lastObservedVisualState = ShellServerVisualState.Starting;
    private bool _runningPanelLoadFailing;
    private bool _processRecoveryExhaustedMode;
    private int _processRecoveryInFlight;
    private int _pendingBrowserRecreate;
    private readonly HashSet<ulong> _blockedNavigationIds = new();
    private readonly PanelNavigationPendingRegistry _panelNavigationPending = new();
    private readonly PanelTrackedCompletedNavigation _trackedCompletedNavigation = new();
    private readonly HashSet<ulong> _loopbackPanelNavigationTimedOutIds = new();
    private bool _probeOkPanelNavTimeoutCycleConsumed;
    private LoopbackPanelNavTimeoutTimer? _loopbackPanelNavTimeoutTimer;
    private DispatcherTimer? _healthyPanelProbeTimer;
    private int _healthyProbeConsecutiveFailures;
    private Task? _exhaustedRecoveryRetryTask;
    private int _panelWebViewWireCount;
    private int _navigationCompletedHandledCount;
    private TaskCompletionSource<bool>? _loadingPlaceholderCompletion;
    // Initialized so cancel-guard mutants (P3) that remove the only ++ still compile under CS0649.
    private int _postCloseCancelledNavigationCount = 0;
    // Counts post-close NavigationStarting where args.Cancel ended true (P7 Cancel=false stays 0).
    private int _postCloseNavigationStartingCancelTrueCount = 0;
    // At each CoreWebView2.Navigate/Reload call: enqueue whether _closed was already true (issue-time).
    // Dequeued in NavigationStarting and keyed by NavigationId — test-readable only; product never branches on it.
    private readonly ConcurrentQueue<bool> _navigateIssuedWhileClosed = new();
    private readonly ConcurrentDictionary<ulong, bool> _navigationIssuedWhileClosedById = new();
    private readonly List<(ulong Id, bool IssuedWhileClosed)> _postCloseCancelRecords = new();
    private readonly object _postCloseCancelRecordsGate = new();

    public int NavigationStartingCount => _navigationStartingCount;

    internal int PostCloseCancelledNavigationCount => _postCloseCancelledNavigationCount;

    internal int PostCloseNavigationStartingCancelTrueCount => _postCloseNavigationStartingCancelTrueCount;

    /// <summary>Test-only: Navigate/Reload calls not yet paired with NavigationStarting.</summary>
    internal int NavigateIssueAwaitingStartingCountForTests => _navigateIssuedWhileClosed.Count;

    /// <summary>Test-only: snapshot of post-close cancel records (id + issued-while-closed).</summary>
    internal IReadOnlyList<(ulong Id, bool IssuedWhileClosed)> PostCloseCancelRecordsForTests
    {
        get
        {
            lock (_postCloseCancelRecordsGate)
            {
                return _postCloseCancelRecords.ToArray();
            }
        }
    }

    /// <summary>Test-only: whether Navigate for <paramref name="navigationId"/> was issued while <c>_closed</c>.</summary>
    internal bool WasNavigationIssuedWhileClosedForTests(ulong navigationId) =>
        _navigationIssuedWhileClosedById.TryGetValue(navigationId, out var issued) && issued;

    internal bool WebViewReadyForTests => _webViewReady;

    internal bool OfflineShownForTests => _offlineShown;

    internal bool IsOfflineDataPageActiveForTests => IsOfflineDataPageActive();

    /// <summary>Test-only: last completed-success panel URI tracked by the shell (not WPF Source).</summary>
    internal string? TrackedCompletedSuccessUriForTests => _trackedCompletedNavigation.CompletedSuccessUri;

    internal int PanelWebViewWireCountForTests => _panelWebViewWireCount;

    internal int NavigationCompletedHandledCountForTests => _navigationCompletedHandledCount;

    internal int PanelNavigationPendingCountForTests => _panelNavigationPending.PendingCount;

    internal bool LoopbackPanelNavTimeoutArmedForTests => _loopbackPanelNavTimeoutTimer?.IsArmed == true;

    /// <summary>Test-only: fires for every NavigationCompleted (including after close), before product handling.</summary>
    internal Action<ulong, bool, CoreWebView2WebErrorStatus, int>? NavigationCompletedObservedForTests { get; set; }

    /// <summary>
    /// Test-only: invoked at the end of <see cref="WirePanelWebView"/> so tests can subscribe their own
    /// CoreWebView2.NavigationStarting handlers after the product handler (observe Cancel/URI without
    /// waiting on product cancel-path hooks that mutants delete).
    /// </summary>
    internal Action<CoreWebView2>? AfterWirePanelWebViewForTests { get; set; }

    internal CoreWebView2? PanelCoreWebView2ForTests => PanelWebView?.CoreWebView2;

    public double CurrentZoomFactor => PanelWebView?.ZoomFactor ?? 1.0;

    public MainWindow()
    {
        InitializeComponent();
        WindowPlacementStore.Apply(this);
        _trayHintShown = WindowPlacementStore.TrayHintShown;
        Loaded += OnLoadedAsync;
        Closing += OnClosing;
        PreviewKeyDown += OnShellPreviewKeyDown;
    }

    private async void OnLoadedAsync(object sender, RoutedEventArgs e)
    {
        _tray = new ShellTrayHost(this);
        _poller = new ServerStatePoller();
        _onPollerChanged = OnPollerSnapshotChanged;
        _poller.Changed += _onPollerChanged;

        _flags = new FlagFileWatcher();
        _flags.FlagBalloon += (title, text) => ShellSeams.Notifications.ShowBalloon(title, text);

        AutostartRegistry.EnsureDefaultOn();
        await EnsureWebViewAsync();
    }

    private void OnPollerSnapshotChanged(ServerStateSnapshot snap)
    {
        Dispatcher.Invoke(() =>
        {
            if (_closed)
            {
                return;
            }

            _tray?.UpdateSnapshot(snap);
            var priorVisual = _lastObservedVisualState;
            _lastObservedVisualState = snap.VisualState;
            var utcNow = DateTime.UtcNow;
            _runningStabilityTracker.Observe(snap.VisualState, utcNow);
            if (_runningStabilityTracker.TryConsumeStableRunningResetEdge(utcNow))
            {
                _panelNavRetryPolicy.Reset();
            }

            if (snap.VisualState == ShellServerVisualState.Running && _webViewReady)
            {
                if (_offlineShown && _runningPanelLoadFailing)
                {
                    TryRunningPanelProbeWhenDue();
                }
                else if (_offlineShown)
                {
                    if (_processRecoveryExhaustedMode)
                    {
                        ScheduleExhaustedRecoveryRetryIfNeeded();
                        return;
                    }

                    if (!_processRecoveryPolicy.CanRetryFast(utcNow))
                    {
                        ShowOfflineAfterProcessRecoveryExhausted();
                        ScheduleExhaustedRecoveryRetryIfNeeded();
                        return;
                    }

                    _ = TryRunningRecoverViaProbeAsync(utcNow);
                }
                else if (RunningPanelLoadFailingPollerPolicy.Applies(_runningPanelLoadFailing, _offlineShown))
                {
                    var presentAction = RunningPanelLoadFailingPollerPolicy.ResolvePresentAction(
                        _offlinePresentInFlightState);
                    if (presentAction == PanelFailingHiddenOfflinePresentAction.SkipPresentOfflineInFlight)
                    {
                        LogOfflineTrace(
                            "poller-panel-failing-offline-hidden",
                            $"present=skip inFlight={_offlinePresentInFlightState}");
                    }
                    else
                    {
                        LogOfflineTrace(
                            "poller-panel-failing-offline-hidden",
                            "present=panel-unavailable");
                        _ = PresentOfflinePageAsync("panel-unavailable");
                    }

                    TryRunningPanelProbeWhenDue();
                }
                else if (HealthyRunningPanelProbePolicy.ShouldProbeOnPollerTick(
                             _runningPanelLoadFailing,
                             _panelNavigated,
                             IsActiveOnPanelOrigin()))
                {
                    TryHealthyRunningPanelProbeWhenDue();
                }
                else if (!_runningPanelLoadFailing)
                {
                    _ = TryProbeThenNavigatePanelAsync();
                }
            }
            else if (!snap.OperatorAnswers)
            {
                LogOfflineTrace(
                    "poller-show-offline",
                    $"operatorAnswers=false visual={snap.VisualState} icon={snap.IconState}");
                _ = ShowOfflineAsync(snap);
            }
        });
    }

    private Task EnsureWebViewAsync() => _ensureWebViewTask ??= EnsureWebViewCoreAsync();

    private async Task EnsureWebViewCoreAsync()
    {
        try
        {
            Directory.CreateDirectory(ShellPaths.WebView2UserData);
            _webViewEnvironment ??= await CoreWebView2Environment.CreateAsync(userDataFolder: ShellPaths.WebView2UserData);
            _webViewEnvironment.BrowserProcessExited -= OnEnvironmentBrowserProcessExited;
            _webViewEnvironment.BrowserProcessExited += OnEnvironmentBrowserProcessExited;
            await PanelWebView.EnsureCoreWebView2Async(_webViewEnvironment);
            if (ShellSeams.AfterEnsureCoreWebView2Async is { } afterEnsureCore)
            {
                await afterEnsureCore();
            }

            if (_closed)
            {
                return;
            }

            if (PanelWebView.CoreWebView2 is null)
            {
                throw new InvalidOperationException("Panel WebView2 core is null after EnsureCoreWebView2Async");
            }

            WirePanelWebView(PanelWebView.CoreWebView2);

            PanelWebView.Visibility = Visibility.Visible;
            NativeHost.Visibility = Visibility.Collapsed;

            // Commit a non-blank loading data: document before any /operator/ nav so
            // location.href is never about:blank during the first in-flight panel load.
            // Keep _webViewReady false until this wait finishes (or its 15s timeout fires);
            // otherwise a poller tick can Navigate(/operator/) while the placeholder is in flight.
            await ShowInitialLoadingPlaceholderAsync();
            if (ShellSeams.AfterShowInitialLoadingPlaceholderAsync is { } afterPlaceholder)
            {
                await afterPlaceholder();
            }

            if (_closed)
            {
                return;
            }

            _webViewReady = true;

            if (_pendingOffline)
            {
                _pendingOffline = false;
                if (ShouldPresentPendingOffline())
                {
                    await PresentOfflinePageAsync(_pendingOfflineState);
                }
                else if (_poller?.Current.VisualState == ShellServerVisualState.Running)
                {
                    await TryProbeThenNavigatePanelAsync();
                }
            }
            else
            {
                if (_poller?.Current is { OperatorAnswers: false } snap && ShouldPresentPendingOffline())
                {
                    await ShowOfflineAsync(snap);
                }
                else if (_poller?.Current.VisualState == ShellServerVisualState.Running)
                {
                    await TryProbeThenNavigatePanelAsync();
                }
                else
                {
                    await NavigatePanelAsync();
                }
            }
        }
        catch (Exception ex)
        {
            LogOfflineTrace("ensure-webview-failed", ex.GetType().Name);
            NativeHost.Visibility = Visibility.Visible;
            PanelWebView.Visibility = Visibility.Collapsed;
            NativeTitle.Text = "برای نمایش پنل، WebView2 لازم است";
            NativeBody.Text = "بستهٔ WebView2 روی این رایانه نصب نیست یا خراب است.";
        }
    }

    internal static string HostHash8ForTests(string host) => Sha256Hex8(host.ToLowerInvariant());

    internal ShellServerVisualState? PollerVisualStateForTests => _poller?.Current.VisualState;

    internal bool OfflineDataNavigationPermissionArmedForTests => _allowOfflineDataNav;

    internal void ArmOfflineDataNavigationPermissionForTests()
    {
        _allowOfflineDataNav = true;
    }

    internal void EnterProcessRecoveryExhaustedModeForTests()
    {
        if (_closed)
        {
            return;
        }

        var utcNow = DateTime.UtcNow;
        _processRecoveryPolicy.Reset();
        _processRecoveryPolicy.RecordAttemptAndGetIndex(utcNow);
        _processRecoveryPolicy.RecordAttemptAndGetIndex(utcNow);
        _processRecoveryPolicy.RecordAttemptAndGetIndex(utcNow);
        ShowOfflineAfterProcessRecoveryExhausted();
        ScheduleExhaustedRecoveryRetryIfNeeded();
    }

    internal void TriggerRunningPanelProbeForTests()
    {
        _ = TryRunningPanelProbeCoreAsync();
    }

    internal Task TriggerProbeThenNavigatePanelForTestsAsync() => TryProbeThenNavigatePanelAsync();

    internal Task ShowOfflineForTestsAsync(ServerStateSnapshot snap) => ShowOfflineAsync(snap);

    internal Task PresentOfflineForTestsAsync(string state) => PresentOfflinePageAsync(state);

    /// <summary>Test-only: arm load-failing so <see cref="RestoreRunningPanelOfflineView"/> may run.</summary>
    internal void SetRunningPanelLoadFailingForTests(bool value) => _runningPanelLoadFailing = value;

    /// <summary>Test-only: invoke restore path that must read tracked last-nav, not WPF Source.</summary>
    internal void RestoreRunningPanelOfflineViewForTests() => RestoreRunningPanelOfflineView();

    /// <summary>
    /// Test-only: mark closed without disposing WebView2 so NavigationStarting can still fire.
    /// Used to behaviourally kill OnPanelNavigationStarting cancel-guard mutants (P3/P4/P6/P7).
    /// </summary>
    internal void MarkClosedForTests()
    {
        // r17: do not abort in-flight CoreWebView2 navigation here — late NavigationCompleted after
        // close is a no-op via OnNavigationCompleted _closed (item 3). Source-at-close was
        // timing-dependent on 4f19d1a when an abort call raced the commit.
        LogOfflineTrace(
            "mark-closed-source",
            $"source={FormatUriForLog(PanelWebView?.Source?.ToString())}");
        _closed = true;
        CancelLoopbackPanelNavTimeoutTimer("tests-mark-closed");
        CancelHealthyPanelProbeTimer("tests-mark-closed");
    }

    /// <summary>
    /// Test-only: CoreWebView2.Navigate that still raises OnPanelNavigationStarting after
    /// <see cref="MarkClosedForTests"/> (product nav entry points abort on <c>_closed</c> earlier).
    /// </summary>
    internal bool TryForceCoreWebView2NavigateForTests(string uri)
    {
        var core = PanelWebView.CoreWebView2;
        if (core is null)
        {
            return false;
        }

        NoteNavigateIssued();
        core.Navigate(uri);
        return true;
    }

    internal string PanelSourceForTests
    {
        get
        {
            try
            {
                return PanelWebView?.Source?.ToString() ?? "";
            }
            catch (InvalidOperationException)
            {
                return "";
            }
        }
    }

    internal void NavigateToStringWithOfflineDataPermissionForTests(string html)
    {
        _allowOfflineDataNav = true;
        try
        {
            PanelWebView.NavigateToString(html);
        }
        catch
        {
            _allowOfflineDataNav = false;
            throw;
        }
        finally
        {
            if (_closed)
            {
                _allowOfflineDataNav = false;
            }
        }
    }

    private void WirePanelWebView(CoreWebView2 core)
    {
        var settings = core.Settings;
        settings.AreDefaultContextMenusEnabled = false;
        settings.AreDevToolsEnabled = false;
        settings.AreBrowserAcceleratorKeysEnabled = false;
        settings.IsZoomControlEnabled = true;
        settings.IsStatusBarEnabled = false;

        core.NavigationStarting += OnPanelNavigationStarting;
        core.NewWindowRequested += OnPanelNewWindowRequested;
        core.NavigationCompleted += OnNavigationCompleted;
        core.ProcessFailed += OnWebViewProcessFailed;
        core.SourceChanged += OnPanelSourceChangedForTrace;
        _panelWebViewWireCount++;
        AfterWirePanelWebViewForTests?.Invoke(core);
    }

    private void OnPanelSourceChangedForTrace(object? sender, CoreWebView2SourceChangedEventArgs e)
    {
        var source = PanelWebView?.CoreWebView2?.Source ?? PanelWebView?.Source?.ToString();
        LogOfflineTrace(
            "source-changed",
            $"isNewDocument={e.IsNewDocument} source={FormatUriForLog(source)}");
    }

    private void NoteNavigateIssued()
    {
        // Record issue-time _closed for the next NavigationStarting (paired by FIFO).
        // Observable only — never consulted by product control flow.
        _navigateIssuedWhileClosed.Enqueue(_closed);
        // New Navigate invalidates prior completed-success (data: never raises SourceChanged).
        _trackedCompletedNavigation.InvalidateOnNavigateIssued();
    }

    private bool TakeIssuedWhileClosedForNavigationId(ulong navigationId)
    {
        // Unmatched Starting (browser-initiated / no preceding Navigate note) => not issued by us while closed.
        var issuedWhileClosed = _navigateIssuedWhileClosed.TryDequeue(out var flagged) && flagged;
        _navigationIssuedWhileClosedById[navigationId] = issuedWhileClosed;
        return issuedWhileClosed;
    }

    private void OnPanelNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs args)
    {
        var issuedWhileClosed = TakeIssuedWhileClosedForNavigationId(args.NavigationId);
        if (_closed)
        {
            _postCloseCancelledNavigationCount++;
            args.Cancel = true;
            // Test-visible Cancel observable independent of Source (kills P7 when Cancel=false).
            if (args.Cancel)
            {
                _postCloseNavigationStartingCancelTrueCount++;
            }

            lock (_postCloseCancelRecordsGate)
            {
                _postCloseCancelRecords.Add((args.NavigationId, issuedWhileClosed));
            }

            // r19: single cancel-branch trace (id / uri / issued-while-closed). Logging only.
            LogOfflineTrace(
                "nav-starting-closed-cancel",
                $"id={args.NavigationId} uri={FormatUriForLog(args.Uri)} issuedWhileClosed={issuedWhileClosed}");
            return;
        }

        _lastNavigationUri = args.Uri;
        LogOfflineTrace("nav-starting", $"id={args.NavigationId} uri={FormatUriForLog(args.Uri)}");
        _trackedCompletedNavigation.BeginNavigation(args.NavigationId);
        _panelNavigationPending.RecordNavigationStarting(args.NavigationId, args.Uri, DateTime.UtcNow);
        _navigationStartingCount++;
        if (_allowOfflineDataNav
            && args.Uri.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase))
        {
            _allowOfflineDataNav = false;
            return;
        }

        if (!PanelNavigationOrigin.IsAllowedPanelNavigationUri(args.Uri))
        {
            args.Cancel = true;
            _blockedNavigationIds.Add(args.NavigationId);
            if (args.Uri.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase))
            {
                _offlinePresentInFlightState = null;
                _offlineShown = false;
                _allowOfflineDataNav = false;
            }

            if (Uri.TryCreate(args.Uri, UriKind.Absolute, out var blocked))
            {
                var host = (blocked.Host ?? "").ToLowerInvariant();
                var hash8 = Sha256Hex8(host);
                ShellFileLog.Write(
                    $"navigation-blocked id={args.NavigationId} scheme={blocked.Scheme} host_hash8={hash8}");
            }
            else
            {
                ShellFileLog.Write($"navigation-blocked id={args.NavigationId} scheme=unknown host_hash8=00000000");
            }

            return;
        }

        if (_offlinePresentInFlightState is not null)
        {
            _offlinePresentInFlightState = null;
        }

        if (IsLoopbackPanelTarget(args.Uri))
        {
            ArmLoopbackPanelNavTimeoutTimer(args.NavigationId);
        }

        if (ShellBlankRaceDiagnostics.Enabled)
        {
            ShellBlankRaceDiagnostics.LogNavigationStarting(args.NavigationId, args.Uri, _offlineShown);
        }
    }

    private static void OnPanelNewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs args)
    {
        args.Handled = true;
        if (Uri.TryCreate(args.Uri, UriKind.Absolute, out var blocked))
        {
            var host = (blocked.Host ?? "").ToLowerInvariant();
            ShellFileLog.Write($"new-window-blocked scheme={blocked.Scheme} host_hash8={Sha256Hex8(host)}");
        }
        else
        {
            ShellFileLog.Write("new-window-blocked scheme=unknown host_hash8=00000000");
        }
    }

    private void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        NavigationCompletedObservedForTests?.Invoke(
            e.NavigationId,
            e.IsSuccess,
            e.WebErrorStatus,
            e.HttpStatusCode);

        // Close (or MarkClosedForTests) can leave CoreWebView2 alive long enough for an in-flight
        // or superseded panel NavigationCompleted to arrive. Abort before TryTake/handled++/offline
        // so post-close completions are not treated as panel nav (CLOSED_NAV_HANDLED / HELD_NAV_HANDLED)
        // and do not call PresentOffline (TRYPROBE_OFFLINE). Leave pending uncleared so a dropped
        // cancel-return (P4) still leaves pending visible to the closed-core navigate test.
        if (_closed)
        {
            LogOfflineTrace(
                "nav-completed-closed",
                $"id={e.NavigationId} IsSuccess={e.IsSuccess} webError={e.WebErrorStatus} http={e.HttpStatusCode}");
            return;
        }

        if (!_panelNavigationPending.TryTakeNavigationCompleted(e.NavigationId, out var startUri))
        {
            var timedOut = _loopbackPanelNavigationTimedOutIds.Contains(e.NavigationId);
            LogOfflineTrace(
                "nav-completed-orphan",
                $"id={e.NavigationId} IsSuccess={e.IsSuccess} webError={e.WebErrorStatus} http={e.HttpStatusCode} timedOut={timedOut}");
            return;
        }

        _navigationCompletedHandledCount++;
        if (_panelNavigationPending.PendingCount == 0)
        {
            _probeOkPanelNavTimeoutCycleConsumed = false;
        }

        var loopbackPanel = IsLoopbackPanelTarget(startUri);
        if (loopbackPanel)
        {
            CancelLoopbackPanelNavTimeoutTimer();
        }

        if (_blockedNavigationIds.Remove(e.NavigationId))
        {
            if (startUri.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase))
            {
                _offlinePresentInFlightState = null;
                _offlineShown = false;
                _allowOfflineDataNav = false;
            }

            LogOfflineTrace(
                "nav-completed-blocked",
                $"id={e.NavigationId} IsSuccess={e.IsSuccess} webError={e.WebErrorStatus} http={e.HttpStatusCode} startUri={FormatUriForLog(startUri)}");
            return;
        }

        // Tracked last-nav: only this navigation's IsSuccess + active id (not WPF Source).
        // Failed or superseded (stale id) must not mark a page shown. Not recorded for blocked ids.
        if (e.IsSuccess && e.NavigationId == _trackedCompletedNavigation.ActiveNavigationId)
        {
            _trackedCompletedNavigation.SetCompletedSuccess(e.NavigationId, startUri);
        }

        if (startUri.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase))
        {
            // Logging only: CoreWebView2.Source for data: (often stays about:blank; no SourceChanged).
            var coreSource = "";
            try
            {
                coreSource = PanelWebView?.CoreWebView2?.Source ?? "";
            }
            catch
            {
                coreSource = "";
            }

            LogOfflineTrace(
                "nav-completed-data-core-source",
                $"id={e.NavigationId} IsSuccess={e.IsSuccess} coreSource={FormatUriForLog(coreSource)}");

            _allowOfflineDataNav = false;
            if (ShellPanelLoadingHtml.IsLoadingDataUri(startUri))
            {
                // Loading placeholder must not mark offline-shown; /operator/ and offline fallback still apply.
                _loadingPlaceholderCompletion?.TrySetResult(e.IsSuccess);
                LogOfflineTrace(
                    "nav-completed-loading-data",
                    $"id={e.NavigationId} IsSuccess={e.IsSuccess} webError={e.WebErrorStatus}");
                if (ShellBlankRaceDiagnostics.Enabled)
                {
                    ShellBlankRaceDiagnostics.LogNavigationCompleted(
                        e.NavigationId,
                        e.IsSuccess,
                        e.WebErrorStatus.ToString(),
                        e.HttpStatusCode,
                        startUri,
                        CurrentPanelUriForTrace(),
                        _offlineShown,
                        _currentOfflineState);
                }

                return;
            }

            _offlinePresentInFlightState = null;
            if (e.IsSuccess)
            {
                _offlineShown = true;
            }
            else
            {
                _offlineShown = false;
            }

            LogOfflineTrace(
                "nav-completed-offline-data",
                $"id={e.NavigationId} IsSuccess={e.IsSuccess} webError={e.WebErrorStatus} offlineState={_currentOfflineState} offlineShown={_offlineShown}");
            if (ShellBlankRaceDiagnostics.Enabled)
            {
                ShellBlankRaceDiagnostics.LogNavigationCompleted(
                    e.NavigationId,
                    e.IsSuccess,
                    e.WebErrorStatus.ToString(),
                    e.HttpStatusCode,
                    startUri,
                    CurrentPanelUriForTrace(),
                    _offlineShown,
                    _currentOfflineState);
            }

            return;
        }

        if (loopbackPanel && PanelNavigationOrigin.IsAllowedPanelNavigationUri(startUri))
        {
            if (ShouldRecoverFromPanelNavigation(e))
            {
                _panelNavRetryPolicy.Reset();
                _runningPanelLoadFailing = false;
                _processRecoveryExhaustedMode = false;
                if (_offlineShown)
                {
                    _offlineShown = false;
                    _currentOfflineState = null;
                    _offlinePresentInFlightState = null;
                }

                LogOfflineTrace(
                    "nav-completed-panel-ok",
                    $"webError={e.WebErrorStatus} http={e.HttpStatusCode} startUri={FormatUriForLog(startUri)}");
                _healthyProbeConsecutiveFailures = 0;
                _loopbackPanelNavigationTimedOutIds.Clear();
                ArmHealthyPanelProbeTimer();
                return;
            }

            if (_poller?.Current.VisualState == ShellServerVisualState.Running)
            {
                LogOfflineTrace(
                    "nav-completed-panel-fail",
                    $"id={e.NavigationId} IsSuccess={e.IsSuccess} webError={e.WebErrorStatus} http={e.HttpStatusCode} startUri={FormatUriForLog(startUri)}");
                HandleRunningPanelNavigationFailure();
                return;
            }
        }

        if (_offlineShown && !_runningPanelLoadFailing)
        {
            LogOfflineTrace(
                "nav-completed-skip",
                "offlineAlreadyShown=true");
            return;
        }

        if (!loopbackPanel)
        {
            LogOfflineTrace(
                "nav-completed-skip",
                $"IsSuccess={e.IsSuccess} webError={e.WebErrorStatus} loopbackTarget=false startUri={FormatUriForLog(startUri)}");
            return;
        }

        if (e.IsSuccess)
        {
            LogOfflineTrace(
                "nav-completed-skip",
                $"IsSuccess={e.IsSuccess} webError={e.WebErrorStatus} loopbackTarget={loopbackPanel} startUri={FormatUriForLog(startUri)}");
            return;
        }

        var state = _poller?.Current.VisualState switch
        {
            ShellServerVisualState.Starting => "starting",
            _ => "stopped",
        };
        LogOfflineTrace(
            "nav-completed-fallback",
            $"IsSuccess={e.IsSuccess} webError={e.WebErrorStatus} offlineState={state} startUri={FormatUriForLog(startUri)}");
        _panelNavigated = false;
        _ = PresentOfflinePageAsync(state);
    }

    private void HandleRunningPanelNavigationFailure()
    {
        PanelProbeNavigateGeneration.Invalidate();
        CancelHealthyPanelProbeTimer("panel-nav-failure");
        _runningPanelLoadFailing = true;
        var utcNow = DateTime.UtcNow;
        _panelNavRetryPolicy.RecordFailure(utcNow);
        var attempt = _panelNavRetryPolicy.FailureCount;
        var nextDelay = _panelNavRetryPolicy.GetNextDelayAfterLastFailure();
        ShellFileLog.Write($"panel-nav-retry attempt={attempt} nextDelaySec={nextDelay.TotalSeconds:F0}");
        _panelNavigated = false;
        if (!_offlineShown)
        {
            _ = PresentOfflinePageAsync("panel-unavailable");
        }
        else
        {
            RestoreRunningPanelOfflineView();
        }
    }

    private void TryRunningPanelProbeWhenDue()
    {
        var utcNow = DateTime.UtcNow;
        if (!_panelNavRetryPolicy.CanAttempt(utcNow))
        {
            LogOfflineTrace(
                "panel-retry-throttle-skip",
                $"failureCount={_panelNavRetryPolicy.FailureCount} nextDelaySec={_panelNavRetryPolicy.GetNextDelayAfterLastFailure().TotalSeconds:F0}");
            return;
        }

        _ = TryRunningPanelProbeCoreAsync();
    }

    private void TryHealthyRunningPanelProbeWhenDue()
    {
        if (_panelProbeInFlight != 0)
        {
            return;
        }

        _ = TryHealthyRunningPanelProbeCoreAsync();
    }

    private LoopbackPanelNavTimeoutTimer LoopbackPanelNavTimeout =>
        _loopbackPanelNavTimeoutTimer ??= new LoopbackPanelNavTimeoutTimer(
            new DispatcherPanelNavTimeoutScheduler(),
            () => DateTime.UtcNow,
            () => _closed,
            () => _probeOkPanelNavTimeoutCycleConsumed,
            utcNow => TryConfirmTimedOutLoopbackPanelNavigation(utcNow, fromTimer: true),
            (DateTime utcNow, out TimeSpan age, out ulong navigationId) =>
                _panelNavigationPending.TryGetOldestPendingLoopbackPanelNavigation(
                    IsLoopbackPanelTarget,
                    utcNow,
                    out age,
                    out navigationId),
            LogOfflineTrace);

    private void ArmLoopbackPanelNavTimeoutTimer(ulong navigationId)
    {
        LoopbackPanelNavTimeout.Cancel("rearm");
        _probeOkPanelNavTimeoutCycleConsumed = false;
        LoopbackPanelNavTimeout.Arm(navigationId);
    }

    private void CancelLoopbackPanelNavTimeoutTimer(string reason = "cancel") =>
        _loopbackPanelNavTimeoutTimer?.Cancel(reason);

    /// <summary>Production <see cref="IPanelNavTimeoutScheduler"/>: a one-shot DispatcherTimer on the UI thread.</summary>
    private sealed class DispatcherPanelNavTimeoutScheduler : IPanelNavTimeoutScheduler
    {
        public IDisposable Schedule(TimeSpan dueIn, Action onFire) => new Handle(dueIn, onFire);

        private sealed class Handle : IDisposable
        {
            private readonly DispatcherTimer _timer;
            private readonly Action _onFire;

            public Handle(TimeSpan dueIn, Action onFire)
            {
                _onFire = onFire;
                _timer = new DispatcherTimer { Interval = dueIn };
                _timer.Tick += OnTick;
                _timer.Start();
            }

            public void Dispose()
            {
                _timer.Stop();
                _timer.Tick -= OnTick;
            }

            private void OnTick(object? sender, EventArgs e) => _onFire();
        }
    }

    private bool TryConfirmTimedOutLoopbackPanelNavigation(DateTime utcNow, bool fromTimer)
    {
        var deadline = PendingLoopbackPanelNavigationTimeoutPolicy.Deadline;
        if (!_panelNavigationPending.TryGetOldestPendingLoopbackPanelNavigation(
                IsLoopbackPanelTarget,
                utcNow,
                out var age,
                out var navigationId))
        {
            return false;
        }

        if (!PendingLoopbackPanelNavigationExpiryPolicy.HasReachedDeadline(age, deadline))
        {
            return false;
        }

        if (!_loopbackPanelNavigationTimedOutIds.Add(navigationId))
        {
            _panelNavigationPending.TryRemovePendingLoopbackNavigation(navigationId);
            LogOfflineTrace(
                "panel-nav-timeout-skip",
                $"reason=already-confirmed pendingId={navigationId}");
            return fromTimer;
        }

        _panelNavigationPending.TryRemovePendingLoopbackNavigation(navigationId);
        LogOfflineTrace(
            "panel-nav-timeout",
            $"pendingId={navigationId} ageSec={age.TotalSeconds:F1} offlineShown={_offlineShown} loadFailing={_runningPanelLoadFailing} fromTimer={fromTimer}");
        if (ShellBlankRaceDiagnostics.Enabled)
        {
            ShellBlankRaceDiagnostics.LogPanelNavTimeout(
                navigationId,
                age.TotalSeconds,
                _offlineShown,
                _runningPanelLoadFailing,
                CurrentPanelUriForTrace());
        }

        _probeOkPanelNavTimeoutCycleConsumed = true;
        HandleRunningPanelNavigationFailure();
        return true;
    }

    private void ArmHealthyPanelProbeTimer()
    {
        if (_closed || !_webViewReady)
        {
            return;
        }

        if (!HealthyRunningPanelProbePolicy.ShouldProbeOnPollerTick(
                _runningPanelLoadFailing,
                _panelNavigated,
                IsActiveOnPanelOrigin()))
        {
            CancelHealthyPanelProbeTimer("not-applicable");
            return;
        }

        if (_healthyPanelProbeTimer is not null)
        {
            return;
        }

        _healthyPanelProbeTimer = new DispatcherTimer
        {
            Interval = HealthyRunningPanelProbePolicy.DispatcherPollInterval,
        };
        _healthyPanelProbeTimer.Tick += OnHealthyPanelProbeTimerTick;
        _healthyPanelProbeTimer.Start();
        LogOfflineTrace(
            "healthy-panel-probe-timer-arm",
            $"intervalMs={HealthyRunningPanelProbePolicy.DispatcherPollInterval.TotalMilliseconds:F0}");
    }

    private void CancelHealthyPanelProbeTimer(string reason)
    {
        if (_healthyPanelProbeTimer is null)
        {
            return;
        }

        _healthyPanelProbeTimer.Stop();
        _healthyPanelProbeTimer.Tick -= OnHealthyPanelProbeTimerTick;
        _healthyPanelProbeTimer = null;
        LogOfflineTrace("healthy-panel-probe-timer-cancel", $"reason={reason}");
    }

    private void OnHealthyPanelProbeTimerTick(object? sender, EventArgs e)
    {
        if (_closed)
        {
            CancelHealthyPanelProbeTimer("closed");
            return;
        }

        if (!HealthyRunningPanelProbePolicy.ShouldProbeOnPollerTick(
                _runningPanelLoadFailing,
                _panelNavigated,
                IsActiveOnPanelOrigin()))
        {
            CancelHealthyPanelProbeTimer("not-applicable");
            return;
        }

        TryHealthyRunningPanelProbeWhenDue();
    }

    private async Task TryHealthyRunningPanelProbeCoreAsync()
    {
        if (Interlocked.CompareExchange(ref _panelProbeInFlight, 1, 0) != 0)
        {
            ShellFileLog.Write("panel-nav-retry action=healthy-probe outcome=skipped reason=probe-in-flight");
            return;
        }

        try
        {
            var (ok, statusCode) = await Task.Run(ProbePanelHttpForHealthyRunning).ConfigureAwait(false);
            await Dispatcher.InvokeAsync(() =>
            {
                if (_closed
                    || _runningPanelLoadFailing
                    || !_panelNavigated
                    || !IsActiveOnPanelOrigin())
                {
                    return;
                }

                if (ok)
                {
                    _healthyProbeConsecutiveFailures = 0;
                    return;
                }

                _healthyProbeConsecutiveFailures++;
                LogOfflineTrace(
                    "healthy-panel-probe-fail",
                    $"status={statusCode} consecutive={_healthyProbeConsecutiveFailures}");
                if (_healthyProbeConsecutiveFailures
                    < HealthyRunningPanelProbePolicy.ConsecutiveFailuresForConfirmation)
                {
                    return;
                }

                _healthyProbeConsecutiveFailures = 0;
                EnterRunningPanelLoadFailingMode(statusCode);
            });
        }
        finally
        {
            Interlocked.Exchange(ref _panelProbeInFlight, 0);
        }
    }

    private async Task TryRunningPanelProbeCoreAsync()
    {
        if (Interlocked.CompareExchange(ref _panelProbeInFlight, 1, 0) != 0)
        {
            ShellFileLog.Write("panel-nav-retry action=probe outcome=skipped reason=probe-in-flight");
            return;
        }

        var generationAtProbeStart = PanelProbeNavigateGeneration.CaptureForProbe();
        try
        {
            var attempt = _panelNavRetryPolicy.FailureCount + 1;
            var nextDelayBeforeAttempt = _panelNavRetryPolicy.GetNextDelayAfterLastFailure();
            var (ok, statusCode) = await Task.Run(ProbePanelRecoveryHttp);
            if (!ok)
            {
                var utcNow = DateTime.UtcNow;
                _panelNavRetryPolicy.RecordFailure(utcNow);
                var nextDelay = _panelNavRetryPolicy.GetNextDelayAfterLastFailure();
                ShellFileLog.Write(
                    $"panel-nav-retry attempt={attempt} nextDelaySec={nextDelay.TotalSeconds:F0} action=probe outcome=fail status={statusCode}");
                ShellFileLog.Write(
                    $"panel-recovery-probe target=panel status={statusCode} outcome=fail");
                LogOfflineTrace(
                    "panel-probe-fail",
                    $"status={statusCode} scheduledDelaySec={nextDelayBeforeAttempt.TotalSeconds:F0}");
                return;
            }

            ShellFileLog.Write(
                $"panel-recovery-probe target=panel status={statusCode} outcome=ok");
            ShellFileLog.Write(
                $"panel-nav-retry attempt={attempt} nextDelaySec=0 action=probe outcome=ok status={statusCode}");
            var probeGeneration = generationAtProbeStart;
            await Dispatcher.InvokeAsync(() => NavigatePanelFromProbe(probeGeneration));
        }
        finally
        {
            Interlocked.Exchange(ref _panelProbeInFlight, 0);
        }
    }

    private static (bool Ok, int StatusCode) ProbePanelHttp()
    {
        if (!ShellSeams.HttpProbe.TryGetOperatorOk(out var statusCode))
        {
            return (false, statusCode);
        }

        return (statusCode is >= 200 and < 300, statusCode);
    }

    private static (bool Ok, int StatusCode) ProbePanelRecoveryHttp()
    {
        if (!ShellSeams.HttpProbe.TryGetPanelOk(
                out var statusCode,
                HttpProbeRequestTimeoutPolicy.StandardMilliseconds))
        {
            return (false, statusCode);
        }

        return (statusCode is >= 200 and < 300, statusCode);
    }

    private static (bool Ok, int StatusCode) ProbePanelHttpForHealthyRunning()
    {
        if (!ShellSeams.HttpProbe.TryGetOperatorOk(
                out var statusCode,
                HttpProbeRequestTimeoutPolicy.HealthyProbeMilliseconds))
        {
            return (false, statusCode);
        }

        return (statusCode is >= 200 and < 300, statusCode);
    }

    private async Task TryProbeThenNavigatePanelAsync()
    {
        if (Interlocked.CompareExchange(ref _panelProbeInFlight, 1, 0) != 0)
        {
            ShellFileLog.Write("panel-nav-retry action=probe outcome=skipped reason=probe-in-flight");
            return;
        }

        var generationAtProbeStart = PanelProbeNavigateGeneration.CaptureForProbe();
        try
        {
            var (ok, statusCode) = await Task.Run(ProbePanelHttp);
            if (ok)
            {
                // NavigatePanelFromProbe owns the post-close nav abort when probe succeeded.
                NavigatePanelFromProbe(generationAtProbeStart);
                return;
            }

            // Close can land during ProbePanelHttp; do not enter failing/offline after close.
            if (_closed)
            {
                return;
            }

            EnterRunningPanelLoadFailingMode(statusCode);
        }
        finally
        {
            Interlocked.Exchange(ref _panelProbeInFlight, 0);
        }
    }

    private void EnterRunningPanelLoadFailingMode(int statusCode)
    {
        CancelHealthyPanelProbeTimer("panel-load-failing");
        _healthyProbeConsecutiveFailures = 0;
        _runningPanelLoadFailing = true;
        var utcNow = DateTime.UtcNow;
        _panelNavRetryPolicy.RecordFailure(utcNow);
        var attempt = _panelNavRetryPolicy.FailureCount;
        var nextDelay = _panelNavRetryPolicy.GetNextDelayAfterLastFailure();
        ShellFileLog.Write(
            $"panel-nav-retry attempt={attempt} nextDelaySec={nextDelay.TotalSeconds:F0} action=probe outcome=fail status={statusCode}");
        _panelNavigated = false;
        if (!_offlineShown)
        {
            _ = PresentOfflinePageAsync("panel-unavailable");
        }
    }

    private void NavigatePanelFromProbe(int probeGeneration)
    {
        if (!PanelProbeNavigateGeneration.IsProbeNavigateStillValid(probeGeneration))
        {
            ShellFileLog.Write(
                $"panel-nav-retry action=probe outcome=skipped reason=stale-probe-generation captured={probeGeneration}");
            return;
        }

        if (_closed || !_webViewReady)
        {
            return;
        }

        if (_poller?.Current.VisualState != ShellServerVisualState.Running)
        {
            return;
        }

        var uri = new Uri(ShellSeams.ResolvePanelUrl());
        TryStartLoopbackPanelNavigation("NavigatePanel", uri);
    }

    private async Task TryRunningRecoverViaProbeAsync(DateTime utcNow)
    {
        if (Interlocked.CompareExchange(ref _panelProbeInFlight, 1, 0) != 0)
        {
            ShellFileLog.Write("RunningRecover outcome=skipped reason=probe-in-flight");
            return;
        }

        var runningRecoverAttempt = _processRecoveryPolicy.RecordAttemptAndGetIndex(utcNow);
        var generationAtProbeStart = PanelProbeNavigateGeneration.CaptureForProbe();
        ShellFileLog.Write($"RunningRecover attempt={runningRecoverAttempt} outcome=pending");
        try
        {
            var (ok, statusCode) = await Task.Run(ProbePanelRecoveryHttp).ConfigureAwait(false);
            await Dispatcher.InvokeAsync(() =>
            {
                if (_closed
                    || !_offlineShown
                    || _runningPanelLoadFailing
                    || _processRecoveryExhaustedMode
                    || _poller?.Current.VisualState != ShellServerVisualState.Running)
                {
                    return;
                }

                if (!ok)
                {
                    ShellFileLog.Write(
                        $"RunningRecover attempt={runningRecoverAttempt} outcome=fail status={statusCode}");
                    ShellFileLog.Write(
                        $"panel-recovery-probe target=panel status={statusCode} outcome=fail caller=RunningRecover");
                    return;
                }

                if (!PanelProbeNavigateGeneration.IsProbeNavigateStillValid(generationAtProbeStart))
                {
                    ShellFileLog.Write(
                        $"RunningRecover attempt={runningRecoverAttempt} outcome=skipped reason=stale-probe-generation");
                    return;
                }

                ShellFileLog.Write(
                    $"panel-recovery-probe target=panel status={statusCode} outcome=ok caller=RunningRecover");
                ShellFileLog.Write(
                    $"RunningRecover attempt={runningRecoverAttempt} outcome=ok status={statusCode}");
                _offlineShown = false;
                _currentOfflineState = null;
                _offlinePresentInFlightState = null;
                _allowOfflineDataNav = false;
                var recoverUri = new Uri(ShellSeams.ResolvePanelUrl());
                TryStartLoopbackPanelNavigation("RunningRecover", recoverUri);
            });
        }
        finally
        {
            Interlocked.Exchange(ref _panelProbeInFlight, 0);
        }
    }

    private void RestoreRunningPanelOfflineView()
    {
        if (!_webViewReady || !_offlineShown || !_runningPanelLoadFailing)
        {
            return;
        }

        // Use tracked completed-success URI — WPF Source stays about:blank for data: navigations.
        var uri = _trackedCompletedNavigation.CompletedSuccessUri ?? "";
        if (uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var html = LoadOfflineHtml(_currentOfflineState ?? "panel-unavailable");
        NavigateOfflineHtmlToPanel(html, "RestoreRunningPanelOffline");
    }

    private bool IsActiveOnPanelOrigin()
    {
        var uri = CurrentPanelUriForTrace();
        return PanelNavigationOrigin.IsAllowedPanelNavigationUri(uri);
    }

    private void OnEnvironmentBrowserProcessExited(object? sender, CoreWebView2BrowserProcessExitedEventArgs e)
    {
        if (_closed)
        {
            return;
        }

        ShellFileLog.Write(
            $"webview-process-failed kind=BrowserProcessExited environmentExitKind={e.BrowserProcessExitKind} pid={e.BrowserProcessId}");
        _webViewReady = false;
        try
        {
            if (PanelWebView.CoreWebView2 is not null)
            {
                ShellFileLog.Write(
                    "webview-process-failed kind=BrowserProcessExited outcome=defer-to-core trigger=environment-browser-exited");
                return;
            }
        }
        catch (InvalidOperationException)
        {
        }

        BeginBrowserProcessRecovery("environment-browser-exited");
    }

    private void BeginBrowserProcessRecovery(string trigger)
    {
        if (_closed)
        {
            return;
        }

        if (Volatile.Read(ref _processRecoveryInFlight) == 1)
        {
            Volatile.Write(ref _pendingBrowserRecreate, 1);
            ShellFileLog.Write(
                $"webview-process-failed kind=BrowserProcessExited outcome=escalate-recreate reason=recovery-in-flight trigger={trigger}");
            return;
        }

        if (Interlocked.CompareExchange(ref _processRecoveryInFlight, 1, 0) != 0)
        {
            Volatile.Write(ref _pendingBrowserRecreate, 1);
            ShellFileLog.Write(
                $"webview-process-failed kind=BrowserProcessExited outcome=escalate-recreate reason=recovery-in-flight trigger={trigger}");
            return;
        }

        _ = RunBrowserProcessRecoveryChainAsync(trigger);
    }

    private async Task RunBrowserProcessRecoveryChainAsync(string trigger)
    {
        try
        {
            await RunProcessFailureRecoveryAsync(CoreWebView2ProcessFailedKind.BrowserProcessExited);
        }
        catch (Exception ex)
        {
            ShellFileLog.Write(
                $"webview-process-failed kind=BrowserProcessExited outcome=error trigger={trigger} detail={ex.GetType().Name}");
        }
        finally
        {
            Interlocked.Exchange(ref _processRecoveryInFlight, 0);
            if (Volatile.Read(ref _pendingBrowserRecreate) == 1)
            {
                Volatile.Write(ref _pendingBrowserRecreate, 0);
                if (Interlocked.CompareExchange(ref _processRecoveryInFlight, 1, 0) == 0)
                {
                    try
                    {
                        await RunProcessFailureRecoveryAsync(CoreWebView2ProcessFailedKind.BrowserProcessExited);
                    }
                    finally
                    {
                        Interlocked.Exchange(ref _processRecoveryInFlight, 0);
                    }
                }
            }
        }
    }

    private async void OnWebViewProcessFailed(object? sender, CoreWebView2ProcessFailedEventArgs e)
    {
        if (_closed)
        {
            return;
        }

        CoreWebView2? core = sender as CoreWebView2;
        if (core is null)
        {
            try
            {
                core = PanelWebView.CoreWebView2;
            }
            catch (InvalidOperationException)
            {
                core = null;
            }
        }

        if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited)
        {
            _webViewReady = false;
            if (!ShouldRecoverFromProcessFailure(e, core))
            {
                ShellFileLog.Write($"webview-process-failed kind={e.ProcessFailedKind} outcome=log-only");
                return;
            }

            BeginBrowserProcessRecovery("core-process-failed");
            return;
        }

        if (!ShouldRecoverFromProcessFailure(e, core))
        {
            ShellFileLog.Write($"webview-process-failed kind={e.ProcessFailedKind} outcome=log-only");
            return;
        }

        if (Interlocked.CompareExchange(ref _processRecoveryInFlight, 1, 0) != 0)
        {
            ShellFileLog.Write(
                $"webview-process-failed kind={e.ProcessFailedKind} outcome=deferred reason=recovery-in-flight");
            return;
        }

        try
        {
            await RunProcessFailureRecoveryAsync(e.ProcessFailedKind);
        }
        catch (Exception ex)
        {
            ShellFileLog.Write($"webview-process-failed kind={e.ProcessFailedKind} outcome=error detail={ex.GetType().Name}");
        }
        finally
        {
            Interlocked.Exchange(ref _processRecoveryInFlight, 0);
        }
    }

    private async Task RunProcessFailureRecoveryAsync(CoreWebView2ProcessFailedKind kind)
    {
        while (!_closed)
        {
            var utcNow = DateTime.UtcNow;
            if (!_processRecoveryPolicy.CanRetryFast(utcNow))
            {
                ShellFileLog.Write(
                    $"webview-process-failed kind={kind} attempt=exhausted outcome=offline-page");
                await Dispatcher.InvokeAsync(new Action(ShowOfflineAfterProcessRecoveryExhausted));
                ScheduleExhaustedRecoveryRetryIfNeeded();
                return;
            }

            var attempt = _processRecoveryPolicy.RecordAttemptAndGetIndex(utcNow);
            var delay = _processRecoveryPolicy.GetBackoffForAttempt(attempt);
            ShellFileLog.Write(
                $"webview-process-failed kind={kind} attempt={attempt} delaySec={delay.TotalSeconds:F0} outcome=pending");

            await Task.Delay(delay);
            if (_closed)
            {
                ShellFileLog.Write(
                    $"webview-process-failed kind={kind} attempt={attempt} outcome=cancelled reason=window-closed");
                return;
            }

            if (kind == CoreWebView2ProcessFailedKind.BrowserProcessExited)
            {
                ShellFileLog.Write(
                    $"webview-process-failed kind={kind} attempt={attempt} outcome=recreate-browser");
                try
                {
                    if (Dispatcher.CheckAccess())
                    {
                        await RecreatePanelWebViewAsync();
                    }
                    else
                    {
                        await (await Dispatcher.InvokeAsync(() => RecreatePanelWebViewAsync()));
                    }

                    ShellFileLog.Write(
                        $"webview-process-failed kind={kind} attempt={attempt} outcome=recreate-done result=success");
                }
                catch (Exception ex)
                {
                    ShellFileLog.Write(
                        $"webview-process-failed kind={kind} attempt={attempt} outcome=recreate-done result=failure detail={ex.GetType().Name}");
                }
            }
            else
            {
                ShellFileLog.Write(
                    $"webview-process-failed kind={kind} attempt={attempt} outcome=reload");
                await Dispatcher.InvokeAsync(() =>
                {
                    if (!_closed && PanelWebView.CoreWebView2 is not null)
                    {
                        PanelProbeNavigateGeneration.Invalidate();
                        PanelWebView.CoreWebView2.Reload();
                    }
                });
            }

            return;
        }
    }

    private void ScheduleExhaustedRecoveryRetryIfNeeded()
    {
        if (_closed || _exhaustedRecoveryRetryTask is { IsCompleted: false })
        {
            return;
        }

        _exhaustedRecoveryRetryTask = RunExhaustedRecoveryRetryLoopAsync();
    }

    private async Task RunExhaustedRecoveryRetryLoopAsync()
    {
        while (!_closed && _processRecoveryExhaustedMode)
        {
            var attemptIndex = _processRecoveryPolicy.AttemptCountInWindow(DateTime.UtcNow) + 1;
            var delay = _processRecoveryPolicy.GetBackoffForAttempt(attemptIndex);
            ShellFileLog.Write(
                $"webview-process-failed attempt=exhausted-long-retry delaySec={delay.TotalSeconds:F0} outcome=pending");
            await Task.Delay(delay);
            if (_closed)
            {
                return;
            }

            var utcNow = DateTime.UtcNow;
            var attempt = _processRecoveryPolicy.RecordAttemptAndGetIndex(utcNow);
            if (_processRecoveryPolicy.CanRetryFast(utcNow))
            {
                await RunProcessFailureRecoveryAsync(CoreWebView2ProcessFailedKind.RenderProcessExited);
                return;
            }

            var generationAtProbeStart = PanelProbeNavigateGeneration.CaptureForProbe();
            var (probeOk, probeStatus) = await Task.Run(ProbePanelRecoveryHttp).ConfigureAwait(false);
            if (probeOk
                && PanelProbeNavigateGeneration.IsProbeNavigateStillValid(generationAtProbeStart))
            {
                ShellFileLog.Write(
                    $"webview-process-failed attempt={attempt} outcome=exhausted-long-retry action=panel-navigate status={probeStatus}");
                await Dispatcher.InvokeAsync(() =>
                {
                    if (_closed || _poller?.Current.VisualState != ShellServerVisualState.Running)
                    {
                        return;
                    }

                    _offlineShown = false;
                    _currentOfflineState = null;
                    _offlinePresentInFlightState = null;
                    _allowOfflineDataNav = false;
                    var uri = new Uri(ShellSeams.ResolvePanelUrl());
                    TryStartLoopbackPanelNavigation("ExhaustedRecover", uri);
                });
            }
            else
            {
                ShellFileLog.Write(
                    $"webview-process-failed attempt={attempt} outcome=exhausted-long-retry action=stay-offline status={probeStatus}");
            }
        }
    }

    private static bool ShouldRecoverFromProcessFailure(CoreWebView2ProcessFailedEventArgs e, CoreWebView2? core)
    {
        return e.ProcessFailedKind switch
        {
            CoreWebView2ProcessFailedKind.RenderProcessExited => true,
            CoreWebView2ProcessFailedKind.RenderProcessUnresponsive => true,
            CoreWebView2ProcessFailedKind.BrowserProcessExited => true,
            CoreWebView2ProcessFailedKind.FrameRenderProcessExited => IsMainFrameRenderProcessFailure(e, core),
            _ => false,
        };
    }

    private static bool IsMainFrameRenderProcessFailure(CoreWebView2ProcessFailedEventArgs e, CoreWebView2? core)
    {
        if (core is null)
        {
            return false;
        }

        var mainSource = core.Source ?? "";
        foreach (var frame in e.FrameInfosForFailedProcess)
        {
            if (string.Equals(frame.Source, mainSource, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private void ShowOfflineAfterProcessRecoveryExhausted()
    {
        if (_closed)
        {
            return;
        }

        _processRecoveryExhaustedMode = true;
        _panelNavigated = false;
        _ = PresentOfflinePageAsync(ResolveExhaustedOfflineState());
    }

    private string ResolveExhaustedOfflineState()
    {
        return _poller?.Current.VisualState switch
        {
            ShellServerVisualState.Starting => "starting",
            ShellServerVisualState.Running => "webview-recovery-exhausted",
            _ => "stopped",
        };
    }

    private void UnwirePanelWebView(CoreWebView2? core)
    {
        if (core is null)
        {
            return;
        }

        core.ProcessFailed -= OnWebViewProcessFailed;
        core.NavigationStarting -= OnPanelNavigationStarting;
        core.NewWindowRequested -= OnPanelNewWindowRequested;
        core.NavigationCompleted -= OnNavigationCompleted;
        _panelWebViewWireCount = Math.Max(0, _panelWebViewWireCount - 1);
    }

    private async Task RecreatePanelWebViewAsync()
    {
        if (_closed)
        {
            return;
        }

        _webViewReady = false;
        _ensureWebViewTask = null;

        var oldWebView = PanelWebView;
        var zoom = oldWebView.ZoomFactor;
        var visibility = oldWebView.Visibility;
        CoreWebView2? oldCore = null;
        try
        {
            oldCore = oldWebView.CoreWebView2;
        }
        catch (InvalidOperationException)
        {
        }

        UnwirePanelWebView(oldCore);

        try
        {
            UnregisterName("PanelWebView");
        }
        catch
        {
        }

        PanelHost.Children.Remove(oldWebView);
        oldWebView.Dispose();

        var replacement = new WebView2
        {
            Visibility = visibility,
            ZoomFactor = zoom,
        };
        PanelWebView = replacement;
        RegisterName("PanelWebView", replacement);
        PanelHost.Children.Add(replacement);

        if (_webViewEnvironment is not null)
        {
            _webViewEnvironment.BrowserProcessExited -= OnEnvironmentBrowserProcessExited;
            _webViewEnvironment = null;
        }

        _webViewEnvironment = await CoreWebView2Environment.CreateAsync(userDataFolder: ShellPaths.WebView2UserData);
        _webViewEnvironment.BrowserProcessExited += OnEnvironmentBrowserProcessExited;
        await PanelWebView.EnsureCoreWebView2Async(_webViewEnvironment);
        if (PanelWebView.CoreWebView2 is null)
        {
            ShellFileLog.Write("webview-recreate failed reason=null-core");
            return;
        }

        WirePanelWebView(PanelWebView.CoreWebView2);
        _webViewReady = true;
        _panelNavigated = false;
        PanelWebView.Visibility = Visibility.Visible;
        NativeHost.Visibility = Visibility.Collapsed;

        if (_offlineShown)
        {
            var state = _currentOfflineState ?? "stopped";
            await PresentOfflinePageAsync(state);
        }
        else if (_poller?.Current.VisualState == ShellServerVisualState.Running)
        {
            await NavigatePanelAsync();
        }
        else if (_poller?.Current is { } snap && !snap.OperatorAnswers)
        {
            await ShowOfflineAsync(snap);
        }
    }

    private bool ShouldRecoverFromPanelNavigation(CoreWebView2NavigationCompletedEventArgs e) =>
        PanelNavigationHttpOutcome.ShouldRecoverFromPanelNavigation(
            _runningPanelLoadFailing,
            e.IsSuccess,
            e.WebErrorStatus == CoreWebView2WebErrorStatus.Unknown,
            e.HttpStatusCode);

    private static bool IsLoopbackPanelTarget(string uriString)
    {
        if (!Uri.TryCreate(uriString, UriKind.Absolute, out var uri))
        {
            return false;
        }

        var host = (uri.Host ?? "").ToLowerInvariant();
        return host is "127.0.0.1" or "localhost" or "::1";
    }

    private static string Sha256Hex8(string lowercaseHost)
    {
        using var sha = SHA256.Create();
        var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(lowercaseHost));
        var hex = new StringBuilder(bytes.Length * 2);
        foreach (var b in bytes)
        {
            hex.Append(b.ToString("x2"));
        }

        return hex.Length >= 8 ? hex.ToString(0, 8) : hex.ToString().PadRight(8, '0');
    }

    private static string FormatUriForLog(string? uriString)
    {
        var raw = uriString ?? "";
        if (string.IsNullOrWhiteSpace(raw))
        {
            return "";
        }

        if (raw.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            return "scheme=data host_hash8=" + Sha256Hex8("offline-html");
        }

        if (!Uri.TryCreate(raw, UriKind.Absolute, out var uri))
        {
            return "scheme=unknown host_hash8=00000000";
        }

        var host = (uri.Host ?? "").ToLowerInvariant();
        if (host is "127.0.0.1" or "localhost" or "::1")
        {
            return host + uri.AbsolutePath;
        }

        return $"scheme={uri.Scheme} host_hash8={Sha256Hex8(host)}";
    }

    private bool TryStartLoopbackPanelNavigation(string caller, Uri uri)
    {
        // Callers (NavigatePanelFromProbe / recover paths) own the _closed check so each
        // call-site guard stays load-bearing for post-close behavioural mutants. Ready is
        // still enforced here; _closed is re-checked after logging, before Navigate.
        if (!_webViewReady)
        {
            return false;
        }

        if (!string.Equals(caller, "NavigatePanel", StringComparison.Ordinal))
        {
            PanelProbeNavigateGeneration.Invalidate();
        }

        var utcNow = DateTime.UtcNow;
        var deadline = PendingLoopbackPanelNavigationTimeoutPolicy.Deadline;
        if (TryConfirmTimedOutLoopbackPanelNavigation(utcNow, fromTimer: false))
        {
            return false;
        }

        var hasPending = _panelNavigationPending.TryGetOldestPendingLoopbackPanelNavigation(
            IsLoopbackPanelTarget,
            utcNow,
            out var oldestAge,
            out var oldestId);
        var pendingCount = _panelNavigationPending.PendingCount;
        if (LoopbackPanelNavigationInFlightPolicy.ShouldDeferNewPanelNavigation(
                hasPending,
                oldestAge,
                deadline))
        {
            LogOfflineTrace(
                "panel-nav-defer-in-flight",
                $"caller={caller} pendingCount={pendingCount} oldestId={oldestId} oldestAgeSec={oldestAge.TotalSeconds:F1} deadlineSec={deadline.TotalSeconds:F0}");
            return false;
        }

        LogOfflineTrace(
            "panel-nav-start",
            $"caller={caller} pendingCount={pendingCount} oldestId={oldestId} oldestAgeSec={oldestAge.TotalSeconds:F1} dispatch={PanelLoopbackNavigationDispatchPolicy.RequiredApi}");
        LogPanelNavigate(caller, uri);
        LogRaceNav($"{caller}.Navigate");
        if (_closed)
        {
            return false;
        }

        return NavigateLoopbackPanelUri(uri);
    }

    private bool NavigateLoopbackPanelUri(Uri uri)
    {
        var core = PanelWebView.CoreWebView2;
        if (core is null)
        {
            return false;
        }

        var uriString = uri.IsAbsoluteUri ? uri.AbsoluteUri : uri.ToString();
        _lastNavigationUri = uriString;
        _panelNavigated = true;
        NoteNavigateIssued();
        core.Navigate(uriString);
        return true;
    }

    private static void LogPanelNavigate(string caller, Uri uri)
    {
        var host = (uri.Host ?? "").ToLowerInvariant();
        ShellFileLog.Write($"panel-navigate caller={caller} scheme={uri.Scheme} host_hash8={Sha256Hex8(host)}");
    }

    private void LogNavigateToString(string caller)
    {
        ShellFileLog.Write($"panel-navigate caller={caller} scheme=data host_hash8={Sha256Hex8("offline-html")}");
    }

    private void NavigateOfflineHtmlToPanel(string html, string caller)
    {
        var dataUri = "data:text/html;charset=utf-8," + Uri.EscapeDataString(html);
        _lastNavigationUri = dataUri;
        LogNavigateToString(caller);
        LogRaceNav($"{caller}.NavigateData");
        _allowOfflineDataNav = true;
        try
        {
            NoteNavigateIssued();
            PanelWebView.CoreWebView2!.Navigate(dataUri);
        }
        catch
        {
            _allowOfflineDataNav = false;
            throw;
        }
        finally
        {
            if (_closed)
            {
                _allowOfflineDataNav = false;
            }
        }
    }

    private async Task ShowInitialLoadingPlaceholderAsync()
    {
        if (_closed || PanelWebView.CoreWebView2 is null)
        {
            return;
        }

        var dataUri = ShellPanelLoadingHtml.BuildDataUri();
        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _loadingPlaceholderCompletion = tcs;
        _lastNavigationUri = dataUri;
        LogOfflineTrace("loading-placeholder-nav", "initial");
        LogRaceNav("ShowInitialLoadingPlaceholder.NavigateData");
        _allowOfflineDataNav = true;
        try
        {
            NoteNavigateIssued();
            PanelWebView.CoreWebView2.Navigate(dataUri);
        }
        catch
        {
            _allowOfflineDataNav = false;
            _loadingPlaceholderCompletion = null;
            throw;
        }

        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            using (timeout.Token.Register(() => tcs.TrySetResult(false)))
            {
                await tcs.Task.ConfigureAwait(true);
            }
        }
        finally
        {
            if (ReferenceEquals(_loadingPlaceholderCompletion, tcs))
            {
                _loadingPlaceholderCompletion = null;
            }
        }
    }

    private bool IsOfflineDataPageActive()
    {
        // Tracked last completed-success URI (not WPF Source — data: never raises SourceChanged).
        var uri = _trackedCompletedNavigation.CompletedSuccessUri ?? "";
        if (ShellPanelLoadingHtml.IsLoadingDataUri(uri))
        {
            return false;
        }

        return uri.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase);
    }

    private string CurrentPanelUriForTrace()
    {
        try
        {
            return PanelWebView?.Source?.ToString() ?? _lastNavigationUri ?? "";
        }
        catch
        {
            return _lastNavigationUri ?? "";
        }
    }

    private void LogOfflineTrace(string branch, string reason)
    {
        ShellFileLog.Write(
            $"SHELL-OFFLINE-TRACE UTC={DateTime.UtcNow:O} thread={Environment.CurrentManagedThreadId} branch={branch} reason={reason} uri={FormatUriForLog(CurrentPanelUriForTrace())}");
    }

    private void LogRaceNav(string caller)
    {
        ShellFileLog.Write(
            $"SHELL-RACE-NAV UTC={DateTime.UtcNow:O} thread={Environment.CurrentManagedThreadId} closed={_closed} caller={caller} stack={Environment.StackTrace}");
    }

    private void OnShellPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (!_webViewReady || !PanelWebView.IsFocused)
        {
            return;
        }

        var ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        if (ctrl && (e.Key == Key.OemPlus || e.Key == Key.Add))
        {
            e.Handled = true;
            PanelWebView.ZoomFactor = Math.Min(5.0, Math.Round(PanelWebView.ZoomFactor + 0.1, 2));
            return;
        }

        if (ctrl && (e.Key == Key.OemMinus || e.Key == Key.Subtract))
        {
            e.Handled = true;
            PanelWebView.ZoomFactor = Math.Max(0.25, Math.Round(PanelWebView.ZoomFactor - 0.1, 2));
            return;
        }

        if (ctrl && e.Key == Key.D0)
        {
            e.Handled = true;
            PanelWebView.ZoomFactor = 1.0;
            return;
        }

        if (ctrl && e.Key == Key.P)
        {
            e.Handled = true;
            return;
        }

        if (e.Key is Key.F5 or Key.F12 || (ctrl && e.Key is Key.R))
        {
            e.Handled = true;
        }
    }

    public Task NavigatePanelAsync()
    {
        if (_closed)
        {
            return Task.CompletedTask;
        }

        if (!_webViewReady)
        {
            return Task.CompletedTask;
        }

        if (_offlineShown)
        {
            return Task.CompletedTask;
        }

        if (_poller?.Current.VisualState != ShellServerVisualState.Running)
        {
            return Task.CompletedTask;
        }

        if (!_runningPanelLoadFailing && _panelNavigated && IsActiveOnPanelOrigin())
        {
            return Task.CompletedTask;
        }

        if (_runningPanelLoadFailing)
        {
            return Task.CompletedTask;
        }

        // Observable enter marker so post-close behavioural mutants can kill this guard alone
        // (TryProbeThenNavigatePanelAsync has its own after-await _closed).
        LogOfflineTrace("navigate-panel-async-enter", "post-ready");
        return TryProbeThenNavigatePanelAsync();
    }

    public void ReloadPanel()
    {
        if (!_webViewReady)
        {
            return;
        }

        try
        {
            PanelProbeNavigateGeneration.Invalidate();
            LogRaceNav("ReloadPanel");
            if (PanelWebView.CoreWebView2 is { } core)
            {
                NoteNavigateIssued();
                core.Reload();
            }
        }
        catch (InvalidOperationException)
        {
        }
    }

    private async Task ShowOfflineAsync(ServerStateSnapshot snap)
    {
        if (_closed)
        {
            return;
        }

        var state = snap.VisualState switch
        {
            ShellServerVisualState.Starting => "starting",
            _ => "stopped",
        };

        if (!_webViewReady)
        {
            LogOfflineTrace("show-offline-deferred", $"webViewReady=false offlineState={state}");
            _pendingOffline = true;
            _pendingOfflineState = state;
            _ = EnsureWebViewAsync();
            return;
        }

        var sinceLastAttempt = DateTime.UtcNow - _lastReconnectAttempt;
        if (sinceLastAttempt < TimeSpan.FromSeconds(5))
        {
            LogOfflineTrace(
                "show-offline-throttle-skip",
                $"elapsedSec={sinceLastAttempt.TotalSeconds:F3} offlineState={state}");
            return;
        }

        LogOfflineTrace("show-offline-enter", $"offlineState={state}");
        _lastReconnectAttempt = DateTime.UtcNow;
        await PresentOfflinePageAsync(state);
    }

    private Task PresentOfflinePageAsync(string state)
    {
        if (_closed)
        {
            LogOfflineTrace("present-offline-skip", $"closed=true offlineState={state}");
            return Task.CompletedTask;
        }

        if (!_webViewReady)
        {
            LogOfflineTrace("present-offline-skip", $"webViewReady=false offlineState={state}");
            _pendingOffline = true;
            _pendingOfflineState = state;
            return Task.CompletedTask;
        }

        if (_offlineShown
            && string.Equals(_currentOfflineState, state, StringComparison.Ordinal)
            && IsOfflineDataPageActive())
        {
            LogOfflineTrace("present-offline-skip", $"offlineState={state} alreadyShown=true");
            return Task.CompletedTask;
        }

        if (string.Equals(_offlinePresentInFlightState, state, StringComparison.Ordinal))
        {
            LogOfflineTrace("present-offline-skip", $"offlineState={state} alreadyInFlight=true");
            return Task.CompletedTask;
        }

        LogOfflineTrace("present-offline-enter", $"offlineState={state}");
        if (ShellBlankRaceDiagnostics.Enabled)
        {
            ShellBlankRaceDiagnostics.LogPresentOffline("present-offline-enter", state, CurrentPanelUriForTrace(), _offlineShown);
        }
        _panelNavigated = false;
        _currentOfflineState = state;
        _offlinePresentInFlightState = state;
        var html = LoadOfflineHtml(state);
        try
        {
            NavigateOfflineHtmlToPanel(html, "PresentOffline");
        }
        catch
        {
            _offlinePresentInFlightState = null;
            throw;
        }

        LogOfflineTrace("present-offline-navigated", $"offlineState={state}");
        if (ShellBlankRaceDiagnostics.Enabled)
        {
            ShellBlankRaceDiagnostics.LogPresentOffline("present-offline-navigated", state, CurrentPanelUriForTrace(), _offlineShown);
        }

        return Task.CompletedTask;
    }

    private bool ShouldPresentPendingOffline()
    {
        var visual = _poller?.Current.VisualState;
        return visual is ShellServerVisualState.Stopped or ShellServerVisualState.NoAnswer;
    }

    private static string LoadOfflineHtml(string state)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("GameClub.Shell.Assets.offline.html")
            ?? throw new InvalidOperationException("offline.html missing");
        using var reader = new StreamReader(stream);
        var html = reader.ReadToEnd();
        return OfflineHtmlContent.ApplyState(html, state);
    }

    internal static string LoadOfflineHtmlForTests(string state) => LoadOfflineHtml(state);

    public void ShowFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    public void ExitShell()
    {
        SavePlacement();
        System.Windows.Application.Current.Shutdown();
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (ShellEnvironment.ForceExit)
        {
            SavePlacement();
            return;
        }

        e.Cancel = true;
        Hide();
        _tray?.ShowFirstCloseBalloonIfNeeded();
        SavePlacement();
    }

    private void SavePlacement()
    {
        WindowPlacementStore.Save(this, _trayHintShown);
    }

    protected override void OnClosed(EventArgs e)
    {
        _closed = true;
        CancelLoopbackPanelNavTimeoutTimer("window-closed");
        CancelHealthyPanelProbeTimer("window-closed");
        _allowOfflineDataNav = false;
        if (_webViewEnvironment is not null)
        {
            _webViewEnvironment.BrowserProcessExited -= OnEnvironmentBrowserProcessExited;
        }

        if (_poller is not null && _onPollerChanged is not null)
        {
            _poller.Changed -= _onPollerChanged;
        }

        _poller?.Dispose();
        _flags?.Dispose();
        _tray?.Dispose();
        base.OnClosed(e);
    }
}
