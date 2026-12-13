# mutants — k-race-monotonic-offer (r9)

Runner: `specs/002-k-race-monotonic-offer/run-mutants.sh` (full `GameClub.Kiosk.Core.Tests`, Release net10.0, one process).
E2E summary: `mutant-logs/r9-summary-e2e.txt` (also `r9-summary.txt`).
Negative proof: `mutant-logs/negative-proof-survivable.log` — forced `RJ1` expected=KILLED while equivalent → `SURVIVED_OR_BROKEN`, exit 1.

False r5 claims (`R5_G1_offer` / `R5_G2_offer`) removed. Z3–Z5 / CompareVerdict / RJ9 / DuplicateFinalIgnored / prior-dedupe → REMOVED under R3 (`99188dc`).

| ID | Status | Killers | First killer / note | Red log |
|----|--------|---------|---------------------|---------|
| baseline | PASS | 0 | full suite green | `mutant-logs/baseline-green.log` |
| `Z3-order-ignores-epoch` | REMOVED | 0 | anchors absent; commit `99188dc` | (target absent) |
| `Z4-order-epoch-reversed` | REMOVED | 0 | anchors absent; commit `99188dc` | (target absent) |
| `Z5-guid-order` | REMOVED | 0 | anchors absent; commit `99188dc` | (target absent) |
| `RJ9-cross-accept-no-register` | REMOVED | 0 | anchors absent; commit `99188dc` | (target absent) |
| `DuplicateFinalIgnored` | REMOVED | 0 | anchors absent; commit `99188dc` | (target absent) |
| `CompareVerdict` | REMOVED | 0 | anchors absent; commit `99188dc` | (target absent) |
| `prior-dedupe-offer` | REMOVED | 0 | anchors absent; commit `99188dc` | (target absent) |
| `RJ11-publish-reject-unconditional` | REMOVED | 0 | anchors absent; commit `99188dc` | (target absent) |
| `RJ12-offer-reject-no-publish` | REMOVED | 0 | anchors absent; commit `99188dc` | (target absent) |
| `RJ13-dequeue-reject-no-publish` | REMOVED | 0 | anchors absent; commit `99188dc` | (target absent) |
| `RJ14-suppress-always` | REMOVED | 0 | anchors absent; commit `99188dc` | (target absent) |
| `M-f-suppress-off` | REMOVED | 0 | anchors absent; commit `99188dc` | (target absent) |
| `M1-noprev-suppress` | REMOVED | 0 | anchors absent; commit `99188dc` | (target absent) |
| `M1-success-suppress` | REMOVED | 0 | anchors absent; commit `99188dc` | (target absent) |
| `M-a` | KILLED | 8 | GameClub.Kiosk.Core.Tests.KioskRuntimeInternetMonotonicOfferTests.PcInternet_monotonic_apply_failed_v5_not_masked_by_stale_v3_reoffer_v5_republishes_verdict | `mutant-logs/M-a-red.log` |
| `M-b` | KILLED | 8 | GameClub.Kiosk.Core.Tests.KioskRuntimeInternetMonotonicOfferTests.PcInternet_monotonic_apply_failed_v5_not_masked_by_stale_v3_reoffer_v5_republishes_verdict | `mutant-logs/M-b-red.log` |
| `M-c` | KILLED | 12 | GameClub.Kiosk.Core.Tests.GateProbeR4Tests.R5_gate_Y2_pin_reoffer_highest_final_in_its_epoch_after_multi_epoch_finals | `mutant-logs/M-c-red.log` |
| `M-d` | KILLED | 2 | GameClub.Kiosk.Core.Tests.KioskRuntimeInternetMonotonicOfferTests.PcInternet_monotonic_purges_stale_from_queue_at_runtime_when_watermark_rises | `mutant-logs/M-d-red.log` |
| `M-e` | KILLED | 36 | GameClub.Kiosk.Core.Tests.GateBoxR5Tests.P1_valid_old_epoch_dequeue_hi_lo | `mutant-logs/M-e-red.log` |
| `M-g` | KILLED | 21 | GameClub.Kiosk.Core.Tests.GateProbeR4Tests.R5_G3_no_decided_dequeue_same_suppression_both_guid_orders | `mutant-logs/M-g-red.log` |
| `M-h` | KILLED | 3 | GameClub.Kiosk.Core.Tests.GateBoxR5Tests.P6_restart_keeps_sequence_hi_lo | `mutant-logs/M-h-red.log` |
| `X2` | KILLED | 6 | GameClub.Kiosk.Core.Tests.KioskRuntimeInternetMonotonicOfferTests.PcInternet_monotonic_dequeue_probe_p9_skips_stale_v1_after_v2 | `mutant-logs/X2-red.log` |
| `X4-audit-hook-removed` | KILLED | 1 | GameClub.Kiosk.Core.Tests.KioskRuntimeInternetMonotonicOfferTests.PcInternet_monotonic_invalid_issued_at_fail_closed | `mutant-logs/X4-audit-hook-removed-red.log` |
| `X5-cross-epoch-removed` | KILLED | 9 | GameClub.Kiosk.Core.Tests.GateBoxR5Tests.P3_rejected_unseen_epoch_does_not_brick_hi_lo | `mutant-logs/X5-cross-epoch-removed-red.log` |
| `X6-runtime-purge-call-removed` | KILLED | 1 | GameClub.Kiosk.Core.Tests.KioskRuntimeInternetMonotonicOfferTests.PcInternet_monotonic_purges_stale_from_queue_at_runtime_when_watermark_rises | `mutant-logs/X6-runtime-purge-call-removed-red.log` |
| `X7` | KILLED | 13 | GameClub.Kiosk.Core.Tests.GateBoxR5Tests.P1_valid_old_epoch_offer_hi_lo | `mutant-logs/X7-red.log` |
| `N1-finals-not-recorded` | KILLED | 4 | GameClub.Kiosk.Core.Tests.GateProbeR4Tests.R5_gate_Y2_pin_reoffer_highest_final_in_its_epoch_after_multi_epoch_finals | `mutant-logs/N1-finals-not-recorded-red.log` |
| `N2-republish-offer-off` | KILLED | 2 | GameClub.Kiosk.Core.Tests.KioskRuntimeInternetVerdictTests.PcInternet_genuinely_stale_version_is_reported_rejected_stale | `mutant-logs/N2-republish-offer-off-red.log` |
| `N3-dequeue-final-as-stale` | KILLED | 1 | GameClub.Kiosk.Core.Tests.KioskRuntimeInternetMonotonicOfferTests.PcInternet_monotonic_dequeue_highest_final_republishes_without_synthetic_hook | `mutant-logs/N3-dequeue-final-as-stale-red.log` |
| `Y1-republish-any-final` | KILLED | 10 | GameClub.Kiosk.Core.Tests.KioskRuntimeInternetMonotonicOfferTests.PcInternet_monotonic_dequeue_probe_p6_skips_stale_v5_after_v7 | `mutant-logs/Y1-republish-any-final-red.log` |
| `Y2-highest-ignores-epoch` | KILLED | 1 | GameClub.Kiosk.Core.Tests.GateProbeR4Tests.R5_gate_Y2_pin_reoffer_highest_final_in_its_epoch_after_multi_epoch_finals | `mutant-logs/Y2-highest-ignores-epoch-red.log` |
| `GY2` | KILLED | 1 | GameClub.Kiosk.Core.Tests.GateProbeR4Tests.R5_gate_Y2_pin_reoffer_highest_final_in_its_epoch_after_multi_epoch_finals | `mutant-logs/GY2-red.log` |
| `Y3-highest-always-zero` | KILLED | 4 | GameClub.Kiosk.Core.Tests.GateProbeR4Tests.R5_gate_Y2_pin_reoffer_highest_final_in_its_epoch_after_multi_epoch_finals | `mutant-logs/Y3-highest-always-zero-red.log` |
| `Y4-repub-no-newer-check` | EQUIVALENT | 0 | full suite PASS (EQUIVALENT) | `mutant-logs/Y4-repub-no-newer-check-red.log` |
| `Y5-highest-is-first-match` | KILLED | 10 | GameClub.Kiosk.Core.Tests.KioskRuntimeInternetMonotonicOfferTests.PcInternet_monotonic_dequeue_probe_p6_skips_stale_v5_after_v7 | `mutant-logs/Y5-highest-is-first-match-red.log` |
| `Y6-highest-eq-watermark` | EQUIVALENT | 0 | full suite PASS (EQUIVALENT) | `mutant-logs/Y6-highest-eq-watermark-red.log` |
| `Y8-republish-highest-minus` | KILLED | 7 | GameClub.Kiosk.Core.Tests.KioskRuntimeInternetMonotonicOfferTests.PcInternet_monotonic_dequeue_probe_p9_skips_stale_v1_after_v2 | `mutant-logs/Y8-republish-highest-minus-red.log` |
| `Z5-inverse-readd-containskey` | KILLED | 4 | GameClub.Kiosk.Core.Tests.GateBoxR5Tests.P2_undecided_older_epoch_dequeue_hi_lo | `mutant-logs/Z5-inverse-readd-containskey-red.log` |
| `Z8b-gate-seq-check-off-current` | KILLED | 102 | GameClub.Kiosk.Core.Tests.GateBoxR5Tests.P1_valid_old_epoch_dequeue_hi_lo | `mutant-logs/Z8b-gate-seq-check-off-current-red.log` |
| `RJ1-register-on-lower-seq-reject` | EQUIVALENT | 0 | full suite PASS (EQUIVALENT) | `mutant-logs/RJ1-register-on-lower-seq-reject-red.log` |
| `RJ2-register-on-watermark-reject` | EQUIVALENT | 0 | full suite PASS (EQUIVALENT) | `mutant-logs/RJ2-register-on-watermark-reject-red.log` |
| `RJ3-register-on-cross-epoch-reject` | KILLED | 6 | GameClub.Kiosk.Core.Tests.GateBoxR5Tests.P3_rejected_unseen_epoch_does_not_brick_hi_lo | `mutant-logs/RJ3-register-on-cross-epoch-reject-red.log` |
| `RJ4-register-on-invalid-issuedat` | KILLED | 6 | GameClub.Kiosk.Core.Tests.KraceMonotonicRejectionProbeTests.Q5_invalid_unseen_dequeue_hi_lo | `mutant-logs/RJ4-register-on-invalid-issuedat-red.log` |
| `RJ5-register-before-checks` | KILLED | 6 | GameClub.Kiosk.Core.Tests.GateBoxR5Tests.P3_rejected_unseen_epoch_does_not_brick_hi_lo | `mutant-logs/RJ5-register-before-checks-red.log` |
| `RJ6-unseen-rejected` | KILLED | 32 | GameClub.Kiosk.Core.Tests.GateBoxR5Tests.P1_valid_old_epoch_dequeue_hi_lo | `mutant-logs/RJ6-unseen-rejected-red.log` |
| `RJ7-recordguard-no-register` | KILLED | 1 | GameClub.Kiosk.Core.Tests.KioskRuntimeInternetMonotonicOfferTests.PcInternet_monotonic_gate_cross_epoch_old_epoch_at_watermark_is_stale_when_newer_epoch_decided | `mutant-logs/RJ7-recordguard-no-register-red.log` |
| `RJ8-republish-no-register` | EQUIVALENT | 0 | full suite PASS (EQUIVALENT) | `mutant-logs/RJ8-republish-no-register-red.log` |
| `RJ10-final-accept-no-register` | KILLED | 12 | GameClub.Kiosk.Core.Tests.GateBoxR5Tests.P1_valid_old_epoch_dequeue_hi_lo | `mutant-logs/RJ10-final-accept-no-register-red.log` |
| `W1-notify-writes-last` | KILLED | 81 | GameClub.Kiosk.Core.Tests.GateBoxR5Tests.P1_valid_old_epoch_dequeue_hi_lo | `mutant-logs/W1-notify-writes-last-red.log` |
| `W2-offer-reject-writes` | KILLED | 49 | GameClub.Kiosk.Core.Tests.GateBoxR5Tests.P1_valid_old_epoch_offer_hi_lo | `mutant-logs/W2-offer-reject-writes-red.log` |
| `W3-dequeue-reject-writes` | KILLED | 34 | GameClub.Kiosk.Core.Tests.GateBoxR5Tests.P1_valid_old_epoch_dequeue_hi_lo | `mutant-logs/W3-dequeue-reject-writes-red.log` |
| `W4-write-if-last-null` | KILLED | 6 | GameClub.Kiosk.Core.Tests.KraceMonotonicRejectionProbeTests.Q1_first_invalid_dequeue_hi | `mutant-logs/W4-write-if-last-null-red.log` |
| `W5-write-if-same-epoch-newer-version` | KILLED | 12 | GameClub.Kiosk.Core.Tests.KraceMonotonicRejectionProbeTests.K1_z2_dequeue_hi_lo | `mutant-logs/W5-write-if-same-epoch-newer-version-red.log` |
| `W6-write-if-other-epoch` | KILLED | 52 | GameClub.Kiosk.Core.Tests.GateBoxR5Tests.P1_valid_old_epoch_dequeue_hi_lo | `mutant-logs/W6-write-if-other-epoch-red.log` |
| `W7-write-if-last-not-guard-decided` | KILLED | 35 | GameClub.Kiosk.Core.Tests.GateBoxR5Tests.P1_valid_old_epoch_dequeue_hi_lo | `mutant-logs/W7-write-if-last-not-guard-decided-red.log` |
| `W8-write-if-same-epoch-older-version` | KILLED | 12 | GameClub.Kiosk.Core.Tests.GateBoxR5Tests.P9_rejected_older_final_no_publish_hi_lo | `mutant-logs/W8-write-if-same-epoch-older-version-red.log` |
| `RJ11m-publish-reject-unconditional` | KILLED | 81 | GameClub.Kiosk.Core.Tests.GateBoxR5Tests.P1_valid_old_epoch_dequeue_hi_lo | `mutant-logs/RJ11m-publish-reject-unconditional-red.log` |
| `RJ12m-offer-reject-no-notify` | KILLED | 9 | GameClub.Kiosk.Core.Tests.KioskRuntimeInternetMonotonicOfferTests.PcInternet_monotonic_invalid_issued_at_fail_closed | `mutant-logs/RJ12m-offer-reject-no-notify-red.log` |
| `RJ13m-dequeue-reject-no-notify` | KILLED | 6 | GameClub.Kiosk.Core.Tests.KioskRuntimeInternetMonotonicOfferTests.PcInternet_monotonic_dequeue_probe_p9_skips_stale_v1_after_v2 | `mutant-logs/RJ13m-dequeue-reject-no-notify-red.log` |
| `N4m-repub-not-guard-decided` | EQUIVALENT | 0 | full suite PASS (EQUIVALENT) | `mutant-logs/N4m-repub-not-guard-decided-red.log` |
| `WR-invalid-reason-write` | KILLED | 43 | GameClub.Kiosk.Core.Tests.GateBoxR5Tests.P8_rejected_highest_final_no_publish_hi_lo | `mutant-logs/WR-invalid-reason-write-red.log` |
| `WR-lowerseq-reason-write` | KILLED | 20 | GameClub.Kiosk.Core.Tests.GateBoxR5Tests.P1_valid_old_epoch_dequeue_hi_lo | `mutant-logs/WR-lowerseq-reason-write-red.log` |
| `WR-watermark-reason-write` | KILLED | 10 | GameClub.Kiosk.Core.Tests.KioskRuntimeInternetMonotonicOfferTests.PcInternet_monotonic_apply_failed_v5_not_masked_by_stale_v3_reoffer_v5_republishes_verdict | `mutant-logs/WR-watermark-reason-write-red.log` |
| `WR-crossepoch-reason-write` | KILLED | 8 | GameClub.Kiosk.Core.Tests.GateBoxR5Tests.P3_rejected_unseen_epoch_does_not_brick_hi_lo | `mutant-logs/WR-crossepoch-reason-write-red.log` |
| `WRD-crossepoch-dequeue-only-write` | KILLED | 3 | GameClub.Kiosk.Core.Tests.KraceMonotonicRejectionProbeTests.Q4_dequeue_rejected_unseen_hi_lo | `mutant-logs/WRD-crossepoch-dequeue-only-write-red.log` |
| `Z2` | KILLED | 81 | GameClub.Kiosk.Core.Tests.GateBoxR5Tests.P1_valid_old_epoch_dequeue_hi_lo | `mutant-logs/Z2-red.log` |
| `GY7` | KILLED | 81 | GameClub.Kiosk.Core.Tests.GateBoxR5Tests.P1_valid_old_epoch_dequeue_hi_lo | `mutant-logs/GY7-red.log` |
| `GM1-noprev` | KILLED | 81 | GameClub.Kiosk.Core.Tests.GateBoxR5Tests.P1_valid_old_epoch_dequeue_hi_lo | `mutant-logs/GM1-noprev-red.log` |
| `GM1-noprev-observable` | KILLED | 81 | GameClub.Kiosk.Core.Tests.GateBoxR5Tests.P1_valid_old_epoch_dequeue_hi_lo | `mutant-logs/GM1-noprev-observable-red.log` |
| `R2-lock-removed` | KILLED | 1 | GameClub.Kiosk.Core.Tests.KraceR10GateRaceTests.GL2_stale_old_epoch_must_not_win_arrival_sequence_over_newer_epoch (r10 re-anchor) | `mutant-logs/R2-lock-removed-red.log` |
| `IVT-kiosk-removed` | KILLED | 1 | build-error | `mutant-logs/IVT-kiosk-removed-red.log` |

