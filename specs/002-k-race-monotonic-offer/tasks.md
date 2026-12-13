# Tasks: k-race-monotonic-offer (r2)

**Input**: `spec.md` v1.0.1 + بن clarifications; `plan.md` r2

**Prerequisites**: Branch `cursor/k-race-fix`; product base `0855ea0`. **No implement** until `APPROVED: implement`.

**Organization**: **TDD** — all **RED** tasks before any **GREEN**. **DDD** — `InternetOfferMonotonicGate` (domain); `KioskRuntime` orchestrates. **No billing/money.** New kiosk tests: gates only, **no sleeps**.

**Measured baseline** (VM 2026-12-04, dotnet 10.0.404):

| Suite | Base `0855ea0` | Log |
|-------|---------------|-----|
| `GameClub.Kiosk.Core.Tests` net10.0 Release | **228/228 pass** | `/tmp/agent-test-487I.log` |
| `KRace_stale_v1…` (Server characterization) | **1/1 pass** on 0855ea0-class server code | `/tmp/krace-server-char-run.log` |

---

## Phase 1: Setup

- [x] **T001** Toolchain + baseline: `scripts/agent/build.sh` Core; record Kiosk count **228** (re-run if base moves).

- [x] **T002** **CHARACTERIZATION** (done r2): `tests/GameClub.Server.Tests/KRaceMonotonicOfferServerCharacterizationTests.cs` — stale v1 `rejected_stale` after v2 applied; station not pending; grid not pending; ack still lists `DesiredVersion` **2**. **PASS** — log above.

- [x] **T003** Create `tests/GameClub.Kiosk.Core.Tests/KioskRuntimeInternetMonotonicOfferTests.cs` (helpers mirror `KioskRuntimeInternetVerdictTests`).

---

## Phase 2: RED — monotonic offer + watermark inputs (no GREEN until Phase 6)

### Core defect + M1 + Q2 + Q7

- [x] **T004** [US1] **RED**: `PcInternet_monotonic_stale_v1_after_v2_no_extra_guard_apply` — v1,v2 guard success; offer v1 again → exactly **2** guard applies, **no** third gen applying v1, synthetic `rejected_stale` for v1 without guard.

- [x] **T004b** [US1] **RED** (**M1**): same fixture — after synthetic stale v1 report, **v2 success remains authoritative**: `LastInternetReportForTests` still v2 decided (`On`, `Error` null); test hook for heartbeat payload / `InternetApplied` on next beat still reflects v2 terminal state (not masked by v1 stale row).

- [x] **T005** [Q2] **RED**: `PcInternet_monotonic_transport_error_v1_then_v2_decided_then_v1_offer_is_stale` — v1 `guardDecided:false` transport error; v2 guard-decided success; re-offer v1 → `rejected_stale`, **no** guard call (transport retry for v1 allowed **only before** v2 decided).

- [x] **T006** [Q7] **RED**: `PcInternet_monotonic_apply_failed_v5_then_v3_offer_is_stale` — v5 guard-decided `apply_failed`; offer v3 → `rejected_stale`, no guard call.

### Each `guardDecided:true` watermark path (RED only)

- [x] **T007** **RED**: `PcInternet_monotonic_success_watermark_blocks_older_offer` — v2 success raises watermark; offer v1 → stale without guard (narrower than T004 if split).

- [x] **T008** **RED**: `PcInternet_monotonic_guard_json_error_watermark_blocks_older_offer` — guard JSON error (`err` field, `guardDecided:true`) for v4; offer v3 → stale without guard.

### Queue + dequeue (Q4)

- [x] **T009** [US4] **RED**: `PcInternet_monotonic_purges_stale_from_queue_when_watermark_rises`.

- [x] **T010** [US4] **RED**: `PcInternet_monotonic_dequeue_skips_stale_without_guard`.

### Heartbeat restart (Q5) — RED before GREEN

- [x] **T011** **RED**: `PcInternet_monotonic_watermark_survives_heartbeat_start_async` — guard-decided v2; `StartAsync` heartbeat restart on **same** instance; offer v1 → stale without guard (watermark retained).

### Cross-epoch (Q6)

- [x] **T012** **RED**: `PcInternet_monotonic_cross_epoch_issued_at_stale_at_offer`.

- [x] **T013** **RED**: `PcInternet_monotonic_invalid_issued_at_fail_closed` — missing/invalid `IssuedAtUtc` → `rejected_stale` + auditable test hook.

### Legacy defect test

- [x] **T014** **RED** (pre-GREEN): `PcInternet_command_offered_after_worker_exit_decision_applied_by_new_worker_without_overlap` — must **fail** on base (4 applies) until GREEN; **pass** after monotonic fix.

---

## Phase 3: RED posture check

