using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using GameClub.Kiosk.Core.Connection;
using GameClub.Kiosk.Core.Guard;
using GameClub.Kiosk.Core.Internet;
using GameClub.Kiosk.Core.Offline;
using GameClub.Kiosk.Core.Protocol;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR.Client;

namespace GameClub.Kiosk.Core.Runtime;

public enum KioskRuntimeState
{
    Unpaired,
    Locked,
    Playing,
    ManualSettle,
    Ended,
}

public sealed class KioskRuntime : IAsyncDisposable
{
    private readonly Func<HttpClient> _httpFactory;
    private IKioskHubTransport? _transport;
    private HubConnection? _hub;
    private IOfflineEventQueue? _queue;
    private CancellationTokenSource? _heartbeatCts;
    private CancellationTokenSource? _heartbeatIntervalCts;
    private CancellationTokenSource? _lifecycleCts;
    private KioskHubLifecycle? _lifecycle;
    private Task? _heartbeatSupervisor;
    private Guid _sessionId;
    private readonly Stopwatch _monotonic = new();
    private bool _monotonicArmedForStart;
    private bool _monotonicRestartedForInstance;
    private bool _disposed;
    private bool _stopped;
    private int _consecutiveHeartbeatFailures;
    private long? _lastSuccessfulHeartbeatAckMonotonicMs;
    private int _heartbeatInvokeInFlight;
    private int _heartbeatKickPending;
    private readonly GuardInternetClient _guardInternet = new();
    private readonly InternetOfferMonotonicGate _internetOfferGate = new();
    private readonly object _internetApplyGate = new();
    private readonly Queue<SignedInternetCommand> _internetApplyQueue = new();
    private (Guid Epoch, long Version)? _internetApplyInFlightKey;
    private CancellationTokenSource? _internetApplyCts;
    private Task? _internetApplyWorker;
    private Task _internetApplyWorkerJoin = Task.CompletedTask;
    private int _internetApplyGeneration;
    private int _internetApplyActiveWorkerGeneration;
    private int _internetApplyLastPublishedGeneration;
    private int _internetApplyInvocationCount;
    private int _internetApplyWorkerStartCount;
    private KioskInternetAppliedReport? _lastInternetReport;
    private bool _lastInternetReportGuardDecided;
    private bool _internetOffApplied;

    public KioskRuntimeState State { get; private set; } = KioskRuntimeState.Unpaired;
    public bool InternetOffBadgeVisible => _internetOffApplied;
    public string ServerBase { get; private set; } = "";
    public string StationId { get; private set; } = "";
    public Guid DeviceId { get; private set; }
    public string DeviceKey { get; private set; } = "";

    public Guid BoundSessionId => _sessionId;

    public event Action<KioskHeartbeatAck>? HeartbeatAcknowledged;

    public event Action? HeartbeatTransportFailed;

    /// <summary>Raised after each consecutive heartbeat failure increment (disconnected or Invoke error).</summary>
    public event Action<int>? HeartbeatFailureRecorded;

    public event Action<KioskTransportPhase, string>? ConnectionStatusChanged;

    public long ClientMonotonicMs => _monotonic.ElapsedMilliseconds;

    public bool IsTransportConnected =>
        _lifecycle?.IsTransportConnected == true || _transport?.State == HubConnectionState.Connected;

    public KioskTransportPhase TransportPhase =>
        _lifecycle?.CurrentPhase ?? KioskTransportPhase.Unconfigured;

    public bool SignalRAutoReconnecting => _transport?.SignalRAutoReconnecting == true;

    public int ConsecutiveHeartbeatFailures => _consecutiveHeartbeatFailures;

    public DateTime? LastSuccessfulHeartbeatAckUtc { get; private set; }

    /// <summary>Monotonic age since last successful heartbeat ack (null if never acked).</summary>
    public TimeSpan? AgeSinceLastSuccessfulHeartbeatAck
    {
        get
        {
            if (_lastSuccessfulHeartbeatAckMonotonicMs is not long ackMs)
            {
                return null;
            }

            var ageMs = _monotonic.ElapsedMilliseconds - ackMs;
            return TimeSpan.FromMilliseconds(ageMs < 0 ? 0 : ageMs);
        }
    }

    public string LastTransportErrorDetail { get; private set; } = "";

    public bool LastTransportUnreachable { get; private set; }

    public bool LastTransportTimeout { get; private set; }

