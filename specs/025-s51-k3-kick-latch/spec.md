# Feature Specification: S51-K3 FU-1 — KioskRuntime.RequestHeartbeatKick Pending-Kick Latch

**Feature Branch**: `cursor/s51-k3-kick-latch` (git); SpecKit dir `specs/025-s51-k3-kick-latch` (`024` reserved by parallel Lane 1 `cursor/s51-k3-grid-fence`)

**Created**: 2026-12-20

**Status**: Stage 1 — specify + clarify + plan + tasks + analyze complete. **STOP before `implement`.** Single push of specs only; **no PR**.

**Input**: Locked Pre-Spec Criteria (`/cursor/stores/bot/s51-k3-kick-latch/criteria.md`, sha256 `b3ac67c695138f6cd22afa2502eb7c4983918b85cb08937e34bf66479701f7e1`) — **AC-1..AC-9**, **M-01..M-11**, locked Dekker-ordered latch design verbatim.

**Base commit**: `187d27a178908a7bbbe29fbec28a4aa5e1d64848` (`main`)

**Scope fence (Stage 3)**:
- **App code**: `src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs` ONLY (`netstandard2.0;net10.0` — Dekker-ordered `Interlocked` pending-kick latch + null-by-default internal test hooks).
- **Tests**: `tests/GameClub.Kiosk.Core.Tests/**` ONLY (`net10.0;net48` — keep all 7 existing `KioskHeartbeatConnectedKickTests` green and unweakened; cover AC-1..AC-9; kill M-01..M-11 via real behavioural tests; **zero** source-regex proofs).
- **Forbidden**: 0 server edits, 0 migrations, 0 UI (Kiosk WPF/Shell/operator wwwroot), 0 `.github`, 0 overlap with Lane 1 (`OperatorBillService.cs` + `tests/GameClub.Server.Tests/**`).

**Product / UX**: No new operator-facing or kiosk-facing copy, panels, or screens. Heartbeat interval remains the existing default (`TestHeartbeatInterval` = 5 s in production path). In-flight Connected kicks stay dropped (prior K3 M-11 lock).

---

## Goal

Close the Connected-kick race where a kick that lands after the heartbeat `Invoke` ends but before `DelayHeartbeatIntervalAsync` publishes `_heartbeatIntervalCts` is a no-op `Cancel` on a null CTS, so the loop sleeps a full interval. Introduce a Dekker-ordered `Interlocked` pending-kick latch so a pre-publish kick is never lost, coalesces to exactly one prompt Invoke, never spins, never latches while Invoke is in flight, clears on restart/shutdown, and is proven by deterministic behavioural tests that kill M-01..M-11.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `187d27a178908a7bbbe29fbec28a4aa5e1d64848` (`git rev-parse HEAD`) |
| Criteria hash | **PASS** — sha256 `b3ac67c695138f6cd22afa2502eb7c4983918b85cb08937e34bf66479701f7e1` |
| Feature dir | **PASS** — `specs/025-s51-k3-kick-latch` (`024` reserved) |
| Git branch | **PASS** — `cursor/s51-k3-kick-latch` |
| Goal already met on base? | **NO** — see ground truth |
| Lane 1 overlap | **PASS** — `OperatorBillService.cs` / `tests/GameClub.Server.Tests/**` forbidden |

### Observed `main` (`187d27a1`) ground truth (read-only)

