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
runm M1-success 'FullyQualifiedName~apply_failed_v5_not_masked' 'python3 -c "
from pathlib import Path
p=Path(\"src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs\")
t=p.read_text()
t=t.replace(
    \"&& current.Version > report.Version)\\n        {\\n            return true;\",
    \"&& current.Version > report.Version\\n            && string.IsNullOrEmpty(current.Error))\\n        {\\n            return true;\",
    1)
t=t.replace(
    \"return _internetOfferGate.HighestFinalGuardVersion(report.Epoch) > report.Version;\",
    \"return false;\",
    1)
p.write_text(t)
"'
runm M1-noprev 'FullyQualifiedName~stale_v2_after_v5_transport' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs\");p.write_text(p.read_text().replace(\"return _internetOfferGate.HighestFinalGuardVersion(report.Epoch) > report.Version;\",\"return false;\",1))"'
runm M-g 'FullyQualifiedName~invalid_issued_at' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Internet/InternetOfferMonotonicGate.cs\");p.write_text(p.read_text().replace(\"            return false;\",\"            return true;\",1))"'
runm M-h 'FullyQualifiedName~watermark_survives_heartbeat' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs\");p.write_text(p.read_text().replace(\"        _heartbeatSupervisor = RunHeartbeatSupervisorAsync(_heartbeatCts.Token);\",\"        _internetOfferGate.ResetForMutantTests();\\n        _heartbeatSupervisor = RunHeartbeatSupervisorAsync(_heartbeatCts.Token);\",1))"'
runm X7 'FullyQualifiedName~synchronously_at_offer' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Internet/InternetOfferMonotonicGate.cs\");p.write_text(p.read_text().replace(\"        if (sameEpochWatermark > 0 && payload.Version <= sameEpochWatermark)\",\"        if (false && sameEpochWatermark > 0 && payload.Version <= sameEpochWatermark)\",1))"'
runm X2 'FullyQualifiedName~dequeue_skips_stale' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs\");p.write_text(p.read_text().replace(\"                            PublishSyntheticStaleReport(skipReport);\",\"                            _ = skipReport;\",1))"'
runm N2 'FullyQualifiedName~offer_path_republishes_highest_final|apply_failed_v5_not_masked' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs\");p.write_text(p.read_text().replace(\"                PublishRepublishedGuardFinalReport(admission.FinalGuardReport);\",\"                _ = admission.FinalGuardReport;\",1))"'
runm X6 'FullyQualifiedName~purges_stale_from_queue_at_runtime' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs\");p.write_text(p.read_text().replace(\"                _internetOfferGate.PurgeStaleFromQueue(_internetApplyQueue);\",\"                _ = _internetApplyQueue;\",1))"'
runm N1 'FullyQualifiedName~gate_reoffer_v5_is_stale_when_v7|probe_p6_v5' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Internet/InternetOfferMonotonicGate.cs\");p.write_text(p.read_text().replace(\"&& payload.Version == HighestFinalGuardVersion(payload.Epoch)\",\"&& true\",1))"'
runm N3 'FullyQualifiedName~probe_p6' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Internet/InternetOfferMonotonicGate.cs\");p.write_text(p.read_text().replace(\"return SyntheticStale(payload);\",\"return new InternetOfferAdmissionResult { Decision = InternetOfferDecision.Accept };\",2))"'

restore
echo "mutant run complete; logs in $MDIR"
