# mutants — k-race-monotonic-offer

Each mutant **RED** then revert **GREEN** (logs under `mutant-logs/`).

| ID | Defect | Killing test | RED log | GREEN log |
|----|--------|--------------|---------|-----------|
| M-a | `RecordGuardDecided` skips when `report.Error` set | `PcInternet_monotonic_apply_failed_v5_then_v3_offer_is_stale` | `M-a-red.log` | `M-a-green.log` |
| M-b | `RecordGuardDecided` skips all `report.Error` | `PcInternet_monotonic_guard_json_error_watermark_blocks_older_offer` | `M-b-red.log` | `M-b-green.log` |
| M-c | `version < wm` instead of `<=` | `PcInternet_monotonic_gate_equal_version_at_watermark_is_stale` | `M-c-red.log` | `M-c-green.log` |
| M-d | `PurgeStaleFromQueue` no-op | `PcInternet_monotonic_purges_stale_from_queue_when_watermark_rises` | `M-d-red.log` | `M-d-green.log` |
| M-e | Dequeue skip disabled | `PcInternet_monotonic_dequeue_skips_stale_without_guard` | `M-e-red.log` | `M-e-green.log` |
| M-f | M1 early-return removed | `PcInternet_monotonic_stale_v1_after_v2_last_report_stays_v2_success` | `M-f-red.log` | `M-f-green.log` |
| M-g | `IsIssuedAtUtcValid` always true | `PcInternet_monotonic_invalid_issued_at_fail_closed` | `M-g-red.log` | `M-g-green.log` |
| M-h | `ResetForMutantTests` on `StartAsync` | `PcInternet_monotonic_watermark_survives_heartbeat_start_async` | `M-h-red.log` | `M-h-green.log` |

Script: `run-mutants.sh`.