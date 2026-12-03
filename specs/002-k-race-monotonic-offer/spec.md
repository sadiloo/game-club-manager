# Feature Specification: k-race-monotonic-offer — kiosk Internet offer monotonic dedupe

**Feature Branch**: `cursor/k-race-fix` (implementation; this directory is Spec Kit only)

**Created**: 2026-12-03

**Status**: Draft (specify + clarify phase; no plan/tasks/code)

**Input**: KERNEL-SK checkpoint v2.2; product defect ruling — older internet command offered after a newer guard-decided version must not start a new apply worker or re-apply.

## Traceability

| Source | Location | Role |
|--------|----------|------|
| Defect | `OfferInternetCommand` exact `(epoch, version)` dedupe only | Root cause |
| Code | `src/GameClub.Kiosk.Core/Runtime/KioskRuntime.cs` ~414–454, ~631–659 | Kiosk offer + publish |
| Guard contract | `src/GameClub.Kiosk.Core/Guard/InternetCommandAdmission.cs` ~20–23 (`rejected_stale` when `Version <= appliedVersion`) | Newest decision wins |
| Red test (today) | `tests/GameClub.Kiosk.Core.Tests/KioskRuntimeInternetApplyTests.cs` ~255–340 `PcInternet_command_offered_after_worker_exit_decision_applied_by_new_worker_without_overlap` | Expected 2 applies; bug gives 4 (gen 2:v1, gen 3:v2, gen 4:v1, gen 5:v2) |
| Regressions | `KioskRuntimeInternetVerdictTests.cs` ~12–14 (class doc), ~130–234, ~279–324, ~327+ | Same-version finality; transport retry; genuine stale |

## Goal

Align kiosk **offer** deduplication with the Guard’s monotonic admission rule: within an epoch, once the kiosk has a **guard-decided** outcome for version *V*, any later heartbeat offer with version *≤ V* must be ignored at the kiosk (no queue enqueue, no new `RunInternetApplyWorkerAsync` generation, no guard apply). Transport/pipe failures where the guard never decided remain retriable for the **same** version. Exact same-version offers with a final guard-decided report remain ignored (unchanged).

## User Scenarios & Testing

### User Story 1 — Stale older offer after newer applied (Priority: P1)

After version 2 is guard-decided (success), a delayed server heartbeat that still lists version 1 must not spawn another worker or invoke the guard again.

**Independent Test**: Deterministic red test derived from `PcInternet_command_offered_after_worker_exit_decision_applied_by_new_worker_without_overlap`, **without** `WaitUntilAsync` / sleeps for the assertion path (use gates/hooks only).

**Acceptance Scenarios**:

1. **Given** epoch *E*, v1 and v2 applied in order with guard-decided success for both, **When** `TestOfferInternetCommandForTests(v1)` runs after v2 is final, **Then** `InternetApplyInvocationCountForTests` remains **2**; `appliesByGeneration` shows exactly one generation for v1 and one for v2 (no third generation applying v1); `peakConcurrent <= 1`.
2. **Given** the same sequence, **When** the stale v1 offer is dropped, **Then** `LastInternetReportForTests` remains the v2 success report (not overwritten).

---

### User Story 2 — Transport/pipe retry unchanged (Priority: P1)

If the guard never decided because of a transport/pipe error, the next offer of the **same** version must still enqueue, start a new worker generation when needed, and reach the guard.

**Independent Test**: `PcInternet_transport_error_is_retried_and_reaches_guard` (theory cases) continues to pass unchanged.

**Acceptance Scenarios**:

1. **Given** v1 publish with `guardDecided: false` and a pipe/timeout error, **When** the next ack re-offers v1, **Then** worker generation increases and the guard admits v1 once.

---

### User Story 3 — Same-version guard verdict finality (Priority: P1)

Resend of the same version after `apply_failed` or success must not mask the guard verdict or create extra applies.

**Independent Test**: Existing pins in `KioskRuntimeInternetVerdictTests` (~130–234, ~236–277) pass without loosening.

**Acceptance Scenarios**:

1. **Given** v3 in-flight with slow apply ending in `apply_failed`, **When** heartbeats keep listing v3, **Then** server reports stay `apply_failed`; no `rejected_stale` masking; guard admitted exactly once.

---

## Edge Cases (design notes for implement)

