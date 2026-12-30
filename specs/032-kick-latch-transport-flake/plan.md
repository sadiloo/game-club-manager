# Implementation Plan: FakeKioskHubTransport HeartbeatCallCount race (`latch_fast_path` SyncContext flake)

**Branch**: `cursor/kick-latch-transport-flake` | **Date**: 2026-12-21 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/032-kick-latch-transport-flake/spec.md` (AC-1..AC-7, M-01..M-05; **0 open business questions**). Locked criteria sha256 `b7fa28074c20a4f1934013f06fc691cab4b50b9a87affb54cb649395b737a919`.

**Plan + tasks + analyze stage only.** Do **not** `/speckit.implement` until an explicit implement approval for `specs/032-kick-latch-transport-flake`. Stage 1 may push this specs branch; **NO PR**.

**Base**: `main` `cc05470f1c92c45339d929208c46e0c29b24de53`.

**Clarify**: **0 open business questions** (recorded in `spec.md` § Clarifications). No `clarify-questions.md`.

## Summary

Fix a **CONDITIONAL TEST-ONLY (`t1566`)** flake: `FakeKioskHubTransport.InvokeAsync("Heartbeat")` increments `HeartbeatCallCount` at `:65` **before** awaiting `HeartbeatHandler` at `:74`. `latch_fast_path_does_not_resume_on_captured_synchronization_context` (`KioskHeartbeatPendingKickLatchTests.cs:723`) waits on that count (`:804`) then asserts handler-written `postsAtPromptedInvokeEntry` (`:805-806`). On a thread-pool thread the test can observe the increment while the sentinel is still `-1` → false "prompted Invoke did not enter handler". Product latch fast path (`KioskRuntime.cs:539-544` `Task.Run` + `ConfigureAwait(false)`) is **not** edited under TEST-ONLY; AC-2 `Assert.Equal(0, postsAtPromptedInvokeEntry)` stays. Stage 3: handler-entry wait (**AC-1**), keep SyncContext assert (**AC-2**), Interlocked/Volatile count (+ optional signal) (**AC-3**), sibling audit (**AC-4**), forbid Sleep/Skip/retries (**AC-5**), 50× + suite (**AC-6**), 5/5 CI (**AC-7**), scratch RED→GREEN + M-01..M-05. Reclass PRODUCT only if AC-2 fails with real `PostCount != 0`. Fence: `tests/GameClub.Kiosk.Core.Tests/**` + this specs dir; **0** `src/**` / `installer/**` / `.github/**`; **0** Lane 1 overlap.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# / xunit 2; TFMs `net10.0;net48` on `GameClub.Kiosk.Core.Tests` |
| Primary fake | `tests/GameClub.Kiosk.Core.Tests/Fakes/FakeKioskHubTransport.cs` |
| Primary test | `KioskHeartbeatPendingKickLatchTests.latch_fast_path_does_not_resume_on_captured_synchronization_context` (`:723-815`) |
| Sibling suites | `KioskHeartbeatConnectedKickTests.cs`; also audit `KioskReconnectCoreTests.cs`, `KioskRuntimeInternetApplyTests.cs` |
| Product (read-only / scratch mutants) | `src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs` — `DelayHeartbeatIntervalAsync` `:529-568`, `RequestHeartbeatKick` `:~292-311` |
| Testing | `scripts/agent/test.sh tests/GameClub.Kiosk.Core.Tests/… --filter FullyQualifiedName~KioskHeartbeatPendingKickLatchTests`; Linux net10.0; Windows CI net48+net10 |
| Gate profile | **`t1566` TEST-ONLY fast gate** — `0 src/**` + scratch RED→GREEN + exact-SHA 5/5 CI + M-01..M-05 |
| Constraints | No Sleep/Delay polling fix; no timeout bumps; no Skip/retries; no weaken AC-2; no installer/`.github` |
| Scale | Small fake + one (or few) test wait sites |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Business / PO | **0 open** | Implement AC text as locked |
| Classification | CONDITIONAL TEST-ONLY (`t1566`) | Stage 3 plans **`0 src/**`**; document AC-2 reclass trigger |
| Gate | t1566 + scratch RED→GREEN + 5/5 CI | No Full Product Mutant Gate unless reclass |
| Lane 1 | Overlap 0 | Never touch `installer/**` / Lane 1 specs |
| AC-2 SyncContext | Keep `PostCount == 0` | Real `PostCount != 0` → PRODUCT reclass |
| Count-only siblings | No change | Audit marks COUNT-ONLY |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 1 only (no implement) | PASS |
| File fence Core.Tests + specs; 0 src/installer/.github | PASS |
| TDD / fail-capable; scratch RED→GREEN planned | PASS |
| TEST-ONLY → test/fake fix (not product latch) | PASS |
| No fake-green / no Sleep workaround / no Skip / no weaken AC-2 | PASS |
| Stage 1 push OK / **NO PR** | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/032-kick-latch-transport-flake/
├── spec.md       # Feature spec + clarify (0 business Qs)
├── plan.md       # This file
├── tasks.md      # Ordered TDD / gate tasks
└── analyze.md    # Coverage / consistency verdict
```

### Source & tests (Stage 3 allow-list ONLY)

```text
tests/GameClub.Kiosk.Core.Tests/
├── Fakes/FakeKioskHubTransport.cs                 # EDIT — Interlocked/Volatile count; optional entry/completion signal (AC-3)
├── KioskHeartbeatPendingKickLatchTests.cs         # EDIT — SyncContext fact wait (AC-1/AC-2); any MUST-FIX siblings
└── KioskHeartbeatConnectedKickTests.cs            # EDIT only if audit marks MUST-FIX (base: all COUNT-ONLY / already TCS)

# READ-ONLY evidence / must NOT edit under TEST-ONLY:
src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs    # latch fast path; scratch mutants only
installer/**                                        # Lane 1 forbidden
.github/**                                          # CI workflows forbidden
```

**Forbidden**: `src/**` (unless PRODUCT reclass), `installer/**`, `.github/**`, Sleep/Delay polling as fix, Skip, retries, weakened AC-2, committed scratch injection.

**Structure decision**: Prefer the smallest change that satisfies AC-1+AC-3: (a) make `HeartbeatCallCount` Interlocked-backed, and (b) either expose a fake handler-entered signal set immediately before/inside handler await, **or** wait on a TCS the SyncContext fact already owns inside its `HeartbeatHandler` (pattern already used by `ac2` `:137-163` and `ac5` `:327-361`). Do **not** change count-per-Invoke semantics.

---

## Detailed design

### 1. AC-1 / AC-2 / M-05 — Handler-entry wait + keep SyncContext assert

**Today** (`KioskHeartbeatPendingKickLatchTests.cs:791-806`):

```csharp
var postsAtPromptedInvokeEntry = -1;
transport.HeartbeatHandler = _ =>
{
    Interlocked.Exchange(ref postsAtPromptedInvokeEntry, counting.PostCount);
    TryRestoreLoopScIfPresent();
    return Task.FromResult(new KioskHeartbeatAck { SessionStatus = "Locked" });
};

var before = transport.HeartbeatCallCount;
// ... kick + release ...
await WaitUntil(() => transport.HeartbeatCallCount > before, 5000);
Assert.True(Volatile.Read(ref postsAtPromptedInvokeEntry) >= 0, "prompted Invoke did not enter handler");
Assert.Equal(0, Volatile.Read(ref postsAtPromptedInvokeEntry));
```

**Target**:

1. Wait until handler entry has published `postsAtPromptedInvokeEntry` (TCS set at top of handler, or fake `HeartbeatHandlerEntered` / completed signal) — **not** `HeartbeatCallCount > before` as the readiness predicate for handler-written state.
2. Keep both asserts' **meaning**: handler entered + `PostCount == 0`.
3. **M-05**: Reverting the wait to `HeartbeatCallCount` must go RED under scratch injection.
4. **AC-2 reclass**: If `PostCount != 0` with correct wait → PRODUCT (full gate; may touch `KioskRuntime.cs`).

### 2. AC-3 — Thread-safe fake counting (+ optional signal)

**Today** (`FakeKioskHubTransport.cs:14`, `:61-76`):

```csharp
public int HeartbeatCallCount { get; private set; }
// ...
HeartbeatCallCount++;
if (HeartbeatRequestHandler is not null) { ... await HeartbeatRequestHandler... }
else if (HeartbeatHandler is not null) { ... await HeartbeatHandler... }
```

**Target**:

1. Back count with `Interlocked.Increment` (private field + Volatile/Interlocked read property), preserving public `int HeartbeatCallCount` observation for existing asserts.
2. Optionally expose entry/completion TCS or callbacks for tests that need handler-phase ordering.
3. Keep single increment per Heartbeat Invoke on both `HeartbeatRequestHandler` and `HeartbeatHandler` paths.
4. Optional scratch-only delay hook between increment and handler (for RED→GREEN) — **not committed**.

### 3. AC-4 — Sibling audit (base `cc05470f`, verified by source read)

Rule: **MUST-FIX** = waits on `HeartbeatCallCount` **then** reads state written inside `HeartbeatHandler` / `HeartbeatRequestHandler`. **COUNT-ONLY** = wait/assert on count (and/or delay-seam counters) only. **ALREADY-OK** = already waits on handler-set TCS / other non-count signal before reading handler state.

#### `KioskHeartbeatPendingKickLatchTests.cs`

| Lines (approx) | Fact / region | Wait predicate | State read after wait | Verdict |
| --- | --- | --- | --- | --- |
| `:60` | `ac1_pre_publish_connected_kick_invokes_without_interval_delay` | `HeartbeatCallCount > before` | count + `delayFullyElapsed` / `delayEntryCount` (delay seam, not handler) | **COUNT-ONLY** — no change |
| `:137-163` | `ac2_dekker_interleave_prompt_invoke_without_intervening_delay` | `WaitTcs(nextInvokeStarted)` set **inside** handler `:140` | `delayCountAtPromptedInvoke` written in handler; then count assert `:164` | **ALREADY-OK** — do not regress |
| `:201`, `:212` | `ac3_one_kick_yields_exactly_one_invoke_then_parks` | count thresholds | count + `delayEntryCount` | **COUNT-ONLY** |
| `:254` | `ac3_pre_publish_fast_path_exactly_one_then_park` | `HeartbeatCallCount > before` | count + `delayEntryCount` | **COUNT-ONLY** |
| `:305` | `ac4_n_kicks_in_pre_publish_window_coalesce_to_one_invoke` | `HeartbeatCallCount >= before + 1` | count + `delayEntryCount` | **COUNT-ONLY** |
| `:327-361` | `ac5_inflight_connected_does_not_latch_immediate_second_invoke` | `WaitTcs(entered)` inside handler | `maxConcurrent` / count | **ALREADY-OK** |
| `:404`, `:431` | `ac6_start_async_clears_stale_pending_latch` | `HeartbeatCallCount >= 1` | count / park | **COUNT-ONLY** |
| `:494` | `ac7_steady_state_passes_configured_interval_and_parks` | `HeartbeatCallCount > invokesWhileParked` | count + `delayEntryCount` / `lastDelay` | **COUNT-ONLY** |
| `:578` | `ac8_cancel_on_disposed_cts_does_not_throw` | `HeartbeatCallCount > beforeInvoke` | count + `delayEntryCount` | **COUNT-ONLY** |
| `:648` | `heartbeat_failure_recorded_on_disconnected_else_branch` | `HeartbeatCallCount >= 1` | then ForceClose; failures list via event | **COUNT-ONLY** |
| `:681-706` | `heartbeat_failure_recorded_on_invoke_throw_catch_branch` | waits on `failures.Count` (event), not count | attempts in handler | **ALREADY-OK** (non-count wait) |
| `:804-806` | `latch_fast_path_does_not_resume_on_captured_synchronization_context` | `HeartbeatCallCount > before` | `postsAtPromptedInvokeEntry` written in handler `:794` | **MUST-FIX** (**AC-1**) |

#### `KioskHeartbeatConnectedKickTests.cs`

| Lines (approx) | Fact / region | Wait predicate | State read after wait | Verdict |
| --- | --- | --- | --- | --- |
| `:35` | `connected_kick_invokes_heartbeat_before_interval_elapses` | `HeartbeatCallCount > before` | count only `:37` | **COUNT-ONLY** |
| `:77` | `n_connected_events_wake_existing_loop_without_second_loop` | count ≥ before+i+1 | count + `delayCount` (delay seam) | **COUNT-ONLY** |
| `:97-134` | `kick_while_invoke_in_flight_does_not_start_parallel_invoke` | `entered.Task` inside handler | `maxConcurrent` / count | **ALREADY-OK** |
| `:163` | `stop_async_then_connected_does_not_invoke` | `HeartbeatCallCount >= 1` | snapshot count; post-stop count | **COUNT-ONLY** |
| `:192` | `down_state_attempts_use_interval_delay` | `HeartbeatCallCount >= 1` | then ForceClose; `intervalDelays` | **COUNT-ONLY** |
| `:213-235` | `consecutive_failures_reset_on_ack` | `ConsecutiveHeartbeatFailures` | failures counter | **ALREADY-OK** (non-count wait) |
| `:246-267` | `reconnect_keeps_session_id_on_heartbeat_request` | `seenSession == sessionId` set in `HeartbeatRequestHandler` | session | **ALREADY-OK** |

#### Other `HeartbeatCallCount` callers in `tests/GameClub.Kiosk.Core.Tests/**`

| File:lines | Usage | Verdict |
| --- | --- | --- |
| `KioskReconnectCoreTests.cs:143-149`, `:444-449` | Spin until `HeartbeatCallCount < 2` / assert `>= 2` | **COUNT-ONLY** |
| `KioskRuntimeInternetApplyTests.cs:315-328` | Snapshot counts around delay-gate beats (no wait-on-count→handler-state) | **COUNT-ONLY** / not race class |
| `FakeKioskHubTransport.cs:14`, `:65` | Definition / increment | **EDIT** under **AC-3** |

**AC-4 summary at base**: **1 MUST-FIX** (`:804-806` SyncContext fact). All criteria candidate lines (`PendingKickLatch` ~60,201,212,254,305,404,431; `ConnectedKick` ~35,77,163,192) audited as **COUNT-ONLY**. Several facts already use handler TCS (**ALREADY-OK**).

### 4. AC-5 — Forbidden tactics

Do not add `Thread.Sleep` / `Task.Delay` polling as the readiness mechanism for handler-written state; do not bump timeouts; do not Skip/retry; do not weaken or remove AC-2. Existing `WaitUntil` helpers that already poll with short Delay for **count-only** predicates may remain for COUNT-ONLY sites.

### 5. AC-6 / AC-7 — Local + CI

1. Repeat `KioskHeartbeatPendingKickLatchTests` 50× on net10 locally; net48 on Windows CI.
2. One full `scripts/agent/test.sh all` (or Core.Tests project) green.
3. Exact-SHA 5/5 `pull_request` CI incl. windows net48 and net10.

### 6. RED → GREEN (scratch-only)

| Step | Action | Expect |
| --- | --- | --- |
| RED | Inject gate in fake between increment and handler; hold until test would have read count | SyncContext fact fails with "prompted Invoke did not enter handler" |
| GREEN | AC-1/AC-3 fix; same injection | Fact passes; remove injection (not committed) |
| Mutants | Apply M-01..M-05 on scratch | Each mapped assert red → revert → green |
| CI | `pull_request` on exact SHA | 5/5 green |

### 7. Mutants (Stage 3 empirical; scratch under TEST-ONLY)

| Mutant | How to kill |
| --- | --- |
| M-01 | Remove `ConfigureAwait(false)` / replace fast-path yield with capturing resume (e.g. `Task.Yield`) in `KioskRuntime.cs:543` → AC-2 `PostCount == 0` red |
| M-02 | Skip fast path / do not consume `_heartbeatKickPending` → prompted Invoke missing → kick/SyncContext facts red |
| M-03 | Double Invoke per kick → count asserts (AC-3 consumers / ac3/ac4) red |
| M-04 | Break SC restore / before-publish hook ordering on fast path → SyncContext / installPhase asserts red |
| M-05 | Revert test wait to `HeartbeatCallCount` → scratch injection RED |

Regex/source-text kills **do not** count. Product mutants restored before commit under TEST-ONLY.

---

## Line-number anchors (base `cc05470f`)

| Symbol / region | Path:lines |
| --- | --- |
| `HeartbeatCallCount` property | `FakeKioskHubTransport.cs:14` |
| `HeartbeatCallCount++` before handler | `:65` |
| `HeartbeatRequestHandler` / `HeartbeatHandler` await | `:66-75` |
| SyncContext fact | `KioskHeartbeatPendingKickLatchTests.cs:723-815` |
| `postsAtPromptedInvokeEntry` + handler write | `:791-796` |
| Race wait + asserts | `:804-806` |
| `CountingSynchronizationContext` | `:829+` |
| AC-2 Dekker already-OK TCS | `:137-163` |
| Product fast path | `KioskRuntime.cs:539-544` |
| Before-publish hook invoke | `:531` |
| `RequestHeartbeatKick` latch set | `:303` |
| Kick collection definition | `KioskHeartbeatConnectedKickTests.cs:308-309` |

---

## Risks / non-goals

| Risk | Mitigation |
| --- | --- |
| "Fix" by Sleep / timeout bump / Skip | **Forbidden** — AC-5 |
| Weakening `Assert.Equal(0, postsAtPromptedInvokeEntry)` | **Forbidden** — AC-2 |
| Editing product latch under false TEST-ONLY | Only if AC-2 real `PostCount != 0` reclass |
| Touching installer / Lane 1 | Fence + analyze |
| Changing count semantics for other suites | AC-3 — preserve count-per-Invoke |
| Committing scratch injection | Explicit not committed |
| Claiming Linux-only as full proof | net48 still required on Windows CI (AC-6/AC-7) |

## Implementation order (Stage 3 preview)

1. RED: scratch injection proves SyncContext fact fails on count wait.
2. GREEN: AC-3 fake count safety + AC-1 handler-entry wait; keep AC-2 assert.
3. Confirm AC-4: only MUST-FIX sites edited; COUNT-ONLY/ALREADY-OK untouched.
4. 50× class + full Core.Tests; M-01..M-05 scratch kills; 5/5 CI.
5. Diff fence audit (`tests/GameClub.Kiosk.Core.Tests/**` + specs only).

**STOP** — no product/test code in Stage 1.
)
