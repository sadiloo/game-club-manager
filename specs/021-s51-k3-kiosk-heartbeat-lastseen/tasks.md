# Tasks: S51-K3 — Kiosk Heartbeat & `LastSeen` Recovery After Server Restart

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/s51-k3-kiosk-heartbeat-lastseen`  
**Status**: Stage 1 — tasks written; **STOP before implement**.  
**Rule**: TDD — **RED tests first**, then GREEN allow-list only. Fence: plan.md Stage 3 allow-list. **Zero** edits to `OperatorBillService.cs` / PR #110 paths. Zero sleeps in unit correctness. Zero regex/source-text proofs. Zero push / PR until GO.

---

## Phase 0 — Gate (before any product edit)

- [ ] T000 Confirm review-locked mutant list for MI-1..MI-10 + explicit `APPROVED: implement specs/021-s51-k3-kiosk-heartbeat-lastseen`
- [ ] T001 [P] Re-read allow-list / forbidden list in `plan.md`; working tree has no accidental product edits from Stage 1
- [ ] T002 [P] Confirm **0 open business questions** still holds; criteria sha256 `4dbb3cff8ff68542f357bfc00616c72291a80f119b8b39e7545582fcab8dde4c` unchanged
- [ ] T003 [P] Confirm Option A fence: `git diff --name-only` will never include `OperatorBillService.cs`, Billing, `MemberBillComposer.cs`, `S51_12_*`, `S51_15_*`, or other PR #110 paths

---

## Phase 1 — RED tests (no product green yet)

**Harness**: Server — fake `IClock` + fake `IKioskServerProcessStartClock`, existing DB isolation. Core — fake transport, `TestDelayAsync`, `TestHeartbeatInterval`. Expect RED until Phase 2.

### US1 — restart fence + first contact — Server tests

- [ ] T1.1 [P] [US1] `KioskLastSeenConnectivity`: LastSeen before process start → not connected even if within wall 15 s (AC-1, MI-1, MI-2)
- [ ] T1.2 [P] [US1] LastSeen ≥ process start and within 15 s of now → connected (AC-1)
- [ ] T1.3 [P] [US1] LastSeen ≥ process start but older than 15 s → not connected (AC-1)
- [ ] T1.4 [US1] `SessionInternetSupport.IsKioskConnectedAsync` uses shared rule / process start (AC-1, MI-3) — DB-backed
- [ ] T1.5 [P] [US1] Free-use live-contact: pre-start LastSeen treated as not live; post-start LastSeen still respects 180 s NoContact (AC-1, MI-3)
- [ ] T1.6 [US1] Authenticated HTTP contact after restart writes LastSeen when stored value is before process start even if age &lt; 30 s (AC-2, MI-4)
- [ ] T1.7 [P] [US1] Hub Heartbeat after restart sets LastSeen ≥ start and flips connected on next read (AC-2)

### US2 — Connected kick + stop — Core tests

- [ ] T1.8 [P] [US2] Transition to Connected triggers one immediate Heartbeat Invoke (no full interval wait) (AC-3, MI-5)
- [ ] T1.9 [P] [US2] N Connected events → ≤N kicks; one heartbeat loop; one Invoke in flight; HeartbeatLoopStartCount bounded (AC-3, MI-6)
- [ ] T1.10 [P] [US2] StopAsync/Dispose → kick no-op; no further Invokes; no leaked CTS/Task; StartAsync after Stop → exactly one supervisor (AC-8, MI-7)

### US3 — session continuity — Core tests

- [ ] T1.11 [P] [US3] Across reconnect, SessionId still sent on Heartbeat; `_sessionId` not cleared by Connected alone (AC-5, MI-10)
- [ ] T1.12 [P] [US3] After session clear, first matching ack adopts only (Locked); Playing on following ack — never Playing on that first matching ack (AC-5)

### US4 — monotonic NoResponse + down-state + regression

- [ ] T1.13 [P] [US4] ±1 h wall-clock jump does not create/hide NoResponse when monotonic ack age unchanged (AC-7, MI-8)
- [ ] T1.14 [US4] Server-down fake-time window: attempts ≤1 per interval (+ ≤1 Connected kick); supervisor gap ≥100 ms; HeartbeatTransportFailed 30 s debounce kept; failures reset on successful ack (AC-6, MI-9)
- [ ] T1.15 [P] [US4] Existing `two_heartbeat_failures_without_stale_ack_show_no_server_response` and related ReconnectCore / status pins still pass without weakened asserts (AC-9) — call-site updates add-only
- [ ] T1.16 [P] [US4] Existing Server `KioskFixR1..R7` + `KioskHttpLastSeenContactTests` behavioural pins stay compilable/pass with add-only asserts (AC-9)

### US2 / AC-4 — Windows K12 (authored in Stage 3; may stay machine-gated)

- [ ] T1.17 [US2] Windows integration: real server process restart while paired kiosk runs — log evidence for (1) not connected before first post-restart heartbeat (2) connected within AC-4 bound after listening (3) ≥1 ack (4) no re-pair; harness exit code/result not rewritten (AC-4, SC-005); DEV-28 named if seen (FR-014)

**Checkpoint**: Phase 1 tests exist and fail for the right reasons (RED). No Skip. No product green.

---

## Phase 2 — GREEN product (allow-list only)

### P1 Server shared rule + DI

- [ ] P2.1 Add `IKioskServerProcessStartClock` + `KioskServerProcessStartClock` under `src/GameClub.Server/Kiosk/` (capture once)
- [ ] P2.2 Add `KioskLastSeenConnectivity` shared pure rule (IsConnected + EffectiveLastContactUtc or equivalent)
- [ ] P2.3 Register process-start clock singleton in `ServerApplication.cs`

### P2 In-lane call sites + middleware

- [ ] P2.4 Wire `SessionInternetSupport.IsKioskConnectedAsync` to shared rule + process start (remove local 15 s-only copy)
- [ ] P2.5 Fence free-use live contact via `KioskFreeUseReadModel` / report service (pre-start LastSeen not live)
- [ ] P2.6 `KioskDeviceAuthMiddleware`: write LastSeen when stored value &lt; process start even if age &lt; 30 s

### P3 Kiosk Core

- [ ] P2.7 Connected kick in `KioskRuntime` (prompt Invoke; no second concurrent loop; CTS linked to stop)
- [ ] P2.8 Record monotonic last-ack; update `KioskStationStatus` NoResponse path to monotonic age (keep UTC for display/logs if needed)
- [ ] P2.9 Preserve down-state pacing (≥100 ms supervisor; interval delay on failure path; 30 s transport-fail debounce; reset failures on ack)
- [ ] P2.10 Preserve SessionId across reconnect; leave adopt→Playing order unchanged

### P4 Verify green + fence

- [ ] P2.11 All new Server fence / HTTP / heartbeat-flip tests green
- [ ] P2.12 All new Core kick / monotonic / pacing / session tests green
- [ ] P2.13 Adapted existing Core + Server suites green (no weakened asserts)
- [ ] P2.14 `scripts/agent/build.sh` for Server + Kiosk.Core; `scripts/agent/test.sh` targeted projects green on Linux net10.0; net48 Kiosk.Core compile
- [ ] P2.15 Diff fence check: **zero** PR #110 / `OperatorBillService.cs` / Billing / `S51_12_*` / `S51_15_*` paths; only allow-list + specs

**Checkpoint**: AC-1..AC-9 behaviour green under fakes; Windows T1.17 ready for CI on eventual PR head.

---

## Phase 3 — Mutants (after review lock)

- [ ] V1 Apply each locked MI-1..MI-10 mutant → RED on named test → revert → GREEN
- [ ] V2 Record RED/GREEN evidence paths under `specs/021-s51-k3-kiosk-heartbeat-lastseen/` (or review store) as required by parent
- [ ] V3 Full `scripts/agent/test.sh all` (net10.0) once at end; trailing LF / CRLF=0 on touched files

---

## Phase 4 — Polish

- [ ] T3.1 [P] Confirm no in-lane private “≥ now−15 s” copies remain outside `KioskLastSeenConnectivity`
- [ ] T3.2 [P] Confirm `OperatorBillService.cs` untouched; document post-#110 one-line follow-up still outstanding for grid AC-1 completeness
- [ ] T3.3 [P] Confirm test-only observables stay internal/read-only/side-effect free where introduced
- [ ] T3.4 Stop before push/PR until parent GO; Windows CI + ubuntu net10 required on eventual PR head (SC-007); DEV-28 named if seen

---

## Dependencies & execution order

- Phase 0 blocks all product work.
- Phase 1 (RED) before Phase 2 (GREEN).
- P2.1–P2.3 before P2.4–P2.6; P2.7–P2.10 can proceed in parallel with Server once Core RED tests exist.
- T1.17 Windows proof runs on Windows CI / Windows agent; Linux authors the test source.
- Phase 3 mutants only after review-locked list.
- US1 Server tests [P] where separate files; US2/US3/US4 Core tests [P] with care on shared runtime seams.

## Implementation strategy

1. Gate → RED Server fence + HTTP throttle + Core kick/monotonic/session tests.
2. GREEN shared rule + DI + in-lane wiring + middleware.
3. GREEN Connected kick + monotonic NoResponse + pacing/session pins.
4. Adapt existing suites without loosening.
5. Kill locked mutants; full test run; wait for push GO; Windows K12 on PR head.
