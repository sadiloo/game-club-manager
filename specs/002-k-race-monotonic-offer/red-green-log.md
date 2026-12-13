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

## r8 (AB relaunch; base `e1c01278` → HEAD)

| Task | RED (mutant / pre-pin) | GREEN (shipped HEAD) |
|------|------------------------|----------------------|
| T-r8-1 (B2 / Q5) | Mutant `RJ4-register-on-invalid-issuedat` (`InternetOfferMonotonicGate.cs:89-90`): **6 FAIL** (`Q5_invalid_unseen_offer_lo_hi`, `Q5_invalid_unseen_offer_hi_lo`, `Q5_invalid_unseen_dequeue_lo_hi`, `Q5_invalid_unseen_dequeue_hi_lo`, `KraceRejectionPublishGuardTests.Offer_reject_unseen_epoch_leaves_last_report_unchanged`, `Dequeue_reject_unseen_epoch_leaves_last_report_unchanged`) — `handoff/k-race-ab/mutant-logs/RJ4-register-on-invalid-issuedat-red.log` | PASS (`baseline-green.log`, `post-mutants-green.log`) |
| T-r8-2 (B3 / Q4 + guard) | Mutant `WRD-crossepoch-dequeue-only-write` (`Gate.cs:133` / `KioskRuntime.cs:608`): **3 FAIL** (`Q4_dequeue_rejected_unseen_lo_hi`, `Q4_dequeue_rejected_unseen_hi_lo`, `KraceRejectionPublishGuardTests.Dequeue_reject_cross_epoch_issued_at_leaves_last_report_unchanged`) — `handoff/k-race-ab/mutant-logs/WRD-crossepoch-dequeue-only-write-red.log`; all `WR-*` reason mutants killed by both offer and dequeue guard tests | PASS |
| T-r8-3 (mutants.md) | Full `RJ1`–`RJ14` + `4-mutants` re-run against shipped `GameClub.Kiosk.Core.Tests` (`handoff/k-race-ab/mutant-logs/summary.txt`); `RJ3` (6), `RJ4` (6), `RJ5` (6), `RJ6` (32), `RJ7` (1), `RJ10` (12), `RJ11m` (81), `RJ12m` (9), `RJ13m` (6), `Z5-inverse` (4), `W1`–`W8`, `WR-*`, `WRD` all KILLED | PASS |
| T-r8-4 (`CurrentDecidedEpoch`) | Removed unused `internal Guid CurrentDecidedEpoch => _currentEpoch;` (`InternetOfferMonotonicGate.cs:40`), updated `run-mutants.sh:37` anchor | `net10.0` + `net48` Release `-warnaserror` 0/0 |
| T-r8-5 (B1 newlines) | Stripped-copy negative test FAILS (`newline-check-fail-stripped.log`) | Final-tree newline check PASSES on all allowed/touched files (`newline-check-pass.log`, `HEAD^{tree}` header) |
| T-r8-6 (final suite) | — | Final-tree `GameClub.Kiosk.Core.Tests` Debug **335/335**, Release **335/335** (`HEAD^{tree}` header); `net48` Release `-warnaserror` 0/0; `merge-tree` vs `0af6267` clean |


## r9 (base `411ded1ead7afe22c4b9d52020755731b98ab6d7` → HEAD)

ASSUMPTIONS (technical):
- **B2 lock shape:** gate self-locks every public/internal entry (`lock (_sync)` in `InternetOfferMonotonicGate`) *and* Runtime keeps `_internetApplyGate` around dequeue `ShouldSkip` (belt-and-suspenders). Self-lock is the smaller change that covers all entry points; Runtime lock alone did not yield a reliable deterministic proof without hanging.
- **Observation-only seams (R2):** `TestHoldGateEnterForTests` / `TestReleaseGateEnterForTests` / `TestOnGateEnterForTests` — null by default, one-shot Exchange under lock, never alter admission decisions.
- **R3:** REMOVE all five dead spots (RJ9 Accept branch, `DuplicateFinalIgnored` + dead Decision check, `CompareVerdict` + republish guard, shadowed `prior` dedupe).

