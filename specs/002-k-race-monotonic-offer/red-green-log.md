# red-green-log — k-race-monotonic-offer

## r1 implement (base `0855ea0`)

T004–T014 **FAIL** on 0855ea0-class code; GREEN **240/240** Kiosk.Core.Tests (see historical `/tmp/agent-test-AipV.log`).

## r2

See `red-green-log-r2.md` and `mutant-logs/X7-*`, `X2-*`, `M1-success-*`.

## r3 (base `9145178` → `996fff4`)

| Task | RED command | RED excerpt | GREEN |
|------|-------------|-------------|-------|
| T-r3-1 | `--filter FullyQualifiedName~probe_p9_v1_ok` on 9145178 product | last report v1 not v2 | PASS on B3 gate |
| T-r3-2 | `--filter FullyQualifiedName~stale_v1_after_v2_no_extra_guard_apply` on 9145178 | guardCalls 1 | guardCalls 2 PASS |
| T-r3-5 | `actionlint k-race-repro.yml` | parse error `matrix.shard * 50` | exit 0 `actionlint-r4.log` |

## r4 (base `996fff4` → HEAD)

| Task | RED command | RED excerpt | GREEN |
|------|-------------|-------------|-------|
| T-r4-1 | `--filter FullyQualifiedName~cross_epoch_delayed_old_epoch_v5_ok` with 996fff4 gate/rt | Expected epoch B, Actual A (`/tmp/r4-red-cross-epoch.log`) | PASS 1/1 |
| T-r4-2 | `--filter FullyQualifiedName~rejected_reoffer_invalid_issued_at` with 996fff4 rt | FAIL line 970 (`/tmp/agent-test-t8oF.log`) | PASS 1/1 |
| T-r4-4 | `aggregate-cells.sh` 20 shards | `validated=200` per cell | PASS |
| T-r4-9 N3 | `run-mutants.sh` N3 | `N3-red.log` Failed≥1 | `N3-green.log` PASS |
