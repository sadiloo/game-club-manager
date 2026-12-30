# Feature Specification: S51-K4 — Shell panel navigation-timeout re-arm

**Feature Branch**: `cursor/s51-k4-shell-nav-timeout-rearm` (git); SpecKit dir `specs/020-s51-k4-shell-nav-timeout-rearm`

**Created**: 2026-12-20

**Status**: Stage 1 — specify + clarify + plan + tasks + analyze complete. **STOP before `implement`.** No push / no PR.

**Input**: Lane 2 Stage 1 Brief (`/cursor/stores/bot/s51-k4/stage1-speckit.md`, sha256 `64a591869fead147bd7fd6c7dd6a451791f93f912340127283fab6defdad0605`) + Locked Criteria (`/cursor/stores/bot/s51-k4/criteria.md`, sha256 `b24964da336eb381ebc4a31d56b14a23fbc0747880081777c401560a2a288e81`) — **G1..G3**, **AC-1..AC-11**, **MI-1..MI-9** verbatim.

**Base commit**: `a4fd2815b0fa832a6c7e275f7170af50dbcb5dc0` (`main`, merge of PR #109)

**Scope fence (Stage 3)**: `src/GameClub.Shell/**` and `tests/GameClub.Shell.Tests/**` ONLY (+ this `specs/020-*/**`). Zero edits to Billing, Server, Kiosk, `.github/**`, installer, `package*.json`, `tests/GameClub.Shell.Windows.IntegrationTests/**`, or any PR #110 (S51-12 + S51-15) file.

**Product / UX**: No new operator-visible copy, screens, or deadline values. Existing 10 s deadline (`PendingLoopbackPanelNavigationTimeoutPolicy.Deadline` = `PanelNavigationRetryBackoff.Delay2`), offline page, retry backoff, and ignore-late-completion rule are kept.

---

## Goal

Fix three Shell reliability gaps in the loopback panel-navigation 10 s deadline so a hung survivor still reaches the offline page exactly once, wall-clock jumps never move the deadline, and a consumed/timeout flag for one navigation cannot swallow another still-pending navigation — proven by deterministic `net10.0` xUnit tests on linked pure `Shell/*.cs` (zero sleeps, zero source-text/regex proofs).

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `a4fd2815b0fa832a6c7e275f7170af50dbcb5dc0` |
| Criteria hash | **PASS** — sha256 `b24964da336eb381ebc4a31d56b14a23fbc0747880081777c401560a2a288e81` |
| Stage 1 brief hash | **PASS** — sha256 `64a591869fead147bd7fd6c7dd6a451791f93f912340127283fab6defdad0605` |
| Feature dir | **PASS** — `specs/020-s51-k4-shell-nav-timeout-rearm` |
| Git branch | **PASS** — `cursor/s51-k4-shell-nav-timeout-rearm` |
| Goal already met on base? | **NO** — see ground truth |

### Observed `main` (`a4fd2815`) ground truth (read-only)

| Claim | Confirmed |
| --- | --- |
| Pending start recorded with `DateTime.UtcNow` | `MainWindow.xaml.cs:508` → `PanelNavigationPendingRegistry.RecordNavigationStarting(..., StartedUtc)` |
| Arm on every loopback `NavigationStarting` | `MainWindow.xaml.cs:548-551` → `ArmLoopbackPanelNavTimeoutTimer` (`:836-841`) cancels + arms fresh 10 s; resets `_probeOkPanelNavTimeoutCycleConsumed` |
| One-shot timer + early-tick re-arm | `LoopbackPanelNavTimeoutTimer.cs` — `IPanelNavTimeoutScheduler`, `RemainingUntilDeadline` (1 ms floor), OnTick early re-arm |
| Clock is wall UTC | Production `() => DateTime.UtcNow` (`MainWindow:824`); registry age = `utcNow - StartedUtc` |
| Completion cancels timer unconditionally | `OnNavigationCompleted` `:606-613` — any tracked loopback completion calls `CancelLoopbackPanelNavTimeoutTimer()` even when `PendingCount > 0` (**G1**) |
| Global cycle-consumed skip | OnTick skips when `_probeOkPanelNavTimeoutCycleConsumed` (**G3** vs survivors) |
| Confirm once + offline | `TryConfirmTimedOutLoopbackPanelNavigation` `:874-916`; NavigatePanel sync check `:1759-1763`; defer in-flight `:1766-1777` |
| Orphan late completion | `:594-600` — timedOut log, ignore; timed-out set cleared on panel OK `:725` |
| Close cancels timer | `OnClosed` `:2174-2175`; `MarkClosedForTests` `:379-380` |
| Linked unit tests | `tests/GameClub.Shell.Tests` links `Shell/*.cs` on `net10.0`; MainWindow is net48 WPF (not linked) |

---

## Clarifications

### `/speckit.clarify` — 2026-12-20

**0 open business questions.**

Rationale (criteria §5 + Stage 1 brief): this is pure Shell reliability hardening. The 10 s deadline, offline page, retry backoff (`PanelNavigationRetryBackoff`), and ignore-late-completion / orphan rule already exist and are kept. No operator-visible UX, copy, or product-policy choice is introduced.

Non-business note (criteria header, for parent only — **not** a Stage 1 clarify stop): no backlog text named "S51-K4" was found in-repo; this feature implements the code-grounded item in the locked criteria. Parent confirms scope identity outside this Spec Kit stop.

No `clarify-questions.md` produced. No `[NEEDS CLARIFICATION]` markers remain.

---

## Gaps addressed

| ID | Defect | Spec response |
| --- | --- | --- |
| **G1** | Any tracked loopback completion cancels the timer; survivors lose their deadline | **AC-2** — re-arm for oldest survivor's *remaining* monotonic time (min 1 ms); cancel only when no loopback pending left |
| **G2** | Wall-clock `DateTime.UtcNow` for start/age/timer/NavigatePanel | **AC-8** — one injectable monotonic source for all deadline arithmetic; log timestamps may stay UTC |
| **G3** | Global `cycleConsumed` skips ticks for a different still-pending navigation | **AC-5** — consumed applies only to the navigation that already timed out; survivors still confirm once |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Survivor deadline re-arm after sibling completion (Priority: P1)

As an operator whose panel has two overlapping loopback navigations, when the first completes (success or failure) while the second is still pending, the Shell MUST keep a single live deadline timer armed for the *remaining* time of the oldest survivor — not cancel permanently and not reset to a fresh 10 s — so a hung survivor still reaches the offline page at its original 10 s age.

**Why this priority**: Direct fix for **G1**; without it the panel can stay blank/stuck with no offline page.

**Independent Test**: Deterministic coordinator + fake scheduler + fake monotonic clock: arm two pending loopbacks; complete the newer (or older) one; assert one live timer with `dueIn == remaining(oldest survivor)`; advance clock to exactly 10 s of survivor age → exactly one timeout confirm + one offline failure path; zero `Thread.Sleep`/`Task.Delay`.

**Acceptance Scenarios**:

1. **Given** two pending loopback navigations A (older) and B, **When** B completes successfully and A is still pending, **Then** the timer is re-armed for A's remaining time (deadline − A's monotonic age, ≥ 1 ms), not cancelled and not a fresh 10 s (**AC-2**, **MI-1**, **MI-2**).
2. **Given** two pending loopbacks, **When** the last remaining loopback completes, **Then** the timer is cancelled and stays cancelled (**AC-2**).
3. **Given** a re-armed survivor timer, **When** the survivor's monotonic age reaches the deadline, **Then** timeout is confirmed exactly once and `HandleRunningPanelNavigationFailure` runs once (**AC-4**).

