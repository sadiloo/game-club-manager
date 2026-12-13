using System.Collections.Concurrent;
using System.Reflection;
using System.Threading;
using GameClub.Kiosk.Core.Internet;
using GameClub.Kiosk.Core.Protocol;

namespace GameClub.Kiosk.Core.Tests;

/// <summary>
/// K-RACE r10 M-R10-b: RecordGuardDecided must take the same gate lock as TryOffer.
/// Parks on first register-miss inside RecordGuardDecided; offer thread must not
/// interleave an admission sequence ahead of the parked registration.
/// </summary>
public sealed class KraceR10RecordGuardRaceTests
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
    public void RecordGuardDecided_register_must_not_resequence_below_concurrent_offer()
    {
        Console.WriteLine("KRACE_R10_B2_RG_BODY_START");

        var gate = new InternetOfferMonotonicGate();
        var eRecord = Guid.Parse("bbbbbbbb-bbbb-cccc-dddd-000000000001");
        var eOffer = Guid.Parse("bbbbbbbb-bbbb-cccc-dddd-000000000002");
        var payloadRecord = Cmd(eRecord, 1, T0).Payload;
        var cmdOffer = Cmd(eOffer, 1, T0.AddMinutes(1));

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

            if (Interlocked.CompareExchange(ref parkTaken, 1, 0) != 0)
            {
                return;
            }

            Console.WriteLine("KRACE_R10_B2_RG_PARKED");
            parked.Set();
            release.Wait();
        };

        var threadA = new Thread(() =>
        {
            try
            {
                gate.RecordGuardDecided(
                    new KioskInternetAppliedReport
                    {
                        Epoch = eRecord,
                        Version = 1,
                        On = false,
                        AppliedAtUtc = T0,
                    },
                    payloadRecord);
            }
            catch (Exception ex)
            {
                errors.Enqueue("A:" + ex.GetType().Name + ":" + ex.Message);
            }
        })
        {
            IsBackground = true,
            Name = "KRACE_R10_B2_RG_A",
        };

        var bDone = 0;
        var threadB = new Thread(() =>
        {
            try
            {
                _ = gate.TryOffer(cmdOffer, "PC-1");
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
            Name = "KRACE_R10_B2_RG_B",
        };

        threadA.Start();
        var hangDeadline = DateTime.UtcNow.AddSeconds(30);
        while (!parked.IsSet)
        {
            if (DateTime.UtcNow > hangDeadline)
            {
                release.Set();
                Assert.Fail("KRACE_R10_B2_RG_HANG timeline=wait-parked");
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
                Assert.Fail("KRACE_R10_B2_RG_HANG timeline=wait-b");
            }

            Thread.Yield();
        }

        release.Set();
        if (!threadA.Join(TimeSpan.FromSeconds(30)))
        {
            Assert.Fail("KRACE_R10_B2_RG_HANG timeline=join-A");
        }

        if (!threadB.Join(TimeSpan.FromSeconds(30)))
        {
            Assert.Fail("KRACE_R10_B2_RG_HANG timeline=join-B");
        }

        Assert.True(errors.IsEmpty, "KRACE_R10_B2_RG_THREAD_ERROR " + string.Join(" | ", errors));

        var seq = EpochSequences(gate);
        Assert.True(seq.ContainsKey(eRecord), "KRACE_R10_B2_RG_PRECONDITION_RECORD_SEQ_MISSING");
        Assert.True(seq.ContainsKey(eOffer), "KRACE_R10_B2_RG_PRECONDITION_OFFER_SEQ_MISSING");
        var seqRecord = seq[eRecord];
        var seqOffer = seq[eOffer];
        Console.WriteLine($"KRACE_R10_B2_RG_BEFORE_ASSERT seqRecord={seqRecord} seqOffer={seqOffer}");

        Assert.True(
            seqRecord < seqOffer,
            $"KRACE_R10_B2_RG_RECORD_EPOCH_RESEQUENCED seqRecord={seqRecord} seqOffer={seqOffer}");
    }
}
