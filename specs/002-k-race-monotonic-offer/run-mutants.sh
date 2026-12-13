#!/usr/bin/env bash
# Reproduces mutants.md against the full GameClub.Kiosk.Core.Tests suite (Release net10.0).
# Exact-once anchors; no || true; trap restore EXIT; one test process at a time.
set -euo pipefail
export PATH="${HOME}/.dotnet:${PATH}"

REPO_ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$REPO_ROOT"
MDIR="specs/002-k-race-monotonic-offer/mutant-logs"
mkdir -p "$MDIR"

G_SRC="src/GameClub.Kiosk.Core/Internet/InternetOfferMonotonicGate.cs"
K_SRC="src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs"
CS_SRC="src/GameClub.Kiosk.Core/GameClub.Kiosk.Core.csproj"
G_BAK="$(mktemp)"
K_BAK="$(mktemp)"
CS_BAK="$(mktemp)"
cp "$G_SRC" "$G_BAK"
cp "$K_SRC" "$K_BAK"
cp "$CS_SRC" "$CS_BAK"

restore() {
  cp "$G_BAK" "$G_SRC"
  cp "$K_BAK" "$K_SRC"
  cp "$CS_BAK" "$CS_SRC"
}
trap restore EXIT

SUMMARY="$MDIR/r10-summary.txt"
: >"$SUMMARY"
FAILS=0

python3 - "$REPO_ROOT" "$MDIR" "$SUMMARY" <<'PY'
import os, re, subprocess, sys, pathlib, time
from collections import OrderedDict

repo, mdir, summary_path = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2]), pathlib.Path(sys.argv[3])
G = repo / "src/GameClub.Kiosk.Core/Internet/InternetOfferMonotonicGate.cs"
K = repo / "src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs"
CS = repo / "src/GameClub.Kiosk.Core/GameClub.Kiosk.Core.csproj"
env = dict(os.environ)
env["PATH"] = os.path.expanduser("~/.dotnet") + ":" + env.get("PATH", "")

def read(p): return p.read_text()
def write(p, t): p.write_text(t)

def replace_exact(p, old, new, *, count=1):
    t = read(p)
    n = t.count(old)
    if n != 1:
        raise AssertionError(f"anchor count={n} expected=1 in {p.name}: {old[:80]!r}")
    write(p, t.replace(old, new, count))
    t2 = read(p)
    if t2 == t:
        raise AssertionError(f"mutant did not change tree: {p.name}")
    if old in t2 and count == 1:
        # ok if old still appears elsewhere; for count=1 we replaced one
        pass

def replace_all(p, old, new):
    t = read(p)
    n = t.count(old)
    if n < 1:
        raise AssertionError(f"anchor missing in {p.name}: {old[:80]!r}")
    write(p, t.replace(old, new))
    if read(p) == t:
        raise AssertionError(f"mutant did not change tree: {p.name}")

def assert_absent(needle, *paths):
    for p in paths:
        if needle in read(p):
            raise AssertionError(f"REMOVED mutant target still present in {p}: {needle[:60]!r}")

def restore_sources():
    # shell trap also restores; this is for between mutants
    pass

NOTIFY = "        TestSyntheticStalePublishedForTests?.Invoke(report);\n    }"
WRITE_LAST = (
    "        TestSyntheticStalePublishedForTests?.Invoke(report);\n"
    "        lock (_internetApplyGate) { _lastInternetReportGuardDecided = false; "
    "Volatile.Write(ref _lastInternetReport, report); }\n    }"
)

def inject_mut_reason_helpers():
    replace_exact(
        G,
        "    internal bool TryGetFinalGuardReport",
        "    [ThreadStatic] internal static int MutReason;\n    internal bool TryGetFinalGuardReport",
    )
    replace_exact(
        G,
        "        var payload = command.Payload;\n"
        "        // IssuedAt validity uses only the payload; invoke audit hook outside the gate lock.\n"
        "        if (!IsIssuedAtUtcValid(payload))",
        "        var payload = command.Payload;\n"
        "        // IssuedAt validity uses only the payload; invoke audit hook outside the gate lock.\n"
        "        MutReason = 0;\n"
        "        if (!IsIssuedAtUtcValid(payload))",
    )