---

### User Story 2 — Monotonic deadline immunity to wall-clock jumps (Priority: P1)

As an operator on a machine whose UTC clock steps backward or forward (NTP/manual), the panel-navigation timeout MUST still confirm at the same monotonic age (± timer resolution). Wall-clock jumps MUST NOT delay offline for hours or flash offline early on a healthy navigation.

**Why this priority**: Direct fix for **G2**.

**Independent Test**: Fake monotonic clock advances independently of any `DateTime`; inject ±1 h and ±10 s wall jumps (if any wall clock remains for logs only) and assert confirm time unchanged; assert no `DateTime.Now`/`UtcNow` in deadline arithmetic paths under test.

**Acceptance Scenarios**:

1. **Given** a pending loopback armed at monotonic T0, **When** wall clock jumps −1 h or +1 h (and ±10 s), **Then** timeout still confirms when monotonic age ≥ 10 s (±1 timer resolution) (**AC-8**, **MI-3**).
2. **Given** production wiring, **When** inspecting deadline paths (registry start, timer now, NavigatePanel check, age), **Then** all use the same injectable monotonic source (**AC-8**).

---

### User Story 3 — Per-navigation consumed vs survivor confirm (Priority: P1)

As an operator, after one pending navigation times out and shows offline, a *different* still-pending loopback navigation MUST still be confirmed when its own deadline passes. The consumed/skip flag from the first timeout MUST NOT swallow the survivor's re-armed tick, and MUST NOT double-fire offline for the same id.

