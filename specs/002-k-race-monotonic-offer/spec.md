# Feature Specification: k-race-monotonic-offer — kiosk Internet offer monotonic dedupe

**Feature Branch**: `cursor/k-race-fix` (implementation; this directory is Spec Kit only)

**Created**: 2026-12-03

**Status**: Draft v1.0.1 (gate 3 — clarifications resolved by بن; awaiting `APPROVED: implement` token)

**Input**: KERNEL-SK checkpoint v2.2; product defect ruling — older internet command offered after a newer guard-decided version must not start a new apply worker or re-apply.

## Clarifications

Recorded **decided by بن (technical)** — coordinator بن, 2026-12-04 ~01:06 Asia/Tehran.

| ID | Ruling |
|----|--------|
| **Q1** | **A**: The watermark is the highest version reported with `guardDecided: true`, including `apply_failed`. |
| **Q2** | A transport error (`guardDecided: false`) does not advance the watermark, and the same version may be retried. Once a higher version is guard-decided, lower versions are permanently dead. |
| **Q3** | **B**: The kiosk drops the stale offer without calling Guard and publishes a terminal `rejected_stale` report for that `(epoch, version)`, the same outcome the production Guard gives. No new server or UI state. |
| **Q4** | **A+C**: Purge queued commands with `version <= watermark` when the watermark rises, **and** guard at dequeue (skip without calling Guard; defence in depth). Both get deterministic tests. |
| **Q5** | **A**: In memory, per `KioskRuntime` instance, surviving heartbeat restarts; process restart is out of scope. |
| **Q6** | **C**: Per-epoch watermark plus the cross-epoch `IssuedAtUtc` check mirroring `InternetCommandAdmission`. If `IssuedAtUtc` is missing or invalid, fail closed (reject as stale) and audit it. |
| **Q7** | **A**: Yes — a guard-decided `apply_failed` for v5 raises the watermark to 5. |
| **Q8** | **Removed** because of Q3=B: the command always reaches the terminal `rejected_stale` state and never stays pending on the dashboard. |

**2026-12-08 (reviewer ruling B3, technical) — highest-final republish only**

Republish exists **only** so the server receives the real verdict of the **newest decided** version. **The newest final always wins.** An older version’s verdict must **never** become the last report or applied state. A final from an older epoch never overrides one from a newer epoch. A final verdict is re-published **only if** that `(epoch, version)` is the **highest guard-decided final** for its epoch and its epoch is the current newest decided epoch. Any re-offer at or below the watermark that is **not** that highest final gets `rejected_stale` and leaves `LastInternetReport` (and applied state) untouched. A rejected re-offer must never publish over the last report (including invalid `IssuedAt` on the highest final). The **same-version** re-offer of the highest final still re-publishes that verdict (`apply_failed:x` stays `apply_failed:x`; success stays success; never `rejected_stale`). Verdicts are ordered by **kiosk arrival sequence** for epoch (monotonic number assigned only when an offer or dequeue is **admitted** through all admission checks on this `KioskRuntime` instance), then by version within the epoch. Never by `Guid` byte order or clocks. The sequence is held in memory with the gate watermark on the same instance (survives heartbeat `StartAsync` on that instance; process restart is out of scope, same as the watermark). **بن technical ruling 2026-12-08:** Any rejected attempt—including from a never-before-seen epoch—registers nothing (no sequence, watermark, applied state, or last-report change) and publishes nothing; the rejection is only the admission result returned to the caller. **Reason:** the server must receive the real verdict of the newest decided version.

## Traceability

| Source | Location | Role |
|--------|----------|------|
| Defect | `OfferInternetCommand` exact `(epoch, version)` dedupe only | Root cause |
| Code | `src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs` ~414–454, ~631–659 | Kiosk offer + publish |
| Guard contract | `src/GameClub.Kiosk.Core/Guard/InternetCommandAdmission.cs` ~20–23 (`rejected_stale` when `Version <= appliedVersion`) | Newest decision wins |
| Red test (today) | `tests/GameClub.Kiosk.Core.Tests/KioskRuntimeInternetApplyTests.cs` ~255–340 `PcInternet_command_offered_after_worker_exit_decision_applied_by_new_worker_without_overlap` | Expected 2 applies; bug gives 4 (gen 2:v1, gen 3:v2, gen 4:v1, gen 5:v2) |
| Regressions | `KioskRuntimeInternetVerdictTests.cs` ~12–14 (class doc), ~130–234, ~279–324, ~327+ | Same-version finality; transport retry; genuine stale |

## Goal

Align kiosk **offer** deduplication with the Guard’s monotonic admission rule: within an epoch, once the kiosk has a **guard-decided** outcome for version *V*, any later heartbeat offer with version *≤ V* must not reach the guard (no apply). Stale offers publish kiosk-synthesized `rejected_stale` (Q3=B). Transport/pipe failures where the guard never decided remain retriable for the **same** version until a higher version is guard-decided. Exact same-version offers with a final guard-decided report remain ignored (unchanged).

## User Scenarios & Testing

### User Story 1 — Stale older offer after newer applied (Priority: P1)

After version 2 is guard-decided (success), a delayed offer of version 1 must not spawn another worker generation or invoke the guard; it publishes `rejected_stale` for v1 without a guard call.