def md_purge_empty():
    t = read(G)
    i = t.find("    public void PurgeStaleFromQueue")
    j = t.find("    private long HighestFinalGuardVersionUnlocked", i)
    if i < 0 or j <= i:
        raise AssertionError("PurgeStaleFromQueue block not found")
    write(G, t[:i] + "    public void PurgeStaleFromQueue(Queue<SignedInternetCommand> queue) { }\n\n" + t[j:])
    if read(G) == t:
        raise AssertionError("M-d did not change tree")

def mh_reset():
    replace_exact(
        G,
        "    internal bool TryGetFinalGuardReport",
        "    internal void GateMutReset() { _watermarkByEpoch.Clear(); _lastPayloadByEpoch.Clear(); "
        "_finalGuardReports.Clear(); _currentEpoch = Guid.Empty; _epochArrivalSequence.Clear(); "
        "_nextEpochSequence = 0; _highestEpochSequence = 0; }\n    internal bool TryGetFinalGuardReport",
    )
    replace_exact(
        K,
        "        _heartbeatSupervisor = RunHeartbeatSupervisorAsync(_heartbeatCts.Token);",
        "        _internetOfferGate.GateMutReset();\n"
        "        _heartbeatSupervisor = RunHeartbeatSupervisorAsync(_heartbeatCts.Token);",
    )

# status: KILLED | EQUIVALENT | REMOVED
# apply: callable or None for REMOVED (absent check via absent_needles)
Mutants = OrderedDict()

def add(mid, status, apply=None, absent=None):
    Mutants[mid] = {"status": status, "apply": apply, "absent": absent or []}

# --- REMOVED targets (R3 / CompareVerdict / old suppress) ---
add("Z3-order-ignores-epoch", "REMOVED", absent=["var epochOrder = seq1.CompareTo(seq2)"])
add("Z4-order-epoch-reversed", "REMOVED", absent=["var epochOrder = seq1.CompareTo(seq2)"])
add("Z5-guid-order", "REMOVED", absent=["CompareVerdict", "var epochOrder = seq1.CompareTo(seq2)"])
add("RJ9-cross-accept-no-register", "REMOVED", absent=[
    "RegisterAdmittedEpoch(payload.Epoch);\n                return new InternetOfferAdmissionResult { Decision = InternetOfferDecision.Accept };\n            }"
])
add("DuplicateFinalIgnored", "REMOVED", absent=["DuplicateFinalIgnored"])
add("CompareVerdict", "REMOVED", absent=["CompareVerdict"])
add("prior-dedupe-offer", "REMOVED", absent=["var prior = Volatile.Read(ref _lastInternetReport)"])
add("RJ11-publish-reject-unconditional", "REMOVED", absent=["ShouldSuppressSyntheticOverwriteLocked"])
add("RJ12-offer-reject-no-publish", "REMOVED", absent=["PublishSyntheticStaleReport"])
add("RJ13-dequeue-reject-no-publish", "REMOVED", absent=["PublishSyntheticStaleReport"])
add("RJ14-suppress-always", "REMOVED", absent=["ShouldSuppressSyntheticOverwriteLocked"])
add("M-f-suppress-off", "REMOVED", absent=["ShouldSuppressSyntheticOverwriteLocked"])
add("M1-noprev-suppress", "REMOVED", absent=["HighestFinalGuardVersion(report.Epoch) > report.Version"])
add("M1-success-suppress", "REMOVED", absent=["ShouldSuppressSyntheticOverwriteLocked"])

# --- behavioural / live mutants ---
add("M-a", "KILLED", lambda: replace_exact(
    G, "            var epoch = report.Epoch;",
    "            if (!string.IsNullOrEmpty(report.Error)) { return; }\n            var epoch = report.Epoch;"))
add("M-b", "KILLED", lambda: replace_exact(
    G, "            var epoch = report.Epoch;",
    "            if (report.Error is not null) { return; }\n            var epoch = report.Epoch;"))
