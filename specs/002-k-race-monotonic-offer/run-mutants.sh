#!/usr/bin/env bash
set -euo pipefail
export PATH="$HOME/.dotnet:$PATH"
REPO_ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$REPO_ROOT"
MDIR=specs/002-k-race-monotonic-offer/mutant-logs
mkdir -p "$MDIR"
cp src/GameClub.Kiosk.Core/Internet/InternetOfferMonotonicGate.cs /tmp/gate-good.cs
cp src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs /tmp/rt-good.cs
restore() {
  cp /tmp/gate-good.cs src/GameClub.Kiosk.Core/Internet/InternetOfferMonotonicGate.cs
  cp /tmp/rt-good.cs src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs
}
runm() {
  local name="$1" filter="$2"
  restore
  bash -c "$3"
  scripts/agent/test.sh tests/GameClub.Kiosk.Core.Tests/GameClub.Kiosk.Core.Tests.csproj --filter "$filter" >"$MDIR/${name}-red.log" 2>&1 || true
  restore
  scripts/agent/test.sh tests/GameClub.Kiosk.Core.Tests/GameClub.Kiosk.Core.Tests.csproj --filter "$filter" >"$MDIR/${name}-green.log" 2>&1
}

runm M-a 'FullyQualifiedName~apply_failed_v5_then_v3' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Internet/InternetOfferMonotonicGate.cs\");t=p.read_text();p.write_text(t.replace(\"        var epoch = report.Epoch;\",\"        if (!string.IsNullOrEmpty(report.Error)) { return; }\\n        var epoch = report.Epoch;\",1))"'
runm M-b 'FullyQualifiedName~guard_json_error' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Internet/InternetOfferMonotonicGate.cs\");t=p.read_text();p.write_text(t.replace(\"        var epoch = report.Epoch;\",\"        if (report.Error is not null) { return; }\\n        var epoch = report.Epoch;\",1))"'
runm M-c 'FullyQualifiedName~equal_version_at_watermark_republishes' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Internet/InternetOfferMonotonicGate.cs\");p.write_text(p.read_text().replace(\"payload.Version <= sameEpochWatermark\",\"payload.Version < sameEpochWatermark\"))"'
runm M-d 'FullyQualifiedName~purges_stale_from_queue' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Internet/InternetOfferMonotonicGate.cs\");t=p.read_text();i=t.find(\"    public void PurgeStaleFromQueue\");j=t.find(\"    private static bool IsIssuedAtUtcValid\",i);p.write_text(t[:i]+\"    public void PurgeStaleFromQueue(Queue<SignedInternetCommand> queue) { }\\n\\n\"+t[j:])"'
runm M-e 'FullyQualifiedName~dequeue_skips_stale' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs\");p.write_text(p.read_text().replace(\"                if (_internetOfferGate.ShouldSkipDequeuedCommand\",\"                if (false && _internetOfferGate.ShouldSkipDequeuedCommand\",1))"'
runm M-f 'FullyQualifiedName~stale_v1_after_v2_last_report' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs\");p.write_text(p.read_text().replace(\"            if (ShouldSuppressSyntheticOverwriteLocked(report))\",\"            if (false && ShouldSuppressSyntheticOverwriteLocked(report))\",1))"'
runm M1-success 'FullyQualifiedName~apply_failed_v5_not_masked|offer_path_republishes_highest_final' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs\");p.write_text(p.read_text().replace(\"            _lastInternetReportGuardDecided = true;\\n            Volatile.Write(ref _lastInternetReport, report);\",\"            _ = report;\",1))"'
runm M1-noprev 'FullyQualifiedName~stale_v2_after_v5_transport' 'python3 -c "from pathlib import Path;t=Path(\"src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs\").read_text();t=t.replace(\"report.Version) >= 0)\",\"report.Version) < 0)\");t=t.replace(\"return _internetOfferGate.HighestFinalGuardVersion(report.Epoch) > report.Version;\",\"return false;\");Path(\"src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs\").write_text(t)"'
runm M-g 'FullyQualifiedName~invalid_issued_at_fail_closed' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Internet/InternetOfferMonotonicGate.cs\");p.write_text(p.read_text().replace(\"            return false;\",\"            return true;\",1))"'
runm M-h 'FullyQualifiedName~watermark_survives_heartbeat' 'python3 -c "
from pathlib import Path
g=Path(\"src/GameClub.Kiosk.Core/Internet/InternetOfferMonotonicGate.cs\")
t=g.read_text()
inject=\"    internal void __MutantResetState() { _watermarkByEpoch.Clear(); _finalGuardReports.Clear(); _lastPayloadByEpoch.Clear(); _currentEpoch = Guid.Empty; }\\n\"
t=t.replace(\"    internal Guid CurrentDecidedEpoch\", inject + \"    internal Guid CurrentDecidedEpoch\", 1)
g.write_text(t)
r=Path(\"src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs\")
r.write_text(r.read_text().replace(\"        _heartbeatSupervisor = RunHeartbeatSupervisorAsync(_heartbeatCts.Token);\",\"        _internetOfferGate.__MutantResetState();\\n        _heartbeatSupervisor = RunHeartbeatSupervisorAsync(_heartbeatCts.Token);\",1))
"'
runm X7 'FullyQualifiedName~synchronously_at_offer' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Internet/InternetOfferMonotonicGate.cs\");p.write_text(p.read_text().replace(\"        if (sameEpochWatermark > 0 && payload.Version <= sameEpochWatermark)\",\"        if (false && sameEpochWatermark > 0 && payload.Version <= sameEpochWatermark)\",1))"'
runm X2 'FullyQualifiedName~dequeue_skips_stale' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs\");p.write_text(p.read_text().replace(\"                            PublishSyntheticStaleReport(skipReport);\",\"                            _ = skipReport;\",1))"'
runm X6 'FullyQualifiedName~purges_stale_from_queue_at_runtime' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs\");p.write_text(p.read_text().replace(\"                _internetOfferGate.PurgeStaleFromQueue(_internetApplyQueue);\",\"                _ = _internetApplyQueue;\",1))"'
runm N1 'FullyQualifiedName~gate_reoffer_v5_is_stale_when_v7|probe_p6_v5' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Internet/InternetOfferMonotonicGate.cs\");p.write_text(p.read_text().replace(\"&& payload.Version == HighestFinalGuardVersion(payload.Epoch)\",\"&& true\",1))"'
runm N2 'FullyQualifiedName~offer_path_republishes_highest_final|apply_failed_v5_not_masked' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs\");p.write_text(p.read_text().replace(\"                PublishRepublishedGuardFinalReport(admission.FinalGuardReport);\",\"                _ = admission.FinalGuardReport;\",1))"'
runm N3 'FullyQualifiedName~dequeue_highest_final_republishes_without_synthetic' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs\");p.write_text(p.read_text().replace(\"                            PublishRepublishedGuardFinalReport(skipReport);\",\"                            PublishSyntheticStaleReport(skipReport);\",1))"'
runm X5 'FullyQualifiedName~gate_cross_epoch_old_epoch_at_watermark' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Internet/InternetOfferMonotonicGate.cs\");p.write_text(p.read_text().replace(\"            && _watermarkByEpoch.ContainsKey(payload.Epoch))\",\"            && false && _watermarkByEpoch.ContainsKey(payload.Epoch))\",1))"'
runm Y1 'FullyQualifiedName~gate_reoffer_v5_is_stale_when_v7' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Internet/InternetOfferMonotonicGate.cs\");p.write_text(p.read_text().replace(\"&& payload.Version == HighestFinalGuardVersion(payload.Epoch)\",\"&& payload.Version <= HighestFinalGuardVersion(payload.Epoch)\",1))"'
runm Y2 'FullyQualifiedName~gate_cross_epoch_old_epoch_at_watermark|cross_epoch_dequeue_old_epoch_v5_apply_failed' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Internet/InternetOfferMonotonicGate.cs\");p.write_text(p.read_text().replace(\"            && _watermarkByEpoch.ContainsKey(payload.Epoch))\",\"            && false && _watermarkByEpoch.ContainsKey(payload.Epoch))\",1))"'
runm Y3 'FullyQualifiedName~gate_equal_version_at_watermark_republishes' 'python3 -c "from pathlib import Path; p=Path(\"src/GameClub.Kiosk.Core/Internet/InternetOfferMonotonicGate.cs\"); t=p.read_text(); t=t.replace(\"        return max;\",\"        return 0;\",1); p.write_text(t)"'
runm Y4 'FullyQualifiedName~cross_epoch_delayed_old_epoch_v5_apply_failed|cross_epoch_dequeue_old_epoch_v5_apply_failed' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs\");p.write_text(p.read_text().replace(\"            return true;\\n        }\\n\\n        var current = _lastInternetReport;\",\"            return false;\\n        }\\n\\n        var current = _lastInternetReport;\",1))"'
runm Y5 'FullyQualifiedName~gate_reoffer_v5_is_stale_when_v7' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Internet/InternetOfferMonotonicGate.cs\");p.write_text(p.read_text().replace(\"&& payload.Version == HighestFinalGuardVersion(payload.Epoch)\",\"&& _finalGuardReports.ContainsKey((payload.Epoch, payload.Version))\",1))"'
runm Y6 'FullyQualifiedName~gate_reoffer_v5_is_stale_when_v7|gate_lower_version_at_watermark' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Internet/InternetOfferMonotonicGate.cs\");t=p.read_text();t=t.replace(\"            return SyntheticStale(payload);\\n        }\\n\\n        if (_currentEpoch != Guid.Empty && payload.Epoch != _currentEpoch)\",\"            return new InternetOfferAdmissionResult { Decision = InternetOfferDecision.Accept };\\n        }\\n\\n        if (_currentEpoch != Guid.Empty && payload.Epoch != _currentEpoch)\",1);p.write_text(t)"'
runm Y7 'FullyQualifiedName~rejected_reoffer_invalid_issued_at_does_not_overwrite' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs\");t=p.read_text();t=t.replace(\"        var current = _lastInternetReport;\\n        if (current is not null\\n            && InternetVerdictOrder.Compare(\",\"        var current = _lastInternetReport;\\n        if (current is not null\\n            && false && InternetVerdictOrder.Compare(\",1);p.write_text(t)"'
runm Y8 'FullyQualifiedName~equal_version_at_watermark_republishes' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Internet/InternetOfferMonotonicGate.cs\");p.write_text(p.read_text().replace(\"== HighestFinalGuardVersion(payload.Epoch)\",\"== HighestFinalGuardVersion(payload.Epoch) - 1\",1))"'

restore
echo "mutant run complete; logs in $MDIR"