| Task | RED | GREEN |
|------|-----|-------|
| T-r9-1 / B1 | IVT test on base: `KRACE_R9_B1_MISSING_IVT_KIOSK` (`/tmp/krace-r9-logs/r1-ivt-red.log`); net48 kiosk CS0518×8 (`net48-kiosk-red-base.log`); guard CS0122 (`net48-guard-red-base.log`) | commit `f0b2cc5`; net48 kiosk+guard 0/0 warnings match main `0af6267`; IVT test PASS (`r1-ivt-green.log`) |
| T-r9-2 / B2 | commit `5629659`: marker `KRACE_R9_B2_MARKER_BODY_RAN` + assert `KRACE_R9_B2_CONCURRENT_GATE_ENTRY` (`r2-lock-red.log`) | commit `edbb220`: gate `_sync` + Runtime apply lock around dequeue; PASS (`r2-lock-green.log`); 20/20 after final tree |
| T-r9-3 / B3 | (removal; no new product behaviour) | commit `99188dc`; suite **337/337** Release net10 (`/tmp/agent-test-dp2l.log`) |
| T-r9-4 / B4 | false Z3–Z5 “killed” logs deleted; table rewritten | `mutants.md` every row KILLED/EQUIVALENT/REMOVED |
| T-r9-5 / B5 | runner fails on survivable negative proof | `run-mutants.sh` e2e + `r9-summary.txt`; `run-rj-r7.sh` deleted (fully replaced) |
| T-r9-6 / B6 | — | `k-race-repro.yml` adds `cursor/k-race-ab` |
| T-r9-7 / R7 | — | job `krace-r7-flake`; schedule dry-run seed `20261208` identical ×2; actionlint OK; **outcome A/B PENDING CI (coordinator)** |

### R7 (unproven hypothesis)

Job design: `krace-r7-flake`, N=50 MAIN (`0af6267`) + 50 HEAD, filter
`…WindowsPcInternetGuardPersistenceIntegrationTests.internet_off_guard_process_restart_reasserts_before_pipe_ready`,
seed default `20261208`, schedule `r7-flake/generate-schedule.py` /
`r7-flake/evidence/schedule-seed-20261208.txt`.

**UNPROVEN:** The 15s `guard.restart launched_pid_` timeout
(`WindowsPcInternetGuardPersistenceIntegrationTests.cs:234`) could *plausibly* worsen if a
K-RACE epoch-order corruption delayed Guard reassert sequencing — but the same failure
already appeared on non-K-RACE branches (CI 45745853343). No deterministic Linux link in this round;
outcome recorded by coordinator after push.

R2 20/20 consecutive: PASS (`/tmp/r2-20x.log`). Mutant e2e exit_bad=0 (`mutant-logs/r9-summary-e2e.txt`); negative proof exit 1 (`mutant-logs/negative-proof-survivable.log`).

## r10 (base `394ad5e88d2b044a34987925e35b4d3561c35b97` → HEAD)

Note: r9 B2 section above cites `/tmp` RED logs that are **not** in any handoff; superseded by this r10 section (handoff-relative paths only).

ASSUMPTIONS (technical):
- **Probe:** `TestGateProbeForTests` (`Action<string>?`), invoked only between `TryGetValue` miss and `++_nextEpochSequence` in `RegisterAdmittedEpoch`. Null by default; never blocks/returns/throws; parking is only in the test delegate.
- **Interleaving:** Thread A parks on first `register-miss`; test starts B; spin until B completes **or** `WaitSleepJoin`. Unlocked → B finishes while A parked → old epoch resequenced (RED). Locked → B blocks on `_sync` → no interleave (GREEN). Hang detector uses `KRACE_R10_B2_HANG` (never the race verdict). Cannot misclassify: pass/fail never depends on a timeout success path.
- **Runtime lock:** REMOVED in C1; gate self-locks every entry (C4). Supersedes T-r9-2 apply-lock choice.
- **F5:** `r7-flake/run-r7-flake.ps1` + `krace-r7-flake` job only; replicate ExtraAllow/TestHost/restore; measured TFM net48. `git diff 0af6267 HEAD --stat -- scripts/windows .github/workflows/ci.yml` empty (HEAD scripts used for both trees).