add("M-c", "KILLED", lambda: replace_all(G, "payload.Version <= sameEpochWatermark", "payload.Version < sameEpochWatermark"))
add("M-d", "KILLED", md_purge_empty)
add("M-e", "KILLED", lambda: replace_exact(
    K,
    "                if (_internetOfferGate.ShouldSkipDequeuedCommand(\n"
    "                        command!,\n"
    "                        StationId,\n"
    "                        out var skipReport,\n"
    "                        out var skipAsFinal))",
    "                if (false && _internetOfferGate.ShouldSkipDequeuedCommand(\n"
    "                        command!,\n"
    "                        StationId,\n"
    "                        out var skipReport,\n"
    "                        out var skipAsFinal))"))
add("M-g", "KILLED", lambda: replace_exact(G, "            return false;", "            return true;"))
add("M-h", "KILLED", mh_reset)
add("X2", "KILLED", lambda: replace_exact(
    K, "                            NotifySyntheticStaleRejection(skipReport);", "                            _ = skipReport;"))
add("X4-audit-hook-removed", "KILLED", lambda: replace_exact(
    G, '            IssuedAtAuditHook?.Invoke(payload, "invalid_issued_at");\n', ""))
add("X5-cross-epoch-removed", "KILLED", lambda: replace_exact(
    G,
    "            if (_currentEpoch != Guid.Empty && payload.Epoch != _currentEpoch)",
    "            if (_currentEpoch != Guid.Empty && payload.Epoch != _currentEpoch && configuredStationId.Length < 0)"))
add("X6-runtime-purge-call-removed", "KILLED", lambda: replace_exact(
    K, "                _internetOfferGate.PurgeStaleFromQueue(_internetApplyQueue);\n", ""))
add("X7", "KILLED", lambda: replace_exact(
    K,
    "            var admission = _internetOfferGate.TryOffer(command, StationId);",
    "            var admission = new InternetOfferAdmissionResult { Decision = InternetOfferDecision.Accept };"))
add("N1-finals-not-recorded", "KILLED", lambda: replace_exact(
    G, "            _finalGuardReports[(epoch, report.Version)] = report;\n", ""))
add("N2-republish-offer-off", "KILLED", lambda: replace_exact(
    K,
    "            if (admission.Decision == InternetOfferDecision.RepublishGuardFinal\n"
    "                && admission.FinalGuardReport is not null)",
    "            if (admission.Decision == InternetOfferDecision.RepublishGuardFinal\n"
    "                && admission.FinalGuardReport is not null\n"
    "                && StationId.Length < 0)"))
add("N3-dequeue-final-as-stale", "KILLED", lambda: replace_exact(
    K, "                        if (skipAsFinal)\n                        {",
    "                        if (skipAsFinal && StationId.Length < 0)\n                        {"))
add("Y1-republish-any-final", "KILLED", lambda: replace_exact(
    G,
    "                && payload.Version == HighestFinalGuardVersionUnlocked(payload.Epoch))",
    "                && payload.Version <= HighestFinalGuardVersionUnlocked(payload.Epoch))"))
add("Y2-highest-ignores-epoch", "KILLED", lambda: replace_exact(
    G, "            if (key.Epoch == epoch && key.Version > max)", "            if (key.Version > max)"))
add("GY2", "KILLED", lambda: replace_exact(
    G, "            if (key.Epoch == epoch && key.Version > max)", "            if (key.Version > max)"))
add("Y3-highest-always-zero", "KILLED", lambda: replace_exact(
    G, "            if (key.Epoch == epoch && key.Version > max)",
    "            if (key.Epoch == epoch && key.Version < max)"))
add("Y4-repub-no-newer-check", "EQUIVALENT", lambda: replace_exact(
    K,
    # CompareVerdict republish guard was removed; Y4 now targets the equal-version guard-decided early return.
    "            if (current is not null\n"
    "                && _lastInternetReportGuardDecided\n"
    "                && current.Epoch == report.Epoch\n"
    "                && current.Version == report.Version)\n"
    "            {\n"
    "                return;",
    "            if (current is not null\n"
    "                && _lastInternetReportGuardDecided\n"
    "                && current.Epoch == report.Epoch\n"
    "                && current.Version == report.Version\n"
    "                && false)\n"
    "            {\n"
    "                return;"))
