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

### RJ1–RJ14 (r7 run, `mutant-logs/r7-rj/` — superseded by r8 below)

> Note: the r7 table below used narrow filters and misclassified `RJ3`, `RJ4`, `RJ5`, `RJ7`, `RJ10` as equivalent. Corrected in r8 against the full `GameClub.Kiosk.Core.Tests` suite.

| ID | Result | Note |
|----|--------|------|
| RJ1 | EQUIVALENT | Register on lower-seq reject is no-op |
| RJ2 | EQUIVALENT | Register on watermark reject is no-op |
| RJ3 | KILLED (corrected r8) | Killed by `GateBoxR5Tests.P3_*` (×2), `KraceMonotonicRejectionProbeTests.Q4_*` (×2), `KraceRejectionPublishGuardTests.*_cross_epoch_issued_at_*` (×2) |
| RJ4 | KILLED (corrected r8 — NOT equivalent) | Registering an unseen epoch on invalid `IssuedAt` bricks subsequent commands of the current epoch; killed by `KraceMonotonicRejectionProbeTests.Q5_*` (×4) and `KraceRejectionPublishGuardTests.*_unseen_epoch_*` (×2) |
| RJ5 | KILLED (corrected r8) | Killed by `GateBoxR5Tests.P3_*` (×2), `KraceMonotonicRejectionProbeTests.Q4_*` (×2), `KraceRejectionPublishGuardTests.*_cross_epoch_issued_at_*` (×2) |
| RJ6 | KILLED | `payloadSeq < _highestEpochSequence` broadens reject (32 killers incl. guard) |
| RJ7 | KILLED (corrected r8) | Killed by `KioskRuntimeInternetMonotonicOfferTests.PcInternet_monotonic_gate_cross_epoch_old_epoch_at_watermark_is_stale_when_newer_epoch_decided` |
| RJ8 | EQUIVALENT | Republish register is no-op (epoch already registered when decided) |
| RJ9 | EQUIVALENT | Cross-accept register is unreachable for `StationId` match |
| RJ10 | KILLED (corrected r8) | Killed by `GateBoxR5Tests.P1_*` (×4), `P2_*` (×4), `P4_*` (×2), `P6_*` (×2) (12 killers) |
| RJ11 / RJ11m | KILLED | Verbatim target removed; `RJ11m` (write on rejection) killed by 81 shipped tests (all 10 behavioural guard tests) |
| RJ12 / RJ12m | KILLED | Verbatim target removed; `RJ12m` (offer reject drops notify hook) killed by 9 shipped tests (all 5 offer guard tests + KM hook tests) |
| RJ13 / RJ13m | KILLED | Verbatim target removed; `RJ13m` (dequeue reject drops notify hook) killed by 6 shipped tests (4 dequeue guard tests + KM hook tests) |
| RJ14 | N/A (HEAD behaviour) | Verbatim target removed; HEAD already suppresses writes on every rejection |

## r8 full mutant run (shipped `GameClub.Kiosk.Core.Tests`, Release `net10.0`)

Logs in handoff `mutant-logs/` (`baseline-green.log`, `<id>.diff`, `<id>-red.log`, `post-mutants-green.log`, `summary.txt`).

