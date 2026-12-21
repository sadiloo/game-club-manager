# Feature Specification: FakeKioskHubTransport HeartbeatCallCount race (`latch_fast_path` SyncContext flake)

**Feature Branch**: `cursor/kick-latch-transport-flake` (git); SpecKit dir `specs/032-kick-latch-transport-flake`

**Created**: 2026-12-21

**Status**: Stage 1 — specify + clarify + plan + tasks + analyze complete. **STOP before `implement`.** Specs committed + pushed; **NO PR**.

**Input**: Locked Pre-Spec Criteria (`/cursor/stores/bot/kick-latch-transport-flake/criteria.md`, sha256 `b7fa28074c20a4f1934013f06fc691cab4b50b9a87affb54cb649395b737a919`) — root-cause proof, file fence, **AC-1..AC-7**, **M-01..M-05**, CONDITIONAL TEST-ONLY (`t1566` fast gate). Lane 2 Stage 1 Spec Kit ONLY. Target failure: `KioskHeartbeatPendingKickLatchTests.latch_fast_path_does_not_resume_on_captured_synchronization_context`.

**Base commit (Stage 1 branch root)**: `cc05470f1c92c45339d929208c46e0c29b24de53` (`main`, merge of PR #120).

**Classification (Stage 3)**: **CONDITIONAL TEST-ONLY (`t1566` fast gate, `0 src/**`)**. Product latch fast path in `KioskRuntime.DelayHeartbeatIntervalAsync` is **untouched** under this fence. Classification finalizes only after **exact-SHA 5/5 Windows CI green** (incl. windows net48 + net10) **and** scratch-gate **RED→GREEN** demo. **Reclassify PRODUCT** (full gate; fence may reopen `src/GameClub.Kiosk.Core/**`) if any **AC-2** assert fails with a **real** value (`PostCount != 0`) after the handler-entry wait is correct — i.e. not the sentinel `-1` / "prompted Invoke did not enter handler" race.

**Scope fence (Stage 3 — planned)**:
- **Allow**:
  - Tests: `tests/GameClub.Kiosk.Core.Tests/**` — primarily `Fakes/FakeKioskHubTransport.cs` + `KioskHeartbeatPendingKickLatchTests.cs` (and any sibling callers flagged **MUST-FIX** by the AC-4 audit)
  - Specs: `specs/032-kick-latch-transport-flake/**`
- **Forbidden**:
  - **`0 src/**`** (unless re-classified PRODUCT after AC-2 real `PostCount != 0`)
  - **`0 installer/**`** (Lane 1; Lane 1 specs dir must differ — this is `032-*`, not Lane 1)
  - **`0 .github/**`**, **0** Server / migrations / Guard product edits
  - No `Thread.Sleep` / `Task.Delay` polling added as the wait mechanism; no timeout bumps; no `[Fact(Skip=…)]`; no retries; no weakened/removed asserts (especially AC-2 SyncContext `PostCount == 0`)

**Product / UX**: No operator-facing change. SyncContext no-Post guarantee of the latch fast path remains asserted by `Assert.Equal(0, postsAtPromptedInvokeEntry)` and **must stay**. Under TEST-ONLY, only the test fake / wait seam changes.

**Stage 3 Gate Profile (`t1566`)**:
- Exact-SHA **5/5 `pull_request` CI green** (windows net48 + net10 included) (**AC-7**)
- Scratch-only gate injection **RED→GREEN** (not committed) (**AC / RED→GREEN**)
- Local class **50× green** (net10; net48 on Windows CI) + full `GameClub.Kiosk.Core.Tests` green (**AC-6**)
- Mutants **M-01..M-05** killed (scratch product/test tree; restored — **0 `src/**`** committed under TEST-ONLY)
- **0** surviving forbidden tactics

---

## Goal

Eliminate the nondeterministic failure in `latch_fast_path_does_not_resume_on_captured_synchronization_context` caused by waiting on `FakeKioskHubTransport.HeartbeatCallCount` (incremented **before** `HeartbeatHandler` runs) then immediately asserting handler-written `postsAtPromptedInvokeEntry`. Replace that wait with a **handler-entry signal**; make fake heartbeat counting thread-safe; keep the SyncContext `PostCount == 0` assert verbatim in meaning; fix every sibling that shares the same race pattern; prove via scratch RED→GREEN + mutants + exact-SHA CI — without touching product latch code unless AC-2 reclassifies.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `cc05470f1c92c45339d929208c46e0c29b24de53` |
| Criteria hash | **PASS** — sha256 `b7fa28074c20a4f1934013f06fc691cab4b50b9a87affb54cb649395b737a919` |
| Feature dir | **PASS** — `specs/032-kick-latch-transport-flake` |
| Git branch | **PASS** — `cursor/kick-latch-transport-flake` |
| Goal already met on base? | **NO** — `InvokeAsync("Heartbeat")` still does non-atomic `HeartbeatCallCount++` at `:65` **before** `await HeartbeatHandler` at `:74`; SyncContext fact still waits on count at `:804` then reads handler-written sentinel at `:805-806` |
| Lane 1 overlap | **PASS** — Stage 3 allow-list has **0** `installer/**`; specs dir is `032-*` (≠ Lane 1) |
| Business clarify | **PASS** — **0** open (criteria: **PO decision: none needed**) |

### Observed `main` (`cc05470f`) ground truth (read-only)

| Claim | Confirmed |
| --- | --- |
| Classification | **CONDITIONAL TEST-ONLY (`t1566`)** — flake is test-wait vs fake ordering; product SyncContext guarantee still asserted |
| Fake increment-before-handler | `FakeKioskHubTransport.cs:63-76` — `methodName == "Heartbeat"` → `HeartbeatCallCount++` (`:65`, non-atomic, non-volatile property `:14`) → optional `HeartbeatRequestHandler` (`:66-69`) → else `HeartbeatHandler` (`:72-75`) |
| Flaky fact | `KioskHeartbeatPendingKickLatchTests.cs:723` — `latch_fast_path_does_not_resume_on_captured_synchronization_context` |
| Handler writes PostCount | `:791-796` — `postsAtPromptedInvokeEntry` sentinel `-1`; handler `Interlocked.Exchange(..., counting.PostCount)` |
| Race wait | `:799-806` — `WaitUntil(() => transport.HeartbeatCallCount > before, 5000)` then `Assert.True(... >= 0, "prompted Invoke did not enter handler")` then `Assert.Equal(0, …)` |
| Product fast path (read-only evidence) | `KioskRuntime.cs:539-544` — consume `_heartbeatKickPending` then `await Task.Run(() => { }).ConfigureAwait(false);` (non-capturing yield) |
| Kick latch set | `KioskRuntime.cs:303` — `RequestHeartbeatKick` `Interlocked.Exchange(ref _heartbeatKickPending, 1)` then cancel interval CTS |
| Before-publish hook | `KioskRuntime.cs:531` — `TestHeartbeatDelayBeforePublishHook?.Invoke()` at start of `DelayHeartbeatIntervalAsync` |
| Collection | Both kick suites share `[Collection("kiosk-heartbeat-kick")]` (`PendingKickLatchTests.cs:13`, `ConnectedKickTests.cs:8`; definition `ConnectedKickTests.cs:308-309`) |
| TFMs | Tests `net10.0;net48`; Linux runs net10.0; Windows CI runs both |
| CI evidence (criteria) | main runs `50709062310`, `50709036670`; PR #120 run `50806230667` job `156792588786` red; same job green on push run `50806225506` (same SHA) → nondeterministic |

---

## Clarifications

### `/speckit.clarify` — 2026-12-21

**0 open business / product / UI questions.**

Rationale: Locked `criteria.md` states **PO decision: none needed**. AC-1..AC-7, M-01..M-05, TEST-ONLY/`t1566` classification, AC-2 reclass trigger (`PostCount != 0`), file fence, scratch RED→GREEN shape, and forbidden tactics are fully specified. No operator-facing copy, UX, pricing, or policy choice is introduced.

No `clarify-questions.md` produced. No `[NEEDS CLARIFICATION]` markers remain. Proceed to `/speckit.plan`.

---

## Gaps addressed

| ID | Defect | Spec response |
| --- | --- | --- |
| **G-RACE** | Wait on `HeartbeatCallCount` observes increment before `HeartbeatHandler` writes `postsAtPromptedInvokeEntry` → false "did not enter handler" | **AC-1** — wait on handler-entry signal (TCS/latch inside handler, or fake entered/completed signal) |
| **G-SC** | SyncContext no-Post guarantee must remain asserted | **AC-2** — keep `Assert.Equal(0, postsAtPromptedInvokeEntry)` meaning; reclass PRODUCT if real `PostCount != 0` |
| **G-COUNT** | Non-atomic / non-volatile `HeartbeatCallCount++` | **AC-3** — Interlocked/Volatile (+ optional completion signal); count-per-Invoke semantics unchanged |
| **G-SIB** | Other callers may share wait-then-read-handler-state pattern | **AC-4** — full sibling audit table; MUST-FIX sites same pattern; count-only unchanged |
| **G-FAKE** | Sleeps / timeout bumps / Skip / retries / weakened asserts | **AC-5** — forbidden |
| **G-LOCAL** | Need local stability proof | **AC-6** — class 50× + full Core.Tests green |
| **G-CI** | Nondeterministic Windows CI | **AC-7** — 5/5 exact-SHA PR CI green |
| **G-DEMO** | Need deterministic RED before GREEN | Scratch-gate injection between increment and handler (not committed) |
| **G-MUT** | Product + fix-regression survivors | **M-01..M-05** scratch kills |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — SyncContext fact waits for handler entry, not Invoke count (Priority: P1)

As CI on Windows/Linux, `latch_fast_path_does_not_resume_on_captured_synchronization_context` MUST wait until the prompted Heartbeat **handler has entered** (and written `postsAtPromptedInvokeEntry`) before asserting, and MUST still prove `PostCount == 0` at handler entry.

**Why this priority**: Direct fix for the observed flake (`AC-1`, `AC-2`, `M-05`).

**Independent Test**: After fake/test change, fact green under race pressure; scratch injection between increment and handler makes **pre-fix** fail with "prompted Invoke did not enter handler" and **post-fix** pass (**RED→GREEN**).

**Acceptance Scenarios**:

1. **Given** prompted Connected kick after SC install on the loop thread, **When** the test waits on a handler-entry signal (not `HeartbeatCallCount`), **Then** `postsAtPromptedInvokeEntry >= 0` and `Assert.Equal(0, postsAtPromptedInvokeEntry)` (**AC-1**, **AC-2**).
2. **Given** scratch gate holds between `HeartbeatCallCount++` and `HeartbeatHandler`, **When** pre-fix test runs, **Then** it fails deterministically with "prompted Invoke did not enter handler"; post-fix passes (**RED→GREEN**, **M-05**).
3. **Given** a real `PostCount != 0` after correct handler-entry wait, **When** AC-2 fails, **Then** Stage 3 **reclassifies PRODUCT** (out of pure `t1566` fence) (**AC-2** reclass).

---

### User Story 2 — Thread-safe fake counting + unchanged count semantics (Priority: P1)

As every other Core.Tests consumer of `HeartbeatCallCount`, the fake MUST count each Heartbeat Invoke exactly once with thread-safe publication, including the `HeartbeatRequestHandler` path, without changing count-per-Invoke meaning.

**Why this priority**: `AC-3` + protect count-only siblings (**AC-4** count-only rows).

**Independent Test**: Existing count asserts in kick / reconnect / internet-apply suites stay green; Interlocked/Volatile (or equivalent) used for the counter.

**Acceptance Scenarios**:

1. **Given** concurrent Invoke and test-thread reads, **When** `HeartbeatCallCount` is observed, **Then** increments are not lost/torn (**AC-3**).
2. **Given** `HeartbeatRequestHandler` takes precedence over `HeartbeatHandler`, **When** Invoke runs, **Then** count still increments once per Invoke (**AC-3**).

---

### User Story 3 — Sibling audit: fix race-class sites only (Priority: P1)

As a reviewer, every `tests/GameClub.Kiosk.Core.Tests/**` site that waits on `HeartbeatCallCount` then reads state written inside `HeartbeatHandler` / `HeartbeatRequestHandler` MUST be listed and fixed the same way; count-only waits need no change.

**Why this priority**: `AC-4` completeness; avoid leaving isomorphic flakes.

**Independent Test**: Audit table in plan/tasks; MUST-FIX sites use handler-entry (or equivalent) waits; COUNT-ONLY sites untouched.

**Acceptance Scenarios**:

1. **Given** the base-`cc05470f` audit, **When** Stage 3 implements, **Then** every MUST-FIX row is fixed; every COUNT-ONLY row is left as count-only (**AC-4**).
2. **Given** AC-5 constraints, **When** Stage 3 lands, **Then** no Sleep/Delay polling wait, no timeout bump, no Skip, no retry, no weakened AC-2 (**AC-5**).

---

### User Story 4 — Local + CI proof under `t1566` (Priority: P1)

As the gatekeeper for TEST-ONLY, Stage 3 MUST show class 50× green, full Core.Tests green, scratch RED→GREEN, M-01..M-05 kills, and 5/5 exact-SHA CI — with **0 `src/**`** unless AC-2 reclassifies.

**Why this priority**: `AC-6`, `AC-7`, `t1566` close.

**Acceptance Scenarios**:

1. **Given** Stage 3 HEAD, **When** `KioskHeartbeatPendingKickLatchTests` runs 50× on net10 (net48 on Windows CI), **Then** all green (**AC-6**).
2. **Given** full `GameClub.Kiosk.Core.Tests`, **When** run once at end, **Then** green (**AC-6**).
3. **Given** exact Stage 3 SHA, **When** `pull_request` CI runs, **Then** 5/5 green incl. windows net48 and net10 (**AC-7**).

---

## Edge Cases

- Thread-pool runtime observes `HeartbeatCallCount++` before handler body runs (primary flake).
- `HeartbeatRequestHandler` path also increments before awaiting the request handler — same ordering class if a test waited on count then read request-handler-written state (none MUST-FIX on base besides the SyncContext fact).
- Count-only waits that also observe `delayEntryCount` / delay seams are **not** the HeartbeatHandler race class (delay counters are written outside the fake Invoke handler).
- Sites that already wait on a TCS set inside `HeartbeatHandler` (e.g. `ac2_dekker…` `nextInvokeStarted`, `ac5` / ConnectedKick `entered`) are already correct — do not regress them to count waits.
- Scratch injection must not be committed; product mutants applied only on scratch tree under TEST-ONLY.
- If AC-2 fails with real `PostCount != 0`, stop claiming TEST-ONLY and escalate (PRODUCT reclass).

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001 (AC-1)**: SyncContext fact (and any MUST-FIX sibling) MUST wait for a handler-entry signal set inside `HeartbeatHandler` / `HeartbeatRequestHandler` (or a fake `HeartbeatHandlerEntered` / completed signal), **not** for `HeartbeatCallCount`, before asserting handler-written state.
- **FR-002 (AC-2)**: `Assert.Equal(0, postsAtPromptedInvokeEntry)` (SyncContext no-Post) MUST remain verbatim in meaning. If it fails with real `PostCount != 0` after AC-1 is correct → **reclassify PRODUCT**.
- **FR-003 (AC-3)**: `FakeKioskHubTransport` Heartbeat counting MUST be thread-safe (`Interlocked` / `Volatile`) and/or expose a completion/entry signal; count-per-Invoke semantics (incl. `HeartbeatRequestHandler` path) unchanged for other tests.
- **FR-004 (AC-4)**: Full sibling audit of `tests/GameClub.Kiosk.Core.Tests/**` wait-on-`HeartbeatCallCount` then read-handler-state sites; MUST-FIX same way; COUNT-ONLY unchanged. Candidates verified at base (see plan audit table).
- **FR-005 (AC-5)**: No `Thread.Sleep`/`Task.Delay` polling added as the race fix; no timeout bumps; no Skip; no retries; no weakened/removed asserts.
- **FR-006 (AC-6)**: Class 50× green (net10; net48 on Windows CI) + full `GameClub.Kiosk.Core.Tests` green.
- **FR-007 (AC-7)**: 5/5 `pull_request` CI green on exact SHA incl. windows net48 and net10.
- **FR-008 (RED→GREEN)**: Scratch-only gate between increment and handler call → pre-fix RED with "prompted Invoke did not enter handler"; post-fix GREEN. Injection not committed.
- **FR-009 (M-01..M-05)**: All five mutant intents killed; any product survivor blocks; under TEST-ONLY mutants live on scratch tree then restore (`0 src/**` committed).
- **FR-010 (Fence)**: Stage 3 edits stay in `tests/GameClub.Kiosk.Core.Tests/**` + this specs dir; **0** `src/**` / `installer/**` / `.github/**` unless PRODUCT reclass.

### Key Entities

- **`FakeKioskHubTransport`**: Test fake; `HeartbeatCallCount`; `HeartbeatHandler` / `HeartbeatRequestHandler`; Stage 3 makes count safe + optional entry/completion signal.
- **`latch_fast_path_does_not_resume_on_captured_synchronization_context`**: Flaky fact; `postsAtPromptedInvokeEntry` + `CountingSynchronizationContext`.
- **`KioskRuntime.DelayHeartbeatIntervalAsync`**: Product latch fast path (`Task.Run` + `ConfigureAwait(false)`) — **read-only** under TEST-ONLY; scratch mutants only.
- **`t1566`**: Test-only fast gate — exact-SHA CI + scratch RED→GREEN + `0 src/**`.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: SyncContext fact never fails on sentinel `-1` / "prompted Invoke did not enter handler" due to count-vs-handler ordering (**AC-1**).
- **SC-002**: `Assert.Equal(0, postsAtPromptedInvokeEntry)` still enforced; real `PostCount != 0` triggers PRODUCT reclass (**AC-2**).
- **SC-003**: Fake count is Interlocked/Volatile-safe; other count asserts unchanged in meaning (**AC-3**).
- **SC-004**: Audit table complete; only MUST-FIX sites changed (**AC-4**).
- **SC-005**: No forbidden wait tactics (**AC-5**).
- **SC-006**: 50× class + full suite green (**AC-6**); 5/5 CI (**AC-7**).
- **SC-007**: Scratch RED→GREEN captured; M-01..M-05 killed; fence = Core.Tests + specs only (**FR-008..FR-010**).

## Assumptions

- Preferred fix shape: expose a fake handler-entered (and/or completed) signal **or** set a TCS inside the test's `HeartbeatHandler` and wait on that (matching existing `ac2` / `ac5` patterns) — Stage 3 picks the minimal shape that satisfies AC-1/AC-3 for all MUST-FIX rows.
- Count-only `WaitUntil(() => HeartbeatCallCount …)` remains acceptable for tests that only assert invoke counts / delay-seam counters.
- Product latch SyncContext behaviour is already correct on base; TEST-ONLY is conditional until AC-2 stays green with real (non-sentinel) observations on CI.
- Scratch injection / product mutants are never committed under TEST-ONLY.

## Out of Scope

- Any committed edit to `src/**` (unless AC-2 PRODUCT reclass).
- `installer/**` (Lane 1), Guard product, Server, migrations, `.github/**`.
- Weakening or removing AC-2 SyncContext assert.
- Sleeps, timeout increases, Skip, retries.
- Opening a PR in Stage 1.
- Changing CI workflows.

## Locked acceptance criteria (verbatim mapping)

| ID | Locked criterion (criteria.md) |
| --- | --- |
| AC-1 | Wait for handler-entry signal (TCS/latch inside handler, or fake entered/completed), not `HeartbeatCallCount`, before asserting handler-written state |
| AC-2 | `Assert.Equal(0, postsAtPromptedInvokeEntry)` kept verbatim in meaning; real `PostCount != 0` → PRODUCT reclass |
| AC-3 | Fake counting thread-safe (Interlocked/Volatile) and/or completion signal; count-per-Invoke semantics unchanged |
| AC-4 | Sibling audit of every wait-on-count then read-handler-state site; MUST-FIX same way; count-only no change |
| AC-5 | No Sleep/Delay polling, timeout bumps, Skip, retries, weakened/removed asserts |
| AC-6 | Class 50× green (net10; net48 on Windows CI) + full Core.Tests green |
| AC-7 | 5/5 PR CI green on exact SHA incl. windows net48 and net10 |

## Locked mutants (verbatim mapping)

| ID | Mutant | Must fail |
| --- | --- | --- |
| M-01 (R3-M3) | Latch fast-path await resumes on captured SyncContext (remove `ConfigureAwait(false)` / equivalent) | AC-2 (`PostCount == 0`) |
| M-02 | Prompted kick on Connected not dispatched (fast path skipped) | kick / SyncContext / count facts |
| M-03 | Duplicate prompted Invoke per kick | count asserts |
| M-04 | SyncContext restore / before-publish hook ordering broken in fast path | SyncContext / ordering asserts |
| M-05 | Fix-regression: test reverts to waiting on `HeartbeatCallCount` | scratch injection RED |

## RED → GREEN proof plan (Stage 3, scratch-only injection)

1. **RED**: Inject a test-only gate in the fake between `HeartbeatCallCount++` and handler call; release only after the test has observed the count advance (or hold until timeout). Pre-fix SyncContext fact fails deterministically with "prompted Invoke did not enter handler".
2. **GREEN**: Apply AC-1/AC-3 fix; same injection → fact passes; remove injection (not committed).
3. **Mutants**: Empirically apply M-01..M-05 on scratch; each mapped test red → revert → green.
4. **CI**: 5/5 `pull_request` green on exact HEAD SHA (**AC-7**).
)