- [x] **T015** Run all Phase 2 filters on **0855ea0-class code without GREEN** — expect T004–T014 **FAIL** (except T002 server char **PASS**). Record in `red-green-log.md`.

---

## Phase 4: GREEN — blocked (implement token)

Pair each RED cluster with explicit GREEN; **do not start** without `APPROVED: implement`.

- [x] **T016** [GREEN] Implement `InternetOfferMonotonicGate` + offer path synthetic `rejected_stale` (T004–T008, T005–T007).

- [x] **T017** [GREEN] Wire watermark updates on **every** `PublishInternetReport(..., guardDecided: true)` — success, `apply_failed`, JSON errors (moved from old “finish” T016).

- [x] **T018** [GREEN] Queue purge on watermark rise + dequeue skip (T009–T010).

- [x] **T019** [GREEN] Heartbeat `StartAsync` watermark retention (T011).

- [x] **T020** [GREEN] Cross-epoch + invalid `IssuedAtUtc` fail-closed + audit hook (T012–T013).

- [x] **T021** [GREEN] Integrate + `PcInternet_command_offered_after_worker_exit…` **PASS** (T014).

---

## Phase 5: CHARACTERIZATION (after GREEN)

- [x] **T022** `KioskRuntimeInternetVerdictTests` — all **PASS**.

- [x] **T023** `PcInternet_transport_error_is_retried_and_reaches_guard` (all theories) — **PASS**.

- [x] **T024** `PcInternet_genuinely_stale_version_is_reported_rejected_stale` — **PASS**.

- [x] **T025** Re-run **T002** server characterization — **PASS**.

- [x] **T026** Full `GameClub.Kiosk.Core.Tests` — expect **228 + N** (N = new kiosk tests ~10–12).

---

## Phase 6: Finish (implement token)

- [x] **T027** Diff allow-list: `GameClub.Kiosk.Core/**`, `tests/GameClub.Kiosk.Core.Tests/**`, specs — **no** `GameClub.Billing*`, **no** `src/GameClub.Server/**` product changes (T002 test file already merged as characterization-only).

---

## Coverage map

| Ruling | Tasks |
|--------|-------|
| Q1/Q7 watermark | T006–T008, T017 |
| Q2 transport | T005 |
| Q3 synthetic stale | T004, T016 |
| M1 v2 authoritative | T004b |
| Q4 purge + dequeue | T009–T010, T018 |
| Q5 restart | T011, T019 |
| Q6 epoch | T012–T013, T020 |
| Server terminality | T002, T025 |
---

# Tasks: k-race-monotonic-offer (r3 fix round)

Base TREE `36276c27` @ `9145178`. DONE on `996fff4` (see `red-green-log.md` § r3).

- [x] **T-r3-1** … **T-r3-9** — B3, tests, CI harness, mutants.

---

# Tasks: k-race-monotonic-offer (r4 fix round)

Base HEAD `996fff4`. Branch `cursor/k-race-fix-r3`.

- [x] **T-r4-1** Cross-epoch before republish; pinned A1/A2/A6 offer+dequeue tests; Y2 killed.
- [x] **T-r4-2** Rejection must not overwrite last report (Y7 test + suppress).
- [x] **T-r4-3** spec.md wording (newest final + older epoch).
- [x] **T-r4-4** aggregate-cells.sh; workflow aggregate timeout; dry-run 200.
- [x] **T-r4-5** cell_slug Windows paths/artifacts.
- [x] **T-r4-6** Remove ResetForMutantTests; M-h mutant-only reset.
- [x] **T-r4-7** Revert server test newline-only change.
- [x] **T-r4-8** tasks + red-green-log restored/expanded.
- [x] **T-r4-9** N3 killed; N4 equivalent; Y1–Y8 in run-mutants.sh.
- [x] **T-r4-10** actionlint log; handoff.

---

# Tasks: k-race-monotonic-offer (r5 fix round)

Base HEAD `51699ae` (tree `4eda544e`). Branch `cursor/k-race-fix-r3`.

- [x] **T-r5-1** [RED] Gate probes G1–G3 (both GUID orders, offer + dequeue); grep guard (no Guid epoch order in `src/`); gate Y2 pin.
- [x] **T-r5-2** [GREEN] Epoch **arrival sequence** (first-seen monotonic); remove `Guid.CompareTo` epoch ordering; document persistence in spec.
- [x] **T-r5-3** [GREEN] `krace-aggregate`: `actions/checkout@v4` before aggregate script.
- [x] **T-r5-4** Restore r1 `red-green-log.md` text from `b95e32d` verbatim; append r5 rows.
- [x] **T-r5-5** `run-mutants.sh`: verbatim **GY2**, **GY7**, **GM1-noprev** from gate tgz; **Z2–Z5**; all RED/GREEN logs.
- [x] **T-r5-6** Real `actionlint-r5.log` (command, version, exit 0); remove empty r4 log if still empty.

