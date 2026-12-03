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

- [ ] **T001** Toolchain + baseline: `scripts/agent/build.sh` Core; record Kiosk count **228** (re-run if base moves).

- [ ] **T002** **CHARACTERIZATION** (done r2): `tests/GameClub.Server.Tests/KRaceMonotonicOfferServerCharacterizationTests.cs` — stale v1 `rejected_stale` after v2 applied; station not pending; grid not pending; ack still lists `DesiredVersion` **2**. **PASS** — log above.

- [ ] **T003** Create `tests/GameClub.Kiosk.Core.Tests/KioskRuntimeInternetMonotonicOfferTests.cs` (helpers mirror `KioskRuntimeInternetVerdictTests`).

---

## Phase 2: RED — monotonic offer + watermark inputs (no GREEN until Phase 6)

### Core defect + M1 + Q2 + Q7

- [ ] **T004** [US1] **RED**: `PcInternet_monotonic_stale_v1_after_v2_no_extra_guard_apply` — v1,v2 guard success; offer v1 again → exactly **2** guard applies, **no** third gen applying v1, synthetic `rejected_stale` for v1 without guard.

- [ ] **T004b** [US1] **RED** (**M1**): same fixture — after synthetic stale v1 report, **v2 success remains authoritative**: `LastInternetReportForTests` still v2 decided (`On`, `Error` null); test hook for heartbeat payload / `InternetApplied` on next beat still reflects v2 terminal state (not masked by v1 stale row).

- [ ] **T005** [Q2] **RED**: `PcInternet_monotonic_transport_error_v1_then_v2_decided_then_v1_offer_is_stale` — v1 `guardDecided:false` transport error; v2 guard-decided success; re-offer v1 → `rejected_stale`, **no** guard call (transport retry for v1 allowed **only before** v2 decided).

- [ ] **T006** [Q7] **RED**: `PcInternet_monotonic_apply_failed_v5_then_v3_offer_is_stale` — v5 guard-decided `apply_failed`; offer v3 → `rejected_stale`, no guard call.

### Each `guardDecided:true` watermark path (RED only)

- [ ] **T007** **RED**: `PcInternet_monotonic_success_watermark_blocks_older_offer` — v2 success raises watermark; offer v1 → stale without guard (narrower than T004 if split).

- [ ] **T008** **RED**: `PcInternet_monotonic_guard_json_error_watermark_blocks_older_offer` — guard JSON error (`err` field, `guardDecided:true`) for v4; offer v3 → stale without guard.

### Queue + dequeue (Q4)

- [ ] **T009** [US4] **RED**: `PcInternet_monotonic_purges_stale_from_queue_when_watermark_rises`.

- [ ] **T010** [US4] **RED**: `PcInternet_monotonic_dequeue_skips_stale_without_guard`.

### Heartbeat restart (Q5) — RED before GREEN

- [ ] **T011** **RED**: `PcInternet_monotonic_watermark_survives_heartbeat_start_async` — guard-decided v2; `StartAsync` heartbeat restart on **same** instance; offer v1 → stale without guard (watermark retained).

### Cross-epoch (Q6)

- [ ] **T012** **RED**: `PcInternet_monotonic_cross_epoch_issued_at_stale_at_offer`.

- [ ] **T013** **RED**: `PcInternet_monotonic_invalid_issued_at_fail_closed` — missing/invalid `IssuedAtUtc` → `rejected_stale` + auditable test hook.

### Legacy defect test

- [ ] **T014** **RED** (pre-GREEN): `PcInternet_command_offered_after_worker_exit_decision_applied_by_new_worker_without_overlap` — must **fail** on base (4 applies) until GREEN; **pass** after monotonic fix.

---

## Phase 3: RED posture check

- [ ] **T015** Run all Phase 2 filters on **0855ea0-class code without GREEN** — expect T004–T014 **FAIL** (except T002 server char **PASS**). Record in `red-green-log.md`.

---

## Phase 4: GREEN — blocked (implement token)

Pair each RED cluster with explicit GREEN; **do not start** without `APPROVED: implement`.

- [ ] **T016** [GREEN] Implement `InternetOfferMonotonicGate` + offer path synthetic `rejected_stale` (T004–T008, T005–T007).

- [ ] **T017** [GREEN] Wire watermark updates on **every** `PublishInternetReport(..., guardDecided: true)` — success, `apply_failed`, JSON errors (moved from old “finish” T016).

- [ ] **T018** [GREEN] Queue purge on watermark rise + dequeue skip (T009–T010).

- [ ] **T019** [GREEN] Heartbeat `StartAsync` watermark retention (T011).

- [ ] **T020** [GREEN] Cross-epoch + invalid `IssuedAtUtc` fail-closed + audit hook (T012–T013).

- [ ] **T021** [GREEN] Integrate + `PcInternet_command_offered_after_worker_exit…` **PASS** (T014).

---

## Phase 5: CHARACTERIZATION (after GREEN)

- [ ] **T022** `KioskRuntimeInternetVerdictTests` — all **PASS**.

- [ ] **T023** `PcInternet_transport_error_is_retried_and_reaches_guard` (all theories) — **PASS**.

- [ ] **T024** `PcInternet_genuinely_stale_version_is_reported_rejected_stale` — **PASS**.

- [ ] **T025** Re-run **T002** server characterization — **PASS**.

- [ ] **T026** Full `GameClub.Kiosk.Core.Tests` — expect **228 + N** (N = new kiosk tests ~10–12).

---

## Phase 6: Finish (implement token)

- [ ] **T027** Diff allow-list: `GameClub.Kiosk.Core/**`, `tests/GameClub.Kiosk.Core.Tests/**`, specs — **no** `GameClub.Billing*`, **no** `src/GameClub.Server/**` product changes (T002 test file already merged as characterization-only).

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