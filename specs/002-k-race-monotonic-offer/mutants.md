# mutants — k-race-monotonic-offer (r3)

Runner: `specs/002-k-race-monotonic-offer/run-mutants.sh` from repo root. Logs: `mutant-logs/`.

| ID | Anchor | Killing test | RED | GREEN |
|----|--------|--------------|-----|-------|
| M-a..M-h | gate/runtime (r1) | per r2 table | `M-*-red.log` | `M-*-green.log` |
| M1-success | ShouldSuppress | `apply_failed_v5_not_masked` | yes | yes |
| M1-noprev | suppress highest-final | `stale_v2_after_v5_transport` (P7) | yes | yes |
| X7 | gate stale branch | `synchronously_at_offer` | yes | yes |
| X2 | dequeue synthetic | `dequeue_skips_stale` | yes | yes |
| X6 | PurgeStaleFromQueue call | `purges_stale_from_queue_at_runtime` | yes | yes |
| N1 | B3 highest-final | `gate_reoffer_v5_is_stale_when_v7`, `probe_p6_*` | yes | yes |
| N2 | offer republish publish | `offer_path_republishes_*`, `apply_failed_v5_not_masked` | yes | yes |
| N3 | SyntheticStale paths | `probe_p6`, `gate_reoffer_v5` | yes | yes |
| N4 | republish `guardDecided=true` | **Equivalent**: `PublishRepublishedGuardFinalReport` sets decided=true to match stored guard final; `ShouldSuppress` already prevents older finals masking newer on synthetic path. No separate RED required. |
