using System.Collections.Concurrent;
using System.Reflection;
using System.Threading;
using GameClub.Kiosk.Core.Internet;
using GameClub.Kiosk.Core.Protocol;

namespace GameClub.Kiosk.Core.Tests;

/// <summary>
/// K-RACE r10 B2: deterministic GL2 race — old epoch re-registered with a higher arrival
/// sequence after a newer epoch was admitted, via real InternetOfferMonotonicGate.
/// Zero timing windows; parking is entirely in this test's probe delegate.
/// </summary>
public sealed class KraceR10GateRaceTests
{
    private static readonly DateTime T0 = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static SignedInternetCommand Cmd(Guid epoch, long version, DateTime issued) => new()
    {
        Payload = new InternetCommandPayload
        {
            StationId = "PC-1",
            Epoch = epoch,
            Version = version,
            On = false,
            IssuedAtUtc = issued,
        },
        SignatureBase64 = "dGVzdA==",
    };

    private static Dictionary<Guid, long> EpochSequences(InternetOfferMonotonicGate gate)
    {
        var field = typeof(InternetOfferMonotonicGate).GetField(
            "_epochArrivalSequence",
            BindingFlags.NonPublic | BindingFlags.Instance)!;
        return (Dictionary<Guid, long>)field.GetValue(gate)!;
    }

    [Fact]
    public void GL2_stale_old_epoch_must_not_win_arrival_sequence_over_newer_epoch()
    {
        Console.WriteLine("KRACE_R10_B2_BODY_START");

        var gate = new InternetOfferMonotonicGate();
        var eOld = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-000000000001");
        var eNew = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-000000000002");
        var cmdOld = Cmd(eOld, 1, T0);
        var cmdOldB = Cmd(eOld, 1, T0);
        var cmdNew = Cmd(eNew, 1, T0.AddMinutes(1));

        var parked = new ManualResetEventSlim(false);
        var release = new ManualResetEventSlim(false);
        var parkTaken = 0;
        var errors = new ConcurrentQueue<string>();

        gate.TestGateProbeForTests = point =>
        {
            if (point != "register-miss")
            {
                return;
            }

            // Only the first miss parks; later registrations (thread B) must proceed.
            if (Interlocked.CompareExchange(ref parkTaken, 1, 0) != 0)
            {
                return;
            }

            Console.WriteLine("KRACE_R10_B2_PARKED");
            parked.Set();
            release.Wait();
        };

        var threadA = new Thread(() =>
        {
            try
            {
                // Dequeue path (mirrors KioskRuntime worker → ShouldSkipDequeuedCommand).
                _ = gate.ShouldSkipDequeuedCommand(cmdOld, "PC-1", out _, out _);
            }
            catch (Exception ex)
            {
                errors.Enqueue("A:" + ex.GetType().Name + ":" + ex.Message);
            }
        })
        {
            IsBackground = true,
            Name = "KRACE_R10_B2_A",
        };

        var bDone = 0;
        var threadB = new Thread(() =>
        {
            try
            {
                // Offer path (mirrors KioskRuntime offer / RecordGuardDecided).
                _ = gate.TryOffer(cmdOldB, "PC-1");
                _ = gate.TryOffer(cmdNew, "PC-1");
                gate.RecordGuardDecided(
                    new KioskInternetAppliedReport
                    {
                        Epoch = eNew,
                        Version = 1,
                        On = false,
                        AppliedAtUtc = T0.AddMinutes(1),
                    },
                    cmdNew.Payload);
            }
            catch (Exception ex)
            {
                errors.Enqueue("B:" + ex.GetType().Name + ":" + ex.Message);
            }
            finally
            {
                Volatile.Write(ref bDone, 1);
            }
        })
        {
            IsBackground = true,
            Name = "KRACE_R10_B2_B",
        };

        threadA.Start();

        // Hang detection only — never the pass/fail verdict for the race.
        var hangDeadline = DateTime.UtcNow.AddSeconds(30);
        while (!parked.IsSet)
        {
            if (DateTime.UtcNow > hangDeadline)
            {
                release.Set();
                Assert.Fail("KRACE_R10_B2_HANG timeline=wait-parked");
            }

            Thread.Yield();
        }

        threadB.Start();

        while (Volatile.Read(ref bDone) == 0
               && (threadB.ThreadState & ThreadState.WaitSleepJoin) == 0)
        {
            if (DateTime.UtcNow > hangDeadline)
            {
                release.Set();
                Assert.Fail("KRACE_R10_B2_HANG timeline=wait-b-blocked-or-done");
            }

            Thread.Yield();
        }

        release.Set();
        if (!threadA.Join(TimeSpan.FromSeconds(30)))
        {
            Assert.Fail("KRACE_R10_B2_HANG timeline=join-A");
        }

        if (!threadB.Join(TimeSpan.FromSeconds(30)))
        {
            Assert.Fail("KRACE_R10_B2_HANG timeline=join-B");
        }

        Assert.True(errors.IsEmpty, "KRACE_R10_B2_THREAD_ERROR " + string.Join(" | ", errors));

        var seq = EpochSequences(gate);
        Assert.True(seq.ContainsKey(eOld), "KRACE_R10_B2_PRECONDITION_OLD_SEQ_MISSING");
        Assert.True(seq.ContainsKey(eNew), "KRACE_R10_B2_PRECONDITION_NEW_SEQ_MISSING");
        var seqOld = seq[eOld];
        var seqNew = seq[eNew];

        // Post-interleave: eOld v1 after eNew decided must be RejectSyntheticStale;
        // eNew v2 (newer version of the newer epoch) must be Accept.
        var staleAgain = gate.TryOffer(Cmd(eOld, 1, T0.AddHours(1)), "PC-1");
        var newerNext = gate.TryOffer(Cmd(eNew, 2, T0.AddMinutes(2)), "PC-1");

        Console.WriteLine(
            $"KRACE_R10_B2_BEFORE_ASSERT seqOld={seqOld} seqNew={seqNew} "
            + $"staleDecision={staleAgain.Decision} newerDecision={newerNext.Decision}");

        Assert.True(
            seqOld < seqNew,
            $"KRACE_R10_B2_OLD_EPOCH_RESEQUENCED seqOld={seqOld} seqNew={seqNew}");

        Assert.True(
            staleAgain.Decision == InternetOfferDecision.RejectSyntheticStale,
            $"KRACE_R10_B2_STALE_ACCEPTED decision={staleAgain.Decision}");

        Assert.True(
            newerNext.Decision == InternetOfferDecision.Accept,
            $"KRACE_R10_B2_NEW_EPOCH_REJECTED decision={newerNext.Decision}");
    }
}