| Claim | Confirmed |
| --- | --- |
| `_heartbeatIntervalCts` field | `KioskRuntime.cs:30` |
| `_disposed` / `_stopped` / `_heartbeatInvokeInFlight` | `:38` / `:39` / `:42` |
| `TestHeartbeatIntervalDelayAsync` seam | `:115` |
| `TestSingleHeartbeatIteration` | `:119` |
| `HeartbeatLoopStartCount` | `:123` |
| `TestHeartbeatInterval` default 5 s | `:125` |
| `ForwardConnectionStatus` → Connected kick | `:252-274` (kick at `:265`) |
| `RequestHeartbeatKick` (disposed/stopped/`_heartbeatCts`; in-flight drop `:287`; Cancel + ODE `:292-298`) | `:280-299` — **no latch today** |
| `TestRaiseConnectionStatusForTests` | `:301-302` |
| `StartAsync` resets `_heartbeatIntervalCts` | `:322-324` — **no `_heartbeatKickPending` reset** |
| `StopAsync` Cancel interval CTS | `:345` (`:355`) |
| `RunHeartbeatAsync` in-flight flag around Invoke; Delay `:508` | `:450-510` |
| `DelayHeartbeatIntervalAsync` publish `:514-516`, delay `:520-521`, kick-OCE `:523`, finally dispose/null `:529-530` | `:512-532` — **publish then delay; no latch consume** |
| `DisposeAsync` cancel `:909`, dispose `:956` | `~900-960` |
| `InternalsVisibleTo` Tests | `GameClub.Kiosk.Core.csproj:4` |
| TFMs | Core `netstandard2.0;net10.0`; Tests `net10.0;net48` |
| Existing kick suite (7 facts) | `KioskHeartbeatConnectedKickTests.cs` + collection `KioskHeartbeatKickCollection` |
| Race defect | Kick after Invoke clears in-flight and before interval CTS publish → `_heartbeatIntervalCts` is null → Cancel no-op → full interval sleep (QA FU-1) |

Existing `KioskHeartbeatConnectedKickTests` facts (all MUST stay green, unweakened):

1. `connected_kick_invokes_heartbeat_before_interval_elapses`
2. `n_connected_events_wake_existing_loop_without_second_loop` (exactly +3)
3. `kick_while_invoke_in_flight_does_not_start_parallel_invoke`
4. `stop_async_then_connected_does_not_invoke`
5. `down_state_attempts_use_interval_delay`
6. `consecutive_failures_reset_on_ack`
7. `reconnect_keeps_session_id_on_heartbeat_request`

---

## Clarifications

### `/speckit.clarify` — 2026-12-20

**0 open business questions.**

Rationale (locked criteria § “Business ambiguities: 0” + locked design):

- Pending-kick latch algorithm, Dekker order (latch then read/cancel), coalescing (flag not counter), in-flight drop (do **not** latch while Invoke is in flight — prior K3 M-11), StartAsync reset, kick-OCE latch clear, and null-by-default test hooks are all **locked**.
- No new product, UX, or Persian UI copy decisions.
- No `[NEEDS CLARIFICATION]` markers remain.
- No `clarify-questions.md` produced.

---

## Gaps addressed

| ID | Defect | Spec response |
| --- | --- | --- |
| **FU-1 / Race** | Connected kick between Invoke end and interval CTS publish is a no-op Cancel | **AC-1 / AC-2** — latch set before Cancel; delay consumes latch after publish for fast path |
| **Lost wakeup (Dekker)** | Cancel-before-latch or check-before-publish loses the kick | **AC-2 / M-08 / M-02** — locked order |
| **Spin / double** | Uncleared latch or counter semantics cause tight re-entry | **AC-3 / AC-4** — Exchange clear on fast path + OCE; flag not counter |
| **In-flight** | Latched kick while Invoke held would force immediate second Invoke | **AC-5 / M-07** — in-flight guard before latch set |
| **Stale latch across restart** | Latched-but-unconsumed kick survives Stop/Start | **AC-6 / M-06** — StartAsync resets latch |
| **Dispose / stop** | Cancel on disposed CTS / pending latch on shutdown | **AC-8 / AC-9 / M-09** — ODE catch kept; stop/dispose end loop |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Pre-publish Connected kick is not lost (Priority: P1)

As a kiosk whose SignalR transport just became Connected in the window after a heartbeat Invoke completed and before the interval CTS is published, the existing heartbeat loop MUST start the next Invoke promptly (no full interval park). A Dekker interleave where the kick sets the latch, reads null CTS, and is held before Cancel, while the loop publishes then consumes the latch, MUST also produce a prompt Invoke — never a full-interval sleep.

**Why this priority**: Direct fix for FU-1 / the lost Connected kick.