add("Y5-highest-is-first-match", "KILLED", lambda: replace_exact(
    G, "                max = key.Version;\n", "                max = key.Version;\n                break;\n"))
add("Y6-highest-eq-watermark", "EQUIVALENT", lambda: replace_exact(
    G,
    "                && payload.Version == HighestFinalGuardVersionUnlocked(payload.Epoch))",
    "                && payload.Version == sameEpochWatermark)"))
add("Y8-republish-highest-minus", "KILLED", lambda: replace_exact(
    G,
    "                && payload.Version == HighestFinalGuardVersionUnlocked(payload.Epoch))",
    "                && payload.Version >= HighestFinalGuardVersionUnlocked(payload.Epoch) - 1)"))
add("Z5-inverse-readd-containskey", "KILLED", lambda: replace_exact(
    G,
    "            if (payloadSeq > 0 && payloadSeq < _highestEpochSequence)",
    "            if (payloadSeq > 0 && payloadSeq < _highestEpochSequence && _watermarkByEpoch.ContainsKey(payload.Epoch))"))
add("Z8b-gate-seq-check-off-current", "KILLED", lambda: replace_exact(
    G,
    "            if (payloadSeq > 0 && payloadSeq < _highestEpochSequence)",
    "            if ((payloadSeq > 0 && payloadSeq < _highestEpochSequence) == false)"))

add("RJ1-register-on-lower-seq-reject", "EQUIVALENT", lambda: replace_exact(
    G,
    "            if (payloadSeq > 0 && payloadSeq < _highestEpochSequence)\n"
    "            {\n"
    "                return SyntheticStale(payload);",
    "            if (payloadSeq > 0 && payloadSeq < _highestEpochSequence)\n"
    "            {\n"
    "                RegisterAdmittedEpoch(payload.Epoch);\n"
    "                return SyntheticStale(payload);"))
add("RJ2-register-on-watermark-reject", "EQUIVALENT", lambda: replace_exact(
    G,
    "                return SyntheticStale(payload);\n            }\n\n"
    "            if (_currentEpoch != Guid.Empty && payload.Epoch != _currentEpoch)",
    "                RegisterAdmittedEpoch(payload.Epoch);\n"
    "                return SyntheticStale(payload);\n            }\n\n"
    "            if (_currentEpoch != Guid.Empty && payload.Epoch != _currentEpoch)"))
add("RJ3-register-on-cross-epoch-reject", "KILLED", lambda: replace_exact(
    G,
    '                if (admission == "rejected_stale")\n                {\n                    return SyntheticStale(payload);',
    '                if (admission == "rejected_stale")\n                {\n                    RegisterAdmittedEpoch(payload.Epoch);\n                    return SyntheticStale(payload);'))
add("RJ4-register-on-invalid-issuedat", "KILLED", lambda: replace_exact(
    G,
    '            IssuedAtAuditHook?.Invoke(payload, "invalid_issued_at");\n            return SyntheticStale(payload);',
    '            IssuedAtAuditHook?.Invoke(payload, "invalid_issued_at");\n            RegisterAdmittedEpoch(payload.Epoch);\n            return SyntheticStale(payload);'))
add("RJ5-register-before-checks", "KILLED", lambda: replace_exact(
    G,
    "            var payloadSeq = SequenceOf(payload.Epoch);",
    "            RegisterAdmittedEpoch(payload.Epoch);\n            var payloadSeq = SequenceOf(payload.Epoch);"))
add("RJ6-unseen-rejected", "KILLED", lambda: replace_exact(
    G,
    "            if (payloadSeq > 0 && payloadSeq < _highestEpochSequence)",
    "            if (payloadSeq < _highestEpochSequence)"))
add("RJ7-recordguard-no-register", "KILLED", lambda: replace_exact(
    G,
    "            var epoch = report.Epoch;\n            RegisterAdmittedEpoch(epoch);",
    "            var epoch = report.Epoch;"))
