using System.Threading;
using GameClub.Kiosk.Core.Connection;
using GameClub.Kiosk.Core.Offline;
using GameClub.Kiosk.Core.Protocol;
using GameClub.Kiosk.Core.Runtime;
using GameClub.Kiosk.Core.Tests.Fakes;

namespace GameClub.Kiosk.Core.Tests.Krace;

/// <summary>
/// Diagnostic mirror of
/// <see cref="KioskRuntimeInternetApplyTests.PcInternet_command_offered_after_worker_exit_decision_applied_by_new_worker_without_overlap"/>.
/// Logging is gated on KRACE_DIAG=1. Does not replace the production test for correctness gating.
/// </summary>
public sealed class KraceInternetApplyReproTests
{
    private sealed class NoOpQueue : IOfflineEventQueue
    {
        public Task EnqueueAsync(Guid eventId, string type, string payloadJson, DateTime createdUtc, CancellationToken ct = default)
            => Task.CompletedTask;

        public Task<IReadOnlyList<QueuedEvent>> PendingAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<QueuedEvent>>(Array.Empty<QueuedEvent>());

        public Task AckAsync(Guid eventId, CancellationToken ct = default) => Task.CompletedTask;

        public void Close()
        {
        }
    }

    private static SignedInternetCommand Command(Guid epoch, long version, bool on = false)
        => new()
        {
            Payload = new InternetCommandPayload
            {
                StationId = "PC-1",
                Epoch = epoch,
                Version = version,
                On = on,
                IssuedAtUtc = DateTime.UtcNow,
            },
            SignatureBase64 = "dGVzdA==",
        };

    private static async Task WaitUntilAsync(Func<bool> condition, int timeoutMs)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline && !condition())
        {
            await Task.Yield();
        }

        Assert.True(condition(), "condition not met before deadline");
    }

    [Fact]
    public async Task PcInternet_command_offered_after_worker_exit_decision_applied_by_new_worker_without_overlap()
    {
        KraceFrameworkProbe.LogAndAssertForCell();
        KraceApplyTrace.Clear();
        var drainContinue = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var reachedDrain = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var concurrent = 0;
        var peakConcurrent = 0;
        var appliesByGeneration = new Dictionary<int, List<long>>();
        var exitingGenerationCaptured = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var transport = new FakeKioskHubTransport();
        var runtime = new KioskRuntime(() => new HttpClient())
        {
            TestHeartbeatInterval = TimeSpan.FromMilliseconds(20),
        };
        var epoch = Guid.NewGuid();
        var first = Command(epoch, 1);
        var second = Command(epoch, 2);
        transport.HeartbeatHandler = _ => Task.FromResult(new KioskHeartbeatAck
        {
            SessionStatus = "Open",
            Internet = first,
        });
        runtime.TestInternetApplyWorkerOnQueueDrainedAsync = async () =>
        {
            exitingGenerationCaptured.TrySetResult(runtime.TestInternetApplyWorkerExitingGenerationForTests);
            reachedDrain.TrySetResult(true);
            runtime.TestOfferInternetCommandForTests(second);
            await drainContinue.Task;
        };
        runtime.TestInternetApplyCommandStartedForTests = (gen, version) =>
        {
            KraceApplyTrace.Record(gen, version);
            lock (appliesByGeneration)
            {
                if (!appliesByGeneration.TryGetValue(gen, out var list))
                {
                    list = new List<long>();
                    appliesByGeneration[gen] = list;
                }

                list.Add(version);
            }
        };
        runtime.TestGuardInternetApplyAsync = async (_, ct) =>
        {
            var depth = Interlocked.Increment(ref concurrent);
            try
            {
                var peak = Volatile.Read(ref peakConcurrent);
                while (depth > peak
                       && Interlocked.CompareExchange(ref peakConcurrent, depth, peak) != peak)
                {
                    peak = Volatile.Read(ref peakConcurrent);
                }

                await Task.Yield();
                ct.ThrowIfCancellationRequested();
                return """{"on":false,"appliedAtUtc":"2026-01-01T00:00:00.0000000Z"}""";
            }
            finally
            {
                Interlocked.Decrement(ref concurrent);
            }
        };
        runtime.ConfigureForTests(transport, new NoOpQueue(), "http://127.0.0.1:5000", Guid.NewGuid(), "key", "PC-1");
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var failed = false;
        try
        {
            await runtime.StartAsync(cts.Token);
            await transport.StartAsync(default);

            await reachedDrain.Task.WaitAsync(TimeSpan.FromSeconds(2));
            drainContinue.TrySetResult(true);

            await WaitUntilAsync(() => runtime.LastInternetReportForTests is { Version: 2, Error: null }, 2_000);
            var exitingGeneration = await exitingGenerationCaptured.Task.WaitAsync(TimeSpan.FromSeconds(2));
            Assert.True(peakConcurrent <= 1, $"peakConcurrent={peakConcurrent}");
            Assert.Equal(2, runtime.InternetApplyInvocationCountForTests);

            lock (appliesByGeneration)
            {
                Assert.True(appliesByGeneration.TryGetValue(exitingGeneration, out var exitingApplies));
                Assert.Equal(new long[] { 1 }, exitingApplies);
                var successorGens = appliesByGeneration.Keys.Where(g => g != exitingGeneration).ToList();
                Assert.Single(successorGens);
                Assert.Equal(new long[] { 2 }, appliesByGeneration[successorGens[0]]);
            }
        }
        catch
        {
            failed = true;
            if (KraceApplyTrace.Enabled)
            {
                Console.WriteLine($"KRACE_APPLY_SEQUENCE {KraceApplyTrace.FormatSequence()}");
                Console.WriteLine(
                    $"KRACE_COUNTS invocations={runtime.InternetApplyInvocationCountForTests} peakConcurrent={peakConcurrent}");
            }

            throw;
        }
        finally
        {
            await runtime.DisposeAsync();
            var cell = Environment.GetEnvironmentVariable("KRACE_CELL") ?? "local/unknown";
            if (KraceApplyTrace.Enabled)
            {
                Console.WriteLine($"KRACE cell={cell} runs=1 fail={(failed ? 1 : 0)}");
            }
        }
    }
}