**Independent Test**: Deterministic TCS seams via `TestHeartbeatDelayBeforePublishHook` + `TestHeartbeatKickBeforeCancelHook` + `TestHeartbeatIntervalDelayAsync` with a 60 s parked interval that must never elapse; assert next `HeartbeatCallCount` advances without the delay completing (**AC-1**, **AC-2**, **M-01..M-03**, **M-08**).

**Acceptance Scenarios**:

1. **Given** Invoke completed and the loop is held in `TestHeartbeatDelayBeforePublishHook` before CTS publish, **When** Connected is raised, **Then** after the hook releases and publish+latch-check run, the next Invoke starts promptly; the 60 s interval seam never completes (**AC-1**, **M-01**, **M-02**, **M-03**).
2. **Given** the kick thread has set the latch and read null CTS and is held in `TestHeartbeatKickBeforeCancelHook`, **When** the loop publishes and checks the latch, then the kick thread is released only when the loop parks or starts the next Invoke, **Then** the next Invoke starts without a full-interval park (**AC-2**, **M-08**).

---

### User Story 2 — Coalescing, no spin, in-flight drop (Priority: P1)

As a kiosk receiving one or many Connected kicks around one interval boundary, exactly one extra Invoke MUST occur per consumed wake, then the loop MUST park again. N kicks in one pre-publish window coalesce to one. A kick while Invoke is in flight MUST stay dropped (max concurrent Invoke = 1; no latched immediate second Invoke after release).

**Why this priority**: Prevents tight spin (M-04/M-05/M-10) and preserves the locked in-flight-drop policy (M-07 / prior K3 M-11).

**Independent Test**: Count Invokes and delay-entry increments with TCS parking; N≥3 Connected in pre-publish window; hold Invoke via `HeartbeatHandler` then Connected (**AC-3**, **AC-4**, **AC-5**).

**Acceptance Scenarios**:

1. **Given** one Connected kick wakes a parked interval (or the AC-1 fast path), **When** the loop returns to Delay, **Then** Invoke count is exactly +1 then parks (delay-entry increments); a later distinct kick produces exactly one more Invoke (**AC-3**, **M-04**, **M-05**).
2. **Given** N≥3 Connected kicks inside one pre-publish window, **When** the latch is consumed, **Then** exactly one immediate extra Invoke then park — flag semantics, not a counter (**AC-4**, **M-10**).
3. **Given** Invoke held in flight, **When** Connected is raised, **Then** max concurrent Invoke stays 1; after release, loop parks with `HeartbeatCallCount == 1` (no latched immediate second) (**AC-5**, **M-07**). Existing `kick_while_invoke_in_flight_does_not_start_parallel_invoke` stays green.

---

### User Story 3 — Restart clear, steady state, dispose, shutdown (Priority: P2)

As a maintainer, a stale latched kick MUST NOT survive Stop→Start; with no kick the loop MUST park for the configured interval; Cancel on a disposed CTS MUST not escape; Stop/Dispose with a pending latch MUST end the loop cleanly.

**Why this priority**: Safety rails; keeps existing stop/connected and steady-state behaviour.

**Independent Test**: `TestSingleHeartbeatIteration` + latch then Stop/Start; no-kick park with configured `TestHeartbeatInterval`; dispose CTS inside `TestHeartbeatKickBeforeCancelHook`; Stop/Dispose with latch set (**AC-6**–**AC-9**).

**Acceptance Scenarios**:

1. **Given** a kick latched and never consumed (`TestSingleHeartbeatIteration = true`, then Connected), **When** StopAsync → `TestSingleHeartbeatIteration = false` → StartAsync, **Then** first post-restart Invoke is followed by a park (exactly 1 Invoke), not an immediate second (**AC-6**, **M-06**).
2. **Given** no kick, **When** `DelayHeartbeatIntervalAsync` runs, **Then** the interval delay seam receives `TestHeartbeatInterval` and parks; Invoke count does not advance while parked (**AC-7**, **M-11**).
3. **Given** a kick whose captured CTS is disposed inside `TestHeartbeatKickBeforeCancelHook`, **When** `TestRaiseConnectionStatusForTests(Connected)` runs, **Then** no exception escapes and the loop keeps working (**AC-8**, **M-09**).
4. **Given** a kick pending (latched) at StopAsync/DisposeAsync, **When** shutdown completes, **Then** no Invoke after stop and no unobserved exception; existing `stop_async_then_connected_does_not_invoke` stays green (**AC-9**).