add("RJ8-republish-no-register", "EQUIVALENT", lambda: replace_exact(
    G,
    "                    RegisterAdmittedEpoch(payload.Epoch);\n"
    "                    return new InternetOfferAdmissionResult\n"
    "                    {\n"
    "                        Decision = InternetOfferDecision.RepublishGuardFinal,",
    "                    return new InternetOfferAdmissionResult\n"
    "                    {\n"
    "                        Decision = InternetOfferDecision.RepublishGuardFinal,"))
add("RJ10-final-accept-no-register", "KILLED", lambda: replace_exact(
    G,
    "            RegisterAdmittedEpoch(payload.Epoch);\n"
    "            return new InternetOfferAdmissionResult { Decision = InternetOfferDecision.Accept };\n"
    "        }",
    "            return new InternetOfferAdmissionResult { Decision = InternetOfferDecision.Accept };\n"
    "        }"))

add("W1-notify-writes-last", "KILLED", lambda: replace_exact(K, NOTIFY, WRITE_LAST))
add("W2-offer-reject-writes", "KILLED", lambda: replace_exact(
    K,
    "                NotifySyntheticStaleRejection(admission.SyntheticStaleReport);",
    "                NotifySyntheticStaleRejection(admission.SyntheticStaleReport);\n"
    "                { var report = admission.SyntheticStaleReport; lock (_internetApplyGate) "
    "{ _lastInternetReportGuardDecided = false; Volatile.Write(ref _lastInternetReport, report); } }"))
add("W3-dequeue-reject-writes", "KILLED", lambda: replace_exact(
    K,
    "                            NotifySyntheticStaleRejection(skipReport);",
    "                            NotifySyntheticStaleRejection(skipReport);\n"
    "                            { var report = skipReport; lock (_internetApplyGate) "
    "{ _lastInternetReportGuardDecided = false; Volatile.Write(ref _lastInternetReport, report); } }"))
add("W4-write-if-last-null", "KILLED", lambda: replace_exact(
    K, NOTIFY,
    "        TestSyntheticStalePublishedForTests?.Invoke(report);\n"
    "        if (_lastInternetReport is null) { lock (_internetApplyGate) "
    "{ _lastInternetReportGuardDecided = false; Volatile.Write(ref _lastInternetReport, report); } }\n    }"))
add("W5-write-if-same-epoch-newer-version", "KILLED", lambda: replace_exact(
    K, NOTIFY,
    "        TestSyntheticStalePublishedForTests?.Invoke(report);\n"
    "        var cur = _lastInternetReport; if (cur is not null && cur.Epoch == report.Epoch && report.Version > cur.Version) "
    "{ lock (_internetApplyGate) { _lastInternetReportGuardDecided = false; Volatile.Write(ref _lastInternetReport, report); } }\n    }"))
add("W6-write-if-other-epoch", "KILLED", lambda: replace_exact(
    K, NOTIFY,
    "        TestSyntheticStalePublishedForTests?.Invoke(report);\n"
    "        var cur = _lastInternetReport; if (cur is not null && cur.Epoch != report.Epoch) "
    "{ lock (_internetApplyGate) { _lastInternetReportGuardDecided = false; Volatile.Write(ref _lastInternetReport, report); } }\n    }"))
add("W7-write-if-last-not-guard-decided", "KILLED", lambda: replace_exact(
    K, NOTIFY,
    "        TestSyntheticStalePublishedForTests?.Invoke(report);\n"
    "        if (_lastInternetReport is not null && !_lastInternetReportGuardDecided) "
    "{ lock (_internetApplyGate) { _lastInternetReportGuardDecided = false; Volatile.Write(ref _lastInternetReport, report); } }\n    }"))
add("W8-write-if-same-epoch-older-version", "KILLED", lambda: replace_exact(
    K, NOTIFY,
    "        TestSyntheticStalePublishedForTests?.Invoke(report);\n"
    "        var cur = _lastInternetReport; if (cur is not null && cur.Epoch == report.Epoch && report.Version < cur.Version) "
    "{ lock (_internetApplyGate) { _lastInternetReportGuardDecided = false; Volatile.Write(ref _lastInternetReport, report); } }\n    }"))
