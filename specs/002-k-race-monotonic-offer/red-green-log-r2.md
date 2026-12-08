# k-race fix round 2 — RED → GREEN (2026-12-08)

Base impl tree `0b3c61564753b8bb65441bc8b7612363dde562f8` (reviewer HEAD `563d446`).

## B1 — offer-time stale gate (mutant X7)

| Step | Test | Result |
|------|------|--------|
| RED | `PcInternet_monotonic_stale_offer_rejected_synchronously_at_offer_no_worker_start` with X7 (`if (false && !TestBypassOfferMonotonicGateForTests)`) | FAIL — see `mutant-logs/X7-red.log` |
| GREEN | same filter, gate restored | PASS — `mutant-logs/X7-green.log` |

## B2 — dequeue skip publishes `rejected_stale` (mutant X2)

| Step | Test | Result |
|------|------|--------|
| RED | `PcInternet_monotonic_dequeue_skips_stale_without_guard` with X2 (dequeue skip without `PublishSyntheticStaleReport`) | FAIL — `mutant-logs/X2-red.log` |
| GREEN | restored | PASS — `mutant-logs/X2-green.log` |

## B3 — M1 any final verdict (mutant M1-success)

| Step | Test | Result |
|------|------|--------|
| RED | `PcInternet_monotonic_apply_failed_v5_not_masked_by_stale_v3_reoffer_v5_republishes_verdict` with M1-success (suppress successes only + disable `HighestFinalVersion`) | FAIL — `mutant-logs/M1-success-red.log` |
| GREEN | restored | PASS — `mutant-logs/M1-success-green.log` |
| GREEN | `PcInternet_monotonic_success_v2_not_masked_by_stale_v1_reoffer_v2_republishes_success` | PASS (suite) |

Legacy mutants M-a … M-h: see `run-mutants.sh` / `mutant-logs/M-*-{red,green}.log`.