| Case | Current behaviour / risk | Spec intent |
|------|--------------------------|-------------|
| **Decided vs applied** | Offer dedupe treats only exact version + `_lastInternetReportGuardDecided` | Watermark = highest **guard-decided** version per epoch (includes `apply_failed`, guard errors); successful apply is a subset. Transport errors (`guardDecided: false`) do **not** raise watermark. |
| **Transport error then newer version** | Newer v2 can decide while v1 still retryable | v1 offers after v2 guard-decided must drop (monotonic), even though v1 once had a retryable transport error. |
| **Heartbeat restart (`StartAsync`)** | Queue cleared; `_lastInternetReport` kept on same instance | Monotonic watermark must survive heartbeat restart on the same `KioskRuntime` instance. |
| **Process dispose / new runtime** | No persisted watermark in `KioskRuntime` today | Cold start has no in-memory watermark; clarify whether offer-side drop is required before first report or guard stale is sufficient. |
| **Epoch / version reset** | `InternetCommandAdmission` uses epoch + `IssuedAtUtc` for cross-epoch stale | Kiosk watermark is **per epoch**; new epoch resets monotonic counter for offers (align with Guard). |
| **Concurrent offers** | Queue FIFO; duplicate versions in queue deduped | v1 and v2 both enqueued before either completes remains valid FIFO; after v2 decided, late v1 offers dropped at offer time; clarify whether stale v1 already **in queue** must be purged at watermark advance. |
| **In-flight older version** | Worker may be applying v1 while v2 offered | v2 proceeds per FIFO; after v2 guard-decided, v1 must not run again from a **new** offer. |

## Requirements

### Functional Requirements

- **FR-001**: In `OfferInternetCommand`, for commands whose `Payload.Epoch` matches the kiosk’s tracked epoch watermark, **MUST NOT** enqueue when `Payload.Version` is less than or equal to the highest guard-decided version already recorded for that epoch (monotonic stale drop).
- **FR-002**: **MUST** retain exact `(epoch, version)` dedupe for inflight, queued, and final same-version guard-decided reports (existing behaviour per `KioskRuntime.cs` ~424–448 and verdict tests).
- **FR-003**: **MUST NOT** change `InternetCommandAdmission` or Guard pipe server behaviour (kiosk-only offer gate).
- **FR-004**: Transport/pipe error path **MUST** still allow re-offer and re-apply of the **same** version when no guard-decided report exists for that version (`guardDecided: false` publishes).
- **FR-005**: A new deterministic test **MUST** assert the v1-after-v2 scenario: exactly **2** guard apply invocations and **no** extra worker generation for stale v1, using synchronization primitives only (no test sleeps/timers for the core assertion).
- **FR-006**: Existing tests `PcInternet_command_offered_after_worker_exit_decision_applied_by_new_worker_without_overlap`, `PcInternet_transport_error_is_retried_and_reaches_guard`, and the `KioskRuntimeInternetVerdictTests` pins listed in traceability **MUST** pass after implementation.

### Acceptance Criteria (testable)

| ID | Criterion |
|----|-----------|
| AC-1 | Stale v1 offer after guard-decided v2: `InternetApplyInvocationCountForTests == 2`; no generation applies v1 twice. |
| AC-2 | Transport error retry on v1 still reaches guard on second offer (pin 2 theory). |
| AC-3 | Same-version mid-apply ack does not produce `rejected_stale` or double admit (pin 1). |
| AC-4 | Genuine stale version still reported `rejected_stale` when offer reaches guard (pin 3) — unless clarify resolves kiosk-side silent drop for stale offers. |
| AC-5 | No new sleeps in the new monotonic test; existing tests may keep their current wait patterns. |

## Out of Scope

- `src/GameClub.Kiosk.Guard` / `InternetPipeServer` / `InternetCommandAdmission` changes
- Billing, lease, session, or money flows
- CI workflow (`.github/workflows/ci.yml`) changes
- Persisting monotonic watermark to disk (unless clarify expands scope)
- Server command issuance or heartbeat payload changes

## Assumptions (pending clarify)

- Monotonic watermark is derived from kiosk runtime state, not from a new Guard API.
- “Decided” matches `PublishInternetReport(..., guardDecided: true)` outcomes for any error string or success.
- Per-epoch watermark is sufficient when the server rotates `Epoch`.

## Open Questions

See `clarify-questions.md` (unanswered; owner/coordinator only).