    private long _lastTransportFailedSignalMs;

    internal Func<TimeSpan, CancellationToken, Task>? TestDelayAsync { get; set; }

    /// <summary>Optional test seam for the heartbeat interval delay only (not lifecycle backoff).</summary>
    internal Func<TimeSpan, CancellationToken, Task>? TestHeartbeatIntervalDelayAsync { get; set; }

    /// <summary>Test seam: invoked after Invoke ends, before the interval CTS is published. Null by default.</summary>
    internal Action? TestHeartbeatDelayBeforePublishHook { get; set; }

    /// <summary>Test seam: invoked after latch set / CTS read, before Cancel. Null by default.</summary>
    internal Action<CancellationTokenSource?>? TestHeartbeatKickBeforeCancelHook { get; set; }

    internal Func<int, TimeSpan>? TestBackoffPolicy { get; set; }

    internal bool TestSingleHeartbeatIteration { get; set; }

    internal bool TestDisableHeartbeatSupervisorRestart { get; set; }

    internal int HeartbeatLoopStartCount { get; private set; }

    internal TimeSpan TestHeartbeatInterval { get; set; } = TimeSpan.FromSeconds(5);

    internal Func<SignedInternetCommand, CancellationToken, Task<string>>? TestGuardInternetApplyAsync { get; set; }

    internal KioskInternetAppliedReport? LastInternetReportForTests => Volatile.Read(ref _lastInternetReport);

    internal int InternetApplyInvocationCountForTests => Volatile.Read(ref _internetApplyInvocationCount);

    /// <summary>Runs after the worker atomically decides to exit on an empty queue (worker ref cleared under lock).</summary>
    internal Func<Task>? TestInternetApplyWorkerOnQueueDrainedAsync { get; set; }

    internal int InternetApplyActiveWorkerGenerationForTests => Volatile.Read(ref _internetApplyActiveWorkerGeneration);

    internal int TestInternetApplyWorkerExitingGenerationForTests { get; private set; }

    internal Action<int, long>? TestInternetApplyCommandStartedForTests { get; set; }

    internal void TestOfferInternetCommandForTests(SignedInternetCommand command) => OfferInternetCommand(command);

    internal InternetOfferMonotonicGate TestInternetOfferGateForTests => _internetOfferGate;

    internal Action<KioskInternetAppliedReport>? TestSyntheticStalePublishedForTests { get; set; }

    internal int TestInternetApplyWorkerStartCountForTests => Volatile.Read(ref _internetApplyWorkerStartCount);

    internal void TestEnqueueInternetCommandForTests(SignedInternetCommand command)
    {
        if (_heartbeatCts is null)
        {
            throw new InvalidOperationException("Runtime not started.");
        }

        lock (_internetApplyGate)
        {
            _internetApplyQueue.Enqueue(command);
            EnsureInternetApplyWorkerLocked(_heartbeatCts.Token);
        }
    }

    public KioskRuntime(Func<HttpClient> httpFactory) => _httpFactory = httpFactory;

    public void Configure(
        Uri hubUri,
        Guid deviceId,
        string deviceKey,
        string stationId,
        string queuePath,
        bool legacyWindows,
        HttpMessageHandler? testHubHandler = null)
    {
        ServerBase = hubUri.GetLeftPart(UriPartial.Authority);
        DeviceId = deviceId;
        DeviceKey = deviceKey;
        StationId = stationId;
        if (_queue is null)
        {
            _queue = new SqliteOfflineEventQueue(queuePath);
        }

        _hub = KioskConnectionFactory.Create(hubUri, deviceId.ToString(), deviceKey, legacyWindows, testHubHandler);
        _transport = new SignalRHubTransport(_hub);
        WireLifecycle();
        State = KioskRuntimeState.Locked;
    }

    internal async Task ResetForReconfigureAsync()
    {
        if (_disposed)
        {
            return;
        }

        _lifecycleCts?.Cancel();
        _lifecycle?.ConnectionStatusChanged -= ForwardConnectionStatus;
        if (_lifecycle is not null)
        {
            await _lifecycle.DisposeAsync().ConfigureAwait(false);
            _lifecycle = null;
        }

        if (_transport is not null)
        {
            await _transport.DisposeAsync().ConfigureAwait(false);
            _transport = null;
        }

        if (_hub is not null)
        {
            await _hub.DisposeAsync().ConfigureAwait(false);
            _hub = null;
        }
    }