**Why this priority**: Direct fix for **G3**.

**Independent Test**: Two pending; advance to confirm A; assert re-arm for B; fire B's deadline → B confirmed once; second tick / sync check for A or B does not re-trigger offline for an already-confirmed id (**AC-4**, **AC-5**, **MI-5**, **MI-6**).

**Acceptance Scenarios**:

1. **Given** A timed out (consumed for A) and B still pending, **When** the re-armed timer fires at B's deadline, **Then** B is confirmed once (**AC-5**).
2. **Given** id A already confirmed, **When** a second tick or NavigatePanel sync check sees A, **Then** offline is not re-triggered (**AC-4**, **MI-5**).

---

### User Story 4 — Orphan completion, close, steady-state, no regression (Priority: P2)

As a maintainer, late/orphan completions, window close, server-down steady state, early-tick re-arm, arm rules, and existing SHELL-BLANK / timer / registry / in-flight / expiry tests MUST keep their behavioural pins.

**Why this priority**: Safety rails around the P1 fixes; prevents collateral blank-panel regressions.

**Independent Test**: Existing `LoopbackPanelNavTimeoutTimerTests` (incl. 9.985 s), `PendingLoopbackPanelNavigationExpiryPolicyTests`, `LoopbackPanelNavigationInFlightPolicyTests`, `PanelNavigationPendingRegistryTests` stay green without weakened asserts; new coordinator tests cover orphan, close, steady-state bound, single live timer (**AC-1**, **AC-3**, **AC-6**–**AC-11**, **MI-4**, **MI-7**–**MI-9**).

**Acceptance Scenarios**:

1. **Given** a NavigationCompleted for an already-timed-out or unknown id, **When** another navigation is still pending with a live timer, **Then** the orphan does not cancel/re-arm that timer, clear offline/overlay, or navigate (**AC-6**, **MI-7**).
2. **Given** `_closed` (OnClosed / MarkClosedForTests), **When** a tick, completion re-arm, or Arm would run, **Then** no tick work, re-arm, confirm, offline present, or navigation (**AC-10**, **MI-8**).
3. **Given** server stays down across N timeout cycles, **When** observing offline presentations, **Then** at most one offline per timed-out navigation cycle, no flash loop faster than existing retry backoff, at most one live timer; panel OK clears timed-out set and cancels timer as today (**AC-9**).
4. **Given** a tick at 9.985 s of age, **When** OnTick runs, **Then** re-arm for remaining (≥ 1 ms) with existing log lines; tick at/after deadline confirms once (**AC-3**, **MI-9**).
5. **Given** loopback NavigationStarting (not closed, not offline `data:`), **When** arming, **Then** exactly one live 10 s deadline for the oldest pending; non-loopback / offline data never arm; ArmCore always cancels before schedule (**AC-1**, **MI-4**).
6. **Given** in-flight loopback under deadline, **When** NavigatePanel runs, **Then** defer remains (**AC-7**); newer NavigationStarting re-arms from oldest pending without clearing an older survivor's deadline (**AC-2**, **AC-7**).

---

### Edge Cases

