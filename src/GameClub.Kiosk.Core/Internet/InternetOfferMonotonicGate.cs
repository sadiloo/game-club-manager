using System.Collections.Generic;
using GameClub.Kiosk.Core.Guard;
using GameClub.Kiosk.Core.Protocol;

namespace GameClub.Kiosk.Core.Internet;

public enum InternetOfferDecision
{
    Accept,
    DuplicateFinalIgnored,
    RejectSyntheticStale,
    RepublishGuardFinal,
}

public readonly struct InternetOfferAdmissionResult
{
    public InternetOfferDecision Decision { get; init; }

    public KioskInternetAppliedReport? SyntheticStaleReport { get; init; }

    public KioskInternetAppliedReport? FinalGuardReport { get; init; }
}

/// <summary>Monotonic internet command offer admission and watermark (k-race-monotonic-offer).</summary>
public sealed class InternetOfferMonotonicGate
{
    private readonly Dictionary<Guid, long> _watermarkByEpoch = new();
    private readonly Dictionary<Guid, InternetCommandPayload> _lastPayloadByEpoch = new();
    private readonly Dictionary<(Guid Epoch, long Version), KioskInternetAppliedReport> _finalGuardReports = new();
    private readonly Dictionary<Guid, long> _epochArrivalSequence = new();
    private Guid _currentEpoch;
    private long _nextEpochSequence;
    private long _highestEpochSequence;

    internal Action<InternetCommandPayload, string>? IssuedAtAuditHook { get; set; }

    internal long WatermarkForTests(Guid epoch)
        => _watermarkByEpoch.TryGetValue(epoch, out var w) ? w : 0;

    internal Guid CurrentDecidedEpoch => _currentEpoch;

    internal long HighestEpochSequenceForTests => _highestEpochSequence;

    internal bool TryGetFinalGuardReport(Guid epoch, long version, out KioskInternetAppliedReport report)
        => _finalGuardReports.TryGetValue((epoch, version), out report!);

    /// <summary>Order verdicts by kiosk arrival sequence for epoch, then version (never Guid bytes).</summary>
    public int CompareVerdict(Guid epoch1, long version1, Guid epoch2, long version2)
    {
        var seq1 = SequenceOf(epoch1);
        var seq2 = SequenceOf(epoch2);
        var epochOrder = seq1.CompareTo(seq2);
        return epochOrder != 0 ? epochOrder : version1.CompareTo(version2);
    }

    public long HighestFinalGuardVersion(Guid epoch)
    {
        long max = 0;
        foreach (var key in _finalGuardReports.Keys)
        {
            if (key.Epoch == epoch && key.Version > max)
            {
                max = key.Version;
            }
        }

        return max;
    }

    public void RecordGuardDecided(KioskInternetAppliedReport report, InternetCommandPayload payload)
    {
        var epoch = report.Epoch;
        EnsureEpochSeen(epoch);
        _currentEpoch = epoch;
        if (!_watermarkByEpoch.TryGetValue(epoch, out var prev) || report.Version > prev)
        {
            _watermarkByEpoch[epoch] = report.Version;
        }

        _lastPayloadByEpoch[epoch] = payload;
        _finalGuardReports[(epoch, report.Version)] = report;
    }