add("RJ11m-publish-reject-unconditional", "KILLED", lambda: replace_exact(K, NOTIFY, WRITE_LAST))
add("RJ12m-offer-reject-no-notify", "KILLED", lambda: replace_exact(
    K, "                NotifySyntheticStaleRejection(admission.SyntheticStaleReport);\n", ""))
add("RJ13m-dequeue-reject-no-notify", "KILLED", lambda: replace_exact(
    K, "                            NotifySyntheticStaleRejection(skipReport);\n", "                            _ = skipReport;\n"))
add("N4m-repub-not-guard-decided", "EQUIVALENT", lambda: replace_exact(
    K,
    "            _lastInternetReportGuardDecided = true;\n            Volatile.Write(ref _lastInternetReport, report);",
    "            _lastInternetReportGuardDecided = false;\n            Volatile.Write(ref _lastInternetReport, report);"))

def wr(reason_code, gate_old, gate_new):
    def apply():
        inject_mut_reason_helpers()
        replace_exact(G, gate_old, gate_new)
        replace_exact(
            K, NOTIFY,
            "        TestSyntheticStalePublishedForTests?.Invoke(report);\n"
            f"        if (InternetOfferMonotonicGate.MutReason == {reason_code}) "
            "{ lock (_internetApplyGate) { _lastInternetReportGuardDecided = false; "
            "Volatile.Write(ref _lastInternetReport, report); } }\n    }")
    return apply

add("WR-invalid-reason-write", "KILLED", wr(
    1,
    '            IssuedAtAuditHook?.Invoke(payload, "invalid_issued_at");\n            return SyntheticStale(payload);',
    '            IssuedAtAuditHook?.Invoke(payload, "invalid_issued_at");\n            MutReason = 1; return SyntheticStale(payload);'))
add("WR-lowerseq-reason-write", "KILLED", wr(
    2,
    "            if (payloadSeq > 0 && payloadSeq < _highestEpochSequence)\n"
    "            {\n"
    "                return SyntheticStale(payload);",
    "            if (payloadSeq > 0 && payloadSeq < _highestEpochSequence)\n"
    "            {\n"
    "                MutReason = 2; return SyntheticStale(payload);"))
add("WR-watermark-reason-write", "KILLED", wr(
    3,
    "                return SyntheticStale(payload);\n            }\n\n"
    "            if (_currentEpoch != Guid.Empty && payload.Epoch != _currentEpoch)",
    "                MutReason = 3; return SyntheticStale(payload);\n            }\n\n"
    "            if (_currentEpoch != Guid.Empty && payload.Epoch != _currentEpoch)"))
add("WR-crossepoch-reason-write", "KILLED", wr(
    4,
    '                if (admission == "rejected_stale")\n                {\n                    return SyntheticStale(payload);',
    '                if (admission == "rejected_stale")\n                {\n                    MutReason = 4; return SyntheticStale(payload);'))

def wrd():
    inject_mut_reason_helpers()
    replace_exact(
        G,
        '                if (admission == "rejected_stale")\n                {\n                    return SyntheticStale(payload);',
        '                if (admission == "rejected_stale")\n                {\n                    MutReason = 4; return SyntheticStale(payload);')
    replace_exact(
        K,
        "                            NotifySyntheticStaleRejection(skipReport);",
        "                            NotifySyntheticStaleRejection(skipReport);\n"
        "                            if (InternetOfferMonotonicGate.MutReason == 4) { var report = skipReport; "
        "lock (_internetApplyGate) { _lastInternetReportGuardDecided = false; Volatile.Write(ref _lastInternetReport, report); } }")
add("WRD-crossepoch-dequeue-only-write", "KILLED", wrd)

# behavioural stand-ins for removed suppress mutants (same write-on-reject)
add("Z2", "KILLED", lambda: replace_exact(K, NOTIFY, WRITE_LAST))
add("GY7", "KILLED", lambda: replace_exact(K, NOTIFY, WRITE_LAST))
add("GM1-noprev", "KILLED", lambda: replace_exact(K, NOTIFY, WRITE_LAST))
add("GM1-noprev-observable", "KILLED", lambda: replace_exact(K, NOTIFY, WRITE_LAST))

