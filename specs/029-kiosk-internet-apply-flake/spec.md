# Feature Specification: KioskRuntimeInternetApplyTests Windows net10.0 Flake (Conditional Test-Only `t1566`)

**Feature Branch**: `cursor/kiosk-internet-apply-flake` (git); SpecKit dir `specs/029-kiosk-internet-apply-flake`

**Created**: 2026-12-21

**Status**: Stage 1 — specify + clarify + plan + tasks + analyze complete. **STOP before `implement`.** Single push of specs only; **no PR**.

**Input**: Locked Pre-Spec Criteria (`/cursor/stores/bot/kiosk-internet-apply-flake/criteria.md`, sha256 `4c495a30fd6ece92b30ad6fc7b12fd2bb1b6cedee9b3748cb238288825a76134`) — **AC-1..AC-6**, **M-01..M-07**, CONDITIONAL TEST-ONLY (`t1566` fast gate).

**Base commit**: `29596bb1a82975a36eca3cbbe0dae7015ac4e0ee` (`main` — Merge PR #118)

**Classification (Stage 3)**: **CONDITIONAL TEST-ONLY (`t1566` fast gate)**. Product trace found **0** lost-signal defects in `src/GameClub.Kiosk.Core/**`. Label becomes final only after **AC-4** passes on real Windows CI (`windows net48 and net10`). If AC-4 still fails there after event-driven waits, **re-classify as PRODUCT** and re-open `src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs` (out of this fence until then).

**Scope fence (Stage 3)**:
- **Allowed**: `tests/GameClub.Kiosk.Core.Tests/**` ONLY — primary `KioskRuntimeInternetApplyTests.cs` (+ test-local helpers); optionally pool-blocking hooks in `KioskHeartbeatPendingKickLatchTests.cs` if **AC-5** needs them; plus this specs dir.
- **Forbidden**: **`0` `src/**`** (unless re-classified), `0` `installer/**`, `0` `src/GameClub.Kiosk.Guard/**` (Lane 1), `0` Server, `0` migrations, `0` `.github/**`.
- **Forbidden test tactics**: no `Skip`, no retries, no catch-ignore, no timeout increases (bounded waits ≤ today's **2 s / 5 s**), no `.Wait` / `.GetResult()` blocking thread-pool threads in new/changed code, no weakened FIFO / dedup / stop-restart asserts.

**Product / UX**: No product, UX, or API changes under the conditional fence. Heartbeat / internet-apply behaviour stays as verified on base.

---

## Goal

Eliminate Windows `net10.0` flakes in `KioskRuntimeInternetApplyTests` where wall-clock `WaitUntilAsync` (`Task.Yield` spin) times out under thread-pool starvation from parallel collections (notably latch-test hooks that `ManualResetEventSlim.Wait` up to 8 s on pool threads). Replace those waits with **event-driven** TCS signals; keep FIFO / stop-restart / dedup asserts unweakened; add a deterministic **AC-4** product-behaviour proof that does not rely on wall-clock heartbeat cadence; keep pool hygiene (**AC-5**); kill locked mutants **M-01..M-07** via the new/changed tests on a scratch product tree that is then restored (**0 `src/**` diff**).

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `29596bb1a82975a36eca3cbbe0dae7015ac4e0ee` (`git rev-parse HEAD`) |
| Criteria hash | **PASS** — sha256 `4c495a30fd6ece92b30ad6fc7b12fd2bb1b6cedee9b3748cb238288825a76134` |
| Feature dir | **PASS** — `specs/029-kiosk-internet-apply-flake` |
| Git branch | **PASS** — `cursor/kiosk-internet-apply-flake` |
| Goal already met on base? | **NO** — `WaitUntilAsync` still wall-clock spins; CI flakes documented |
| Lane 1 / Guard overlap | **PASS** — `src/GameClub.Kiosk.Guard/**` forbidden |
| Business clarify | **PASS** — **0** open (criteria § Business / PO ambiguities: 0) |

### Observed `main` (`29596bb1`) ground truth (read-only)

| Claim | Confirmed |
| --- | --- |
| `WaitUntilAsync` wall-clock `Task.Yield` spin + Assert | `KioskRuntimeInternetApplyTests.cs:43-52` (Assert `:51`) |
| Failing wait `:158` — `order.Count >= 2` within 2 s | FIFO fact `PcInternet_internet_apply_fifo_without_reordering_or_duplicate_enqueue` (`:118-168`) |
| Failing wait `:241` — `duplicateBeats >= 3` within 2 s | Stop/restart fact `PcInternet_runtime_stop_during_internet_apply_publishes_report_and_skips_duplicate_on_restart` (`:171-253`) |
| Sibling `WaitUntilAsync` call sites (same class) | `:95-97` (5 s), `:107`, `:156`, `:161-163`, `:207`, `:230`, `:250`, `:327`, `:405`, `:485` (2 s) |
| FIFO uses non-thread-safe `List<long> order` | `:133` written on apply worker / read on test thread |
| Class has **no** `[Collection]` (can parallelize with latch suite) | class `:12` |
| Latch pool-blocking hooks | `KioskHeartbeatPendingKickLatchTests.cs` `ManualResetEventSlim.Wait` `:771`, `ArmOneShotBeforePublishHold` `:857`, `ArmOneShotBeforeCancelHold` `:875` (up to 8 s); collection `kiosk-heartbeat-kick` |
| Offer path | `KioskRuntime.OfferInternetCommand` `:590-632` — in-flight key `:601-604`, queue dedup `:606-612`, `TryOffer` `:614`, Enqueue + `EnsureInternetApplyWorkerLocked` `:629-630` |
| Worker ensure / restart | `EnsureInternetApplyWorkerLocked` `:634-649` — returns only if worker non-null **and** not completed (`:636`) |
| Worker loop | `RunInternetApplyWorkerAsync` `:681-779` — drain under lock `:697-717`; `ShouldSkipDequeuedCommand` `:729`; apply `:752`; clear in-flight `:756-761` |
| Apply / `pipe_error` | `ApplyInternetCommandAsync` `:781-828` — catch → `GuardInternetClientErrorCodes.MapException` → `pipe_error` for non-timeout (`GuardInternetClientErrorCodes.cs:10,19`) |
| Publish locks (re-entrant with offer) | `PublishInternetReport` lock `:844`; `PublishRepublishedGuardFinalReport` lock `:879` |
| Heartbeat loop (no apply-worker dependency) | `RunHeartbeatAsync` `:465-520+` — cadence via `TestHeartbeatIntervalDelayAsync` / `TestHeartbeatInterval` (`:119`, `:135`, delay seam `:548-549`) |
| Test seams for apply | `TestGuardInternetApplyAsync` `:137`; `InternetApplyInvocationCountForTests` `:141`; `TestInternetApplyWorkerOnQueueDrainedAsync` `:144`; `TestOfferInternetCommandForTests` `:152`; `TestInternetApplyCommandStartedForTests` `:150` |
| Gate `TryOffer` | `InternetOfferMonotonicGate.cs:83-146` — IssuedAt validity `:235-244`; same-epoch watermark `:108-123` (criteria cites `:103-118` for the watermark/stale path intent) |
| Existing 6 facts (all must stay green, unweakened) | listed below |
| TFMs | Core `netstandard2.0;net10.0`; Tests `net10.0;net48` |

Existing `KioskRuntimeInternetApplyTests` facts (all MUST stay green, unweakened except wait mechanism):

1. `PcInternet_heartbeat_continues_during_slow_internet_apply_and_reports_result_on_later_beat`
2. `PcInternet_internet_apply_fifo_without_reordering_or_duplicate_enqueue` (**AC-2**)
3. `PcInternet_runtime_stop_during_internet_apply_publishes_report_and_skips_duplicate_on_restart` (**AC-3**)
4. `PcInternet_command_offered_after_worker_exit_decision_applied_by_new_worker_without_overlap`
5. `PcInternet_heartbeat_restart_during_apply_preserves_single_flight_and_newer_report`
6. `PcInternet_restart_defers_v2_guard_apply_until_orphaned_v1_finishes`

### CI flake evidence (criteria verbatim context)

| Job | Run / SHA | Failing fact (wait line) |
| --- | --- | --- |
| 156433354544 | 50695857139 / main `edc6ee2a` | stop_during_apply…restart (`:241`) and fifo… (`:158`) |
| 156433023796 | 50695756535 / `c7dccb0a` (PR #117) | fifo… (`:158`) |
| 156438725400 | 50697547158 / `7ccef485` (PR #118) | stop_during_apply…restart (`:241`) |

All raise `"condition not met before deadline"` from `WaitUntilAsync` Assert `:51`. Failures cluster after PR #116 latch suite entered. Linux local: 0 failures (including suite pinned to 1–2 CPUs). Trigger: Windows-runner thread-pool / CPU starvation under blocked-pool-thread load.

---

## Clarifications

### `/speckit.clarify` — 2026-12-21

**0 open business questions.**

Rationale (locked criteria § “Business / PO ambiguities: 0”):

- Classification, file fence, AC-1..AC-6, M-01..M-07, timeout ceilings (2 s / 5 s), and forbidden tactics are **locked**.
- No product, UX, Persian UI, or API decisions.
- No `[NEEDS CLARIFICATION]` markers remain.
- No `clarify-questions.md` produced.

---

## Gaps addressed

| ID | Defect | Spec response |
| --- | --- | --- |
| **Flake / WaitUntil** | Wall-clock `Task.Yield` spin misses apply/beat progress under pool starvation | **AC-1** — event-driven TCS from apply entry / beat observation; bounded `WaitAsync` ≤ 2 s / 5 s |
| **FIFO flake + racey list** | `:158` timeout; `List<long>` shared across threads | **AC-2** — event-driven Nth-apply wait; thread-safe order; v2-entry TCS not completed before `gate[0]` release |
| **Stop/restart flake** | `:241` timeout waiting for ≥3 duplicate beats | **AC-3** — event-driven beat count; keep `pipe_error`, exactly-once v1 under ≥3 dup beats, then v2 |
| **Classification proof** | Test-only label not final without deterministic product proof on Windows | **AC-4** — controlled delay-gate fact; offer-in-flight / drain-race applied exactly once FIFO |
| **Pool hygiene** | Latch hooks block pool threads with `.Wait` up to 8 s | **AC-5** — new/changed code must not `.Wait`/`.GetResult()`; optional latch-hook conversion if Windows still fails |
| **Weakening / Skip** | Temptation to raise timeouts or Skip | **AC-6** — forbidden; Windows CI green on exact SHA; 10× local class loop + latch/Krace co-run green |
| **Mutant coverage** | Product regressions must still be killed by tests | **M-01..M-07** — scratch-tree mutants; restore → `0 src/**` |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Event-driven waits replace wall-clock spin (Priority: P1)

As a maintainer running Windows CI `net10.0`, the internet-apply facts MUST wait on **signals** (Nth apply entry via `TestGuardInternetApplyAsync`, Nth heartbeat via `HeartbeatHandler`) rather than spinning on `Task.Yield` until a wall-clock deadline. Bounded waits MUST NOT exceed today's 2 s / 5 s values. No busy spin and no sleeps as the wait mechanism.

**Why this priority**: Direct fix for the documented CI flake root cause (starvation vs product lost-signal).

**Independent Test**: Refactor `WaitUntilAsync` usages in `KioskRuntimeInternetApplyTests` (all 6 facts that call it) to TCS / `WaitAsync` patterns; prove FIFO and stop/restart no longer depend on wall-clock cadence for the previously failing lines (**AC-1**, **AC-2**, **AC-3**).

**Acceptance Scenarios**:

1. **Given** the class helper that today spins until a deadline (`:43-52`), **When** Stage 3 lands, **Then** the two flake facts and sibling facts in the class that used it wait on event-driven signals with bounded `WaitAsync` ≤ today's timeouts (**AC-1**).
2. **Given** FIFO v1 held in `TestGuardInternetApplyAsync` behind `gate[0]`, **When** v2 is offered while v1 is in flight, **Then** order is exactly `[1,2]`, `InternetApplyInvocationCountForTests == 2`, v2-entry TCS is **not** completed before `gate[0]` release, last report is Version 2 with `Error` null, and order uses a **thread-safe** collection (**AC-2**).
3. **Given** runtime1 dispose during in-flight apply, **When** runtime2 re-offers v1 then ≥3 further duplicate beats then v2, **Then** runtime1 publishes `Error == "pipe_error"`, runtime2 applies v1 exactly once while ≥3 dup beats are observed (event-driven), then applyCount reaches 2 for v2 — asserts unweakened (**AC-3**).

---

### User Story 2 — Deterministic product-behaviour proof (AC-4) (Priority: P1)

As a reviewer deciding whether the flake is test-only, a new fact MUST drive beats through a controlled `TestHeartbeatIntervalDelayAsync` gate and MUST NOT rely on wall-clock heartbeat cadence. It MUST prove that an offer made while another apply is in flight, or racing the worker's drain decision, is applied **exactly once** and in **FIFO** order. Passing this on real Windows CI finalizes the TEST-ONLY classification.

**Why this priority**: Gate for `t1566` conditional classification (criteria).

**Independent Test**: New fact in `KioskRuntimeInternetApplyTests` (or tightly scoped sibling under the same test project path fence) using delay-gate + apply-entry TCS; assert exactly-once FIFO (**AC-4**, kills **M-02**, **M-03**, **M-04**, **M-05** as applicable).

**Acceptance Scenarios**:

1. **Given** apply v1 held in flight and a controlled delay gate (no free-running 20 ms interval as proof), **When** v2 is offered (or an offer races the drain decision via existing drain seam `TestInternetApplyWorkerOnQueueDrainedAsync` / `TestOfferInternetCommandForTests`), **Then** both versions apply exactly once in order `[1,2]` with invocation count 2 (**AC-4**).

---

### User Story 3 — Pool hygiene and anti-weakening (Priority: P2)

As a Windows CI runner sharing a thread pool with the kick-latch suite, new or changed test code MUST NOT block pool threads with `.Wait` / `.GetResult()`. If AC-1/AC-4 still fail on Windows only because latch hooks block the pool, converting those hooks to non-blocking gates is in scope (**tests only**). No Skip, retries, catch-ignore, timeout increases, or weakened FIFO/dedup/stop-restart asserts.

**Why this priority**: Prevents re-introducing the starvation vector; locks quality bar (**AC-5**, **AC-6**).

**Independent Test**: Code review of changed tests + optional rewrite of `ArmOneShotBeforePublishHold` / `ArmOneShotBeforeCancelHold` / inline `:771` Wait; Windows CI green on exact SHA; 10× local class loop and co-run with latch/Krace classes (**AC-5**, **AC-6**).

**Acceptance Scenarios**:

1. **Given** Stage 3 diffs under the fence, **When** reviewed, **Then** no new/changed `.Wait` / `.GetResult()` on pool threads (**AC-5**).
2. **Given** the exact Stage 3 SHA on Windows CI job `windows net48 and net10`, **When** Kiosk.Core.Tests `net10.0` runs, **Then** green; local 10× class + latch/Krace co-run green; no Skip/retries/catch-ignore/timeout↑/weakened asserts (**AC-6**).

---

### Edge Cases

- Bounded waits remain ≤ **2_000** ms (majority of today's calls) and ≤ **5_000** ms (today's slow-apply heartbeat wait at `:95-97`) — never larger.
- FIFO: assert v2 has **not** started before releasing `gate[0]` (TCS incomplete), not merely final order.
- Stop/restart: `pipe_error` on dispose-cancel path via `MapException` → `PipeError`; watermark + in-flight/queue dedup prevent duplicate v1 applies under ≥3 re-offers.
- AC-4 must not use free-running wall-clock cadence as the proof of progress.
- Mutants applied only on a scratch/temporary tree; after kill evidence, restore so Stage 3 product diff is **`0 src/**`**.
- Re-classification trigger: AC-4 fails on real Windows CI after event-driven waits → PRODUCT; then (and only then) `KioskRuntime.cs` may leave the fence — out of Stage 3 as planned here.
- Existing Krace drain fact (`PcInternet_command_offered_after_worker_exit_decision_applied_by_new_worker_without_overlap`) stays unweakened; may inform AC-4 design but AC-4 must be cadence-controlled.

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001 (AC-1)**: Replace `WaitUntilAsync`'s wall-clock `Task.Yield` spin (`:43-52`) for the flake facts and sibling facts in `KioskRuntimeInternetApplyTests` that use it with event-driven waits (e.g. TCS signalled from `TestGuardInternetApplyAsync` on Nth apply entry and/or from `HeartbeatHandler` on Nth beat), awaited with bounded `WaitAsync`. No busy spin; no sleeps as the wait. Bounds ≤ today's 2 s / 5 s.
- **FR-002 (AC-2)**: FIFO fact keeps order exactly `[1,2]`; `InternetApplyInvocationCountForTests == 2`; v2-entry TCS not completed before `gate[0]` release; last report Version 2 / `Error` null; replace `List<long> order` with a thread-safe collection.
- **FR-003 (AC-3)**: Stop/restart fact: runtime1 dispose during in-flight apply → `Error == "pipe_error"`; runtime2 applies v1 exactly once while ≥3 further duplicate beats of v1 are observed (event-driven count); then v2 applied (`applyCount` reaches 2). No assertion weakened.
- **FR-004 (AC-4)**: Add a deterministic fact that drives beats through a controlled `TestHeartbeatIntervalDelayAsync` gate (never wall-clock cadence as proof). Proves offer-while-in-flight and/or race with worker drain is applied exactly once in FIFO order. This is the evidence that finalizes TEST-ONLY classification when green on real Windows CI.
- **FR-005 (AC-5)**: New or changed code in this class (and any optional latch-hook edits) MUST NOT block thread-pool threads with `.Wait` or `.GetResult()`. Converting latch `ManualResetEventSlim.Wait` hooks to non-blocking gates is in scope **only if** needed for Windows AC-1/AC-4 after the primary rewrite.
- **FR-006 (AC-6)**: No Skip, no retries, no catch-ignore, no timeout increases, no weakened FIFO/dedup/stop-restart asserts. Windows CI (`windows net48 and net10`) green on the exact SHA. A 10× local loop of the class, plus the class run together with the latch/Krace classes, must be green.
- **FR-007 (fence)**: Stage 3 edits only under `tests/GameClub.Kiosk.Core.Tests/**` (+ this specs dir). **`0 src/**`** unless re-classified after AC-4 Windows failure.
- **FR-008 (M coverage)**: Every **M-01..M-07** MUST be killed by the new/changed behavioural tests when the mutant is applied on a scratch tree; then restore so committed diff has **`0 src/**`**.
- **FR-009 (regression)**: All 6 existing facts stay green and unweakened (wait mechanism may change; behavioural asserts must not loosen).

### Key Entities

- **Event-driven wait**: `TaskCompletionSource` (or equivalent) signalled from apply-entry / beat-observation seams; awaited with bounded `WaitAsync`.
- **Thread-safe apply order**: concurrent collection (or lock-protected list) replacing `List<long> order` in the FIFO fact.
- **Controlled heartbeat delay gate**: `TestHeartbeatIntervalDelayAsync` used to release beats deliberately for AC-4.
- **Drain race seam** (existing): `TestInternetApplyWorkerOnQueueDrainedAsync` + `TestOfferInternetCommandForTests` (already used by Krace fact `:255+`).
- **Mutant scratch tree**: temporary product edits for M-01..M-07 kill proofs; never left in the Stage 3 commit.

---

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: AC-1 — no wall-clock `Task.Yield` spin helper remains as the wait for these facts; event-driven bounded waits ≤ 2 s / 5 s.
- **SC-002**: AC-2 — FIFO asserts as specified; thread-safe order; v2 not started before gate[0] release.
- **SC-003**: AC-3 — `pipe_error`, exactly-once v1 under ≥3 dup beats, then v2; unweakened.
- **SC-004**: AC-4 — new cadence-controlled fact green locally and on Windows CI; classification may then be treated as final TEST-ONLY.
- **SC-005**: AC-5/AC-6 — no pool-blocking in new/changed code; no Skip/retries/catch-ignore/timeout↑; Windows CI green on exact SHA; 10× + co-run green.
- **SC-006**: M-01..M-07 each RED on a named AC/fact then restored GREEN with **`0 src/**`** in the Stage 3 diff.
- **SC-007**: Stage 3 diff fence: only `tests/GameClub.Kiosk.Core.Tests/**` + `specs/029-kiosk-internet-apply-flake/**`. Verify with `scripts/agent/build.sh` / `scripts/agent/test.sh` (Linux net10.0); Windows CI for net48+net10.

---

## Assumptions

- Product offer/FIFO/dedup/restart behaviour on base is correct (criteria product trace); flake is wait/starvation unless AC-4 disproves on Windows.
- Concrete mutants M-01..M-07 are locked by criteria (not candidates).
- Stage 1 does not edit `src/**` or `tests/**`.
- Lane 1 Guard work is out of scope.
- No PR in Stage 1; `/speckit.implement` waits for parent GO.

---

## Criteria traceability

| Criterion | Spec coverage |
| --- | --- |
| CONDITIONAL TEST-ONLY / t1566 | Classification + FR-007 + AC-4 gate |
| AC-1 | FR-001 / US1.1 |
| AC-2 | FR-002 / US1.2 |
| AC-3 | FR-003 / US1.3 |
| AC-4 | FR-004 / US2.1 |
| AC-5 | FR-005 / US3.1 |
| AC-6 | FR-006 / US3.2 |
| M-01..M-07 | FR-008 + plan mutant table + tasks V-phase |
| Existing 6 facts | FR-009 |
| File fence / forbidden tactics | Scope fence + FR-006 / FR-007 |

---

## Out of scope

- Any `src/**` edit under the conditional fence (unless later re-classified).
- `installer/**`, `src/GameClub.Kiosk.Guard/**` (Lane 1), Server, migrations, `.github/**`.
- Raising timeouts, Skip, retries, catch-ignore, weakened asserts.
- Opening a PR in Stage 1; `/speckit.implement`.
