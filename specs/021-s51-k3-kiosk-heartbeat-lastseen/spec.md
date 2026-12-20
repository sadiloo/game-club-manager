# Feature Specification: S51-K3 — Kiosk Heartbeat & `LastSeen` Recovery After Server Restart

**Feature Branch**: `cursor/s51-k3-kiosk-heartbeat-lastseen` (git); SpecKit dir `specs/021-s51-k3-kiosk-heartbeat-lastseen`

**Created**: 2026-12-20

**Status**: Stage 1 — specify + clarify + plan + tasks + analyze complete. **STOP before `implement`.** No push / no PR.

**Input**: Lane 2 Stage 1 Brief (`/cursor/stores/bot/s51-k3/stage1-speckit.md`, sha256 `b77fca62d8a1d6fbcac969ba21698608e0c855d6d1296824d98c8e4fb54784a6`) + Locked Criteria (`/cursor/stores/bot/s51-k3/criteria.md`, sha256 `4dbb3cff8ff68542f357bfc00616c72291a80f119b8b39e7545582fcab8dde4c`) — **G1..G4**, **AC-1..AC-9**, **MI-1..MI-10** verbatim.

**Base commit**: `d1c1c720824fc336a2ee2a95cf6867bd10f483f1` (`main`, merge of PR #111)

**Scope fence (Stage 3 / Option A — zero PR #110 file overlap)**:
- **Allow**: new `KioskLastSeenConnectivity` + `IKioskServerProcessStartClock` / `KioskServerProcessStartClock`; `SessionInternetSupport.cs`; `KioskFreeUseReportService` / `KioskFreeUseReadModel` (live-contact fence only); `KioskDeviceAuthMiddleware.cs` (first-contact throttle bypass); DI registration (`ServerApplication.cs`); `KioskRuntime.cs` / `KioskStationStatus.cs`; new + non-weakening tests under `tests/GameClub.Server.Tests/**`, `tests/GameClub.Kiosk.Core.Tests/**`, `tests/GameClub.Kiosk.Windows.IntegrationTests/**`; this `specs/021-*/**`.
- **Forbidden**: `OperatorBillService.cs` (including `:1442`), `Accounts.cs`, `MemberBillComposer.cs`, `PaymentSplitter.cs` / `Payments.cs`, any `S51_12_*` / `S51_15_*` file, and every other PR #110 path. Grid `kioskConnected` fence at `:1442` is a **one-line follow-up after #110 merges** — not this PR. Billing untouched.

**Product / UX**: No new operator-facing or kiosk-facing copy, panels, or screens. Restart “not connected” window is already ruled technical (Q8 / B12 / D3). Existing status-line strings and pending→applied internet behaviour stay.

**Not DEV-28**: DEV-28 is Guard `internet_off_guard_process_restart_reasserts_before_pipe_ready` (Guard process / firewall pipe). K12 is kiosk→server heartbeat and server `LastSeen` after a **server** restart. If DEV-28 appears in CI, name it; never hide or silently retry it as this feature.

---

## Goal

After a server process restart that finishes inside the 15 s `LastSeen` window, every kiosk must read **not connected** until its first post-restart heartbeat or authenticated HTTP contact; the shared restart fence must own that rule. On (re)connect the kiosk must kick one heartbeat promptly (no full 5 s wait), keep session adopt→Playing order, bound down-state pacing, and decide NoResponse from a monotonic ack age — proven by deterministic Server + Kiosk.Core unit tests and a real Windows server-restart integration proof (K12).

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `d1c1c720824fc336a2ee2a95cf6867bd10f483f1` |
| Criteria hash | **PASS** — sha256 `4dbb3cff8ff68542f357bfc00616c72291a80f119b8b39e7545582fcab8dde4c` |
| Stage 1 brief hash | **PASS** — sha256 `b77fca62d8a1d6fbcac969ba21698608e0c855d6d1296824d98c8e4fb54784a6` |
| Feature dir | **PASS** — `specs/021-s51-k3-kiosk-heartbeat-lastseen` |
| Git branch | **PASS** — `cursor/s51-k3-kiosk-heartbeat-lastseen` |
| Goal already met on base? | **NO** — see ground truth |
| Option A fence vs PR #110 | **PASS** — `OperatorBillService.cs` and all PR #110 paths excluded from Stage 3 allow-list |

### Observed `main` (`d1c1c720`) ground truth (read-only)

| Claim | Confirmed |
| --- | --- |
| `LastSeenUtc` persisted on device | `Data/Entities/KioskEntities.cs:19` |
| Hub heartbeat writes `LastSeenUtc` | `Kiosk/KioskServices.cs:567` |
| HTTP auth contact writes `LastSeenUtc` (30 s throttle) | `Kiosk/KioskDeviceAuthMiddleware.cs:55-62` — write only if null or age ≥ 30 s |
| Connected = LastSeen within 15 s (internet) | `Services/SessionInternetSupport.cs:243-255` — `IsKioskConnectedAsync` |
| Connected = LastSeen within 15 s (operator grid) | `Operator/OperatorBillService.cs:1442` — **out of lane** (PR #110); follow-up after merge |
| Free-use “live contact” / `noContact` | `KioskFreeUseReportService.cs:35-50` → `KioskFreeUseReadModel` → `KioskFreeUsePresence.IsNoContact` (180 s open-row rule; still uses persisted LastSeen with **no** process-start fence) |
| No process-start clock / shared connectivity helper | Absent on base |
| Heartbeat loop waits interval even after Connected | `KioskRuntime.RunHeartbeatAsync` `:368-418` — Invoke only when Connected, then always `Task.Delay(TestHeartbeatInterval)` (5 s, `:103`) |
| Connected forward does not kick heartbeat | `ForwardConnectionStatus` `:230-255` — monotonic restart + flags only; no wake of heartbeat loop |
| Supervisor restart delay 100 ms | `RunHeartbeatSupervisorAsync` `:325-365` |
| Ack timestamp is wall UTC | `LastSuccessfulHeartbeatAckUtc = DateTime.UtcNow` `:388` |
| NoResponse uses wall-clock age | `KioskStationStatus.ResolveState` `:42-44`, `:78-80` — `utcNow - lastHeartbeatAckUtc` vs 12 s |
| Runtime already owns Stopwatch | `_monotonic` `:34`; used for ClientMonotonicMs / transport-fail debounce, not ack age |
| HeartbeatTransportFailed 30 s debounce | `SignalTransportDownIfNeeded` `:427-434` via `_monotonic` |
| Session adopt → Playing | `ApplyAcknowledgement` `:733+` — first matching ack after clear adopts (Locked); Playing on following ack |

---

## Clarifications

### `/speckit.clarify` — 2026-12-20

**0 open business questions.**

Rationale (criteria §5 + Stage 1 brief): restart window behaviour (8–9 s “not connected” then pending→applied) is already ruled **technical** (QUESTIONS-TRIAGE Q8, RULINGS B12/D3). No new operator/kiosk UI copy or panels are planned. Option A sequencing (ship shared rule + SessionInternetSupport + free-use + kiosk half now; wire `OperatorBillService.cs:1442` after #110) is a technical fence, not a product ambiguity.

No `clarify-questions.md` produced. No `[NEEDS CLARIFICATION]` markers remain.

---

## Gaps addressed

| ID | Defect | Spec response |
| --- | --- | --- |
| **G1** | Stale persisted `LastSeenUtc` counts as connected after server restart (&lt; 15 s) | **AC-1 / AC-2** — process-start fence + shared `KioskLastSeenConnectivity`; first post-restart contact writes despite 30 s HTTP throttle |
| **G2** | No immediate heartbeat on (re)connect; first ack can lag full 5 s interval | **AC-3 / AC-4** — Connected kick (one prompt Invoke; no second concurrent loop) |
| **G3** | NoResponse / 12 s uses wall-clock ack age | **AC-7** — monotonic elapsed for NoResponse decision |
| **G4** | Down-state pacing must stay bounded when fixing G2 | **AC-6** — ≤1 attempt per interval (+ at most one Connected kick); ≥100 ms supervisor gap; debounce kept |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Restart-fenced server connectivity (Priority: P1)

As an operator whose server just restarted, every kiosk that was alive before the restart MUST read **not connected** until that kiosk’s first post-restart heartbeat (hub) or authenticated HTTP contact updates `LastSeenUtc` to ≥ process start. Internet pending→applied MUST NOT treat a pre-restart LastSeen as reachable. In-lane call sites MUST use one shared rule (not local 15 s copies).

**Why this priority**: Direct fix for **G1** / K12 core; without it commands can be “applied” to kiosks whose SignalR connection is not up yet.

**Independent Test**: Deterministic Server tests with fake `IClock` + fake `IKioskServerProcessStartClock` (DB-backed under existing `gameclub_test_*` isolation): LastSeen before start → not connected; LastSeen ≥ start and within 15 s → connected; SessionInternetSupport uses shared rule; first HTTP contact after restart writes despite 30 s throttle; hub heartbeat after restart flips connected. Free-use live-contact derivation must not treat pre-start LastSeen as live contact.

**Acceptance Scenarios**:

1. **Given** server process start at T0 and device `LastSeenUtc` = T0 − 5 s (still within wall 15 s), **When** connectivity is evaluated at T0 + 1 s, **Then** the kiosk is **not connected** (**AC-1**, **MI-1**, **MI-2**).
2. **Given** the same device after a hub Heartbeat that sets `LastSeenUtc` ≥ T0, **When** connectivity is evaluated within 15 s of now, **Then** the kiosk is **connected** (**AC-1**, **AC-2**).
3. **Given** stored LastSeen before process start and an authenticated HTTP request within 30 s of that stored value, **When** middleware runs, **Then** LastSeen is written (throttle MUST NOT skip) (**AC-2**, **MI-4**).
4. **Given** in-lane call sites (`SessionInternetSupport`, free-use live-contact path), **When** reviewing implementations, **Then** none keep a private “≥ now−15 s” (or equivalent live-contact) copy; all use `KioskLastSeenConnectivity` / the shared fence (**AC-1**, **MI-3**).
5. **Given** `OperatorBillService.cs:1442`, **When** this PR ships, **Then** it is **untouched**; grid fence completeness is explicitly deferred to the post-#110 one-line follow-up (Option A).

---

### User Story 2 — Heartbeat kick on Connected + bounded recovery (Priority: P1)

As a paired kiosk that reconnects SignalR after the server is listening again, the runtime MUST attempt one heartbeat promptly on every transition to `KioskTransportPhase.Connected` (initial and each reconnect), then resume the normal 5 s cadence. Recovery to server-side connected and kiosk-side ack MUST occur within the AC-4 bound without re-pair or dropping the device key/token.

**Why this priority**: Direct fix for **G2** and the observed “0 acks in 8 s” window together with G1.

**Independent Test**: Deterministic Kiosk.Core tests (fake transport, `TestDelayAsync`, `TestHeartbeatInterval`): Connected → one immediate Invoke; N reconnects → ≤N kicks, one Invoke in flight, HeartbeatLoopStartCount bounded; Stop/Dispose → kick no-op / no further Invokes. Windows integration: real server process restart while paired kiosk runs — not connected before first post-restart heartbeat; connected within AC-4 bound after listening; ≥1 ack; no re-pair.

**Acceptance Scenarios**:

1. **Given** transport transitions to Connected, **When** the heartbeat loop is waiting the interval, **Then** one heartbeat Invoke runs promptly (no full 5 s wait) and cadence resumes (**AC-3**, **MI-5**).
2. **Given** N Connected events, **When** observing loop starts / Invokes, **Then** no second concurrent heartbeat loop; HeartbeatLoopStartCount stays bounded; one Invoke in flight at a time (**AC-3**, **MI-6**).
3. **Given** StopAsync/Dispose, **When** a late Connected or kick would fire, **Then** it is a no-op; no heartbeat after stop; no leaked timer/Task/CTS per reconnect; no unobserved exceptions; StartAsync after Stop yields exactly one supervisor (**AC-8**, **MI-7**).
4. **Given** a real Windows server restart with a running paired kiosk, **When** the server is listening again, **Then** server-side connected + kiosk ack (LastSuccessfulHeartbeat updated, consecutive failures reset to 0) within SignalR reconnect delay + ≤1 s, and never more than one heartbeat interval after Connected; no manual re-pair (**AC-4**).

---

### User Story 3 — Session continuity across restart (Priority: P1)

As a customer mid-session when the server restarts, the open session MUST survive. The kiosk keeps its SessionId in heartbeats. Ack/adopt rules stay unchanged: after a session is cleared, the first matching ack only adopts (still Locked) and Playing comes on the following ack — never “Playing at the next ack”. The restart itself MUST NOT cause lock/unlock flap.

**Why this priority**: Protects revenue-critical session state while fixing connectivity.

**Independent Test**: Existing adopt/Playing pins stay green; new/reconnect tests assert SessionId still sent; MI-10 mutant would drop/reset session id across reconnect.

**Acceptance Scenarios**:

1. **Given** an open session and a server restart + reconnect, **When** heartbeats resume, **Then** SessionId is still sent and adopt→Playing order is unchanged (**AC-5**, **MI-10**).
2. **Given** session cleared then matching ack, **When** first ack arrives, **Then** adopt only (Locked); Playing on the following ack — never Playing on that first matching ack (**AC-5**).

---

### User Story 4 — Monotonic NoResponse + bounded down-state + no regression (Priority: P2)

As a kiosk whose wall clock jumps (±1 h), NoResponse MUST neither false-fire nor hide. While the server is down, heartbeat attempts stay paced (no flood). Existing Core reconnect/status suites, Server kiosk acceptance (R1..R7 + HTTP LastSeen), pending→applied internet rule, and net48 Kiosk.Core compile stay green with asserts only added.

**Why this priority**: Safety rails for G3/G4 and regression lock.

**Independent Test**: Fake monotonic clock / Stopwatch seam: ±1 h wall jump leaves NoResponse decision unchanged. Down-state: attempts ≤1 per interval (+ at most one Connected kick); supervisor ≥100 ms; `heartbeat_error` queue writes bounded; HeartbeatTransportFailed 30 s debounce kept. Existing `two_heartbeat_failures_without_stale_ack_show_no_server_response` and listed suites pass without weakened asserts.

**Acceptance Scenarios**:

1. **Given** last successful ack recorded via monotonic elapsed, **When** wall clock jumps ±1 h, **Then** NoResponse / 12 s decision is unchanged (**AC-7**, **MI-8**).
2. **Given** transport down, **When** counting heartbeat attempts over a fake-time window, **Then** ≤1 per interval (+ ≤1 Connected kick); supervisor gap ≥100 ms; no unbounded `heartbeat_error` growth per second; HeartbeatTransportFailed keeps 30 s debounce (**AC-6**, **MI-9**).
3. **Given** existing Kiosk.Core / Server kiosk suites named in AC-9, **When** Stage 3 finishes, **Then** all stay green with asserts add-only; net48 Kiosk.Core compiles (**AC-9**).

---

### Edge Cases

- Restart duration &lt; 15 s with many devices all showing pre-start LastSeen → all not connected until each contacts.
- HTTP contact exactly when stored LastSeen age &lt; 30 s but LastSeen &lt; process start → write still happens.
- Repeated Connected events while an Invoke is in flight → no overlapping Invoke / no second loop.
- Connected kick after Stop/Dispose → no-op.
- Supervisor catch path still delays ≥100 ms (G2 fix must not remove it).
- Wall-clock used for display/log timestamps OK; NoResponse arithmetic must not use it.
- DEV-28 flake in Windows CI → report by name; do not silently retry as K12.

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001 (AC-1)**: Server MUST treat a kiosk as connected only if `LastSeenUtc` is within the 15 s window **and** `LastSeenUtc >=` current server process start instant from `IKioskServerProcessStartClock` (captured **once** at process startup). Immediately after restart, every kiosk is not connected until first post-restart contact.
- **FR-002 (AC-1 / MI-3)**: One shared pure rule type `KioskLastSeenConnectivity` MUST be used by every **in-lane** connectivity / live-contact call site (`SessionInternetSupport.IsKioskConnectedAsync`, free-use live-contact derivation). No re-implemented local copies of the 15 s (or restart-fence) rule in those sites. `OperatorBillService.cs:1442` is explicitly **out of lane** for this PR.
- **FR-003 (AC-2 / MI-4)**: First post-restart hub Heartbeat or authenticated kiosk HTTP request MUST set `LastSeenUtc` ≥ process start. Middleware 30 s throttle MUST NOT skip a write when stored LastSeen is before process start. Next status read MUST show connected (when within 15 s).
- **FR-004 (AC-3 / MI-5 / MI-6)**: Every transition to `KioskTransportPhase.Connected` (initial + each reconnect) MUST trigger one heartbeat attempt promptly (no full `TestHeartbeatInterval` wait). Repeated Connected events MUST NOT start a second concurrent heartbeat loop; HeartbeatLoopStartCount stays bounded; at most one Invoke in flight. Kick is a no-op after stop/dispose.
- **FR-005 (AC-4)**: With a real server process restart, a running paired kiosk MUST reach server-side connected (FR-001) and kiosk-side ack (LastSuccessfulHeartbeat updated, consecutive failures = 0) within SignalR reconnect delay + ≤1 s, and never more than one heartbeat interval after Connected. No manual re-pair; device key/token remains valid.
- **FR-006 (AC-5 / MI-10)**: Open session survives server restart. Heartbeats keep SessionId. Adopt rules unchanged: after clear, first matching ack adopts only (Locked); Playing on the following ack — never Playing on that first matching ack. Restart itself MUST NOT cause lock/unlock flap.
- **FR-007 (AC-6 / MI-9)**: While server is down, heartbeat attempts per kiosk ≤1 per interval (plus at most the single Connected kick). Supervisor restart delay ≥100 ms (as today). `heartbeat_error` queue writes stay bounded (no unbounded growth per second). `HeartbeatTransportFailed` keeps 30 s debounce.
- **FR-008 (AC-7 / MI-8)**: Kiosk NoResponse / 12 s decision MUST use a monotonic elapsed value (runtime Stopwatch or injected monotonic clock), not `DateTime.UtcNow` differences against ack time. A ±1 h wall-clock jump neither creates nor hides NoResponse. Display/log timestamps may stay UTC.
- **FR-009 (AC-8 / MI-7)**: `StopAsync`/`Dispose` cancels the kick and the loop. No heartbeat after stop; no new timer/Task/CTS leaked per reconnect; no unobserved task exceptions. `StartAsync` after Stop yields exactly one supervisor.
- **FR-010 (AC-9)**: Existing `KioskReconnectCoreTests` (incl. `two_heartbeat_failures_without_stale_ack_show_no_server_response`), `KioskStationStatus` status-line behaviour, pending→applied internet rule (PR40), Server kiosk acceptance (`KioskFixR1..R7`, `KioskHttpLastSeenContactTests`), and net48 compile of Kiosk.Core all stay green; asserts only added, never weakened.
- **FR-011 (process start clock / MI-2)**: `IKioskServerProcessStartClock` MUST capture process start **once** at startup (singleton). MUST NOT capture per request/call. MUST NOT be wall-clock-shifted in production so the fence never/always blocks.
- **FR-012 (proof architecture)**: Server proofs use fake `IClock` + fake process-start clock, DB-backed under existing isolation. Kiosk.Core proofs use existing seams (`TestDelayAsync`, `TestHeartbeatInterval`, fake transport); **zero** `Thread.Sleep`/real `Task.Delay` for correctness; **zero** regex/source-text proofs. Windows K12 proof restarts the real server process and asserts the four evidence points in criteria §4 without rewriting harness exit code/result.
- **FR-013 (MI coverage)**: Every **MI-1..MI-10** MUST become a concrete review-locked mutant after plan review and be killed RED→GREEN before merge. Stage 1 lists candidates only; Stage 3 waits for review lock + implement approval.
- **FR-014 (DEV-28 hygiene)**: If DEV-28 appears in CI for this PR, report it by name; never silently retry or relabel it as K12.

### Key Entities

- **Server process start instant**: single UTC (or clock-domain) timestamp captured once per process via `IKioskServerProcessStartClock`.
- **LastSeenUtc**: persisted device contact time; meaningful for “connected” only when ≥ process start and within 15 s of now.
- **Shared connectivity rule**: `KioskLastSeenConnectivity` — pure function(s) over LastSeen, now, process start.
- **Connected kick**: one-shot wake of the heartbeat loop on `KioskTransportPhase.Connected`.
- **Monotonic ack age**: elapsed since last successful ack from Stopwatch / injectable monotonic source for NoResponse.
- **SessionId**: kiosk-bound session identity preserved across reconnect; adopt→Playing ordering.

---

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Deterministic Server tests prove LastSeen before process start → not connected; ≥ start and within 15 s → connected; SessionInternetSupport uses shared rule.
- **SC-002**: First HTTP contact after restart writes LastSeen despite 30 s throttle; hub heartbeat flips connected on next read.
- **SC-003**: Connected → one immediate Invoke; N reconnects → ≤N kicks, one loop / one in-flight Invoke; Stop → no further Invokes.
- **SC-004**: ±1 h wall jump does not change NoResponse; down-state attempt rate stays bounded over a fake-time window.
- **SC-005**: Windows real-restart test logs evidence for: not connected before first post-restart heartbeat; connected within AC-4 bound after listening; ≥1 ack; no re-pair.
- **SC-006**: AC-9 named suites stay green without loosened asserts; net48 Kiosk.Core compiles.
- **SC-007**: Stage 3 file diff has **zero** overlap with PR #110 paths (especially `OperatorBillService.cs` / Billing / `S51_12_*` / `S51_15_*`). CI on exact PR head: ubuntu net10, windows net48+net10, windows-2022 kiosk integration green; DEV-28 named if seen.

---

## Assumptions

- 15 s connected window and 5 s heartbeat interval / 12 s NoResponse remain as on base (not retuned).
- Free-use `KioskFreeUsePresence` keeps its 180 s NoContact threshold for post-start contacts; the change is to apply the **process-start fence** so pre-start LastSeen is not treated as live contact.
- Hub Heartbeat write path already sets LastSeen to current clock time; no schema/migration change required.
- Device key/token validity across restart is already true on base; this feature must not break it.
- Concrete mutant diffs are locked by review after Stage 1; Stage 3 does not invent mutants beyond MI intents without that lock.
- Option A follow-up (one-line `:1442` → shared rule) is out of this Spec Kit’s implement stage.

---

## Criteria traceability

| Criterion | Spec coverage |
| --- | --- |
| G1 | Gap table + US1 + FR-001..003 |
| G2 | Gap table + US2 + FR-004..005 |
| G3 | Gap table + US4 + FR-008 |
| G4 | Gap table + US4 + FR-007 |
| AC-1 | FR-001 / FR-002 / US1 |
| AC-2 | FR-003 / US1.2–1.3 |
| AC-3 | FR-004 / US2.1–2.2 |
| AC-4 | FR-005 / US2.4 |
| AC-5 | FR-006 / US3 |
| AC-6 | FR-007 / US4.2 |
| AC-7 | FR-008 / US4.1 |
| AC-8 | FR-009 / US2.3 |
| AC-9 | FR-010 / US4.3 |
| MI-1..MI-10 | FR-013 + plan mutant candidates |

---

## Out of scope

- Editing `OperatorBillService.cs` / wiring `:1442` (post-#110 follow-up).
- Any PR #110 file: Billing (`Accounts.cs`, `Payments.cs`, …), `MemberBillComposer.cs`, `S51_12_*`, `S51_15_*`, etc.
- Changing 15 s / 5 s / 12 s / 180 s thresholds or status-line copy.
- DEV-28 Guard internet_off flake fix.
- Schema / EF migration (none required).
- `/speckit.implement` in this stage; push; PR.
