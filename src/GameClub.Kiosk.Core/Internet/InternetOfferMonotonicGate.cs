using System.Collections.Generic;
using GameClub.Kiosk.Core.Guard;
using GameClub.Kiosk.Core.Protocol;

namespace GameClub.Kiosk.Core.Internet;

public enum InternetOfferDecision
{
    Accept,
    DuplicateFinalIgnored,
    RejectSyntheticStale,
}

public readonly struct InternetOfferAdmissionResult
{
    public InternetOfferDecision Decision { get; init; }

    public KioskInternetAppliedReport? SyntheticStaleReport { get; init; }
}

/// <summary>Monotonic internet command offer admission and watermark (k-race-monotonic-offer).</summary>
public sealed class InternetOfferMonotonicGate
{
    private readonly Dictionary<Guid, long> _watermarkByEpoch = new();
    private readonly Dictionary<Guid, InternetCommandPayload> _lastPayloadByEpoch = new();
    private Guid _currentEpoch;

    internal Action<InternetCommandPayload, string>? IssuedAtAuditHook { get; set; }

    internal long WatermarkForTests(Guid epoch)
        => _watermarkByEpoch.TryGetValue(epoch, out var w) ? w : 0;

    internal void ResetForMutantTests()
    {
        _watermarkByEpoch.Clear();
        _lastPayloadByEpoch.Clear();
        _currentEpoch = Guid.Empty;
    }

    public void RecordGuardDecided(KioskInternetAppliedReport report, InternetCommandPayload payload)
    {
        var epoch = report.Epoch;
        _currentEpoch = epoch;
        if (!_watermarkByEpoch.TryGetValue(epoch, out var prev) || report.Version > prev)
        {
            _watermarkByEpoch[epoch] = report.Version;
        }

        _lastPayloadByEpoch[epoch] = payload;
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

        var sameEpochWatermark = _watermarkByEpoch.TryGetValue(payload.Epoch, out var wm) ? wm : 0;
        if (sameEpochWatermark > 0 && payload.Version <= sameEpochWatermark)
        {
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

    public bool ShouldSkipDequeuedCommand(SignedInternetCommand command, string configuredStationId, out KioskInternetAppliedReport? syntheticStale)
    {
        syntheticStale = null;
        var result = TryOffer(command, configuredStationId);
        if (result.Decision == InternetOfferDecision.RejectSyntheticStale && result.SyntheticStaleReport is not null)
        {
            syntheticStale = result.SyntheticStaleReport;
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