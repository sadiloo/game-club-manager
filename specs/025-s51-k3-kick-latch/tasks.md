# Tasks: S51-K3 FU-1 — Pending-Kick Latch

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/s51-k3-kick-latch`  
**Status**: Stage 1 — tasks written; **STOP before implement**.  
**Rule**: TDD — **RED tests first**, then GREEN allow-list only. Fence: `src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs` + `tests/GameClub.Kiosk.Core.Tests/**` (+ this specs dir). Zero sleeps-as-proof for new ACs. Zero regex/source-text proofs. Specs-only push this stage; **no PR** until parent GO for implement.

---

## Phase 0 — Gate (before any product edit)

- [ ] T000 Confirm explicit `APPROVED: implement specs/025-s51-k3-kick-latch` (mutants M-01..M-11 already locked in criteria)
- [ ] T001 [P] Re-read allow-list / forbidden list in `plan.md`; working tree has no accidental product edits from Stage 1
- [ ] T002 [P] Confirm **0 open business questions** still holds; criteria sha256 `b3ac67c695138f6cd22afa2502eb7c4983918b85cb08937e34bf66479701f7e1` unchanged
- [ ] T003 [P] Confirm base still `187d27a178908a7bbbe29fbec28a4aa5e1d64848` ancestry / no Lane 1 overlap in intended diff

---

## Phase 1 — RED tests (no product green yet)

**Harness**: `FakeKioskHubTransport` + existing `WaitUntil` / TCS helpers; collection `kiosk-heartbeat-kick`. New facts in `KioskHeartbeatConnectedKickTests.cs` or sibling `KioskHeartbeatPendingKickLatchTests.cs` in the same collection. Expect RED until Phase 2 (hooks missing / latch missing on base).

### US1 — Pre-publish + Dekker

- [ ] T1.1 [P] [US1] AC-1: hold loop in before-publish hook; raise Connected; release; assert next Invoke without 60 s seam completing (M-01, M-02, M-03)
- [ ] T1.2 [P] [US1] AC-2: kick thread sets latch, reads null CTS, held in before-cancel hook; loop publishes+checks latch; release only on park or next Invoke start; assert prompt Invoke (M-08)

### US2 — Coalesce / no spin / in-flight

- [ ] T1.3 [P] [US2] AC-3 parked-wake: one Connected while parked in 60 s seam → exactly +1 Invoke → delay-entry increments again while Invoke count stays +1; later kick → exactly +1 more (M-04, M-05)
- [ ] T1.4 [P] [US2] AC-3 fast-path: after AC-1-style pre-publish kick → exactly +1 then park (M-04)
- [ ] T1.5 [P] [US2] AC-4: N≥3 Connected inside one pre-publish window → exactly one immediate extra Invoke then park (M-10)
- [ ] T1.6 [P] [US2] AC-5: hold Invoke; Connected; max concurrent = 1; after release park with `HeartbeatCallCount == 1` (no latched second) (M-07)

### US3 — Restart / steady / dispose / stop

- [ ] T1.7 [P] [US3] AC-6: latch via Connected under `TestSingleHeartbeatIteration`; Stop; clear flag; Start; first Invoke then park (not immediate +2) (M-06)
- [ ] T1.8 [P] [US3] AC-7: no kick; delay seam receives configured `TestHeartbeatInterval` and parks; Invoke stable while parked (M-11)
- [ ] T1.9 [P] [US3] AC-8: dispose captured CTS inside before-cancel hook; `TestRaiseConnectionStatusForTests(Connected)` throws nothing; loop continues (M-09)
- [ ] T1.10 [P] [US3] AC-9: set latch pending then StopAsync/DisposeAsync → no Invoke after stop; no unobserved exception

### Regression pins (must stay green / unweakened)

- [ ] T1.11 [P] Keep existing 7 `KioskHeartbeatConnectedKickTests` facts compiling and asserting as on base (exact +3, max concurrent 1, stop-then-connected, etc.) — do not weaken

**Checkpoint**: Phase 1 tests exist and fail for the right reasons (RED). No Skip. No product green.

---

## Phase 2 — GREEN product (`KioskRuntime.cs` only)

### P1 Seams + field

- [ ] P2.1 Add `private int _heartbeatKickPending`
- [ ] P2.2 Add `internal Action? TestHeartbeatDelayBeforePublishHook` and `internal Action<CancellationTokenSource?>? TestHeartbeatKickBeforeCancelHook` (default null)
- [ ] P2.3 `StartAsync`: `Interlocked.Exchange(ref _heartbeatKickPending, 0)` next to `_heartbeatIntervalCts` reset

### P2 RequestHeartbeatKick

- [ ] P2.4 Keep disposed/stopped/`_heartbeatCts` and in-flight early returns **before** latch set
- [ ] P2.5 After guards: Exchange latch=1 → `Volatile.Read` CTS → before-cancel hook → `Cancel` in existing ODE catch (Dekker order)

### P3 DelayHeartbeatIntervalAsync

- [ ] P2.6 Invoke before-publish hook; publish linked CTS via `Volatile.Write` / `Interlocked.Exchange`
- [ ] P2.7 After publish: if `Interlocked.Exchange(ref _heartbeatKickPending, 0) != 0` return (finally dispose/null)
- [ ] P2.8 Else await delay; on kick-OCE clear latch; outer `ct` cancel unchanged; finally dispose/null

### P4 Verify green

- [ ] P2.9 All new AC-1..AC-9 facts green
- [ ] P2.10 All 7 existing kick facts green without weakened asserts
- [ ] P2.11 `scripts/agent/build.sh src/GameClub.Kiosk.Core/GameClub.Kiosk.Core.csproj` + `scripts/agent/test.sh tests/GameClub.Kiosk.Core.Tests/GameClub.Kiosk.Core.Tests.csproj --filter "FullyQualifiedName~KioskHeartbeat"` green on Linux net10.0
- [ ] P2.12 Diff fence check: only `KioskRuntime.cs`, `tests/GameClub.Kiosk.Core.Tests/**`, `specs/025-*/**`

**Checkpoint**: AC-1..AC-9 behaviour green under TCS seams; existing 7 green.

---

## Phase 3 — Mutants (locked list)

- [ ] V1 Apply each M-01..M-11 mutant → RED on named AC (or existing +3 for M-05) → revert → GREEN
- [ ] V2 Record RED/GREEN evidence as required by parent/reviewer
- [ ] V3 `dotnet build GameClub.linux.slnf -c Release -warnaserror` + `dotnet test tests/GameClub.Kiosk.Core.Tests -c Release -f net10.0 --filter "Category!=MutantRed"`
- [ ] V4 Full `scripts/agent/test.sh all` (net10.0) once at end; trailing LF / CRLF=0 on touched files

---

## Phase 4 — Polish

- [ ] T3.1 [P] Confirm hooks null-by-default; no production call sites set them
- [ ] T3.2 [P] Confirm latch never set on in-flight path; StartAsync reset present; OCE + fast-path both clear
- [ ] T3.3 Confirm 0 server / migration / UI / `.github` / Lane 1 files in diff
- [ ] T3.4 Stop before product PR until parent GO; Windows net48 + kiosk integration required on eventual PR head (SC-007)

---

## Dependencies & execution order

- Phase 0 blocks all product work.
- Phase 1 (RED) before Phase 2 (GREEN).
- P2.1–P2.3 before P2.4–P2.5 before P2.6–P2.8.
- Phase 3 mutants only after green AC suite.
- US1/US2/US3 RED facts can be authored in parallel ([P]).

## Implementation strategy

1. Gate → RED AC-1/AC-2 (prove lost pre-publish kick on base).
2. RED remaining AC-3..AC-9.
3. GREEN latch + hooks + StartAsync reset in `KioskRuntime.cs` only.
4. Keep existing 7 facts unweakened.
5. Kill M-01..M-11; full test run; wait for push/PR GO.
