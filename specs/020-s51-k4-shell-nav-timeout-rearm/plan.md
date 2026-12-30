# Implementation Plan: S51-K4 — Shell panel navigation-timeout re-arm

**Branch**: `cursor/s51-k4-shell-nav-timeout-rearm` | **Date**: 2026-12-20 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/020-s51-k4-shell-nav-timeout-rearm/spec.md` (G1–G3, AC-1..AC-11, MI-1..MI-9; **0 open business questions**).

**Plan + tasks + analyze stage only.** Do **not** `/speckit.implement` until review locks concrete mutants and an explicit implement approval for `specs/020-s51-k4-shell-nav-timeout-rearm`.

**Base**: `main` `a4fd2815b0fa832a6c7e275f7170af50dbcb5dc0`.

**Clarify**: **0 open business questions** (recorded in `spec.md` § Clarifications). No `clarify-questions.md`.

## Summary

Introduce a linked pure C# **coordinator/state** type under `src/GameClub.Shell/Shell/*.cs` that owns loopback panel-nav timeout arm / cancel / survivor re-arm / confirm / per-nav consumed / `_closed` decisions. Wire `MainWindow.xaml.cs` to delegate only. Replace wall-clock deadline arithmetic (`DateTime.UtcNow` / `StartedUtc`) with one injectable **monotonic** clock (`Stopwatch.GetTimestamp` or `Environment.TickCount64`). Keep existing `IPanelNavTimeoutScheduler` seam + early-tick 1 ms floor math. Prove AC-1..AC-11 with deterministic `net10.0` xUnit (fake clock + fake scheduler; zero sleeps; zero source-text proofs). Kill MI-1..MI-9 after review locks concrete mutants.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# — `GameClub.Shell` net48 (WPF host) + linked `Shell/*.cs` tested on `net10.0` |
| Primary types | New coordinator + monotonic clock; evolve `PanelNavigationPendingRegistry` + `LoopbackPanelNavTimeoutTimer` clock types; thin MainWindow delegates |
| Storage | N/A (in-memory pending registry + timed-out set) |
| Testing | xUnit 2.9.2 in `tests/GameClub.Shell.Tests` (`scripts/agent/test.sh`); fake `IPanelNavTimeoutScheduler` + fake monotonic clock |
| Target | Windows Shell production; Linux CI proves linked unit tests only |
| Constraints | File fence Shell + Shell.Tests only; zero wall-clock in deadline math; ≤1 live timer; no sleeps; no regex proofs |
| Scale | Single MainWindow panel WebView2 navigation pipeline |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Business/UX | **0 open** | No product-policy forks; keep 10 s / offline / backoff / orphan ignore |
| Scope note | Parent confirms "S51-K4" naming outside Spec Kit | Implement the locked criteria item as written |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 1 only (no implement) | PASS |
| File fence Shell + Shell.Tests (+ specs) | PASS |
| TDD RED→GREEN; no weakened asserts | PASS — tasks require RED first |
| Linked pure types for behavioural proof | PASS — coordinator under `Shell/*.cs` |
| Deterministic tests (no sleep / no regex) | PASS |
| DDD / Billing / Server | N/A — untouched |
| No push / no PR this stage | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/020-s51-k4-shell-nav-timeout-rearm/
├── spec.md       # Feature spec + clarify (0 business Qs)
├── plan.md       # This file
├── tasks.md      # Ordered TDD tasks
└── analyze.md    # Coverage / consistency verdict
```

### Source & tests (Stage 3 allow-list ONLY)

```text
src/GameClub.Shell/
├── Shell/
│   ├── IMonotonicClock.cs                         # NEW — injectable monotonic now/age
│   ├── StopwatchMonotonicClock.cs                 # NEW — production Stopwatch.GetTimestamp adapter (name may be TickCount64MonotonicClock)
│   ├── LoopbackPanelNavTimeoutCoordinator.cs       # NEW — pure arm/re-arm/confirm/consumed/closed state
│   ├── PanelNavigationPendingRegistry.cs          # EVOLVE — store monotonic start ticks; age via clock
│   ├── LoopbackPanelNavTimeoutTimer.cs             # EVOLVE — Func/IMonotonicClock instead of Func<DateTime>; keep RemainingUntilDeadline
│   ├── PendingLoopbackPanelNavigationExpiryPolicy.cs  # KEEP behaviour (>=); clock-agnostic TimeSpan API
│   ├── PendingLoopbackPanelNavigationTimeoutPolicy.cs # KEEP Deadline = Delay2
│   ├── LoopbackPanelNavigationInFlightPolicy.cs    # KEEP
│   └── … (untouched peers)
└── MainWindow.xaml.cs                             # DELEGATE — record/arm/complete/orphan/close/NavigatePanel sync via coordinator; remove wall-clock deadline math

tests/GameClub.Shell.Tests/
├── GameClub.Shell.Tests.csproj                    # Link new Shell/*.cs files
├── LoopbackPanelNavTimeoutCoordinatorTests.cs     # NEW — AC-2/4/5/6/7/8/9/10 scenarios
├── MonotonicClockDeadlineTests.cs                 # NEW — optional split for AC-8 jumps (or fold into coordinator tests)
├── LoopbackPanelNavTimeoutTimerTests.cs           # ADAPT clock type; keep 9.985 s asserts (add-only)
├── PanelNavigationPendingRegistryTests.cs         # ADAPT start type; keep behavioural asserts
├── PendingLoopbackPanelNavigationExpiryPolicyTests.cs  # unchanged behaviour
└── LoopbackPanelNavigationInFlightPolicyTests.cs  # unchanged
```

**Forbidden**: `tests/GameClub.Shell.Windows.IntegrationTests/**`, Billing, Server, Kiosk, `.github/**`, installer, `package*.json`, PR #110 files.

**Structure decision**: Keep timer + registry; add coordinator as the decision owner MainWindow calls. Do not move WPF/Dispatcher types into linked tests — production scheduler stays nested in MainWindow; tests inject `ManualScheduler`.

---

## Detailed design

### 1. Monotonic clock (`IMonotonicClock`)

```csharp
internal interface IMonotonicClock
{
    long GetTimestamp();
    TimeSpan GetElapsed(long startedTimestamp, long nowTimestamp);
}
```

- **Production**: `StopwatchMonotonicClock` using `Stopwatch.GetTimestamp()` / `Stopwatch.Frequency` (preferred; matches Guard pattern) **or** `Environment.TickCount64` milliseconds. One implementation chosen in Stage 3; both satisfy AC-8.
- **Tests**: `FakeMonotonicClock` with mutable `long Now` advanced by tests (no real time).
- **Ban**: `DateTime.UtcNow` / `DateTime.Now` in registry age, timer now, confirm age, NavigatePanel deadline check. Log lines may still embed `DateTime.UtcNow` for human timestamps only.

### 2. Registry evolution

- Change stored start from `DateTime StartedUtc` → `long StartedTimestamp` (monotonic).
- `RecordNavigationStarting(ulong id, string uri, long startedTimestamp)`.
- `TryGetOldestPendingLoopbackPanelNavigation(isLoopback, long nowTimestamp, out TimeSpan age, out ulong id)` computes `age = clock.GetElapsed(started, now)` (or elapsed helper passed in).
- Existing tests update call sites to fake timestamps; **do not weaken** age/id asserts (AC-11).

### 3. `LoopbackPanelNavTimeoutTimer`

- Replace `Func<DateTime> _utcNow` with monotonic now (`Func<long>` or `IMonotonicClock`).
- Keep `IPanelNavTimeoutScheduler`, `Arm`/`Cancel`/`ArmCore` (Cancel before Schedule — MI-4), `RemainingUntilDeadline` (1 ms floor — MI-9), early-tick re-arm + log payloads for `not-due` / `rearmMs` (AC-3).
- `TryGetOldestPending` delegate signature switches to monotonic now.
- OnTick order: cancel fired handle → `_closed` skip → per-nav consumed skip (see coordinator) → tryConfirm → else oldest remaining re-arm.

### 4. Coordinator (`LoopbackPanelNavTimeoutCoordinator`) — linked pure state

Owns orchestration MainWindow currently spreads across fields:

| Responsibility | Behaviour |
| --- | --- |
| `OnLoopbackNavigationStarting(id, uri)` | Record pending with `clock.GetTimestamp()`; clear consumed for new id as needed; `Arm` oldest-deadline window (AC-1); no-op if closed |
| `OnTrackedLoopbackCompleted(id)` | After successful `TryTake` for a loopback start URI: if other loopback pending → **re-arm remaining of oldest survivor**; else **cancel** (AC-2). No-op if closed (AC-10) |
| `OnOrphanCompletion(id)` | Log-only path from MainWindow; **must not** cancel/re-arm (AC-6) |
| `TryConfirmDue(fromTimer)` | Oldest pending; `HasReachedDeadline`; per-id timed-out set add-once; remove pending; mark consumed for that id; invoke failure callback once (AC-4) |
| `AfterConfirmIfSurvivors()` | If confirm removed one id and others remain → re-arm remaining for new oldest (AC-5 with G1) |
| `MarkClosed()` / `IsClosed` | Cancel timer; all arm/re-arm/confirm/tick paths no-op (AC-10) |
| Per-nav consumed | `HashSet<ulong>` (or reuse timed-out set) so skip applies only to already-confirmed ids; survivors not swallowed (AC-5, MI-6) |
| Live timer invariant | At most one scheduler handle (MI-4) |

**MainWindow delegates** (illustrative call sites on base):

| Base site | After |
| --- | --- |
| `:508` Record + UtcNow | `coordinator` / registry + monotonic timestamp |
| `:548-551` Arm | `coordinator.OnLoopbackNavigationStarting` |
| `:594-600` orphan | `coordinator.OnOrphanCompletion` — no timer ops |
| `:606-613` cancel on any loopback complete | **`OnTrackedLoopbackCompleted`** (re-arm or cancel) — fixes G1 |
| `:821-841` timer factory / Arm helper | construct coordinator once with fakeable seams |
| `:874-916` TryConfirm | `coordinator.TryConfirmDue` |
| `:1759-1777` NavigatePanel sync + defer | monotonic now via coordinator/registry |
| `:379-380` / `:2174-2175` close | `coordinator.MarkClosed()` + cancel |

Failure presentation stays in MainWindow (`HandleRunningPanelNavigationFailure`); coordinator calls an injected `Action` / `Func` so tests can count offline without WPF.

### 5. Survivor re-arm math (exact)

```text
remaining = Deadline - age(oldestSurvivor)
if remaining < 1ms: remaining = 1ms
ArmCore(oldestSurvivorId, remaining, rearm: true)
```

- **Not** a fresh `Deadline` (MI-2).
- **Oldest** pending loopback by start timestamp, not newest (MI-2).
- Early-tick path inside timer unchanged (AC-3 / MI-9).

### 6. Consumed vs survivors (G3)

- Remove reliance on a single bool that skips *all* future ticks after any confirm.
- Track confirmed ids (existing `_loopbackPanelNavigationTimedOutIds` can be owned/mirrored by coordinator).
- OnTick "cycleConsumed" becomes: skip only when it would re-handle an already-confirmed id; after confirm of A, if B pending, re-arm B and allow B's later confirm (AC-5).
- Reset / clear timed-out set on panel OK remains MainWindow `:725` behaviour (AC-9).

### 7. Test plan (deterministic)

All in `tests/GameClub.Shell.Tests`, linked sources, **zero** `Thread.Sleep`/`Task.Delay`, **zero** regex/source-text proofs of MainWindow.

| Scenario | Pins |
| --- | --- |
| Two pending; first completes; re-arm remaining; confirm at 10 s survivor age | AC-2, AC-4, MI-1, MI-2 |
| Early tick 9.985 s → 15 ms re-arm → offline at 10 s | AC-3, MI-9 (existing test adapted) |
| Clock jump ±1 h, ±10 s (wall irrelevant / monotonic only) | AC-8, MI-3 |
| Double-tick exactly once per id | AC-4, MI-5 |
| Confirm A then survivor B confirms once | AC-5, MI-6 |
| Orphan after timeout does not cancel/re-arm | AC-6, MI-7 |
| Close then completion/tick → no-op | AC-10, MI-8 |
| Server-down N cycles → bounded offline, ≤1 live timer | AC-9 |
| ArmCore cancels before schedule; single live handle | AC-1, MI-4 |
| NavigatePanel defer while in-flight under deadline | AC-7 |
| Existing expiry / in-flight / registry suites | AC-11 |

### 8. Mutant candidates (review locks concrete diffs before Stage 3)

| Intent | Candidate kill idea (not yet locked) |
| --- | --- |
| **MI-1** | Completion path cancels without calling survivor re-arm |
| **MI-2** | Re-arm uses fresh 10 s or newest pending instead of oldest remaining |
| **MI-3** | Any deadline path restored to `DateTime.UtcNow` |
| **MI-4** | ArmCore schedules without Cancel / second live handle |
| **MI-5** | Remove already-confirmed guard or `HasReachedDeadline` uses `>` |
| **MI-6** | Global consumed bool swallows survivor ticks / never reset for new arm |
| **MI-7** | Orphan path cancels or re-arms timer / clears offline |
| **MI-8** | Drop `_closed` guard on OnTick, completion re-arm, or Arm |
| **MI-9** | Drop early-tick re-arm or 1 ms floor |

---

## Complexity tracking

| Violation | Why needed | Simpler alternative rejected because |
| --- | --- | --- |
| New coordinator type vs only editing MainWindow | Criteria §4 requires linked pure policy/state testable on net10.0 without WPF | MainWindow-only fix cannot be proven without sleeps or source-text tests (forbidden) |
| Clock type change in registry | AC-8 / G2 | Keeping DateTime storage reintroduces wall-clock age under NTP skew |

---

## Implementation notes (Stage 3)

- Use `scripts/agent/build.sh` / `scripts/agent/test.sh` per AGENTS.md.
- At most surgical MainWindow diffs; no drive-by Shell refactors.
- Trailing LF / `CRLF=0` on all touched text files.
- Windows CI on PR head required for WPF behaviour; Linux unit tests necessary but not sufficient for SC-007.