---

### Edge Cases

- Kick when `_disposed` / `_stopped` / `_heartbeatCts` null or cancelled → early return; latch not set.
- Kick while `_heartbeatInvokeInFlight != 0` → early return; latch not set (M-07).
- Fast path: latch consume returns ≠0 → return immediately; finally still dispose/null CTS.
- Kick-OCE wake path: clear latch so the same kick cannot force a second immediate iteration (M-05).
- Outer `ct` cancellation still ends the loop (unchanged).
- Null hooks (`TestHeartbeatDelayBeforePublishHook`, `TestHeartbeatKickBeforeCancelHook`) → no production behaviour change.
- Existing M-11-style `Task.Delay(50)` in the in-flight test must **not** be copied as proof for new ACs — use TCS seams only.

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001 (AC-1)**: A Connected kick raised after Invoke completes and before interval CTS publish MUST cause the next heartbeat Invoke promptly; with a 60 s interval seam the seam MUST NOT complete as the proof of waiting.
- **FR-002 (AC-2)**: Dekker order is mandatory: `RequestHeartbeatKick` sets latch **before** reading/cancelling CTS; `DelayHeartbeatIntervalAsync` publishes CTS **before** consuming/checking the latch. The held-kick / publish interleave MUST NOT lose the wakeup.
- **FR-003 (AC-3)**: After one kick wake (parked Cancel or pre-publish fast path): exactly one extra Invoke, then park again. Kick-OCE path MUST clear the latch. Fast path MUST clear the latch (Exchange to 0). No tight spin.
- **FR-004 (AC-4)**: N≥3 kicks in one pre-publish window → exactly one immediate extra Invoke then park (boolean latch / Exchange 1↔0, **not** a counter).
- **FR-005 (AC-5)**: Connected while Invoke in flight: max concurrent Invoke = 1; latch MUST NOT be set; after release, park with call count 1 (no immediate latched second). Existing in-flight fact stays green.
- **FR-006 (AC-6)**: `StartAsync` MUST reset `_heartbeatKickPending` to 0 via `Interlocked` next to the existing `_heartbeatIntervalCts` reset so a stale latch cannot force a post-restart immediate second Invoke.
- **FR-007 (AC-7)**: With no kick, every `DelayHeartbeatIntervalAsync` hands `TestHeartbeatInterval` to the interval delay seam and parks; Invoke count does not advance while parked. Fast-path condition MUST be “pending ≠ 0”, not inverted.
- **FR-008 (AC-8)**: `RequestHeartbeatKick` MUST keep `catch (ObjectDisposedException)` around Cancel. Disposing the captured CTS inside the before-cancel hook MUST NOT throw out of `TestRaiseConnectionStatusForTests` / `ForwardConnectionStatus`.
- **FR-009 (AC-9)**: StopAsync/DisposeAsync with a pending latch ends the loop: no Invoke after stop; no unobserved exception. Existing `stop_async_then_connected_does_not_invoke` stays green.
- **FR-010 (design lock)**: New `private int _heartbeatKickPending` with `Interlocked` only. `RequestHeartbeatKick` after existing guards: (1) `Interlocked.Exchange(ref _heartbeatKickPending, 1)`, (2) `Volatile.Read(ref _heartbeatIntervalCts)`, (3) `TestHeartbeatKickBeforeCancelHook?.Invoke(cts)`, (4) `cts?.Cancel()` in existing ODE catch. `DelayHeartbeatIntervalAsync`: (1) `TestHeartbeatDelayBeforePublishHook?.Invoke()`, (2) publish linked CTS (`Volatile.Write` / `Interlocked.Exchange`), (3) if `Interlocked.Exchange(ref _heartbeatKickPending, 0) != 0` return at once (finally dispose/clear), else await delay; on kick-OCE also clear latch. Two new internal hooks default null. In-flight drop unchanged (latch NOT set there).
- **FR-011 (regression)**: All 7 existing `KioskHeartbeatConnectedKickTests` facts stay green and unweakened on `net10.0` and `net48`.
- **FR-012 (M coverage)**: Every **M-01..M-11** MUST be killed by a named AC behavioural test (no source-regex). Reviewer applies mutants one at a time; code restored green.
- **FR-013 (test rules)**: Deterministic sync only (TCS from seams, `WaitUntil` with bounded deadlines, 60 s parks that must never elapse). No fixed sleeps as proof for new ACs. No Skip, no retries, no catch-ignore, no regex/source-text tests. New facts in `KioskHeartbeatConnectedKickTests.cs` or a sibling in the same collection.