## EQUIVALENT arguments

- **RJ1 / RJ2:** registering an epoch already sequenced (lower-seq / watermark reject) is a no-op.
- **RJ8:** republish requires a stored guard final → epoch already registered.
- **Y4:** equal `(epoch,version)` guard-decided early return does not change suite outcomes after CompareVerdict removal.
- **Y6:** `sameEpochWatermark` equals highest final whenever republish is eligible.
- **N4m:** flipping `_lastInternetReportGuardDecided` on republish does not change observable last-report body.

## R3 REMOVED (commit `99188dc`)

Dead code removed; suite 337/337 after removal. Behavioural stand-ins for old suppress mutants: `Z2`/`GY7`/`GM1-*` write-on-reject (KILLED).

## r10 (F1–F4 / F5 mutants)

Former `KioskRuntime` apply-lock around `ShouldSkipDequeuedCommand`: **REMOVED** in C1 (`eadc58e0`); gate self-locks every entry (C4). Gate item AC-M: no untested runtime lock remains.

| ID | Status | Killers | First killer / note | Red log |
|----|--------|---------|---------------------|---------|
| `R2-lock-removed` | KILLED | 1 | `KraceR10GateRaceTests.GL2_stale_old_epoch_must_not_win_arrival_sequence_over_newer_epoch` (re-anchored to TryOffer `_sync`) | `mutant-logs/R2-lock-removed-red.log` |
| `M-R10-a` | KILLED | 1 | alias of `R2-lock-removed` | `logs/m-r10a-red.log` (handoff) |
| `M-R10-b-recordguard-lock-removed` | KILLED | 1 | `KraceR10RecordGuardRaceTests.RecordGuardDecided_register_must_not_resequence_below_concurrent_offer` | `logs/m-r10b-red.log` (handoff) |
| `M-R10-c-probe-moved` | KILLED | 1 | `KraceR10GateRaceTests` → `KRACE_R10_B2_HANG` when probe only on hit | `logs/m-r10c-red.log` (handoff) |
| `M-F5-net10` | KILLED | 1 | `KraceR10R7JobShapeTests` → `KRACE_R10_F5_NOT_NET48` | `logs/f5-mut-net10.log` (handoff) |
| `M-F5-extra-allow` | KILLED | 1 | `KraceR10R7JobShapeTests` → `KRACE_R10_F5_NO_EXTRA_ALLOW` | `logs/f5-mut-allow.log` (handoff) |
| `M-F5-restore` | KILLED | 1 | `KraceR10R7JobShapeTests` → `KRACE_R10_F5_NO_RESTORE` | `logs/f5-mut-restore.log` (handoff) |
| `runtime-apply-lock-shouldskip` | REMOVED | 0 | removed C1 `eadc58e0`; superseded by gate `_sync` | (absent vs 411ded1e) |