    internal void ConfigureForTests(
        IKioskHubTransport transport,
        IOfflineEventQueue queue,
        string serverBase,
        Guid deviceId,
        string deviceKey,
        string stationId)
    {
        ServerBase = serverBase;
        DeviceId = deviceId;
        DeviceKey = deviceKey;
        StationId = stationId;
        _queue = queue;
        _transport = transport;
        WireLifecycle();
        State = KioskRuntimeState.Locked;
    }

    private void WireLifecycle()
    {
        if (_transport is null)
        {
            return;
        }

        _lifecycle?.ConnectionStatusChanged -= ForwardConnectionStatus;
        _lifecycle = new KioskHubLifecycle(_transport)
        {
            DelayAsync = TestDelayAsync,
            BackoffPolicy = TestBackoffPolicy,
        };
        _lifecycle.ConnectionStatusChanged += ForwardConnectionStatus;
    }

    private void ForwardConnectionStatus(KioskTransportPhase phase, string detail)
    {
        if (phase == KioskTransportPhase.Connected && _monotonicArmedForStart && !_monotonicRestartedForInstance)
        {
            _monotonic.Restart();
            _monotonicArmedForStart = false;
            _monotonicRestartedForInstance = true;
        }

        if (phase == KioskTransportPhase.Connected)
        {
            LastTransportUnreachable = false;
            LastTransportTimeout = false;
            RequestHeartbeatKick();
        }

        if (phase == KioskTransportPhase.LastError)
        {
            LastTransportErrorDetail = detail;
            LastTransportTimeout = KioskServerTransportErrors.IsTimeoutDetail(detail);
            LastTransportUnreachable = !LastTransportTimeout
                && KioskServerTransportErrors.IsUnreachableDetail(detail);
        }

        ConnectionStatusChanged?.Invoke(phase, detail);
    }