# R2 / M-R10-a: unlock TryOffer (gate self-lock)
add("R2-lock-removed", "KILLED", lambda: replace_exact(
    G,
    "        lock (_sync)\n        {\n            if (!string.Equals(payload.StationId, configuredStationId, StringComparison.Ordinal))",
    "        {\n            if (!string.Equals(payload.StationId, configuredStationId, StringComparison.Ordinal))"))

# M-R10-b: unlock RecordGuardDecided
add("M-R10-b-recordguard-lock-removed", "KILLED", lambda: replace_exact(
    G,
    "    public void RecordGuardDecided(KioskInternetAppliedReport report, InternetCommandPayload payload)\n    {\n        lock (_sync)\n        {\n            var epoch = report.Epoch;",
    "    public void RecordGuardDecided(KioskInternetAppliedReport report, InternetCommandPayload payload)\n    {\n        {\n            var epoch = report.Epoch;"))

# M-R10-c: probe only on hit (not between miss and increment)
add("M-R10-c-probe-moved", "KILLED", lambda: replace_exact(
    G,
    "        if (!_epochArrivalSequence.TryGetValue(epoch, out var seq))\n        {\n            // Probe sits between miss and increment so tests can force the GL2 interleaving.\n            TestGateProbeForTests?.Invoke(\"register-miss\");\n            seq = ++_nextEpochSequence;\n            _epochArrivalSequence[epoch] = seq;\n        }",
    "        if (!_epochArrivalSequence.TryGetValue(epoch, out var seq))\n        {\n            seq = ++_nextEpochSequence;\n            _epochArrivalSequence[epoch] = seq;\n        }\n        else\n        {\n            TestGateProbeForTests?.Invoke(\"register-miss\");\n        }"))

# R1 IVT (build-only; exercised separately — still listed for completeness when --ivt-only)
add("IVT-kiosk-removed", "KILLED", lambda: replace_exact(
    CS,
    '    <InternalsVisibleTo Include="GameClub.Kiosk" />\n',
    ""))

only = os.environ.get("MUTANT_ONLY", "").strip()
neg = os.environ.get("MUTANT_NEGATIVE", "").strip()
skip_tests = os.environ.get("MUTANT_SKIP_TESTS", "") == "1"

def git_restore():
    subprocess.run(["git", "checkout", "--", str(G), str(K), str(CS)], cwd=repo, check=True)

def run_suite(tag):
    log = mdir / f"{tag}.log"
    cmd = [
        "dotnet", "test",
        "tests/GameClub.Kiosk.Core.Tests/GameClub.Kiosk.Core.Tests.csproj",
        "-c", "Release", "-f", "net10.0", "--nologo",
        "--logger", "console;verbosity=normal",
    ]
    t0 = time.time()
    p = subprocess.run(cmd, cwd=repo, env=env, capture_output=True, text=True)
    text = p.stdout + "\n" + p.stderr
    log.write_text(text)
    # clean bin/obj of mutated assemblies so next mutant rebuilds cleanly is handled by restore+rebuild
    failed = sorted(set(re.findall(r"^\s+Failed\s+(\S+)", text, re.M)))
    cs_err = bool(re.search(r"error CS\d+", text))
    warn_err = bool(re.search(r"error CS0162|error CS0649|warning CS0162.*error|TreatWarningsAsErrors", text))
    return p.returncode, failed, cs_err or warn_err, log, time.time() - t0

def run_ivt_build(tag):
    log = mdir / f"{tag}.log"
    cmd = ["dotnet", "build", "src/GameClub.Kiosk/GameClub.Kiosk.csproj", "-c", "Release", "-f", "net48", "--nologo"]
    p = subprocess.run(cmd, cwd=repo, env=env, capture_output=True, text=True)
    text = p.stdout + "\n" + p.stderr
    log.write_text(text)
    failed = ["net48-kiosk-build"] if p.returncode != 0 else []
    cs_err = bool(re.search(r"error CS\d+", text))
    return p.returncode, failed, cs_err, log, 0.0