**Independent Test**: Deterministic test (gates/hooks only — **no sleeps** on the stale-offer assertion path): extend or complement `PcInternet_command_offered_after_worker_exit_decision_applied_by_new_worker_without_overlap`.

**Acceptance Scenarios**:

1. **Given** epoch *E*, v1 and v2 guard-decided in order, **When** `TestOfferInternetCommandForTests(v1)` runs after v2 is final, **Then** `InternetApplyInvocationCountForTests` remains **2**; no generation applies v1 twice; `LastInternetReportForTests` stays v2 success (stale v1 report published only if spec requires separate report per version — clarify: last published for heartbeat may be v1 stale if published; test must assert apply count and guard invocations).
2. **Given** stale v1 offer, **When** dropped at offer, **Then** a `rejected_stale` report exists for v1 without increasing guard apply count (Q3=B).

---

### User Story 2 — Transport/pipe retry unchanged (Priority: P1)

If the guard never decided because of a transport/pipe error, the next offer of the **same** version must still enqueue, start a new worker generation when needed, and reach the guard.

**Independent Test**: `PcInternet_transport_error_is_retried_and_reaches_guard` (theory cases) continues to pass unchanged.

---

### User Story 3 — Same-version guard verdict finality (Priority: P1)

Resend of the same version after `apply_failed` or success must not mask the guard verdict or create extra applies.

**Independent Test**: Existing pins in `KioskRuntimeInternetVerdictTests` (~130–234, ~236–277) pass without loosening.

---

### User Story 4 — Queue purge and dequeue guard (Priority: P1)

When watermark advances, stale items leave the queue; dequeue path skips stale commands without guard calls (Q4).

**Independent Test**: New deterministic tests with `TestOfferInternetCommandForTests` / hooks only.

---

### User Story 5 — Cross-epoch admission (Priority: P2)

New epoch commands must respect per-epoch watermark reset and cross-epoch `IssuedAtUtc` rule (Q6); invalid/missing `IssuedAtUtc` fails closed as stale with auditable hook.

---

## Edge Cases

| Case | Ruling |
|------|--------|
| **Decided vs applied** | Watermark = highest `guardDecided: true` per epoch (Q1, Q7). |
| **Transport error** | Does not advance watermark; same version retryable until higher guard-decided version (Q2). |
| **Heartbeat restart** | Watermark survives on same instance (Q5). |
| **Process restart** | Out of scope — no disk persistence (Q5). |
| **Epoch / version reset** | Per-epoch watermark + `InternetCommandAdmission` cross-epoch `IssuedAtUtc` (Q6). |
| **Queued stale** | Purge on watermark rise + dequeue skip (Q4). |
| **Server/UI** | `rejected_stale` is existing terminal error string in `app.js`; `StationInternetStateService.ApplyReportAsync` ignores `version <= applied` (no regression of applied state). |

## Requirements

### Functional Requirements

- **FR-001**: `OfferInternetCommand` **MUST** reject offers with `version <= watermark` for the command’s epoch (monotonic), publishing `rejected_stale` without guard apply (Q1, Q3).
- **FR-002**: **MUST** retain exact `(epoch, version)` dedupe for inflight, queued, and final same-version guard-decided reports.
- **FR-003**: **MUST NOT** change `InternetCommandAdmission`, Guard pipe server, billing, or server heartbeat contracts.
- **FR-004**: Transport/pipe errors (`guardDecided: false`) **MUST** still allow same-version retry until a higher guard-decided version exists (Q2).
- **FR-005**: On watermark advance, **MUST** purge queued commands with `version <= watermark` (Q4-A).
- **FR-006**: At dequeue, **MUST** skip commands with `version <= watermark` without guard call; publish `rejected_stale` if not already final for that version (Q4-C).
- **FR-007**: Cross-epoch offers **MUST** use admission-equivalent `IssuedAtUtc` checks; missing/invalid `IssuedAtUtc` → fail closed + audit hook (Q6).
- **FR-008**: Watermark **MUST** survive `StartAsync` heartbeat restart on the same `KioskRuntime` (Q5).
- **FR-009**: Deterministic tests **MUST** cover: v1-after-v2 (2 applies, no extra worker), queue purge, dequeue guard, transport retry regression, cross-epoch cases — **no sleeps** on new monotonic tests.

### Acceptance Criteria

| ID | Criterion |
|----|-----------|
| AC-1 | Stale v1 after guard-decided v2: exactly **2** guard applies; no third generation applying v1. |
| AC-2 | Stale v1 offer publishes `rejected_stale` without guard invoke (Q3). |
| AC-3 | Transport error retry on v1 unchanged (theory pin 2). |
| AC-4 | Verdict pins 1/1b unchanged. |
| AC-5 | Queue purge + dequeue guard tested without timing sleeps. |
| AC-6 | Cross-epoch / invalid `IssuedAtUtc` fail-closed test. |

## Out of Scope

- Guard / `InternetPipeServer` changes
- Billing, lease, session, money
- CI workflow changes
- Disk persistence across process restart
- Server command issuance changes

## Assumptions

- Kiosk-only change in `GameClub.Kiosk.Core`; logic extracted to a domain/service type (DDD), `KioskRuntime` orchestrates.
- `rejected_stale` on heartbeat is terminal for operator copy (existing `app.js` key); server does not regress `AppliedVersion` when report `version <= applied`.
