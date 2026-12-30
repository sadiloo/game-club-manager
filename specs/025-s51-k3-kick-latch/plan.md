# Implementation Plan: S51-K3 FU-1 — Pending-Kick Latch

**Branch**: `cursor/s51-k3-kick-latch` | **Date**: 2026-12-20 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/025-s51-k3-kick-latch/spec.md` (AC-1..AC-9, M-01..M-11; **0 open business questions**).

**Plan + tasks + analyze stage only.** Do **not** `/speckit.implement` until explicit implement approval for `specs/025-s51-k3-kick-latch`.

**Base**: `main` `187d27a178908a7bbbe29fbec28a4aa5e1d64848`.

**Clarify**: **0 open business questions** (recorded in `spec.md` § Clarifications). No `clarify-questions.md`.

## Summary

Add a Dekker-ordered `private int _heartbeatKickPending` latch inside `KioskRuntime` so a Connected kick that arrives after heartbeat Invoke clears `_heartbeatInvokeInFlight` but before `DelayHeartbeatIntervalAsync` publishes `_heartbeatIntervalCts` is not lost. `RequestHeartbeatKick` sets the latch first (after existing guards including in-flight drop), then `Volatile.Read`s the CTS and Cancels. `DelayHeartbeatIntervalAsync` invokes a before-publish test hook, publishes the linked CTS, then `Interlocked.Exchange`s the latch to 0 — if it was set, return immediately (no delay). Kick-OCE wake also clears the latch. `StartAsync` resets the latch. Two null-by-default internal hooks enable deterministic AC tests. Prove AC-1..AC-9 with behavioural xUnit on `net10.0` (Linux) / `net48` (Windows CI); keep all 7 existing kick facts green; kill locked mutants M-01..M-11.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# — `GameClub.Kiosk.Core` `netstandard2.0;net10.0` |
| Primary type | `KioskRuntime` only (latch + hooks encapsulated) |
| Storage | N/A (in-memory `int` latch + CTS field) |
| Testing | xUnit in `tests/GameClub.Kiosk.Core.Tests` (`net10.0;net48`); reuse `FakeKioskHubTransport`, `KioskHeartbeatKickCollection`, TCS seams |
| Target | Kiosk heartbeat loop; Linux proves net10.0; Windows CI proves net48 |
| Constraints | File fence Core Runtime + Core.Tests only; Interlocked/Volatile only for latch; null hooks; no sleeps-as-proof; no regex proofs; no Lane 1 overlap |
| Scale | Single heartbeat supervisor/loop per runtime instance |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Business/UX | **0 open** | No product-policy forks; keep in-flight drop; no UI copy |
| Latch design | Locked verbatim in criteria | FR-010 / §§1–3 below are normative, not optional |
| Mutants | M-01..M-11 already concrete | Stage 3 kills them; no “candidate” phase |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 1 only (no implement) | PASS |
| File fence `KioskRuntime.cs` + `GameClub.Kiosk.Core.Tests/**` (+ specs) | PASS |
| TDD RED→GREEN; no weakened asserts | PASS — tasks require RED first |
| DDD: latch encapsulated in `KioskRuntime` | PASS |
| Deterministic tests (no sleep-as-proof / no regex) | PASS |
| Server / migrations / UI / `.github` / Lane 1 | Forbidden — PASS |
| Single push specs only; no PR this stage | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/025-s51-k3-kick-latch/
├── spec.md       # Feature spec + clarify (0 business Qs)
├── plan.md       # This file
├── tasks.md      # Ordered TDD tasks
└── analyze.md    # Coverage / consistency verdict
```

### Source & tests (Stage 3 allow-list ONLY)

```text
src/GameClub.Kiosk.Core/
└── Runtime/
    └── KioskRuntime.cs          # ONLY app edit — latch + hooks + StartAsync reset + Delay/Request order

tests/GameClub.Kiosk.Core.Tests/
├── KioskHeartbeatConnectedKickTests.cs   # KEEP all 7 facts; ADD AC facts OR sibling in same collection
├── (optional sibling) KioskHeartbeatPendingKickLatchTests.cs  # same [Collection("kiosk-heartbeat-kick")]
└── Fakes/FakeKioskHubTransport.cs        # reuse; edit only if a new observable is required (prefer existing HeartbeatCallCount / HeartbeatHandler)
```

**Forbidden**: `src/GameClub.Server/**`, migrations, UI, `.github/**`, `OperatorBillService.cs`, `tests/GameClub.Server.Tests/**`, any Lane 1 / `024` grid-fence paths.

**Structure decision**: No new production types. Latch stays private on `KioskRuntime`. Test hooks are `internal` null-by-default properties (same pattern as `TestHeartbeatIntervalDelayAsync`).

---

## Detailed design

### 1. Field + StartAsync reset

```csharp
private int _heartbeatKickPending; // 0 = clear, 1 = pending; Interlocked only
```

In `StartAsync`, immediately after the existing `_heartbeatIntervalCts` cancel/dispose/null (`:322-324`):

```csharp
Interlocked.Exchange(ref _heartbeatKickPending, 0);
```

Kills **M-06** / **AC-6**.

### 2. `RequestHeartbeatKick` (normative order)

Existing early returns unchanged:

1. `_disposed || _stopped || _heartbeatCts is null || _heartbeatCts.IsCancellationRequested` → return
2. `Volatile.Read(ref _heartbeatInvokeInFlight) != 0` → return (**do not set latch** — **AC-5** / **M-07**)

Then, in this exact order:

1. `Interlocked.Exchange(ref _heartbeatKickPending, 1)` — set latch (**M-01**, **M-08**)
2. `var cts = Volatile.Read(ref _heartbeatIntervalCts);`
3. `TestHeartbeatKickBeforeCancelHook?.Invoke(cts);` — new seam (null default)
4. `try { cts?.Cancel(); } catch (ObjectDisposedException) { }` — keep ODE catch (**M-09** / **AC-8**)

Latch **before** read/cancel is mandatory Dekker half (**AC-2** / **M-08**). Setting latch above the in-flight guard is forbidden (**M-07**).

### 3. `DelayHeartbeatIntervalAsync` (normative order)

Replace the current publish-then-delay body with:

1. `TestHeartbeatDelayBeforePublishHook?.Invoke();` — new seam (null default); enables **AC-1** hold-before-publish
2. Dispose any prior interval CTS as today; create linked CTS; publish with `Volatile.Write(ref _heartbeatIntervalCts, linked)` (or equivalent `Interlocked.Exchange` publish) so the kick thread’s `Volatile.Read` observes it
3. Capture `intervalToken` from the published CTS
4. **Then** `if (Interlocked.Exchange(ref _heartbeatKickPending, 0) != 0) return;` — fast path; finally still dispose/null (**AC-1**, **M-02**, **M-03**, **M-04**, **M-11**)
5. Else `await delay(TestHeartbeatInterval, intervalToken)`
6. `catch (OperationCanceledException) when (!ct.IsCancellationRequested && intervalToken.IsCancellationRequested)`: also `Interlocked.Exchange(ref _heartbeatKickPending, 0);` (**AC-3** / **M-05**)
7. `finally`: dispose + null `_heartbeatIntervalCts` as today

Outer `ct` cancellation semantics unchanged (still ends the loop).

**Why consume after publish**: If consume ran before publish (or before the before-publish hook), a kick held in the before-publish window would set the latch, get cleared by an early check, then see a null/unpublished CTS Cancel — lost wakeup (**M-02**).

**Why clear on OCE**: Without clear, the kick that cancelled the delay leaves latch=1; the next Delay entry fast-paths again → spin / extra Invoke (**M-05**); also breaks exact +3 in `n_connected_events_wake_existing_loop_without_second_loop`.

### 4. Test hooks (only new seams)

```csharp
internal Action? TestHeartbeatDelayBeforePublishHook { get; set; }
internal Action<CancellationTokenSource?>? TestHeartbeatKickBeforeCancelHook { get; set; }
```

- Default `null` → production path identical aside from latch logic.
- Used only from `tests/GameClub.Kiosk.Core.Tests` via `InternalsVisibleTo`.
- No other new public API.

### 5. Concurrency seam inventory (verified on base)

| Seam | Role in AC proofs |
| --- | --- |
| `TestHeartbeatIntervalDelayAsync` | Park interval; observe delay-entry; never let 60 s elapse as success proof |
| `TestHeartbeatInterval` | Configure 5 s / 60 s / short intervals |
| `TestSingleHeartbeatIteration` | Leave latch unconsumed for AC-6 |
| `TestRaiseConnectionStatusForTests` | Raise Connected → `RequestHeartbeatKick` |
| `FakeKioskHubTransport.HeartbeatHandler` / `HeartbeatCallCount` | Hold Invoke; count Invokes |
| `HeartbeatLoopStartCount` | Prove no second loop |
| New before-publish hook | AC-1 / M-02 window |
| New before-cancel hook | AC-2 / AC-8 / M-08 / M-09 |

### 6. Test plan (deterministic)

All under `tests/GameClub.Kiosk.Core.Tests`, collection `kiosk-heartbeat-kick` (DisableParallelization). **Zero** fixed sleeps as proof for new ACs. **Zero** regex/source-text proofs.

| Scenario | Pins |
| --- | --- |
| Hold before publish; Connected; release; prompt Invoke; 60 s seam incomplete | AC-1, M-01, M-02, M-03 |
| Kick sets latch + reads null; held before Cancel; loop publishes+checks; release on park/next Invoke | AC-2, M-08 |
| One kick wake → +1 Invoke → park; later kick → +1 more | AC-3, M-04, M-05 |
| N≥3 Connected in one pre-publish window → exactly +1 then park | AC-4, M-10 |
| Hold Invoke; Connected; max concurrent 1; after release park at count 1 | AC-5, M-07 (+ existing in-flight fact) |
| Latch unconsumed via single-iteration; Stop; Start; first Invoke then park (not +2) | AC-6, M-06 |
| No kick; delay seam sees configured interval; Invoke stable while parked | AC-7, M-11 |
| Dispose CTS in before-cancel hook; Connected raises no exception | AC-8, M-09 |
| Latch pending + Stop/Dispose → no post-stop Invoke | AC-9 (+ existing stop fact) |
| All 7 existing facts | FR-011 regression |

### 7. Locked mutants (kill matrix — criteria verbatim)

| ID | Mutation | Killed by |
| --- | --- | --- |
| M-01 | Remove latch set in `RequestHeartbeatKick` | AC-1 |
| M-02 | Move latch consume/check above before-publish hook and CTS publish | AC-1 |
| M-03 | Keep consume but drop fast-path return (always await delay) | AC-1 |
| M-04 | Fast path returns without clearing latch | AC-3 (spin / >+1) |
| M-05 | Kick-OCE path does not clear latch | AC-3 / existing `n_connected_events` (+3) |
| M-06 | `StartAsync` does not reset `_heartbeatKickPending` | AC-6 |
| M-07 | Move latch set above in-flight guard | AC-5 |
| M-08 | Read/cancel CTS before setting latch | AC-2 |
| M-09 | Remove ODE catch around Cancel | AC-8 |
| M-10 | Latch becomes a counter (Increment / Decrement) | AC-4 |
| M-11 | Invert fast-path condition (`== 0` returns immediately) | AC-7 |

### 8. Verification gate (Stage 3)

1. `dotnet build GameClub.linux.slnf -c Release -warnaserror` → 0W/0E (Core netstandard2.0 + net10.0).
2. `dotnet test tests/GameClub.Kiosk.Core.Tests -c Release -f net10.0 --filter "Category!=MutantRed"` → all pass (new ACs + existing 7).
3. Mutants M-01..M-11 one at a time → named AC RED → restore GREEN.
4. Exact-SHA CI: ubuntu net10, windows net48+net10, windows-2022 kiosk integration, shell, installer.

Prefer `scripts/agent/build.sh` / `scripts/agent/test.sh` while iterating per AGENTS.md; full `scripts/agent/test.sh all` once at end.

---

## Complexity tracking

| Violation | Why needed | Simpler alternative rejected because |
| --- | --- | --- |
| Two new test hooks | Deterministic AC-1/AC-2/AC-8 without timing races | Sleeps-as-proof forbidden; cannot hold publish/cancel windows otherwise |
| Volatile publish of CTS | Kick thread must observe published CTS after latch set | Plain write without ordering vs latch Exchange can lose the Dekker half on weak models; matches criteria |

---

## Implementation notes (Stage 3)

- Edit **only** `KioskRuntime.cs` for app code.
- TDD: author RED AC facts first (expect fail on base — lost pre-publish kick / no hooks), then implement latch.
- Do not weaken existing 7 facts (especially exact +3 and max concurrent = 1).
- Do not add source-regex “proof” tests.
- Diff fence check before push of product PR: Core Runtime + Core.Tests + specs only.
