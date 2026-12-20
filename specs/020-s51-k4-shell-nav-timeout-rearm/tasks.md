# Tasks: S51-K4 — Shell panel navigation-timeout re-arm

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/s51-k4-shell-nav-timeout-rearm`  
**Status**: Stage 1 — tasks written; **STOP before implement**.  
**Rule**: TDD — **RED tests first**, then GREEN allow-list only. Fence: `src/GameClub.Shell/**` + `tests/GameClub.Shell.Tests/**` (+ this specs dir). Zero sleeps. Zero regex/source-text proofs. Zero push / PR until GO.

---

## Phase 0 — Gate (before any product edit)

- [ ] T000 Confirm review-locked mutant list for MI-1..MI-9 + explicit `APPROVED: implement specs/020-s51-k4-shell-nav-timeout-rearm`
- [ ] T001 [P] Re-read allow-list / forbidden list in `plan.md`; working tree has no accidental product edits from Stage 1
- [ ] T002 [P] Confirm **0 open business questions** still holds; criteria sha256 unchanged

---

## Phase 1 — RED tests (no product green yet)

**Harness**: fake `IMonotonicClock` + existing-style `ManualScheduler` (`IPanelNavTimeoutScheduler`); assert scheduler due-ins, confirm counts, timed-out ids, offline callback counts, live handle count. Expect RED until Phase 2.

### US1 / US3 — survivor re-arm + per-nav consumed — `LoopbackPanelNavTimeoutCoordinatorTests.cs`

- [ ] T1.1 [P] [US1] Two pending loopbacks; complete newer; live timer re-armed for **oldest survivor remaining** (not cancelled, not fresh 10 s) (AC-2, MI-1, MI-2)
- [ ] T1.2 [P] [US1] Two pending; complete older; re-arm for remaining of new oldest (AC-2, MI-2)
- [ ] T1.3 [P] [US1] Last loopback completes → timer cancelled and stays cancelled (AC-2)
- [ ] T1.4 [US1] Survivor confirm fires exactly at 10 s of survivor monotonic age → one offline callback (AC-2, AC-4)
- [ ] T1.5 [US3] After A confirmed, re-arm for B; B deadline confirms once; A not double-fired (AC-4, AC-5, MI-5, MI-6)
- [ ] T1.6 [P] [US3] Second tick / sync `TryConfirmDue` for already-confirmed id does not re-trigger offline (AC-4, MI-5)

### US2 — monotonic — same suite or `MonotonicClockDeadlineTests.cs`

- [ ] T1.7 [P] [US2] ±1 h wall-irrelevant / monotonic-only: confirm age unchanged (AC-8, MI-3)
- [ ] T1.8 [P] [US2] ±10 s same (AC-8, MI-3)
- [ ] T1.9 [P] [US2] Registry age + timer now + confirm path share one fake clock instance (AC-8)

### US4 — orphan / close / steady / arm / early-tick

- [ ] T1.10 [P] [US4] Orphan/late completion does not cancel or re-arm live timer; offline/overlay untouched (AC-6, MI-7)
- [ ] T1.11 [P] [US4] `MarkClosed` then tick / completion re-arm / Arm → no-ops (AC-10, MI-8)
- [ ] T1.12 [US4] Server-down N cycles → offline count bounded (= timed-out navigations); ≤1 live timer always (AC-9)
- [ ] T1.13 [P] [US4] Arm on loopback starting only; non-loopback / offline `data:` never arm; Cancel-before-Schedule → single live handle (AC-1, MI-4)
- [ ] T1.14 [P] [US4] NavigatePanel defer while in-flight under deadline; newer starting re-arms from oldest without clearing older deadline (AC-7, AC-2)
- [ ] T1.15 [P] [US4] Adapt existing `early_tick_at_9_985s_rearms_for_remaining_time_and_shows_offline_at_10s` to monotonic fake clock **without weakening asserts** (AC-3, MI-9, AC-11)
- [ ] T1.16 [P] [US4] Existing `PendingLoopbackPanelNavigationExpiryPolicyTests`, `LoopbackPanelNavigationInFlightPolicyTests`, `PanelNavigationPendingRegistryTests`, remaining `LoopbackPanelNavTimeoutTimerTests` still compile/pass behavioural pins (AC-11) — update call sites for monotonic signatures only; asserts add-only

**Checkpoint**: Phase 1 tests exist and fail for the right reasons (RED). No Skip. No product green.

---

## Phase 2 — GREEN product (allow-list only)

### P1 Monotonic + registry + timer

- [ ] P2.1 Add `IMonotonicClock` + production Stopwatch (or TickCount64) adapter under `src/GameClub.Shell/Shell/`
- [ ] P2.2 Evolve `PanelNavigationPendingRegistry` to monotonic start timestamps + age via clock
- [ ] P2.3 Evolve `LoopbackPanelNavTimeoutTimer` to monotonic now; keep `RemainingUntilDeadline` / ArmCore Cancel-before-Schedule / early-tick logs
- [ ] P2.4 Link new `Shell/*.cs` files in `tests/GameClub.Shell.Tests.csproj`

### P2 Coordinator

- [ ] P2.5 Implement `LoopbackPanelNavTimeoutCoordinator` with starting / tracked-complete re-arm / orphan no-op / confirm-once / per-nav consumed / closed / survivor-after-confirm re-arm
- [ ] P2.6 Wire failure callback seam for offline count in tests; production → `HandleRunningPanelNavigationFailure`

### P3 MainWindow delegates

- [ ] P2.7 Replace `:508` UtcNow record + `:548-551` arm with coordinator starting path
- [ ] P2.8 Replace `:606-613` unconditional cancel with `OnTrackedLoopbackCompleted` (G1)
- [ ] P2.9 Keep orphan `:594-600` from touching timer (AC-6); close paths call `MarkClosed` (`:379-380`, `:2174-2175`)
- [ ] P2.10 Replace `:821-916` / `:1759-1777` confirm + defer to coordinator + monotonic now; remove deadline `DateTime.UtcNow`
- [ ] P2.11 Panel OK still clears timed-out set (`:725`) and cancels timer (AC-9)

### P4 Verify green

- [ ] P2.12 All new coordinator / monotonic tests green
- [ ] P2.13 Adapted existing timer/registry/expiry/in-flight tests green (no weakened asserts)
- [ ] P2.14 `scripts/agent/build.sh src/GameClub.Shell/GameClub.Shell.csproj` + `scripts/agent/test.sh tests/GameClub.Shell.Tests/GameClub.Shell.Tests.csproj` green on Linux net10.0
- [ ] P2.15 Diff fence check: only `src/GameClub.Shell/**`, `tests/GameClub.Shell.Tests/**`, `specs/020-*/**`

**Checkpoint**: AC-1..AC-11 behaviour green under fake clock/scheduler.

---

## Phase 3 — Mutants (after review lock)

- [ ] V1 Apply each locked MI-1..MI-9 mutant → RED on named test → revert → GREEN
- [ ] V2 Record RED/GREEN evidence paths under `specs/020-s51-k4-shell-nav-timeout-rearm/` (or review store) as required by parent
- [ ] V3 Full `scripts/agent/test.sh all` (net10.0) once at end; trailing LF / CRLF=0 on touched files

---

## Phase 4 — Polish

- [ ] T3.1 [P] Confirm no `DateTime.UtcNow`/`Now` remain on deadline arithmetic paths (logs exempt)
- [ ] T3.2 [P] Confirm test-only observables stay internal/read-only/side-effect free (AC-11)
- [ ] T3.3 Stop before push/PR until parent GO; Windows CI required on eventual PR head (SC-007)

---

## Dependencies & execution order

- Phase 0 blocks all product work.
- Phase 1 (RED) before Phase 2 (GREEN).
- P2.1–P2.4 before P2.5–P2.6 before P2.7–P2.11.
- Phase 3 mutants only after review-locked list.
- US1/US3 tests can be authored in parallel ([P]); US2 clock tests parallel; US4 adaptations parallel with care on shared registry API.

## Implementation strategy

1. Gate → RED coordinator scenarios for G1/G2/G3.
2. GREEN monotonic + registry + timer + coordinator.
3. Thin MainWindow wiring.
4. Adapt existing tests without loosening.
5. Kill locked mutants; full test run; wait for push GO.
