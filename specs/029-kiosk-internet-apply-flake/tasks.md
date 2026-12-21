# Tasks: KioskRuntimeInternetApplyTests Windows net10.0 Flake (Conditional Test-Only)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/kiosk-internet-apply-flake`  
**Status**: Stage 3 implement complete (ADJ-1..ADJ-6). Specs+tests only; **0 src/**; no PR this agent.  
**Rule**: Stage 3 edits **tests only** under `tests/GameClub.Kiosk.Core.Tests/**` (+ this specs dir). **`0 src/**`** unless re-classified after AC-4 Windows failure. No Skip, retries, catch-ignore, timeout increases (≤ 2 s / 5 s), no `.Wait`/`.GetResult()` in new/changed code, no weakened FIFO/dedup/stop-restart asserts. Specs-only push this stage; **no PR** until parent GO for implement.

---

## Phase 0 — Gate (before any test edit)

- [ ] T000 Confirm explicit `APPROVED: implement specs/029-kiosk-internet-apply-flake` (mutants M-01..M-07 already locked in criteria)
- [ ] T001 [P] Re-read allow-list / forbidden list in `plan.md`; working tree has no accidental `src/**` edits from Stage 1
- [ ] T002 [P] Confirm **0 open business questions** still holds; criteria sha256 `4c495a30fd6ece92b30ad6fc7b12fd2bb1b6cedee9b3748cb238288825a76134` unchanged
- [ ] T003 [P] Confirm base ancestry includes `29596bb1a82975a36eca3cbbe0dae7015ac4e0ee`; Lane 1 Guard paths remain forbidden

---

## Phase 1 — Event-driven waits + AC-2 / AC-3 (primary file)

**File**: `tests/GameClub.Kiosk.Core.Tests/KioskRuntimeInternetApplyTests.cs`  
**Note**: Under conditional test-only, there is no product GREEN phase. Behavioural asserts stay; wait mechanism changes.

### US1 — AC-1 wait rewrite

- [ ] T1.1 [P] [US1] Replace wall-clock `WaitUntilAsync` (`:43-52`) usage for flake + sibling facts with event-driven TCS / bounded `WaitAsync` (budgets ≤ 2_000 / 5_000 matching today's sites) — **AC-1**
- [ ] T1.2 [P] [US1] Ensure no busy `Task.Yield` deadline spin and no sleep-as-wait remain as the primary wait for those facts — **AC-1**

### US1 — AC-2 FIFO

- [ ] T1.3 [P] [US1] FIFO fact: thread-safe order collection replacing `List<long> order` (`:133`) — **AC-2**
- [ ] T1.4 [P] [US1] FIFO fact: v2-entry TCS; assert not completed before `gates[0]` release; keep order `[1,2]`, invocation count 2, last report v2/`Error` null — **AC-2** / **M-03** / **M-05**
- [ ] T1.5 [P] [US1] FIFO fact: wait for second apply via event-driven signal (not Yield-spin `:158`) — **AC-1** / **AC-2**

### US1 — AC-3 stop/restart

- [ ] T1.6 [P] [US1] Stop/restart: keep `pipe_error` after dispose during in-flight apply — **AC-3** / **M-06**
- [ ] T1.7 [P] [US1] Stop/restart: event-driven ≥3 duplicate v1 beats with `applyCount == 1`; then v2 → `applyCount == 2`; no assert weakened — **AC-3** / **M-01** / **M-02** / **M-07**

### Regression pins

- [ ] T1.8 [P] Keep all 6 existing fact names and behavioural strength; only wait/collection mechanics may change — **FR-009**
- [ ] T1.9 [P] Rewrite remaining sibling `WaitUntilAsync` call sites in the class (`:95-97`, `:107`, `:161-163`, `:207`, `:230`, `:250`, `:327`, `:405`, `:485`) to event-driven bounded waits — **AC-1**

**Checkpoint**: Class compiles; Linux net10.0 filter green; no timeout constants increased; no Skip.

---

## Phase 2 — AC-4 product proof + AC-5/AC-6 hygiene

### US2 — AC-4

- [ ] T2.1 [US2] Add cadence-controlled fact using `TestHeartbeatIntervalDelayAsync` gate (never wall-clock cadence as proof) — **AC-4**
- [ ] T2.2 [US2] Fact proves offer-while-in-flight and/or drain-race offer applied exactly once FIFO (order + invocation count); may reuse drain seam `TestInternetApplyWorkerOnQueueDrainedAsync` / `TestOfferInternetCommandForTests` — **AC-4** / **M-02** / **M-03** / **M-04**
- [ ] T2.3 [US2] Document in test comment that Windows CI green on this fact finalizes TEST-ONLY classification; failure → re-classify PRODUCT / reopen `KioskRuntime.cs` — **AC-4**

### US3 — AC-5 / AC-6

- [ ] T2.4 [P] [US3] Review new/changed code: zero `.Wait` / `.GetResult()` on thread-pool threads — **AC-5**
- [ ] T2.5 [P] [US3] Confirm no Skip, retries, catch-ignore, timeout↑, weakened FIFO/dedup/stop-restart asserts — **AC-6**
- [ ] T2.6 [US3] **Conditional**: if AC-1/AC-4 still fail on Windows only due to latch hooks, convert `KioskHeartbeatPendingKickLatchTests` pool-blocking `ManualResetEventSlim.Wait` helpers (`:771`, `:857`, `:875`) to non-blocking gates — tests only — **AC-5**
- [ ] T2.7 [P] [US3] 10× local loop of `KioskRuntimeInternetApplyTests` + co-run with latch / Krace classes — **AC-6**

**Checkpoint**: AC-1..AC-5 satisfied locally; AC-6 local loops green; Windows CI still required for final AC-4/AC-6.

---

## Phase 3 — Mutants (scratch tree only)

- [ ] V1 Apply M-01 (skip queue dedup `:606-612`) → RED on AC-3 → restore GREEN
- [ ] V2 Apply M-02 (remove in-flight key `:601-604`) → RED on AC-3/AC-4 → restore GREEN
- [ ] V3 Apply M-03 (LIFO queue) → RED on AC-2/AC-4 → restore GREEN
- [ ] V4 Apply M-04 (`EnsureInternetApplyWorkerLocked` never restarts completed worker) → RED on AC-4 → restore GREEN
- [ ] V5 Apply M-05 (drop Nth dequeued command) → RED on AC-2 → restore GREEN
- [ ] V6 Apply M-06 (dispose omits `pipe_error`) → RED on AC-3 → restore GREEN
- [ ] V7 Apply M-07 (remove gate watermark check `:108-123`) → RED on AC-3 → restore GREEN
- [ ] V8 Confirm committed tree has **`0 src/**`** diff vs fence; only Core.Tests (+ specs) remain
- [ ] V9 `scripts/agent/build.sh` + `scripts/agent/test.sh` … `--filter "FullyQualifiedName~KioskRuntimeInternetApplyTests"` green (Linux net10.0)
- [ ] V10 Full `scripts/agent/test.sh all` (net10.0) once at end; trailing LF / CRLF=0 on touched files

---

## Phase 4 — Polish / CI fence

- [ ] T3.1 [P] Diff fence check: only `tests/GameClub.Kiosk.Core.Tests/**` + `specs/029-kiosk-internet-apply-flake/**`
- [ ] T3.2 [P] Confirm classification note: CONDITIONAL TEST-ONLY pending Windows AC-4; no Guard/Server/installer/`.github`
- [ ] T3.3 Stop before product/`src` edits; Windows job `windows net48 and net10` must be green on exact SHA for AC-4 finality + AC-6
- [ ] T3.4 No PR until parent GO for implement / product PR policy

---

## Dependencies & execution order

- Phase 0 blocks all test edits.
- Phase 1 (AC-1..AC-3 rewrite) before Phase 2 AC-4 (AC-4 may share helpers from Phase 1).
- T2.6 only after Windows evidence that latch hooks are the remaining cause.
- Phase 3 mutants only after green AC suite locally.
- US1 tasks T1.1–T1.9 can be authored in parallel where they touch disjoint helpers ([P]).

## Implementation strategy

1. Gate → rewrite waits (AC-1) on FIFO + stop/restart first (known flake lines `:158`, `:241`).
2. Strengthen FIFO collection + pre-release v2 assert (AC-2); keep AC-3 pins.
3. Rewrite sibling waits in the same class.
4. Add AC-4 cadence-controlled fact.
5. Hygiene review (AC-5/AC-6); optional latch hook conversion only if needed.
6. Scratch mutants M-01..M-07; restore; full test run; wait for push/PR GO.