    public InternetOfferAdmissionResult TryOffer(
        SignedInternetCommand command,
        string configuredStationId)
    {
        var payload = command.Payload;
        if (!IsIssuedAtUtcValid(payload))
        {
            IssuedAtAuditHook?.Invoke(payload, "invalid_issued_at");
            return SyntheticStale(payload);
        }

        if (!string.Equals(payload.StationId, configuredStationId, StringComparison.Ordinal))
        {
            return new InternetOfferAdmissionResult { Decision = InternetOfferDecision.Accept };
        }

        EnsureEpochSeen(payload.Epoch);
        var payloadSeq = SequenceOf(payload.Epoch);
        if (_highestEpochSequence > 0
            && payloadSeq < _highestEpochSequence
            && _watermarkByEpoch.ContainsKey(payload.Epoch))
        {
            return SyntheticStale(payload);
        }

        var sameEpochWatermark = _watermarkByEpoch.TryGetValue(payload.Epoch, out var wm) ? wm : 0;
        if (sameEpochWatermark > 0 && payload.Version <= sameEpochWatermark)
        {
            if (_finalGuardReports.TryGetValue((payload.Epoch, payload.Version), out var final)
                && payload.Version == HighestFinalGuardVersion(payload.Epoch))
            {
                return new InternetOfferAdmissionResult
                {
                    Decision = InternetOfferDecision.RepublishGuardFinal,
                    FinalGuardReport = final,
                };
            }

            return SyntheticStale(payload);
        }

        if (_currentEpoch != Guid.Empty && payload.Epoch != _currentEpoch)
        {
            _lastPayloadByEpoch.TryGetValue(_currentEpoch, out var applied);
            var appliedVersion = _watermarkByEpoch.TryGetValue(_currentEpoch, out var av) ? av : 0;
            var admission = InternetCommandAdmission.TryRejectBeforeApply(
                payload,
                configuredStationId,
                _currentEpoch,
                appliedVersion,
                applied);
            if (admission is not null)
            {
                if (admission == "rejected_stale")
                {
                    return SyntheticStale(payload);
                }

                return new InternetOfferAdmissionResult { Decision = InternetOfferDecision.Accept };
            }
        }

        return new InternetOfferAdmissionResult { Decision = InternetOfferDecision.Accept };
    }

    public bool ShouldSkipDequeuedCommand(
        SignedInternetCommand command,
        string configuredStationId,
        out KioskInternetAppliedReport? publishReport,
        out bool publishAsGuardFinal)
    {
        publishReport = null;
        publishAsGuardFinal = false;
        var result = TryOffer(command, configuredStationId);
        if (result.Decision == InternetOfferDecision.RejectSyntheticStale && result.SyntheticStaleReport is not null)
        {
            publishReport = result.SyntheticStaleReport;
            return true;
        }

        if (result.Decision == InternetOfferDecision.RepublishGuardFinal && result.FinalGuardReport is not null)
        {
            publishReport = result.FinalGuardReport;
            publishAsGuardFinal = true;
            return true;
        }

        return false;
    }

    public void PurgeStaleFromQueue(Queue<SignedInternetCommand> queue)
    {
        if (queue.Count == 0)
        {
            return;
        }

        var kept = new Queue<SignedInternetCommand>(queue.Count);
        while (queue.Count > 0)
        {
            var item = queue.Dequeue();
            var epoch = item.Payload.Epoch;
            var wm = _watermarkByEpoch.TryGetValue(epoch, out var w) ? w : 0;
            if (item.Payload.Version > wm)
            {
                kept.Enqueue(item);
            }
        }

        while (kept.Count > 0)
        {
            queue.Enqueue(kept.Dequeue());
        }
    }

    private long EnsureEpochSeen(Guid epoch)
    {
        if (!_epochArrivalSequence.TryGetValue(epoch, out var seq))
        {
            seq = ++_nextEpochSequence;
            _epochArrivalSequence[epoch] = seq;
        }

        if (seq > _highestEpochSequence)
        {
            _highestEpochSequence = seq;
        }

        return seq;
    }

    private long SequenceOf(Guid epoch)
        => _epochArrivalSequence.TryGetValue(epoch, out var seq) ? seq : 0;

    private static bool IsIssuedAtUtcValid(InternetCommandPayload payload)
    {
        var issued = payload.IssuedAtUtc;
        if (issued == default)
        {
            return false;
        }

        return issued.Kind == DateTimeKind.Utc || issued.Kind == DateTimeKind.Unspecified;
    }

    private static InternetOfferAdmissionResult SyntheticStale(InternetCommandPayload payload)
        => new()
        {
            Decision = InternetOfferDecision.RejectSyntheticStale,
            SyntheticStaleReport = new KioskInternetAppliedReport
            {
                Epoch = payload.Epoch,
                Version = payload.Version,
                On = payload.On,
                AppliedAtUtc = DateTime.UtcNow,
                Error = "rejected_stale",
            },
        };
}