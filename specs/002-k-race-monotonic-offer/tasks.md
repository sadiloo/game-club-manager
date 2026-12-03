# Tasks: k-race-monotonic-offer

**Input**: `spec.md` v1.0.1 (بن clarifications 2026-12-04); `plan.md`

**Prerequisites**: Branch `cursor/k-race-fix`; base product code `0855ea0`. Spec commit `606295b`. **No implement** until `APPROVED: implement`.

**Organization**: **TDD** — each RED must fail on base before its GREEN. **DDD** — rules in `InternetOfferMonotonicGate` (or equivalent), not scattered in `KioskRuntime`. **No billing/money files.** New tests: **gates only, no sleeps**.

## Test posture on base `0855ea0`

| Kind | Tasks | Expectation before fix |
|------|-------|-------------------------|
| **RED** | T003–T008 | **FAIL** (or defect test already fails) |
| **CHARACTERIZATION** | T009–T012 | **PASS** — log in `red-green-log.md` |

---

## Phase 1: Setup

- [ ] **T001** Confirm toolchain: `scripts/agent/build.sh src/GameClub.Kiosk.Core/GameClub.Kiosk.Core.csproj`; note baseline `GameClub.Kiosk.Core.Tests` pass count (**228** expected).

- [ ] **T002** Add empty production stub `src/GameClub.Kiosk.Core/Internet/InternetOfferMonotonicGate.cs` (throws `NotImplementedException`) only if needed for compile of tests — prefer **tests first** referencing types that compile after T004 skeleton.

- [ ] **T003** Create `tests/GameClub.Kiosk.Core.Tests/KioskRuntimeInternetMonotonicOfferTests.cs` with shared helpers (`NoOpQueue`, `Command`, gate timeouts) matching `KioskRuntimeInternetVerdictTests` style.

---

## Phase 2: User Story 1 — v1 after v2 (P1)

### Tests (RED)

- [ ] **T004** [US1] **RED**: `PcInternet_monotonic_stale_v1_after_v2_no_extra_guard_apply` — sequence v1,v2 guard success; `TestOfferInternetCommandForTests(v1)`; assert `InternetApplyInvocationCountForTests == 2`, guard never called for second v1, `rejected_stale` published for v1, no extra worker generation applying v1. **No sleeps.**

- [ ] **T005** [US1] **RED**: Update or duplicate coverage so `PcInternet_command_offered_after_worker_exit_decision_applied_by_new_worker_without_overlap` includes explicit stale v1 offer after v2 final (if not covered by T004 alone). Expect **PASS** after GREEN.

### Implementation (GREEN — blocked)

- [ ] **T006** [US1] **GREEN**: Implement watermark + offer reject with synthetic `rejected_stale` in `InternetOfferMonotonicGate`; wire `OfferInternetCommand`. T004–T005 **PASS**.

---

## Phase 3: User Story 4 — Queue purge + dequeue (P1)

### Tests (RED)

- [ ] **T007** [US4] **RED**: `PcInternet_monotonic_purges_stale_from_queue_when_v2_decides` — v1 enqueued but blocked; v2 offered and decided; assert v1 never hits `TestGuardInternetApplyAsync`.

- [ ] **T008** [US4] **RED**: `PcInternet_monotonic_dequeue_skips_stale_without_guard` — force queue state where v1 remains at dequeue; assert skip + `rejected_stale` without guard.

### Implementation (GREEN — blocked)

- [ ] **T009** [US4] **GREEN**: `PurgeStaleFromQueue` on watermark advance; dequeue guard in worker loop. T007–T008 **PASS**.

---

## Phase 4: User Story 5 — Cross-epoch (P2)

### Tests (RED)

- [ ] **T010** [US5] **RED**: `PcInternet_monotonic_cross_epoch_issued_at_stale` — mirror cases from `PcInternetKioskCoreTests` / admission at **offer** layer.

- [ ] **T011** [US5] **RED**: `PcInternet_monotonic_invalid_issued_at_fail_closed` — missing/invalid `IssuedAtUtc` → `rejected_stale` + test audit callback invoked.

### Implementation (GREEN — blocked)

- [ ] **T012** [US5] **GREEN**: Cross-epoch checks via shared admission helper + audit hook. T010–T011 **PASS**.

---

## Phase 5: Regressions (CHARACTERIZATION)

- [ ] **T013** **CHARACTERIZATION**: Run `FullyQualifiedName~KioskRuntimeInternetVerdictTests` — all **PASS** after GREEN.

- [ ] **T014** **CHARACTERIZATION**: Run `PcInternet_transport_error_is_retried_and_reaches_guard` (all theory rows) — **PASS**.

- [ ] **T015** **CHARACTERIZATION**: `PcInternet_genuinely_stale_version_is_reported_rejected_stale` — still **PASS** (may exercise guard path; kiosk path must not weaken).

---

## Phase 6: Finish (implement token only)

- [ ] **T016** Wire watermark update in `PublishInternetReport` for all `guardDecided: true` paths (success, `apply_failed`, JSON errors).

- [ ] **T017** Heartbeat restart: assert watermark survives `StartAsync` on same instance (small test or extend US1).

- [ ] **T018** `scripts/agent/test.sh all` or full `GameClub.Kiosk.Core.Tests` — document pass count **228+N** in PR notes (future).

- [ ] **T019** Diff allow-list: only `GameClub.Kiosk.Core/**`, `tests/GameClub.Kiosk.Core.Tests/**`, specs — **no** `GameClub.Billing*`, `GameClub.Server*`, money paths.

---

## Coverage map

| FR | Tasks |
|----|-------|
| FR-001–003 | T004–T006, T013–T015 |
| FR-004 | T014 |
| FR-005–006 | T007–T009 |
| FR-007 | T010–T012 |
| FR-008 | T017 |
| FR-009 | T004–T011 (no sleep rule) |