### Entry-point audit (AC-M)

| Member | Callers (file:line) | Thread(s) | Shared state | Lock | Killing test/mutant |
|--------|---------------------|-----------|--------------|------|---------------------|
| `TryOffer` | `KioskRuntime.cs:461` (offer); `ShouldSkipDequeuedCommand` | heartbeat/offer + worker | dicts/counters | `lock (_sync)` | `KraceR10GateRaceTests` / `R2-lock-removed` / `M-R10-a` |
| `ShouldSkipDequeuedCommand` | `KioskRuntime.cs:576` (worker) | worker | via `TryOffer` | none extra (delegates to `TryOffer`) | same as `TryOffer` |
| `RecordGuardDecided` | `KioskRuntime.cs:712` (under apply lock) | worker publish | dicts/counters | `lock (_sync)` | `KraceR10RecordGuardRaceTests` / `M-R10-b-recordguard-lock-removed` |
| `PurgeStaleFromQueue` | `KioskRuntime.cs:713` (same publish path) | worker publish | watermarks + queue | `lock (_sync)` | existing purge tests / `M-d` / `X6` |
| `HighestFinalGuardVersion` | tests + republish path via Unlocked | any | finals | `lock (_sync)` | `Y2`/`GY2` family |
| `TryGetFinalGuardReport` | tests | test | finals | `lock (_sync)` | covered with finals mutants |
| `WatermarkForTests` | tests | test | watermarks | `lock (_sync)` | test-only accessor |
| `RegisterAdmittedEpoch` | only under `_sync` callers | — | sequences | unlocked helper under lock | `M-R10-c-probe-moved` |

| Task | RED | GREEN |
|------|-----|-------|
| T-r10-1 C0 | — | `tasks.md` r10 section |
| T-r10-1 C1 RESET | — | unlocked gate + delete `KraceR9GateLockTests`; suite **336/336**; net48 0W/0E; diff vs `411ded1e` = B3 only |
| T-r10-1 C2 | — | observation probe; suite 336/336 |
| T-r10-1 C3 | `bcc6b501`: `KRACE_R10_B2_BODY_START` + `KRACE_R10_B2_OLD_EPOCH_RESEQUENCED` (`logs/c3-red-once.log`, `logs/c3-20x.log` **20/20**) | — |
| T-r10-1 C4 | — | `b44e2dfc`: gate `_sync`; `git diff C3 HEAD -- KraceR10GateRaceTests.cs` empty; `logs/c4-50x.log` **50/50**; PRODUCT defect on C3 |
| T-r10-2 | — | runtime apply-lock REMOVED (C1); `mutants.md` row REMOVED |
| T-r10-3 F5 | `caa56ab0`/`f29d1449`: `KRACE_R10_F5_NOT_NET48` (`logs/f5-red.log`) | `c3cd10de`: net48 + ExtraAllow + TestHost + restore; pin PASS; mutants `logs/f5-mut-*.log` |
| T-r10-1 M-R10-b | unlock prep + `cfc28d38`: `KRACE_R10_B2_RG_RECORD_EPOCH_RESEQUENCED` (`logs/rg-red.log`) | `a06a6db8`: RecordGuard lock restored (`logs/rg-green.log`) |
| T-r10-4 F6 | B1 at `01e142b`: `KRACE_R9_B1_MISSING_IVT_KIOSK` + body marker (`logs/b1-red-01e142b.log`); IVT mutants `logs/ivt-*-mut.log` | handoff-relative citations only |
| T-r10-5 | negative survivable mutant proof | `run-mutants.sh` e2e `mutant-logs/r10-summary.txt` |
| T-r10-6 | — | final VERIFY + handoff |

### R7 (unproven hypothesis — unchanged)

Outcome of 100 Windows runs is the coordinator's after GO push. **PENDING CI.**