---

# Tasks: k-race-monotonic-offer (r7 fix round)

Base HEAD `eea358c` (tree `faf6239a`). Branch `cursor/k-race-fix-r7`.

- [x] **T-r7-1** [R1] Remove `PublishSyntheticStaleReport` from offer/dequeue rejection paths; rejections notify audit hook only; never write `LastInternetReport`.
- [x] **T-r7-2** [R2] [RED→GREEN] Port gate probes Q1–Q3, K1–K3 to `KraceMonotonicRejectionProbeTests.cs` (both GUID orders, offer + dequeue).
- [x] **T-r7-3** [R3] Kill verbatim mutants Z2, GM1-noprev, GY7 (or document removed-code + equivalent); RJ1–RJ14 table + logs.
- [x] **T-r7-4** [R4] Final newlines on all touched files.
- [x] **T-r7-5** [R5] Extend `KraceRejectionPublishGuardTests` with behavioural coverage (keep existing assertions).
- [x] **T-r7-6** [R6] Full `GameClub.Kiosk.Core.Tests` Debug + Release on final tree; handoff artifacts.

---

# Tasks: k-race-monotonic-offer (r8 fix round — AB relaunch)

Base HEAD `e1c01278` (tree `c63f7408`). Branch `cursor/k-race-ab`.

- [x] **T-r8-1** [R8-1 / B2] [RED→GREEN] Port gate probe Q5 (`probes/GateBoxR7Tests.cs`) to `KraceMonotonicRejectionProbeTests.cs` (offer and dequeue, both GUID orders, assertions unchanged) so mutant `RJ4` (`InternetOfferMonotonicGate.cs:89-90`) is killed by shipped tests.
- [x] **T-r8-2** [R8-2 / B3] [RED→GREEN] Port gate probe Q4 (`Q4_dequeue_rejected_unseen` ×2) and extend `KraceRejectionPublishGuardTests.cs` to drive every rejection reason (invalid IssuedAt, lower sequence, watermark, cross-epoch IssuedAt, unseen-epoch rejection) on both offer and dequeue, asserting no publish and unchanged last report, killing `WRD-crossepoch-dequeue-only-write` without deleting or loosening existing asserts.
- [x] **T-r8-3** [R8-3] Correct `mutants.md` (`RJ4` not equivalent — killed; `RJ3`, `RJ5`, `RJ7`, `RJ10` killed by shipped tests) and re-run full `RJ1`–`RJ14` plus the gate's `4-mutants` set with RED/GREEN logs.
- [x] **T-r8-4** [R8-4] Remove unused `CurrentDecidedEpoch` (`InternetOfferMonotonicGate.cs:40`) and update `run-mutants.sh` anchor.
- [x] **T-r8-5** [R8-5 / B1] Ensure final newline on `KraceRejectionPublishGuardTests.cs`, `KraceMonotonicRejectionProbeTests.cs`, `run-rj-r7.sh` and every touched/allowed file in `git diff --name-only 0af6267...HEAD`; run final-tree newline check (with `HEAD^{tree}` header) and prove FAIL on a deliberately stripped copy.
- [x] **T-r8-6** [R8-6] Final-tree `GameClub.Kiosk.Core.Tests` Debug and Release logs with `HEAD^{tree}` header (equal counts, 0 failed), `net48` Release `-warnaserror` build 0/0, clean `merge-tree` vs `0af6267`, clean `git status`, and complete handoff in `/cursor/stores/bot/handoff/k-race-ab/`.

---

# Tasks: k-race-monotonic-offer (r9 fix round)

Base HEAD `411ded1ead7afe22c4b9d52020755731b98ab6d7` (tree `ce40ab5d547a78e43be1d3b963f259f8b3a4bfaf`). Branch `cursor/k-race-ab`. Scope: r8 review blockers B1–B6 + R7 (بن 2026-12-08).

