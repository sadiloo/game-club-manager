#!/usr/bin/env bash
# r7 RJ1–RJ14 (gate mutants.py paths adapted for NotifySyntheticStaleRejection).
set -euo pipefail
export PATH="$HOME/.dotnet:$PATH"
REPO_ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$REPO_ROOT"
MDIR=specs/002-k-race-monotonic-offer/mutant-logs/r7-rj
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
  scripts/agent/test.sh tests/GameClub.Kiosk.Core.Tests/GameClub.Kiosk.Core.Tests.csproj --filter "$filter" >"$MDIR/${name}-mutant.log" 2>&1 || true
  restore
  scripts/agent/test.sh tests/GameClub.Kiosk.Core.Tests/GameClub.Kiosk.Core.Tests.csproj --filter "$filter" >"$MDIR/${name}-good.log" 2>&1
  echo "$name done"
}

G='src/GameClub.Kiosk.Core/Internet/InternetOfferMonotonicGate.cs'
K='src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs'

runm RJ1 'FullyQualifiedName~gate_probe|monotonic_stale' "python3 -c \"from pathlib import Path;p=Path('$G');t=p.read_text();t=t.replace('        if (payloadSeq > 0 && payloadSeq < _highestEpochSequence)\\n        {\\n            return SyntheticStale(payload);','        if (payloadSeq > 0 && payloadSeq < _highestEpochSequence)\\n        {\\n            RegisterAdmittedEpoch(payload.Epoch);\\n            return SyntheticStale(payload);');p.write_text(t)\""
runm RJ2 'FullyQualifiedName~gate_probe|monotonic_stale' "python3 -c \"from pathlib import Path;p=Path('$G');t=p.read_text();i=t.find('            return SyntheticStale(payload);\\n        }\\n\\n        if (_currentEpoch');j=t.rfind('            return SyntheticStale(payload);',0,i);t=t[:j]+'            RegisterAdmittedEpoch(payload.Epoch);\\n            return SyntheticStale(payload);'+t[j+len('            return SyntheticStale(payload);'):];p.write_text(t)\""
runm RJ3 'FullyQualifiedName~Q4_dequeue|DequeueRejectedUnseen' "python3 -c \"from pathlib import Path;p=Path('$G');p.write_text(p.read_text().replace('                if (admission == \\\"rejected_stale\\\")\\n                {\\n                    return SyntheticStale(payload);','                if (admission == \\\"rejected_stale\\\")\\n                {\\n                    RegisterAdmittedEpoch(payload.Epoch);\\n                    return SyntheticStale(payload);'))\""
runm RJ4 'FullyQualifiedName~R5_G3|invalid_issued_at' "python3 -c \"from pathlib import Path;p=Path('$G');p.write_text(p.read_text().replace('            IssuedAtAuditHook?.Invoke(payload, \\\"invalid_issued_at\\\");\\n            return SyntheticStale(payload);','            IssuedAtAuditHook?.Invoke(payload, \\\"invalid_issued_at\\\");\\n            RegisterAdmittedEpoch(payload.Epoch);\\n            return SyntheticStale(payload);'))\""
runm RJ5 'FullyQualifiedName~probe_p3|cross_epoch' "python3 -c \"from pathlib import Path;p=Path('$G');p.write_text(p.read_text().replace('        var payloadSeq = SequenceOf(payload.Epoch);','        RegisterAdmittedEpoch(payload.Epoch);\\n        var payloadSeq = SequenceOf(payload.Epoch);'))\""
runm RJ6 'FullyQualifiedName~unseen|sequence' "python3 -c \"from pathlib import Path;p=Path('$G');p.write_text(p.read_text().replace('        if (payloadSeq > 0 && payloadSeq < _highestEpochSequence)','        if (payloadSeq < _highestEpochSequence)'))\""
runm RJ7 'FullyQualifiedName~RecordGuard' "python3 -c \"from pathlib import Path;p=Path('$G');p.write_text(p.read_text().replace('        var epoch = report.Epoch;\\n        RegisterAdmittedEpoch(epoch);','        var epoch = report.Epoch;'))\""
runm RJ8 'FullyQualifiedName~republish' "python3 -c \"from pathlib import Path;p=Path('$G');p.write_text(p.read_text().replace('                RegisterAdmittedEpoch(payload.Epoch);\\n                return new InternetOfferAdmissionResult\\n                {\\n                    Decision = InternetOfferDecision.RepublishGuardFinal,','                return new InternetOfferAdmissionResult\\n                {\\n                    Decision = InternetOfferDecision.RepublishGuardFinal,'))\""
runm RJ9 'FullyQualifiedName~cross_epoch' "python3 -c \"from pathlib import Path;p=Path('$G');p.write_text(p.read_text().replace('                RegisterAdmittedEpoch(payload.Epoch);\\n                return new InternetOfferAdmissionResult { Decision = InternetOfferDecision.Accept };\\n            }','                return new InternetOfferAdmissionResult { Decision = InternetOfferDecision.Accept };\\n            }'))\""
runm RJ10 'FullyQualifiedName~Accept' "python3 -c \"from pathlib import Path;p=Path('$G');p.write_text(p.read_text().replace('        RegisterAdmittedEpoch(payload.Epoch);\\n        return new InternetOfferAdmissionResult { Decision = InternetOfferDecision.Accept };\\n    }','        return new InternetOfferAdmissionResult { Decision = InternetOfferDecision.Accept };\\n    }'))\""
runm RJ11 'FullyQualifiedName~KraceMonotonicRejectionProbeTests|Q1_' "python3 -c \"from pathlib import Path;p=Path('$K');p.write_text(p.read_text().replace('        TestSyntheticStalePublishedForTests?.Invoke(report);','        TestSyntheticStalePublishedForTests?.Invoke(report);\\n        lock (_internetApplyGate) { _lastInternetReportGuardDecided = false; Volatile.Write(ref _lastInternetReport, report); }'))\""
runm RJ12 'FullyQualifiedName~stale_offer_rejected|invalid_issued_at_fail' "python3 -c \"from pathlib import Path;p=Path('$K');p.write_text(p.read_text().replace('                NotifySyntheticStaleRejection(admission.SyntheticStaleReport);\\n                return;','                return;'))\""
runm RJ13 'FullyQualifiedName~dequeue_skips_stale' "python3 -c \"from pathlib import Path;p=Path('$K');p.write_text(p.read_text().replace('                            NotifySyntheticStaleRejection(skipReport);','                            _ = skipReport;'))\""
runm RJ14 'FullyQualifiedName~KraceMonotonicRejectionProbeTests' "python3 -c \"from pathlib import Path;p=Path('$K');print('RJ14: HEAD already suppresses writes; no-op mutant')\""

restore
echo "RJ logs in $MDIR"