    /// <summary>Wake the existing heartbeat loop for one prompt attempt (no second concurrent loop).</summary>
    private void RequestHeartbeatKick()
    {
        if (_disposed || _stopped || _heartbeatCts is null || _heartbeatCts.IsCancellationRequested)
        {
            return;
        }

        if (Volatile.Read(ref _heartbeatInvokeInFlight) != 0)
        {
            return;
        }

        // Dekker half: latch first, then read/cancel (S51-K3 FU-1).
        Interlocked.Exchange(ref _heartbeatKickPending, 1);
        var cts = Volatile.Read(ref _heartbeatIntervalCts);
        TestHeartbeatKickBeforeCancelHook?.Invoke(cts);
        try
        {
            cts?.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    internal void TestRaiseConnectionStatusForTests(KioskTransportPhase phase, string detail = "")
        => ForwardConnectionStatus(phase, detail);

    public async Task StartAsync(CancellationToken ct)
    {
        if (_transport is null || _queue is null || _lifecycle is null)
        {
            throw new InvalidOperationException("Kiosk runtime is not configured.");
        }

        if (!_monotonicRestartedForInstance)
        {
            _monotonicArmedForStart = true;
        }

        _lifecycleCts?.Cancel();
        _lifecycleCts?.Dispose();
        _lifecycleCts = new CancellationTokenSource();
        await _lifecycle.BeginAsync(_lifecycleCts.Token).ConfigureAwait(false);
        _heartbeatCts?.Cancel();
        _heartbeatCts?.Dispose();
        _heartbeatIntervalCts?.Cancel();
        _heartbeatIntervalCts?.Dispose();
        _heartbeatIntervalCts = null;
        Interlocked.Exchange(ref _heartbeatKickPending, 0);
        _heartbeatCts = new CancellationTokenSource();
        _stopped = false;
        _internetApplyCts?.Cancel();
        _internetApplyCts?.Dispose();
        _internetApplyCts = null;
        lock (_internetApplyGate)
        {
            Interlocked.Increment(ref _internetApplyGeneration);
            _internetApplyActiveWorkerGeneration = 0;
            AppendInternetApplyWorkerJoinLocked(_internetApplyWorker);
            _internetApplyQueue.Clear();
            _internetApplyInFlightKey = null;
            _internetApplyWorker = null;
        }

        _heartbeatSupervisor = RunHeartbeatSupervisorAsync(_heartbeatCts.Token);
        State = _sessionId == Guid.Empty ? KioskRuntimeState.Locked : KioskRuntimeState.Playing;
    }

    /// <summary>Stops heartbeat supervisor/kick without disposing the transport (AC-8).</summary>
    public async Task StopAsync()
    {
        if (_disposed)
        {
            return;
        }

        _stopped = true;
        try
        {
            _heartbeatIntervalCts?.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }

        _heartbeatCts?.Cancel();
        if (_heartbeatSupervisor is not null)
        {
            try
            {
                await _heartbeatSupervisor.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        }
    }

    public Task WaitForTransportConnectedAsync(TimeSpan timeout, CancellationToken ct)
    {
        if (_lifecycle is null)
        {
            throw new InvalidOperationException("Kiosk runtime is not configured.");
        }

        return _lifecycle.WaitForTransportConnectedAsync(timeout, ct);
    }

    public void BindSession(Guid sessionId)
    {
        _sessionId = sessionId;
        if (IsTransportConnected && sessionId != Guid.Empty)
        {
            State = KioskRuntimeState.Playing;
        }
        else if (sessionId == Guid.Empty)
        {
            State = KioskRuntimeState.Locked;
        }
    }

    public IOfflineEventQueue GetQueue()
    {
        if (_queue is null)
        {
            throw new InvalidOperationException("Kiosk runtime is not configured.");
        }

        return _queue;
    }

    private async Task RunHeartbeatSupervisorAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            HeartbeatLoopStartCount++;
            var loop = RunHeartbeatAsync(ct);
            try
            {
                await loop.ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch
            {
                if (ct.IsCancellationRequested)
                {
                    break;
                }
            }

            if (ct.IsCancellationRequested)
            {
                break;
            }

            if (TestDisableHeartbeatSupervisorRestart)
            {
                break;
            }

            try
            {
                await Task.Delay(TimeSpan.FromMilliseconds(100), ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task RunHeartbeatAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                if (_transport?.State == HubConnectionState.Connected)
                {
                    Interlocked.Exchange(ref _heartbeatInvokeInFlight, 1);
                    try
                    {
                        var ack = await _transport.InvokeAsync<KioskHeartbeatAck>(
                            "Heartbeat",
                            new KioskHeartbeatRequest
                            {
                                SessionId = _sessionId == Guid.Empty ? null : _sessionId,
                                ClientMonotonicMs = _monotonic.ElapsedMilliseconds,
                                InternetApplied = Volatile.Read(ref _lastInternetReport),
                            },
                            ct);
                        OfferInternetCommand(ack.Internet);
                        ApplyAcknowledgement(ack);
                        _consecutiveHeartbeatFailures = 0;
                        LastSuccessfulHeartbeatAckUtc = DateTime.UtcNow;
                        _lastSuccessfulHeartbeatAckMonotonicMs = _monotonic.ElapsedMilliseconds;
                        HeartbeatAcknowledged?.Invoke(ack);
                    }
                    finally
                    {
                        Interlocked.Exchange(ref _heartbeatInvokeInFlight, 0);
                    }
                }
                else
                {
                    _consecutiveHeartbeatFailures++;
                    HeartbeatFailureRecorded?.Invoke(_consecutiveHeartbeatFailures);
                    SignalTransportDownIfNeeded();
                }
            }
            catch (Exception ex)
            {
                Interlocked.Exchange(ref _heartbeatInvokeInFlight, 0);
                _consecutiveHeartbeatFailures++;
                HeartbeatFailureRecorded?.Invoke(_consecutiveHeartbeatFailures);
                try
                {
                    await _queue!.EnqueueAsync(Guid.NewGuid(), "heartbeat_error", ex.Message, DateTime.UtcNow, ct);
                }
                catch
                {
                }

                SignalTransportDownIfNeeded();
            }

            if (TestSingleHeartbeatIteration)
            {
                return;
            }

            await DelayHeartbeatIntervalAsync(ct).ConfigureAwait(false);
        }
    }

    private async Task DelayHeartbeatIntervalAsync(CancellationToken ct)
    {
        TestHeartbeatDelayBeforePublishHook?.Invoke();

        var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var previous = Interlocked.Exchange(ref _heartbeatIntervalCts, linked);
        previous?.Dispose();
        var intervalToken = linked.Token;
        try
        {
            // Dekker half: publish CTS, then consume latch (fast path skips delay).
            if (Interlocked.Exchange(ref _heartbeatKickPending, 0) != 0)
            {
                // Non-capturing yield: never resume on DispatcherSynchronizationContext (WPF).
                await Task.Run(() => { }).ConfigureAwait(false);
                return;
            }

            // Do not reuse TestDelayAsync (lifecycle backoff); CompletedTask there must not spin the heartbeat loop.
            var delay = TestHeartbeatIntervalDelayAsync ?? DefaultHeartbeatDelayAsync;
            await delay(TestHeartbeatInterval, intervalToken).ConfigureAwait(false);

            // Kick-cancel may be swallowed by a test delay seam; still clear so the same kick cannot spin.
            if (intervalToken.IsCancellationRequested)
            {
                Interlocked.Exchange(ref _heartbeatKickPending, 0);
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested && intervalToken.IsCancellationRequested)
        {
            // Connected kick cancelled the interval — continue promptly; clear latch so the same kick cannot spin.
            Interlocked.Exchange(ref _heartbeatKickPending, 0);
        }
        finally
        {
            // ADJ-4: dispose only this call's CTS; clear field only if it still holds that instance.
            linked.Dispose();
            Interlocked.CompareExchange(ref _heartbeatIntervalCts, null, linked);
        }
    }

    private static Task DefaultHeartbeatDelayAsync(TimeSpan delay, CancellationToken ct)
        => Task.Delay(delay, ct);

    public void SignalTransportDownIfNeeded()
    {
        if (_sessionId == Guid.Empty || IsTransportConnected)
        {
            return;
        }

        var ms = _monotonic.ElapsedMilliseconds;
        if (_lastTransportFailedSignalMs > 0 && ms - _lastTransportFailedSignalMs < 30_000)
        {
            return;
        }

        HeartbeatTransportFailed?.Invoke();
        _lastTransportFailedSignalMs = ms;
    }

    private void OfferInternetCommand(SignedInternetCommand? command)
    {
        if (command is null || _heartbeatCts is null)
        {
            return;
        }

        var key = (command.Payload.Epoch, command.Payload.Version);
        lock (_internetApplyGate)
        {
            var inflight = _internetApplyInFlightKey;
            if (inflight == key)
            {
                return;
            }

            foreach (var queued in _internetApplyQueue)
            {
                if (queued.Payload.Epoch == key.Epoch && queued.Payload.Version == key.Version)
                {
                    return;
                }
            }

            var admission = _internetOfferGate.TryOffer(command, StationId);
            if (admission.Decision == InternetOfferDecision.RepublishGuardFinal
                && admission.FinalGuardReport is not null)
            {
                PublishRepublishedGuardFinalReport(admission.FinalGuardReport);
                return;
            }

            if (admission.Decision == InternetOfferDecision.RejectSyntheticStale
                && admission.SyntheticStaleReport is not null)
            {
                NotifySyntheticStaleRejection(admission.SyntheticStaleReport);
                return;
            }

            _internetApplyQueue.Enqueue(command);
            EnsureInternetApplyWorkerLocked(_heartbeatCts.Token);
        }
    }

    private void EnsureInternetApplyWorkerLocked(CancellationToken heartbeatCt)
    {
        if (_internetApplyWorker is { IsCompleted: false })
        {
            return;
        }

        _internetApplyCts?.Cancel();
        _internetApplyCts?.Dispose();
        AppendInternetApplyWorkerJoinLocked(_internetApplyWorker);
        var generation = Interlocked.Increment(ref _internetApplyGeneration);
        Interlocked.Increment(ref _internetApplyWorkerStartCount);
        _internetApplyActiveWorkerGeneration = generation;
        _internetApplyCts = CancellationTokenSource.CreateLinkedTokenSource(heartbeatCt);
        _internetApplyWorker = RunInternetApplyWorkerAsync(generation, _internetApplyCts.Token);
    }

    private void AppendInternetApplyWorkerJoinLocked(Task? worker)
    {
        if (worker is null || worker.IsCompleted)
        {
            return;
        }

        var tail = _internetApplyWorkerJoin;
        _internetApplyWorkerJoin = tail.ContinueWith(
            static (_, state) => (Task)state!,
            worker,
            CancellationToken.None,
            TaskContinuationOptions.RunContinuationsAsynchronously,
            TaskScheduler.Default).Unwrap();
    }

    private static async Task AwaitInternetApplyWorkerJoinAsync(Task join)
    {
        try
        {
            await join.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception)
        {
        }
    }

    private async Task RunInternetApplyWorkerAsync(int workerGeneration, CancellationToken ct)
    {
        Task join;
        lock (_internetApplyGate)
        {
            join = _internetApplyWorkerJoin;
        }

        await AwaitInternetApplyWorkerJoinAsync(join).ConfigureAwait(false);

        try
        {
            while (!ct.IsCancellationRequested)
            {
                SignedInternetCommand? command = null;
                var queueDrained = false;
                lock (_internetApplyGate)
                {
                    if (_internetApplyQueue.Count == 0)
                    {
                        queueDrained = true;
                        if (_internetApplyActiveWorkerGeneration == workerGeneration)
                        {
                            _internetApplyWorker = null;
                        }

                        TestInternetApplyWorkerExitingGenerationForTests = workerGeneration;
                    }
                    else
                    {
                        command = _internetApplyQueue.Dequeue();
                        if (_internetApplyActiveWorkerGeneration == workerGeneration)
                        {
                            _internetApplyInFlightKey = (command.Payload.Epoch, command.Payload.Version);
                        }
                    }
                }

                if (queueDrained)
                {
                    if (TestInternetApplyWorkerOnQueueDrainedAsync is not null)
                    {
                        await TestInternetApplyWorkerOnQueueDrainedAsync().ConfigureAwait(false);
                    }

                    break;
                }

                if (_internetOfferGate.ShouldSkipDequeuedCommand(
                        command!,
                        StationId,
                        out var skipReport,
                        out var skipAsFinal))
                {
                    if (skipReport is not null)
                    {
                        if (skipAsFinal)
                        {
                            PublishRepublishedGuardFinalReport(skipReport);
                        }
                        else
                        {
                            NotifySyntheticStaleRejection(skipReport);
                        }
                    }

                    continue;
                }

                try
                {
                    await ApplyInternetCommandAsync(command!, workerGeneration, ct).ConfigureAwait(false);
                }
                finally
                {
                    lock (_internetApplyGate)
                    {
                        if (_internetApplyActiveWorkerGeneration == workerGeneration)
                        {
                            _internetApplyInFlightKey = null;
                        }
                    }
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        finally
        {
            lock (_internetApplyGate)
            {
                if (_internetApplyActiveWorkerGeneration == workerGeneration)
                {
                    _internetApplyWorker = null;
                }
            }
        }
    }

    private async Task ApplyInternetCommandAsync(SignedInternetCommand command, int workerGeneration, CancellationToken ct)
    {
        Interlocked.Increment(ref _internetApplyInvocationCount);
        TestInternetApplyCommandStartedForTests?.Invoke(workerGeneration, command.Payload.Version);
        try
        {
            var raw = TestGuardInternetApplyAsync is not null
                ? await TestGuardInternetApplyAsync(command, ct).ConfigureAwait(false)
                : await _guardInternet.ApplyAsync(command, ct).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(raw) ? "{}" : raw);
            var root = doc.RootElement;
            if (root.TryGetProperty("error", out var err))
            {
                PublishInternetReport(workerGeneration, new KioskInternetAppliedReport
                {
                    Epoch = command.Payload.Epoch,
                    Version = command.Payload.Version,
                    On = command.Payload.On,
                    AppliedAtUtc = DateTime.UtcNow,
                    Error = err.GetString(),
                }, guardDecided: true, command.Payload);
                return;
            }

            var on = root.TryGetProperty("on", out var onEl) && onEl.GetBoolean();
            _internetOffApplied = !on;
            PublishInternetReport(workerGeneration, new KioskInternetAppliedReport
            {
                Epoch = command.Payload.Epoch,
                Version = command.Payload.Version,
                On = on,
                AppliedAtUtc = root.TryGetProperty("appliedAtUtc", out var at) && at.ValueKind == JsonValueKind.String
                    ? DateTime.Parse(at.GetString()!).ToUniversalTime()
                    : DateTime.UtcNow,
            }, guardDecided: true, command.Payload);
        }
        catch (Exception ex)
        {
            var code = GuardInternetClientErrorCodes.MapException(ex);
            PublishInternetReport(workerGeneration, new KioskInternetAppliedReport
            {
                Epoch = command.Payload.Epoch,
                Version = command.Payload.Version,
                On = command.Payload.On,
                AppliedAtUtc = DateTime.UtcNow,
                Error = code,
            }, guardDecided: false);
        }
    }

    /// <summary>
    /// Cancelled/stale worker generations may still publish <c>pipe_error</c> so the server can retry the command on a later beat.
    /// A superseded generation cannot overwrite a newer published report.
    /// A guard-decided report (<paramref name="guardDecided"/>: the guard answered, with or without an error) is final
    /// for its (epoch, version): no later report for the same version replaces it, so the server always receives the
    /// guard's verdict. A transport/pipe error report (guard never decided) may be replaced by a later result.
    /// </summary>
    private void PublishInternetReport(
        int workerGeneration,
        KioskInternetAppliedReport report,
        bool guardDecided,
        InternetCommandPayload? decidedPayload = null)
    {
        lock (_internetApplyGate)
        {
            if (workerGeneration < _internetApplyLastPublishedGeneration)
            {
                return;
            }

            var current = _lastInternetReport;
            if (current is not null
                && _lastInternetReportGuardDecided
                && current.Epoch == report.Epoch
                && current.Version == report.Version)
            {
                return;
            }

            _internetApplyLastPublishedGeneration = workerGeneration;
            _lastInternetReportGuardDecided = guardDecided;
            Volatile.Write(ref _lastInternetReport, report);
            if (guardDecided && decidedPayload is not null)
            {
                _internetOfferGate.RecordGuardDecided(report, decidedPayload);
                _internetOfferGate.PurgeStaleFromQueue(_internetApplyQueue);
            }
        }
    }

    /// <summary>Rejected synthetic stale: auditable hook only; never changes <see cref="_lastInternetReport"/> (بن ruling).</summary>
    private void NotifySyntheticStaleRejection(KioskInternetAppliedReport report)
    {
        TestSyntheticStalePublishedForTests?.Invoke(report);
    }

    private void PublishRepublishedGuardFinalReport(KioskInternetAppliedReport report)
    {
        lock (_internetApplyGate)
        {
            _lastInternetReportGuardDecided = true;
            Volatile.Write(ref _lastInternetReport, report);
        }
    }

    private void ApplyAcknowledgement(KioskHeartbeatAck ack)
    {
        if (ack.ManualSettle)
        {
            State = KioskRuntimeState.ManualSettle;
            return;
        }

        if (string.Equals(ack.SessionStatus, "Open", StringComparison.OrdinalIgnoreCase))
        {
            if (ack.Lease?.Payload.SessionId is Guid leased && leased != Guid.Empty)
            {
                if (_sessionId != Guid.Empty && leased != _sessionId)
                {
                    State = KioskRuntimeState.Locked;
                    return;
                }

                if (_sessionId == Guid.Empty)
                {
                    _sessionId = leased;
                }
            }

            if (_sessionId != Guid.Empty)
            {
                State = KioskRuntimeState.Playing;
            }

            return;
        }

        if (string.Equals(ack.SessionStatus, "AwaitingPayment", StringComparison.OrdinalIgnoreCase)
            || string.Equals(ack.SessionStatus, "Ended", StringComparison.OrdinalIgnoreCase)
            || (_sessionId != Guid.Empty && !string.Equals(ack.SessionStatus, "Open", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrEmpty(ack.SessionStatus) && ack.SessionStatus != "Paused"))
        {
            State = KioskRuntimeState.Ended;
            return;
        }

        if (_sessionId == Guid.Empty)
        {
            State = KioskRuntimeState.Locked;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _stopped = true;
        _lifecycleCts?.Cancel();
        try
        {
            _heartbeatIntervalCts?.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }

        _heartbeatCts?.Cancel();
        _internetApplyCts?.Cancel();
        if (_internetApplyWorker is not null)
        {
            try
            {
                await _internetApplyWorker.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        }

        if (_heartbeatSupervisor is not null)
        {
            try
            {
                await _heartbeatSupervisor.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        }

        if (_lifecycle is not null)
        {
            _lifecycle.ConnectionStatusChanged -= ForwardConnectionStatus;
            await _lifecycle.DisposeAsync();
        }

        if (_transport is not null)
        {
            await _transport.DisposeAsync();
        }

        if (_hub is not null)
        {
            await _hub.DisposeAsync();
        }

        _internetApplyCts?.Dispose();
        _heartbeatIntervalCts?.Dispose();
        _heartbeatCts?.Dispose();
        _lifecycleCts?.Dispose();
    }
}