### Key Entities

- **Pending-kick latch** (`_heartbeatKickPending`): `int` flag (0/1) with `Interlocked.Exchange`; set by kick after in-flight guard; consumed by delay after publish and on kick-OCE; reset on StartAsync.
- **Interval CTS** (`_heartbeatIntervalCts`): linked to outer loop `ct`; published after delay-before-publish hook; cancelled by kick; disposed/nulled in finally.
- **In-flight flag** (`_heartbeatInvokeInFlight`): existing; blocks latch set while Invoke held.
- **Test hooks**: `TestHeartbeatDelayBeforePublishHook` (`Action?`), `TestHeartbeatKickBeforeCancelHook` (`Action<CancellationTokenSource?>?`) — null by default.

---

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: AC-1 deterministic test shows prompt Invoke after pre-publish Connected; 60 s seam never completes.
- **SC-002**: AC-2 Dekker interleave test shows prompt Invoke without full-interval park (TCS only, no timing waits as proof).
- **SC-003**: AC-3/AC-4 prove exactly +1 per wake and N-kick coalesce; no spin.
- **SC-004**: AC-5 proves in-flight drop and no latched second Invoke; existing in-flight fact green.
- **SC-005**: AC-6..AC-9 prove restart clear, steady park, ODE safety, clean stop.
- **SC-006**: All 7 existing kick facts green unweakened; M-01..M-11 each RED on a named AC test then restored GREEN.
- **SC-007**: Stage 3 diff only `KioskRuntime.cs` + `tests/GameClub.Kiosk.Core.Tests/**` (+ this specs dir). Verification: `dotnet build GameClub.linux.slnf -c Release -warnaserror`; `dotnet test tests/GameClub.Kiosk.Core.Tests -c Release -f net10.0 --filter "Category!=MutantRed"`; exact-SHA CI (ubuntu net10, windows net48+net10, windows-2022 kiosk integration, shell, installer).

---

## Assumptions

- In-flight Connected kicks remain dropped (prior K3 lock); not a new product decision.
- Default heartbeat interval stays 5 s; tests may override `TestHeartbeatInterval` (including 60 s parks).
- Concurrency latch stays encapsulated inside `KioskRuntime` (DDD: no new public API surface).
- Concrete mutants M-01..M-11 are already locked by criteria (not candidates).
- TDD mandatory: RED AC tests first, then GREEN latch code.
- Stage 1 does not edit `src/**` or `tests/**`.

---

## Criteria traceability

| Criterion | Spec coverage |
| --- | --- |
| FU-1 race | Gap + US1 + FR-001 / FR-002 / FR-010 |
| AC-1 | FR-001 / US1.1 |
| AC-2 | FR-002 / US1.2 |
| AC-3 | FR-003 / US2.1 |
| AC-4 | FR-004 / US2.2 |
| AC-5 | FR-005 / US2.3 |
| AC-6 | FR-006 / US3.1 |
| AC-7 | FR-007 / US3.2 |
| AC-8 | FR-008 / US3.3 |
| AC-9 | FR-009 / US3.4 |
| M-01..M-11 | FR-012 + plan mutant table + tasks V-phase |
| Existing 7 facts | FR-011 |

---

## Out of scope

- Server, migrations, UI, `.github`, installer.
- Lane 1: `OperatorBillService.cs`, `tests/GameClub.Server.Tests/**`, grid fence work under `024` / `cursor/s51-k3-grid-fence`.
- Changing heartbeat interval defaults, status copy, or session adopt→Playing rules.
- Opening a PR in Stage 1; `/speckit.implement`.