| ID | Result | Shipped killers |
|----|--------|-----------------|
| `Z2` / `GM1-noprev` / `GY7` / `N4` verbatim | N/A (target removed) | `ShouldSuppressSyntheticOverwriteLocked` and `PublishSyntheticStaleReport` removed in r7; behavioural re-adds `W1`–`W8`, `RJ11m`, `WR-*`, `WRD` all KILLED below |
| `RJ1-register-on-lower-seq-reject` | EQUIVALENT | 0 (epoch already registered with lower seq; no-op) |
| `RJ2-register-on-watermark-reject` | EQUIVALENT | 0 (epoch already registered when watermark > 0; no-op) |
| `RJ3-register-on-cross-epoch-reject` | KILLED | 6 (`P3_*` ×2, `Q4_*` ×2, guard `Offer_/Dequeue_reject_cross_epoch_issued_at_*` ×2) |
| `RJ4-register-on-invalid-issuedat` | KILLED | 6 (`Q5_invalid_unseen_*` ×4, guard `Offer_/Dequeue_reject_unseen_epoch_*` ×2) |
| `RJ5-register-before-checks` | KILLED | 6 (`P3_*` ×2, `Q4_*` ×2, guard `Offer_/Dequeue_reject_cross_epoch_issued_at_*` ×2) |
| `RJ6-unseen-rejected` | KILLED | 32 (`P1_*`, `P2_*`, `K1_z2_*`, guard `Offer_/Dequeue_reject_lower_sequence_*`, …) |
| `RJ7-recordguard-no-register` | KILLED | 1 (`PcInternet_monotonic_gate_cross_epoch_old_epoch_at_watermark_is_stale_when_newer_epoch_decided`) |
| `RJ8-republish-no-register` | EQUIVALENT | 0 (republish requires prior guard final, so epoch already registered) |
| `RJ9-cross-accept-no-register` | EQUIVALENT | 0 (cross-epoch `TryRejectBeforeApply` non-stale branch unreachable when `StationId` already checked) |
| `RJ10-final-accept-no-register` | KILLED | 12 (`P1_*` ×4, `P2_*` ×4, `P4_*` ×2, `P6_*` ×2) |
| `RJ11m-publish-reject-unconditional` | KILLED | 81 (all 10 behavioural guard tests + probes) |
| `RJ12m-offer-reject-no-notify` | KILLED | 9 (all 5 offer guard tests + KM hook tests) |
| `RJ13m-dequeue-reject-no-notify` | KILLED | 6 (4 dequeue guard tests + KM hook tests) |
| `Z5-inverse-readd-containskey` | KILLED | 4 (`P2_undecided_older_epoch_*` ×4) |
| `Y4-repub-no-newer-check` | EQUIVALENT | 0 (lower-sequence epochs rejected before republish) |
| `Y6-highest-eq-watermark` | EQUIVALENT | 0 (highest final equals watermark whenever republish is eligible) |
| `N4m-repub-not-guard-decided` | EQUIVALENT | 0 (only the identical `(E, HighestFinal)` report can be rewritten) |
| `W1-notify-writes-last` | KILLED | 81 (all 10 behavioural guard tests + probes) |
| `W2-offer-reject-writes` | KILLED | 49 (all 5 offer guard tests + probes) |
| `W3-dequeue-reject-writes` | KILLED | 34 (all 5 dequeue guard tests + probes) |
| `W4-write-if-last-null` | KILLED | 6 (`Q1_*` ×4, guard `Offer_/Dequeue_reject_invalid_issued_at_*` ×2) |
| `W5-write-if-same-epoch-newer-version` | KILLED | 12 (`K1_z2_*` ×4, `Q2_*` ×4, `Q3_*` ×4) |
| `W6-write-if-other-epoch` | KILLED | 52 (6 guard tests + probes) |
| `W7-write-if-last-not-guard-decided` | KILLED | 35 (`P1_*`, `P2_*`, `K1_*`, `K2_*`, `K3_*`, `Q3_*`, …) |
| `W8-write-if-same-epoch-older-version` | KILLED | 12 (guard `Offer_/Dequeue_reject_watermark_*` ×2 + `P9_*` + KM tests) |
| `WR-invalid-reason-write` | KILLED | 43 (guard `invalid_issued_at` ×2 + `unseen_epoch` ×2 + probes) |
| `WR-lowerseq-reason-write` | KILLED | 20 (guard `lower_sequence` ×2 + probes) |
| `WR-watermark-reason-write` | KILLED | 10 (guard `watermark` ×2 + KM tests) |
| `WR-crossepoch-reason-write` | KILLED | 8 (guard `cross_epoch_issued_at` ×2 + `P3_*` ×2 + `P7_*` ×2 + `Q4_*` ×2) |
| `WRD-crossepoch-dequeue-only-write` | KILLED | 3 (`Q4_dequeue_rejected_unseen_lo_hi`, `Q4_dequeue_rejected_unseen_hi_lo`, `KraceRejectionPublishGuardTests.Dequeue_reject_cross_epoch_issued_at_leaves_last_report_unchanged`) |