- Early tick exactly at `deadline − 15 ms` (9.985 s) then re-arm 15 ms; second early tick near deadline uses 1 ms floor.
- Two pending; complete oldest first → re-arm for remaining of new oldest (former second).
- Orphan after timeout while a *newer* pending exists → timer for newer untouched.
- Close then late NavigationCompleted → no re-arm (**AC-10**).
- Double Arm without dispose → forbidden; Cancel before Schedule in ArmCore (**MI-4**).
- `HasReachedDeadline` uses `>=` not `>` (**MI-5**).
- Wall-clock used only for log timestamps (`DateTime.UtcNow` in log strings OK).

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001 (AC-1)**: Every loopback panel `NavigationStarting` (not `_closed`, not offline `data:` nav) MUST arm exactly one live deadline of `PendingLoopbackPanelNavigationTimeoutPolicy.Deadline` (10 s) for the oldest pending loopback navigation. At most one timer handle live. Non-loopback and offline `data:` MUST NOT arm.
- **FR-002 (AC-2 / G1)**: When a *tracked* loopback navigation completes (success or failure) and another loopback is still pending, the coordinator MUST re-arm for the oldest survivor's remaining time (`deadline − monotonic age`, min 1 ms), not a fresh 10 s. With no loopback pending left, cancel and stay cancelled.
- **FR-003 (AC-3)**: A tick before the deadline MUST re-arm for remaining time (existing 9.985 s → 15 ms behaviour and log lines preserved). A tick at/after the deadline confirms exactly once.
- **FR-004 (AC-4)**: A pending navigation that reaches the deadline is confirmed timed out once (removed from pending, recorded in timed-out set, one `HandleRunningPanelNavigationFailure`). Second tick or NavigatePanel sync for the same id MUST NOT re-trigger offline.
- **FR-005 (AC-5 / G3)**: Consumed-cycle skip MUST apply only to the navigation that already timed out (per-nav consumed tracking). A separate still-pending loopback MUST still be confirmed once by the re-armed timer.
- **FR-006 (AC-6)**: NavigationCompleted for an already-timed-out id or one not in the pending registry is ignored: MUST NOT cancel/re-arm the live timer for another pending navigation, clear offline/overlay, or navigate. Recovery only via existing healthy probe / server-ready RunningRecover / NavigatePanel paths.
- **FR-007 (AC-7)**: While a loopback is in flight under its deadline, NavigatePanel keeps deferring (existing in-flight policy). Newer NavigationStarting re-arms based on oldest pending; its completion never clears an older still-pending deadline (FR-002).
- **FR-008 (AC-8 / G2)**: Navigation start times, pending age, timer now, and NavigatePanel deadline check MUST use one injectable monotonic source (`Stopwatch` / `Environment.TickCount64`-based). Backward/forward wall-clock steps of any size have no effect on confirm time (±1 timer resolution). No `DateTime.Now`/`UtcNow` in deadline arithmetic (log timestamps may stay UTC).
- **FR-009 (AC-9)**: Server-down steady state: offline once per timed-out navigation cycle; no re-navigate → timeout → offline flash loop faster than `PanelNavigationRetryBackoff`; at most one live timer. Panel OK cancels timer and clears timed-out set as today.
- **FR-010 (AC-10)**: After `_closed` (OnClosed / MarkClosedForTests) the timer is cancelled. No tick, re-arm (including post-close completion re-arm), confirm, offline present, or navigation. OnNavCompleted-`_closed` and NavigatePanelAsync-`_closed` stay no-ops.
- **FR-011 (AC-11)**: SHELL-BLANK invariants P1–P9, L1–L5, N1–N6, OnNavCompleted-`_closed`, NavigatePanelAsync-`_closed` stay behaviourally killed by existing tests. Existing `LoopbackPanelNavTimeoutTimerTests`, `PendingLoopbackPanelNavigationExpiryPolicyTests`, `LoopbackPanelNavigationInFlightPolicyTests`, `PanelNavigationPendingRegistryTests` pass without weakened asserts (asserts may only be added). Test-only observables are internal, read-only, not read by product code, side-effect free.
- **FR-012 (architecture)**: Re-arm / completion / confirm / closed / consumed decisions MUST live in a linked pure C# coordinator/state type under `src/GameClub.Shell/Shell/*.cs` that `tests/GameClub.Shell.Tests` compiles on `net10.0` without WPF/WebView2. `MainWindow.xaml.cs` only delegates. Tests use fake scheduler (`IPanelNavTimeoutScheduler`) + fake monotonic clock; **zero** `Thread.Sleep`/`Task.Delay`; **zero** regex/source-text proofs; MainWindow text tests do not count.
- **FR-013 (MI coverage)**: Every **MI-1..MI-9** MUST become a concrete review-locked mutant after plan review and be killed RED→GREEN before merge. Stage 1 lists candidates only; Stage 3 waits for review lock + implement approval.

