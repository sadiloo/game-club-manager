# Implementation Plan: KioskRuntimeInternetApplyTests Windows net10.0 Flake (Conditional Test-Only)

**Branch**: `cursor/kiosk-internet-apply-flake` | **Date**: 2026-12-21 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/029-kiosk-internet-apply-flake/spec.md` (AC-1..AC-6, M-01..M-07; **0 open business questions**).

**Plan + tasks + analyze stage only.** Do **not** `/speckit.implement` until explicit implement approval for `specs/029-kiosk-internet-apply-flake`.

**Base**: `main` `29596bb1a82975a36eca3cbbe0dae7015ac4e0ee`.

**Clarify**: **0 open business questions** (recorded in `spec.md` § Clarifications). No `clarify-questions.md`.

**Classification**: **CONDITIONAL TEST-ONLY (`t1566` fast gate)** — `0` product defects found in `src/GameClub.Kiosk.Core/**` by trace; re-classify to PRODUCT only if deterministic **AC-4** fails on real Windows CI after event-driven waits land.

## Summary

Stabilize `KioskRuntimeInternetApplyTests` on Windows `net10.0` by replacing wall-clock `WaitUntilAsync` (`Task.Yield` spin at `:43-52`) with event-driven TCS waits signalled from `TestGuardInternetApplyAsync` / `HeartbeatHandler`, without raising timeouts beyond today's 2 s / 5 s and without weakening FIFO / dedup / stop-restart asserts. Strengthen the FIFO fact with a thread-safe order collection and a pre-release “v2 not started” assert. Keep the stop/restart `pipe_error` + exactly-once v1 under ≥3 dup beats + v2 path. Add **AC-4**: a cadence-controlled fact using `TestHeartbeatIntervalDelayAsync` that proves offer-in-flight / drain-race applies exactly once FIFO. Enforce **AC-5** pool hygiene (no `.Wait`/`.GetResult()` in new/changed code; optional latch-hook conversion only if Windows still fails). Kill **M-01..M-07** on a scratch product tree, then restore so the Stage 3 commit has **`0 src/**`**.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# — tests in `GameClub.Kiosk.Core.Tests` (`net10.0;net48`) |
| Primary file | `tests/GameClub.Kiosk.Core.Tests/KioskRuntimeInternetApplyTests.cs` |
| Optional | `tests/GameClub.Kiosk.Core.Tests/KioskHeartbeatPendingKickLatchTests.cs` (AC-5 pool hooks only) |
| Product under test (read-only under fence) | `KioskRuntime.OfferInternetCommand` / worker / `InternetOfferMonotonicGate.TryOffer` |
| Testing | xUnit; reuse `FakeKioskHubTransport`, existing TCS apply gates, drain seam |
| Target | Windows CI job `windows net48 and net10` (flake surface); Linux net10.0 for iteration |
| Constraints | Test-only fence; no timeout↑; no Skip/retries/catch-ignore; no pool-blocking Waits in new/changed code; mutants scratch-only |
| Scale | Six existing facts + one new AC-4 fact; class currently has no `[Collection]` |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Business/PO | **0 open** | No product-policy forks |
| Classification | CONDITIONAL TEST-ONLY until AC-4 Windows green | Stage 3 plans **`0 src/**`**; document re-class trigger only |
| Mutants | M-01..M-07 already concrete | Stage 3 kills on scratch tree; restore |
| Timeouts | ≤ today's 2 s / 5 s | Never increase `WaitAsync` budgets |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 1 only (no implement) | PASS |
| File fence Core.Tests (+ specs); `0 src/**` | PASS |
| No Skip / retries / catch-ignore / timeout↑ | PASS |
| Deterministic event-driven waits; no sleep-as-wait | PASS |
| Mutants scratch-only → restore | PASS |
| Server / migrations / Guard / installer / `.github` | Forbidden — PASS |
| Single push specs only; no PR this stage | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/029-kiosk-internet-apply-flake/
├── spec.md       # Feature spec + clarify (0 business Qs)
├── plan.md       # This file
├── tasks.md      # Ordered Stage 3 tasks
└── analyze.md    # Coverage / consistency verdict
```

### Source & tests (Stage 3 allow-list ONLY)

```text
tests/GameClub.Kiosk.Core.Tests/
├── KioskRuntimeInternetApplyTests.cs   # PRIMARY — rewrite waits; AC-2/AC-3 strengthen; add AC-4
└── KioskHeartbeatPendingKickLatchTests.cs  # OPTIONAL — only if AC-5 needs non-blocking hook conversion
```

**Forbidden**: `src/**` (unless re-classified), `installer/**`, `src/GameClub.Kiosk.Guard/**`, Server, migrations, `.github/**`.

**Structure decision**: Prefer keeping all internet-apply facts in `KioskRuntimeInternetApplyTests.cs`. Add test-local helpers in that file (or private nested helpers) rather than new production seams. Do **not** edit product hooks unless re-classified.

---

## Detailed design

### 1. Replace `WaitUntilAsync` (AC-1)

Today (`:43-52`):

```csharp
private static async Task WaitUntilAsync(Func<bool> condition, int timeoutMs)
{
    var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
    while (DateTime.UtcNow < deadline && !condition())
    {
        await Task.Yield();
    }
    Assert.True(condition(), "condition not met before deadline");
}
```

Stage 3 normative approach:

1. For **Nth apply started**: signal a `TaskCompletionSource` (or indexed array of TCS) from `TestGuardInternetApplyAsync` on entry; await with `WaitAsync(TimeSpan.FromMilliseconds(budget))` where budget ∈ {2000, 5000} matching today's call site.
2. For **Nth heartbeat / duplicate beat**: signal from `HeartbeatHandler` when the beat is observed; same bounded await.
3. For **report present / version match**: prefer signalling when the apply completes / report is published if a natural seam exists; otherwise a single bounded await on a TCS set from the apply completion path inside the test's `TestGuardInternetApplyAsync` is preferred over Yield-spin. If a tiny helper remains, it MUST NOT be Yield-spin-until-deadline as today's primary mechanism for the flake lines — event signals first.
4. Remove reliance on `"condition not met before deadline"` as the flake surface for `:158` / `:241`.

**Timeout map (do not increase)**:

| Site (base) | Budget | Purpose |
| --- | --- | --- |
| `:95-97` | 5_000 | ≥3 heartbeats during slow apply |
| `:107`, `:156`, `:158`, `:161-163`, `:207`, `:230`, `:241`, `:250`, `:327`, `:405`, `:485` | 2_000 | apply/report/beat waits |

### 2. FIFO fact (`PcInternet_internet_apply_fifo_without_reordering_or_duplicate_enqueue`) — AC-2

Keep behavioural pins:

- Order exactly `[1, 2]`
- `InternetApplyInvocationCountForTests == 2`
- Last report Version 2 / `Error` null

Add / change:

- Replace `List<long> order` (`:133`) with a thread-safe collection (e.g. `ConcurrentQueue<long>` or lock + list).
- Introduce an explicit **v2-entry** TCS completed when `TestGuardInternetApplyAsync` sees version 2; assert it is **not** completed before `gates[0].TrySetResult(true)`.
- Wait for second apply via that TCS (event-driven), not `WaitUntilAsync(() => order.Count >= 2, 2_000)`.

### 3. Stop/restart fact — AC-3

Keep behavioural pins:

- After `runtime.DisposeAsync()` during in-flight apply: `LastInternetReportForTests.Error == "pipe_error"`
- On runtime2: first apply of v1 (`applyCount >= 1`), then ≥3 further duplicate beats of v1 with `applyCount` still 1, then offer v2 → `applyCount >= 2`

Change:

- Count duplicate beats via TCS / Interlocked + signal on the 3rd beat (event-driven), not Yield-spin to `duplicateBeats >= 3`.
- Do not weaken “exactly once” or drop the ≥3 beat requirement.

### 4. AC-4 product-behaviour proof (new fact)

Name suggestion (snake_case, match suite):  
`PcInternet_offer_while_apply_in_flight_or_drain_race_applies_exactly_once_fifo_under_controlled_delay_gate`

Design:

1. Set `TestHeartbeatIntervalDelayAsync` to park until the test releases a TCS (controlled cadence — never use free-running 20 ms as proof).
2. Hold v1 inside `TestGuardInternetApplyAsync` behind a gate.
3. Offer / deliver v2 while v1 is in flight **and/or** use `TestInternetApplyWorkerOnQueueDrainedAsync` + `TestOfferInternetCommandForTests` to race the drain decision (same seam as existing Krace fact `:255+`, but cadence-controlled and focused on AC-4 proof).
4. Release gates deliberately; assert order `[1,2]`, invocation count 2, single-flight peak ≤ 1 as applicable.
5. This fact is the classification closer: if it fails on real Windows CI after AC-1 waits, re-open product (`KioskRuntime.cs`) — out of this plan's fence.

### 5. Pool hygiene (AC-5)

- In `KioskRuntimeInternetApplyTests` changes: use `await tcs.Task.WaitAsync(...)` only; never `.Wait()` / `.GetResult()` on pool threads.
- Existing latch helpers `ArmOneShotBeforePublishHold` / `ArmOneShotBeforeCancelHold` (`:846-879`) and inline `:771` use `ManualResetEventSlim.Wait` up to 8 s — **leave alone** unless Windows AC-1/AC-4 still fail after the primary rewrite; then convert those hooks to async/non-blocking gates (tests only).

### 6. Anti-weakening (AC-6)

Checklist before Stage 3 push:

- No `[Fact(Skip=...)]` / `Assert.Skip` / retry loops / empty catches swallowing failures.
- No timeout constants raised above mapped budgets.
- FIFO order, invocation count, pipe_error, exactly-once v1, ≥3 dup beats, v2 apply — all remain.

### 7. Locked mutants (kill matrix — criteria verbatim; lines verified on base)

| ID | Mutation (scratch only) | Killed by |
| --- | --- | --- |
| M-01 | `OfferInternetCommand` skips queue dedup loop (`:606-612`) → duplicate apply | **AC-3** |
| M-02 | In-flight key check (`:601-604`) removed → duplicate apply while in flight | **AC-3** / **AC-4** |
| M-03 | Queue replaced by LIFO (Stack / Dequeue from tail) → order wrong | **AC-2** / **AC-4** |
| M-04 | `EnsureInternetApplyWorkerLocked` never restarts completed worker (return when worker non-null) → lost v2 | **AC-4** |
| M-05 | Worker drops the Nth dequeued command (continue without apply) → count wrong | **AC-2** |
| M-06 | Runtime dispose does not publish `pipe_error` for in-flight apply | **AC-3** |
| M-07 | Gate watermark check removed (`InternetOfferMonotonicGate` same-epoch watermark `:108-123`; criteria cites `:103-118`) → restart re-applies v1 | **AC-3** |

Procedure: apply one mutant on a temporary worktree/scratch checkout → run named tests → expect RED → restore → GREEN. Committed Stage 3 tree: **`git diff` shows `0 src/**`**.

### 8. Verification gate (Stage 3)

1. `scripts/agent/build.sh tests/GameClub.Kiosk.Core.Tests/GameClub.Kiosk.Core.Tests.csproj` (or Core + Tests).
2. `scripts/agent/test.sh tests/GameClub.Kiosk.Core.Tests/GameClub.Kiosk.Core.Tests.csproj --filter "FullyQualifiedName~KioskRuntimeInternetApplyTests"` — green on Linux net10.0.
3. Co-run filter including latch + Krace internet facts; 10× loop of the class.
4. Mutants M-01..M-07 scratch RED→restore GREEN.
5. Diff fence: only `tests/GameClub.Kiosk.Core.Tests/**` + `specs/029-*/**`.
6. Windows CI (`windows net48 and net10`) green on exact SHA — required for AC-4 classification finality and AC-6.

Prefer AGENTS.md scripts while iterating; full `scripts/agent/test.sh all` once at end of implement stage.

---

## Complexity tracking

| Violation | Why needed | Simpler alternative rejected because |
| --- | --- | --- |
| New AC-4 fact (not only rewrite waits) | Classification requires deterministic product proof without wall-clock cadence | Raising timeouts / Skip forbidden; existing facts still use short intervals as ambient cadence |
| Optional latch-hook conversion | Pool blockers may still starve internet-apply waits on Windows | Ignoring AC-5 would leave the flake vector in the suite |

---

## Implementation notes (Stage 3)

- Edit **tests only** under the fence.
- Do not touch `src/GameClub.Kiosk.Core/**` in the Stage 3 commit.
- Do not weaken existing 6 facts' behavioural asserts.
- Do not add source-regex “proof” tests.
- Stop before implement until parent GO; Stage 1 push is specs-only, **no PR**.
