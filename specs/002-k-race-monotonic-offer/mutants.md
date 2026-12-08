# mutants — k-race-monotonic-offer

Runner: `specs/002-k-race-monotonic-offer/run-mutants.sh`. Logs: `mutant-logs/`.

## r5 gate verbatim (mutants.py)

| ID | Killing test / note |
|----|---------------------|
| GY2 | `R5_gate_Y2_pin` (RED) |
| GY7 | Equivalent: `>=` highest-final suppress is shadowed by sequence `CompareVerdict` on probes |
| GM1-noprev | Equivalent on `stale_v2_after_v5_transport`; observable: **GM1-noprev-observable** |
| Z2 | Equivalent on G1–G2 with sequence compare |
| Z3–Z5 | `R5_G1_offer` / `R5_G2_offer` (and dequeue siblings) |

## N4 (r4)

Equivalent: republish `guardDecided=true` matches stored guard final body.

## r7 (removed suppress helper)

`ShouldSuppressSyntheticOverwriteLocked` and `PublishSyntheticStaleReport` removed from `KioskRuntime.cs`. Rejections call `NotifySyntheticStaleRejection` (test hook only).

| Verbatim | Status |
|----------|--------|
| Z2 (clause at old :775–776) | Removed; **equivalent** mutant writes `_lastInternetReport` in `NotifySyntheticStaleRejection` — KILLED by `K1_z2` ×4 |
| GM1-noprev (old :792 `return false`) | Removed; **equivalent** write mutant — KILLED by `K2_gm1` ×4 |
| GY7 (old :792 `>` → `>=`) | Removed; **equivalent** write mutant — KILLED by `K3_gy7` ×4 |

### RJ1–RJ14 (r7 run, `mutant-logs/r7-rj/`)

| ID | Result | Note |
|----|--------|------|
| RJ1 | EQUIVALENT | Register on lower-seq reject is no-op |
| RJ2 | EQUIVALENT | Register on watermark reject is no-op |
| RJ3 | EQUIVALENT (cross_epoch filter) | No observable change on shipped cross-epoch tests |
| RJ4 | EQUIVALENT | Invalid IssuedAt register no-op vs existing seq |
| RJ5 | EQUIVALENT | Register-before-checks |
| RJ6 | KILLED | `payloadSeq < _highestEpochSequence` broadens reject |
| RJ7 | EQUIVALENT | Omit register in RecordGuardDecided |
| RJ8 | EQUIVALENT | Republish register unreachable |
| RJ9 | EQUIVALENT | Cross-accept register unreachable |
| RJ10 | EQUIVALENT | Final accept without register |
| RJ11 | KILLED | Write on rejection — probe suite |
| RJ12 | KILLED | Offer reject without notify hook |
| RJ13 | KILLED | Dequeue reject without notify hook |
| RJ14 | SURVIVES | HEAD already matches ruling (no write on rejection) |
