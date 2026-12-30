# Implementation Plan: Kiosk heartbeat slow-apply residual proof gap (Issue #79 / R-1 + R-2)

**Branch**: `cursor/kiosk-heartbeat-slow-apply-flake` | **Date**: 2026-12-21 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/034-kiosk-heartbeat-slow-apply-flake/spec.md` (**AC-1..AC-7**, **M-01..M-06**; **0 open clarify questions**). Locked criteria sha256 `774862ce333b92aea7bf705dea5050094ae07209a06a4c0451d0395fbec4e730`.

**Plan + tasks + analyze stage only.** Do **not** `/speckit.implement` until an explicit implement approval for `specs/034-kiosk-heartbeat-slow-apply-flake`. Stage 1 may push this specs branch; **NO PR**.

**Base**: `main` `e59d6734fbfb3c26169c5737c9b01a190e46a756`.

**Clarify**: **0 open clarify questions** (recorded in `spec.md` § Clarifications). No `clarify-questions.md`.

## Stage 2 binding adjustments (ADJ-1..ADJ-5) — locked by `stage2-REPORT.md`

| ADJ | Binding implement rule |
| --- | --- |
| **ADJ-1** | Record every `InternetApplied` in arrival order tagged with handler beat index; null while blocked; first non-null on a later beat with exact E/1/false/null; keep AC-4 internal asserts |
| **ADJ-2** | Kill **M-05a**, **M-05b**, **M-05c** individually (8 mutant runs total with M-01..M-04, M-06) |
| **ADJ-3** | Await post-apply heartbeat via handler TCS + `WaitAndReleaseOneAsync` loop ≤8; no polling / Delay / budget bumps |
| **ADJ-4** | Each mutant kill must be a named assertion / `Assert.Fail` label (never hang-timeout-only); record exact text |
| **ADJ-5** | ≥3 proof uses **only** handler-side counter; `HeartbeatCallCount` must not appear in the target fact; Fake changes additive-only if any |

## Summary

Fix a **TEST-ONLY (`t1566`)** residual proof gap on already event-driven main (PR #120 / `d9467322` removed Issue #79’s wall-clock `WaitUntilAsync` race). The target fact `PcInternet_heartbeat_continues_during_slow_internet_apply_and_reports_result_on_later_beat` (`KioskRuntimeInternetApplyTests.cs:262`) still:

1. **R-1**: Asserts only `runtime.LastInternetReportForTests` after `TestInternetApplyWorkerOnQueueDrainedAsync` — never observes `KioskHeartbeatRequest.InternetApplied` on a later heartbeat. Product piggyback lives at `KioskRuntime.cs:482`.
2. **R-2**: Sets `beatTarget` from `transport.HeartbeatCallCount` (incremented in `FakeKioskHubTransport.cs:66` **before** the handler) then waits/asserts via a handler-local `beat` counter — same skew class as PR #122 / `032`.

Stage 3: switch the target fact to `HeartbeatRequestHandler` (and/or an additive request log / handler-completed count on the fake), assert null-while-blocked + later-beat exact payload, unify the ≥3 counter to one source, keep drain-hook + internal field asserts, leave the other 8 facts untouched, prove scratch RED→GREEN + **M-01..M-06**, then exact-SHA 5/5 + ≥50× Windows net10.0. **`0 src/**`** unless Stage 3 discovers a real product defect → STOP / escalate to بن.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# / xunit 2; TFMs `net10.0;net48` on `GameClub.Kiosk.Core.Tests` |
| Primary test | `tests/GameClub.Kiosk.Core.Tests/KioskRuntimeInternetApplyTests.cs` — fact `:262-341` |
| Optional fake (additive) | `tests/GameClub.Kiosk.Core.Tests/Fakes/FakeKioskHubTransport.cs` |
| Product (read-only / scratch mutants) | `src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs` — `RunHeartbeatAsync` `:465-527`, `OfferInternetCommand` `:590-632`, apply worker `:681+`, `ApplyInternetCommandAsync` `:781-829`, `PublishInternetReport` `:838-869` |
| Protocol | `KioskHeartbeatRequest.InternetApplied` (`KioskProtocol.cs:49-53`); `KioskInternetAppliedReport` |
| Existing observation pattern | `KioskRuntimeInternetVerdictTests` already uses `HeartbeatRequestHandler` to record `request.InternetApplied` |
| Testing | `scripts/agent/test.sh tests/GameClub.Kiosk.Core.Tests/… --filter FullyQualifiedName~PcInternet_heartbeat_continues_during_slow_internet_apply`; Linux net10.0; Windows CI net48+net10 |
| Gate profile | **`t1566` TEST-ONLY fast gate** — `0 src/**` + scratch RED→GREEN + exact-SHA 5/5 CI + M-01..M-06 + ≥50× target |
| Constraints | No Sleep/Delay polling; no timeout bumps; no Skip/retries/Trait quarantine; do not lower ≥3; no wall-clock cadence; Lane 2 overlap 0 |
| Scale | Small — one fact + optional additive fake surface |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Business / PO | **0 open** | Implement AC text as locked |
| Classification | TEST-ONLY (`t1566`) | Stage 3 plans **`0 src/**`**; escalate if product defect found |
| Gate | t1566 + scratch RED→GREEN + 5/5 CI + ≥50× | No Full Product Mutant Gate unless reclass |
| Lane 2 / PR #124 | Overlap 0 | Never touch Server tests / `033-*` |
| R-3 drain hook | Keep; not sole proof | Keep `reportReady`; add later-beat request assert |
| Counter source | One source | Prefer handler-completed / request-captured; stop mixing with pre-handler `HeartbeatCallCount` for the ≥3 proof |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 1 only (no implement) | PASS |
| File fence target test (+ additive fake) + specs; 0 src/installer/scripts/.github/Server/033 | PASS |
| TDD / fail-capable; scratch RED→GREEN planned | PASS |
| TEST-ONLY → test/fake fix (not product) | PASS |
| No fake-green / no Sleep workaround / no Skip / no weaken ≥3 or field asserts | PASS |
| Stage 1 push OK / **NO PR** | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/034-kiosk-heartbeat-slow-apply-flake/
├── spec.md       # Feature spec + clarify (0 open Qs)
├── plan.md       # This file
├── tasks.md      # Ordered TDD / gate tasks
└── analyze.md    # Coverage / consistency verdict
```

### Source & tests (Stage 3 allow-list ONLY)

```text
tests/GameClub.Kiosk.Core.Tests/
├── KioskRuntimeInternetApplyTests.cs              # EDIT — target fact only (R-1/R-2/AC-1..AC-5)
└── Fakes/FakeKioskHubTransport.cs                 # EDIT only if additive (handler-completed count / request log)

# READ-ONLY evidence / must NOT edit under TEST-ONLY:
src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs    # piggyback + offer/apply; scratch mutants only
tests/GameClub.Server.Tests/**                     # Lane 2 forbidden
specs/033-*/**                                     # Lane 2 forbidden
installer/** / scripts/** / .github/**             # forbidden
```

**Forbidden**: `src/**` (unless PRODUCT escalate), Server tests, `033-*`, other Kiosk.Core test files, Sleep/Delay polling as fix, Skip, retries, Trait quarantine, weakened asserts, committed scratch injection.

**Structure decision (minimal)**: Prefer rewriting the target fact to use `HeartbeatRequestHandler` (already on the fake) to (a) deliver beat-1 command / later Open acks, (b) record each `request.InternetApplied`, and (c) drive the ≥3 / enoughBeats counter from **handler completion** (or from the recorded request list length) — one source. Keep `ControlledDelayGate`, `applyBlock` / `applyEntered`, and `reportReady` drain TCS. Optionally add an additive `HeartbeatHandlerCompletedCount` or request log on the fake **only if** it simplifies AC-5 without changing existing callers’ behaviour.

---

## Detailed design

### 1. AC-1 / AC-2 / AC-3 / AC-4 / R-1 — Observe heartbeat requests

**Today** (`KioskRuntimeInternetApplyTests.cs:262-341`, abbreviated):

```csharp
transport.HeartbeatHandler = _ =>
{
    var n = Interlocked.Increment(ref beat);
    if (n >= Volatile.Read(ref beatTarget)) enoughBeats.TrySetResult(true);
    if (n == 1) return Task.FromResult(ackWithInternetCommand);
    return Task.FromResult(openAck);
};
// ... applyBlock, reportReady ...
var hbBeforeRelease = transport.HeartbeatCallCount;
Volatile.Write(ref beatTarget, hbBeforeRelease + 3);
// gate releases → enoughBeats
Assert.True(transport.HeartbeatCallCount >= hbBeforeRelease + 3, ...);
Assert.Null(runtime.LastInternetReportForTests);
applyBlock.TrySetResult(true);
await AwaitTcs(reportReady.Task, ...);
Assert.Equal(epoch, runtime.LastInternetReportForTests!.Epoch);
// ... Version/On/Error — NO request.InternetApplied observation
```

**Target**:

1. Use `HeartbeatRequestHandler` (pattern: `KioskRuntimeInternetVerdictTests`) so each Invoke exposes `KioskHeartbeatRequest`.
2. Record `request.InternetApplied` (ConcurrentQueue / list under lock) for every completed handler beat.
3. While apply blocked (after applyEntered, before `applyBlock` release): assert every recorded payload so far is `null`; assert `LastInternetReportForTests` null; assert `LastSuccessfulHeartbeatAckUtc` not null (**AC-2**).
4. Drive ≥3 further beats via gate; wait on a TCS tied to the **same** counter that records completed handler/request beats (**AC-1** + **AC-5**).
5. Release apply; await `reportReady` (keep R-3 hook); keep internal field asserts (**AC-4**).
6. Release **≥1 further** gate beat; assert at least one recorded request after publish carries `InternetApplied` with Epoch==E, Version==1, On==false, Error==null (**AC-3** / closes **R-1**).
7. Dispose runtime.

Bounded waits stay ≤ today’s budgets (`AwaitTcs` 2 s / 5 s; 10 s CTS hang backstop). No new wall-clock spin.

### 2. AC-5 / R-2 — Single counter source

**Today skew**:

| Observation | When it advances | Role today |
| --- | --- | --- |
| `FakeKioskHubTransport.HeartbeatCallCount` (`:66`) | Immediately on Heartbeat Invoke, **before** handler | `hbBeforeRelease` / `hbAfterGate` / feeds `beatTarget` |
| Handler-local `beat` (`:278`) | Inside handler after entry | `enoughBeats` completion |

**Target**: Pick **one**:

- **Option A (preferred, no fake API change)**: Count only inside `HeartbeatRequestHandler` (Interlocked); set `beatTarget` from that same counter after applyEntered; assert delta ≥3 from that counter.
- **Option B (additive fake)**: Expose `HeartbeatHandlerCompletedCount` (or request log length) incremented **after** the handler returns; use only that for ≥3 / enoughBeats. Must not change existing `HeartbeatCallCount` semantics for other callers.

Do **not** set targets from pre-handler `HeartbeatCallCount` while waiting on a post-handler counter.

### 3. AC-6 — Sibling isolation

- Edit **only** the target fact body (and shared helpers only if strictly required and behaviour-preserving for siblings).
- Do not change the other 8 facts’ arrange/act/assert.
- If touching `FakeKioskHubTransport`, additions must be opt-in / unused-by-default so existing callers stay green without edits.

### 4. Forbidden tactics (AC + criteria §8)

No `Thread.Sleep` / `Task.Delay` polling; no timeout or CTS bumps as the fix; no Skip / retries / Trait quarantine; no lowering ≥3; no removing field asserts; no wall-clock `TestHeartbeatInterval` cadence (keep 60 s + gate); no `src/**` under TEST-ONLY.

### 5. Local stability + CI (AC-7)

- Include the target test in a **≥50×** repeat on Windows **net10.0** (scratch CI allowed before GO) — 0 failures.
- Exact-SHA **5/5** `pull_request` CI green (windows net48 + net10 included).
- Full `GameClub.Kiosk.Core.Tests` green once at end (Linux net10.0 locally; Windows CI covers net48).

---

## TDD RED→GREEN design (scratch; never committed)

### RED-A — Historical Issue #79 wall-clock shape

1. On a scratch tree at `d9467322^` (or temporarily restore the pre-PR #120 `WaitUntilAsync` wall-clock version of the target fact).
2. Inject a scratch CPU/thread-pool stall in the heartbeat path (e.g. blocking delay inside HeartbeatHandler for beats ≥2).
3. Expect RED: `"condition not met before deadline"` at the old `WaitUntilAsync` site.
4. Show main’s event-driven version (current base / fixed Stage 3 test) passes under the **same** stall.
5. Revert scratch injection; do not commit.

### RED-B — R-1 proof gap (M-02)

1. On **current main** (unfixed test): apply scratch product mutant **M-02** (`InternetApplied` always null on the heartbeat request — e.g. force `InternetApplied = null` in `RunHeartbeatAsync` request construction at `:482`, while still writing `_lastInternetReport`).
2. Expect the **unfixed** target fact stays **GREEN** (gap proved — only `LastInternetReportForTests` is checked).
3. With the **fixed** test (AC-3 later-beat assert): same M-02 is **RED**.
4. Restore product; do not commit mutant.

### GREEN

1. Fixed test passes under RED-A stall (event-driven) and kills RED-B / M-02.
2. Fixed test passes 50/50 (net10.0; net48 via Windows CI if targeted).
3. `git diff` shows only fenced files.

---

## Concrete product mutants M-01..M-06 (scratch tree)

Each mutant is applied on a scratch working tree against product (or, for wait-regression, against the test), run the **fixed** target fact, expect RED, then restore. **Zero survivors. Never commit.**

| ID | Needle (concrete edit intent) | Expected RED signal on fixed test |
| --- | --- | --- |
| **M-01** | In `OfferInternetCommand` (`KioskRuntime.cs:590+`), after enqueue/ensure worker, **await** the in-flight apply / worker join (or call `ApplyInternetCommandAsync` synchronously from the heartbeat path) so `RunHeartbeatAsync` cannot proceed while apply is blocked | ≥3 further beats while `applyBlock` held fails / applyEntered blocks heartbeat progress (**AC-1**) |
| **M-02** | In `RunHeartbeatAsync` request construction (`:482`), always set `InternetApplied = null` (ignore `_lastInternetReport`) | Later-beat payload assert fails (**AC-3**); internal `LastInternetReportForTests` may still pass — proves R-1 power |
| **M-03** | Publish a placeholder report (non-null `_lastInternetReport`) **before** awaiting guard apply inside `ApplyInternetCommandAsync` / at offer time, so mid-apply heartbeats already carry `InternetApplied` | AC-2 null-while-blocked fails |
| **M-04** | At start of `PublishInternetReport` (`:838+`), `return` early (drop all publishes) | AC-3 later-beat missing report; AC-4 `LastInternetReportForTests` null/assert fail |
| **M-05** | On the success path in `ApplyInternetCommandAsync` (`:807-815`), mutate published fields (wrong Epoch, Version≠1, On=true, or Error=`"mutated"`) | AC-3 / AC-4 field equality fails |
| **M-06** | Skip `OfferInternetCommand(ack.Internet)` for the first ack that carries Internet (e.g. comment out / no-op `:485` when command non-null on beat 1) | `applyEntered` never completes / AC-1 fails |

Stage 2 may lock byte-exact needles/hunks; Stage 1 locks the intents above as implement-binding mutant design.

---

## Complexity tracking

| Topic | Decision |
| --- | --- |
| Fake API growth | Prefer Option A (request handler + local counter) first; Option B only if needed for AC-5 clarity |
| Sibling facts | No drive-by “improvements” |
| Product seams | No new test seams in `src/**`; existing `TestGuardInternetApplyAsync`, drain hook, delay gate suffice |
| Issue #79 comment | Human/develop Stage 3 — not this Stage 1 push |

---

## Implementation phases (Stage 3 preview)

1. **Gate** — explicit implement approval; reconfirm criteria hash + fence.
2. **RED** — RED-A + RED-B (M-02) scratch demos.
3. **GREEN** — rewrite target fact (R-1/R-2); optional additive fake; keep siblings.
4. **Mutants** — M-01..M-06 scratch kills; restore.
5. **Prove** — ≥50× Windows net10.0; full Core.Tests; exact-SHA 5/5 CI; fence diff.
6. **Close** — Issue #79 comment by develop/بن (wall-clock fixed in PR #120; residual proof gap fixed here).