- [x] **T-r9-1** [B1/R1] Restore `<InternalsVisibleTo Include="GameClub.Kiosk" />` and `<InternalsVisibleTo Include="GameClub.Kiosk.Guard" />` in `GameClub.Kiosk.Core.csproj` (exact main shape). RED: IVT presence test + net48 kiosk/guard CS0518/CS0122 on base. GREEN: both net48 builds 0 errors; warning count matches main; Core.Tests net10+net48 `-warnaserror` 0/0. Mutant: delete either IVT → matching build red.
- [x] **T-r9-2** [B2/R2] Race-safe gate entry: take `_internetApplyGate` around worker `ShouldSkipDequeuedCommand` (smaller than self-locking the gate). RED (own commit): deterministic test with barriers/`Monitor.IsEntered` proving dequeue runs outside the apply lock on base (unique assert). GREEN: lock held; test 20/20. Mutant: remove lock → test red. Observation-only `Test*` seam permitted.
- [x] **T-r9-3** [B3/R3] Dead code: REMOVE (default) (1) RJ9 non-stale `admission is not null` Accept branch, (2) `DuplicateFinalIgnored` + dead `Decision != Accept` check, (3) `CompareVerdict` + republish CompareVerdict guard, (4) shadowed `prior` dedupe in `OfferInternetCommand`. Record REMOVED in mutants.md with sha + green suite proof. No existing test deleted/edited to pass.
- [x] **T-r9-4** [B4/R4] Rewrite `mutants.md`: every row KILLED / EQUIVALENT / REMOVED with true evidence; Z3–Z5 (incl. inverse) killed or REMOVED with target gone; delete false R5_G1/G2 claims; regenerate/delete contradictory Z3/Z4/Z5 logs.
- [x] **T-r9-5** [B5/R5] Rewrite `run-mutants.sh`: every table row, exact-once anchor, full Core.Tests suite, no `|| true`, `trap restore EXIT`, summary file, fail on survive/mis-kill. End-to-end evidence + negative survivable-mutant proof. Delete `run-rj-r7.sh` only if fully replaced.
- [x] **T-r9-6** [B6/R6] `k-race-repro.yml` `on.push.branches` add `cursor/k-race-ab` (keep workflow_dispatch). Separate R7 job only other change.
- [x] **T-r9-7** [R7] Job `krace-r7-flake`: 50× MAIN (`0af6267`) vs 50× HEAD, seeded schedule (default 20261208), one Windows integration test filter, artifact + summary; job fails if schedule incomplete or HEAD fails ≥1. Local: actionlint + schedule dry-run ×2 identical. Outcome A/B recorded by coordinator after push (not this agent).
- [x] **T-r9-N** Write `follow-ups.md` with N1–N4, N6 (review text + file:line); N5 rejected noted. No code for those.


---

# Tasks: k-race-monotonic-offer (r10 fix round)

Base HEAD `394ad5e88d2b044a34987925e35b4d3561c35b97` (tree `730f7cba58656f43bf296b2722d60dc51d6d4807`). Branch `cursor/k-race-ab`. Scope: r9 box-gate VERDICT.md F1–F6 (sha256 `0b360ed32c5cfc59fe0c7869d38af22c3682335ec3d79bab9f2547454f268681`); بن technical rulings 2026-12-13.

- [ ] **T-r10-1** [F1/F2/F4 / B2] Real GL2 RED→GREEN. C0 docs (this section). C1 RESET: remove gate `_sync`/locks, all r9 B2 `Test*` seams (`TestOnGateEnterForTests`, `TestHoldGateEnterForTests`, `TestReleaseGateEnterForTests`, `TestGateSyncForTests`, `TestInternetApplyGateForTests`, TimeoutException), and the `lock (_internetApplyGate)` around `ShouldSkipDequeuedCommand`; delete `KraceR9GateLockTests.cs` (never on origin `411ded1e`). C2 optional observation-only probe. C3 RED test (new file) 20/20 on own ids, zero timing windows. C4 GREEN gate self-lock (src only; test bytes identical to C3). Mutants M-R10-a/b/c. Entry-point audit in `red-green-log.md`.
- [ ] **T-r10-2** [F3] KioskRuntime dequeue lock: default REMOVE (done in C1). Gate self-locks; supersedes T-r9-2 apply-lock choice. Record former runtime lock REMOVED in `mutants.md`. No untested lock left.
- [ ] **T-r10-3** [F5 / R7] `krace-r7-flake` runs net48 with full CI firewall-integration setup (ExtraAllow, kiosk/guest env, TestHost, per-run cleanup, `ci-firewall-restore.ps1` + always-restore step). TDD pin test RED→GREEN on script/workflow shape. actionlint + pwsh parse + seed dry-run ×2. Outcome PENDING coordinator after GO push.
- [ ] **T-r10-4** [F6] Every cited B1/B2/mutant/20x/50x log inside handoff `logs/` (re-run B1 RED at `01e142b` in detached worktree). `red-green-log.md` r10 section cites handoff-relative paths only; no `/tmp` citations.
- [ ] **T-r10-5** Mutants runner re-anchored (R2 + M-R10-*); end-to-end `run-mutants.sh` + negative proof; AC-1 net48 kiosk/guard builds vs main warning counts; Core.Tests net10+net48 `-warnaserror`.
- [ ] **T-r10-6** VERIFY block 9 on final tree; handoff `/cursor/stores/bot/handoff/k-race-r10/` with patches, bundle, SHA256SUMS; STOP and WAIT (no push).
