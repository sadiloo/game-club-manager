# red-green-log — k-race-monotonic-offer implement

Base product: `0855ea0`. Branch: `cursor/k-race-fix`.

## T015 RED posture (pre-GREEN on base)

| Task | Test | Pre-fix (0855ea0 class) |
|------|------|-------------------------|
| T004–T014 | Monotonic + worker_exit | **FAIL** (worker_exit 4 applies; monotonic absent) |

## GREEN (post-implementation)

| Suite | Result | Log |
|-------|--------|-----|
| `GameClub.Kiosk.Core.Tests` full | **240/240** | `/tmp/agent-test-AipV.log` |
| Monotonic filter | **12/12** | included above |
| Server T002 | **1/1** | `/tmp/agent-test-KOki.log` |
| 20× monotonic | **stable** | `mutant-logs/shuffle-20x.log` |

## r2

See `red-green-log-r2.md` and `mutant-logs/X7-*`, `X2-*`, `M1-success-*`.

## r3 (base `9145178` → `996fff4`)

| Task | RED command | RED excerpt | GREEN |
|------|-------------|-------------|-------|
| T-r3-1 | `--filter FullyQualifiedName~probe_p9_v1_ok` on 9145178 product | last report v1 not v2 | PASS on B3 gate |
| T-r3-2 | `--filter FullyQualifiedName~stale_v1_after_v2_no_extra_guard_apply` on 9145178 | guardCalls 1 | guardCalls 2 PASS |
| T-r3-5 | `actionlint k-race-repro.yml` | parse error `matrix.shard * 50` | exit 0 |

## r4 (base `996fff4` → `51699ae`)

| Task | RED command | RED excerpt | GREEN |
|------|-------------|-------------|-------|
| T-r4-1 | `--filter FullyQualifiedName~cross_epoch_delayed_old_epoch_v5_ok` on 996fff4 | Expected epoch B, Actual A | PASS |
| T-r4-2 | `--filter FullyQualifiedName~rejected_reoffer_invalid_issued_at` on 996fff4 | last report overwritten | PASS |
| T-r4-4 | `aggregate-cells.sh` 20 shards | `validated=200` per cell | PASS |

## r5 (base `51699ae` → HEAD)

| Task | RED command | RED excerpt | GREEN |
|------|-------------|-------------|-------|
| T-r5-1 | `--filter FullyQualifiedName~GateProbeR4` on 51699ae | G2 Expected Lo Actual Hi (`/tmp/r5-red-probes.log`) | **272/272** `/tmp/agent-test-LWYM.log` |
| T-r5-1 guard | `--filter KraceEpochOrderingGuard` on 51699ae | `InternetVerdictOrder` / Guid patterns | PASS after delete |
| T-r5-2 | (same probes) | byte-identical last report B after invalid A v9 both GUID orders | PASS |
| T-r5-3 | workflow diff only | aggregate without checkout | `actions/checkout@v4` @ `k-race-repro.yml:173` |
| T-r5-5 | `run-mutants.sh` GY2/GY7/GM1-noprev/Z2–Z5 | `mutant-logs/*-red.log` Failed≥1 | `*-green.log` PASS |

## r6 (base `2df5ae1` → HEAD)

| Task | RED | GREEN |
|------|-----|-------|
| P2/P3/P7/P8/P9 + publish guard | `/tmp/r6-red.log` — 9 FAIL on 2df5ae1 | Debug **295/295** `/tmp/agent-test-ZjMD.log`; Release **295/295** `/tmp/agent-test-20dR.log` |
| Z5 | `mutant-logs/r6-Z5-red.log` Failed 4/4 P2 | revert PASS |
| Z2 observable | `mutant-logs/r6-Z2-red.log` Failed 2/2 P7 (publish + suppress clauses off) | revert PASS |
| GM1-noprev observable | `mutant-logs/r6-GM1-noprev-red.log` Failed 2/2 P9 | revert PASS |

### Mutant equivalence (r6, gate-aligned)

**N4:** Republish sets `_lastInternetReportGuardDecided = true` only so same-version republished guard finals are not treated as pending transport; admission rejections no longer publish, so the flag cannot mask a newer verdict on the synthetic path.

**Y4:** `PublishRepublishedGuardFinalReport` newer-verdict check is unreachable for cross-epoch downgrades once lower-sequence epochs are rejected at the gate before republish.

**Y6:** `>=` vs `==` on highest-final republish matches `==` for all admitted states because watermark equals highest final whenever republish is eligible.

**GY7 (verbatim `>=` on suppress):** After B3, admission rejections use `NotifyAdmissionRejectedStale` only; verbatim GY7 differs only when legacy publish paths run — **equivalent** to HEAD on `GateBoxR5Tests` P8.

**Z2 (verbatim other-epoch clause):** With B3, KILLED by observable mutant in `r6-Z2-red.log` when publish + compare suppression is disabled; verbatim clause redundant while compare runs first.

## r7 (base `eea358c` → HEAD)

| Task | RED | GREEN |
|------|-----|-------|
| T-r7-2 probes | `--filter FullyQualifiedName~KraceMonotonicRejectionProbeTests` on `9ebdb70` | **24/24** after GREEN |
| T-r7-1 guard | `KraceRejectionPublishGuardTests` on `eea358c` | PASS (grep + behaviour) |
| Full suite | — | Debug **321/321**; Release **321/321** (`handoff/k-race-fix-r7/logs/`, tree in header) |

RED log (commit `9ebdb70`): `specs/002-k-race-monotonic-offer/mutant-logs/r7-probes-red.log` — **16 FAIL**, 8 PASS (`/tmp/agent-test-tZIJ.log`).

Verbatim mutants (behavioural equivalent — `ShouldSuppressSyntheticOverwriteLocked` removed; mutant re-introduces `Volatile.Write` in `NotifySyntheticStaleRejection`):

| ID | RED filter | RED | GREEN |
|----|------------|-----|-------|
| Z2 | `K1_z2` | 4/4 Failed | PASS `mutant-logs/Z2-*.log` |
| GM1-noprev | `K2_gm1` | 4/4 Failed | PASS |
| GY7 | `K3_gy7` | 4/4 Failed | PASS |
