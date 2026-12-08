#!/usr/bin/env bash
set -euo pipefail
export PATH="$HOME/.dotnet:$PATH"
cd /agent/repos/game-club-manager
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

runm M-a 'FullyQualifiedName~apply_failed_v5' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Internet/InternetOfferMonotonicGate.cs\");t=p.read_text();p.write_text(t.replace(\"        var epoch = report.Epoch;\",\"        if (!string.IsNullOrEmpty(report.Error)) { return; }\\n        var epoch = report.Epoch;\",1))"'
runm M-b 'FullyQualifiedName~guard_json_error' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Internet/InternetOfferMonotonicGate.cs\");t=p.read_text();p.write_text(t.replace(\"        var epoch = report.Epoch;\",\"        if (report.Error is not null) { return; }\\n        var epoch = report.Epoch;\",1))"'
runm M-c 'FullyQualifiedName~equal_version_at_watermark' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Internet/InternetOfferMonotonicGate.cs\");p.write_text(p.read_text().replace(\"payload.Version <= sameEpochWatermark\",\"payload.Version < sameEpochWatermark\"))"'
runm M-d 'FullyQualifiedName~purges_stale_from_queue' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Internet/InternetOfferMonotonicGate.cs\");t=p.read_text();i=t.find(\"    public void PurgeStaleFromQueue\");j=t.find(\"    private static bool IsIssuedAtUtcValid\",i);p.write_text(t[:i]+\"    public void PurgeStaleFromQueue(Queue<SignedInternetCommand> queue) { }\\n\\n\"+t[j:])"'
runm M-e 'FullyQualifiedName~dequeue_skips_stale' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs\");p.write_text(p.read_text().replace(\"                if (_internetOfferGate.ShouldSkipDequeuedCommand\",\"                if (false && _internetOfferGate.ShouldSkipDequeuedCommand\",1))"'
runm M-f 'FullyQualifiedName~success_v2_not_masked' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs\");p.write_text(p.read_text().replace(\"            if (ShouldSuppressSyntheticOverwriteLocked(report))\",\"            if (false && ShouldSuppressSyntheticOverwriteLocked(report))\",1))"'
runm M1-success 'FullyQualifiedName~apply_failed_v5_not_masked' 'python3 -c "
from pathlib import Path
p=Path(\"src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs\")
t=p.read_text()
t=t.replace(
    \"&& current.Version > report.Version)\\n        {\\n            return true;\",
    \"&& current.Version > report.Version\\n            && string.IsNullOrEmpty(current.Error))\\n        {\\n            return true;\",
    1)
t=t.replace(
    \"return _internetOfferGate.HighestFinalVersionForTests(report.Epoch) > report.Version;\",
    \"return false;\",
    1)
p.write_text(t)
"'
runm M-g 'FullyQualifiedName~invalid_issued_at' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Internet/InternetOfferMonotonicGate.cs\");p.write_text(p.read_text().replace(\"            return false;\",\"            return true;\",1))"'
runm M-h 'FullyQualifiedName~watermark_survives_heartbeat' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs\");p.write_text(p.read_text().replace(\"        _heartbeatSupervisor = RunHeartbeatSupervisorAsync(_heartbeatCts.Token);\",\"        _internetOfferGate.ResetForMutantTests();\\n        _heartbeatSupervisor = RunHeartbeatSupervisorAsync(_heartbeatCts.Token);\",1))"'
runm X7 'FullyQualifiedName~synchronously_at_offer' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs\");p.write_text(p.read_text().replace(\"if (!TestBypassOfferMonotonicGateForTests)\",\"if (false && !TestBypassOfferMonotonicGateForTests)\",1))"'
runm X2 'FullyQualifiedName~dequeue_skips_stale' 'python3 -c "from pathlib import Path;p=Path(\"src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs\");p.write_text(p.read_text().replace(\"                            PublishSyntheticStaleReport(skipReport);\",\"                            _ = skipReport;\",1))"'
restore
echo done