### Key Entities

- **Pending loopback navigation**: id + loopback URI + monotonic start timestamp; ordered by oldest start for deadline ownership.
- **Live timeout timer**: at most one `IPanelNavTimeoutScheduler` handle; due-in derived from oldest pending remaining time.
- **Timed-out / consumed set**: per-navigation ids already confirmed; blocks double offline; does not block a different survivor.
- **Monotonic clock**: injectable now/age source shared by registry, timer, coordinator, NavigatePanel check.
- **Closed flag**: Shell window disposed/closed; freezes all timeout work.

---

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Deterministic tests prove AC-2 survivor re-arm (remaining, not fresh 10 s) and confirm at exactly 10 s of survivor monotonic age.
- **SC-002**: Clock-jump cases ±1 h and ±10 s leave confirm monotonic age unchanged (±1 timer resolution).
- **SC-003**: Double-tick / sync re-check confirms each id at most once; survivor after sibling timeout still confirms once.
- **SC-004**: Orphan after timeout and close-then-completion/tick are no-ops for timer/offline/nav.
- **SC-005**: Server-down steady-state test shows bounded offline count over N cycles and ≤1 live timer.
- **SC-006**: Existing 9.985 s early-tick test and listed regression suites stay green without loosened asserts.
- **SC-007**: Stage 3 file diff stays inside `src/GameClub.Shell/**` + `tests/GameClub.Shell.Tests/**` (+ specs). Windows CI on the exact PR head SHA: windows net48, net10, and windows-2022 shell jobs green (Linux does not count for WPF behaviour).

---

## Assumptions

- Deadline remains `PendingLoopbackPanelNavigationTimeoutPolicy.Deadline` (10 s via `PanelNavigationRetryBackoff.Delay2`); not retuned.
- Offline presentation, retry backoff, healthy-probe recovery, and orphan ignore semantics stay as on base except where AC-2/5/8 require coordinator behaviour.
- `MainWindow.xaml.cs` may change inside the Shell fence to delegate to the coordinator; behavioural proof is via linked pure types, not MainWindow source-text tests.
- Concrete mutant diffs are locked by review after Stage 1; Stage 3 does not invent mutants beyond MI intents without that lock.
- Parent scope confirmation that "S51-K4" names this item is outside Spec Kit clarify (not a business/UX ambiguity).

---

## Criteria traceability

| Criterion | Spec coverage |
| --- | --- |
| G1 | Gap table + US1 + FR-002 |
| G2 | Gap table + US2 + FR-008 |
| G3 | Gap table + US3 + FR-005 |
| AC-1 | FR-001 / US4.5 |
| AC-2 | FR-002 / US1 |
| AC-3 | FR-003 / US4.4 |
| AC-4 | FR-004 / US1.3 / US3.2 |
| AC-5 | FR-005 / US3 |
| AC-6 | FR-006 / US4.1 |
| AC-7 | FR-007 / US4.6 |
| AC-8 | FR-008 / US2 |
| AC-9 | FR-009 / US4.3 |
| AC-10 | FR-010 / US4.2 |
| AC-11 | FR-011 / US4 |
| MI-1..MI-9 | FR-013 + plan mutant candidates |

---

## Out of scope

- Changing the 10 s deadline value, offline HTML, or retry backoff schedule.
- Billing, Server, Kiosk, Guard, installer, CI workflows, `package*.json`.
- `tests/GameClub.Shell.Windows.IntegrationTests/**` edits.
- PR #110 (S51-12 + S51-15) files.
- `/speckit.implement` in this stage.