items = list(Mutants.items())
if only:
    items = [(k, v) for k, v in items if k == only]
    if not items:
        print(f"MUTANT_ONLY={only} not found", file=sys.stderr)
        sys.exit(2)

# Negative proof: force a survivable mutant expectation of KILLED
if neg:
    if neg not in Mutants:
        print(f"MUTANT_NEGATIVE={neg} not found", file=sys.stderr)
        sys.exit(2)
    Mutants[neg]["status"] = "KILLED"
    items = [(neg, Mutants[neg])]

summary_lines = []
exit_bad = 0

# baseline optional
if os.environ.get("MUTANT_BASELINE", "1") == "1" and not only and not neg and not skip_tests:
    print("baseline starting", flush=True)
    git_restore()
    rc, fails, bad, log, dur = run_suite("baseline-green")
    line = f"baseline: rc={rc} fails={len(fails)} dur={dur:.1f}s log={log.name}"
    print(line, flush=True)
    summary_lines.append(line)
    if rc != 0 or fails or bad:
        print("BASELINE FAILED", file=sys.stderr)
        summary_path.write_text("\n".join(summary_lines) + "\n")
        sys.exit(1)

for mid, meta in items:
    git_restore()
    status = meta["status"]
    print(f"== {mid} expected={status}", flush=True)
    if status == "REMOVED":
        try:
            for needle in meta["absent"]:
                assert_absent(needle, G, K, CS)
            line = f"{mid}: REMOVED anchors_absent=ok killers=0"
            print(line, flush=True)
            summary_lines.append(line)
        except AssertionError as e:
            line = f"{mid}: REMOVED FAIL {e}"
            print(line, flush=True)
            summary_lines.append(line)
            exit_bad = 1
        continue

    try:
        meta["apply"]()
    except AssertionError as e:
        line = f"{mid}: APPLY FAIL {e}"
        print(line, flush=True)
        summary_lines.append(line)
        exit_bad = 1
        git_restore()
        continue

    # prove tree changed
    diff = subprocess.run(["git", "diff", "--", str(G), str(K), str(CS)], cwd=repo, capture_output=True, text=True)
    (mdir / f"{mid}.diff").write_text(diff.stdout)
    if not diff.stdout.strip():
        line = f"{mid}: APPLY FAIL empty diff"
        print(line, flush=True)
        summary_lines.append(line)
        exit_bad = 1
        git_restore()
        continue

    if skip_tests:
        line = f"{mid}: SKIPPED_TESTS diff_ok"
        print(line, flush=True)
        summary_lines.append(line)
        git_restore()
        continue

    if mid.startswith("IVT-"):
        rc, fails, bad, log, dur = run_ivt_build(f"{mid}-red")
    else:
        rc, fails, bad, log, dur = run_suite(f"{mid}-red")

    killers = fails
    first = killers[0] if killers else ""
    if status == "KILLED":
        ok = (not bad) and rc != 0 and len(killers) >= 1
        if mid.startswith("IVT-"):
            ok = rc != 0 and bad
            killers = ["build-error"] if ok else []
            first = killers[0] if killers else ""
        mark = "KILLED" if ok else "SURVIVED_OR_BROKEN"
        if not ok:
            exit_bad = 1
        line = f"{mid}: {mark} expected=KILLED killers={len(killers)} first={first} rc={rc} dur={dur:.1f}s log={log.name}"
    elif status == "EQUIVALENT":
        ok = (not bad) and rc == 0 and len(killers) == 0
        mark = "EQUIVALENT" if ok else "DIED_OR_BROKEN"
        if not ok:
            exit_bad = 1
        line = f"{mid}: {mark} expected=EQUIVALENT killers={len(killers)} first={first} rc={rc} dur={dur:.1f}s log={log.name}"
    else:
        line = f"{mid}: BAD_STATUS {status}"
        exit_bad = 1
    print(line, flush=True)
    summary_lines.append(line)
    git_restore()

summary_path.write_text("\n".join(summary_lines) + "\n")
print(f"SUMMARY written {summary_path} exit_bad={exit_bad}", flush=True)
sys.exit(exit_bad)
PY
