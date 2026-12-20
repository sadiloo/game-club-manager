# /speckit.analyze — S51-K3 FU-2 (`specs/024-s51-k3-grid-fence`)

**Date:** 2026-12-20  
**Inputs:** `spec.md`, `plan.md`, `tasks.md`, criteria sha256 `264755ae693839e5274c5d7c8ebd1acdfaf72e691a704f6e185ebc3b5aad8407`  
**Clarify lock:** **0 open business questions** (spec § Clarifications)  
**Base:** `b709173483488a88bf92b5bd3c1a1be43fcbe650`  
**Verdict:** **PASS** — ready for review + implement gate only (no product code this stage)

## Executive summary

Spec ↔ plan ↔ tasks are consistent. Locked criteria **AC-1..AC-9** and **M-01..M-09** map to FRs, verified ctor/DI/call-site design, and RED/GREEN/mutant tasks. Stage 3 fence confines edits to `OperatorGridService` inside `OperatorBillService.cs` plus `tests/GameClub.Server.Tests/**`, with explicit zero overlap vs PR #114 and no factory/`ServerApplication` edits. Symbols (`KioskLastSeenConnectivity.IsConnected`, `IKioskServerProcessStartClock`, `MutableKioskServerProcessStartClock`, factory `ProcessStartClock`, line `:1481`) verified against `b7091734`. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

## Severity rubric

| Level | Meaning |
|-------|---------|
| CRITICAL | Missing criterion mapping, business ambiguity left open, or Stage 3 fence breach planned |
| HIGH | Doc inconsistency that could cause wrong implement behaviour |
| MEDIUM | Naming drift / optional ambiguity |
| LOW | Style / future nits |

## Findings

| ID | Sev | Finding | Resolution |
|----|-----|---------|------------|
| A1 | LOW | `BuildInternetFields` is currently `private static`; primary-ctor clock is not visible without change | **Accepted** — plan locks instance conversion (prefer) or added `processStartedUtc` param |
| A2 | LOW | Open free-use grid `noContact` still unfenced at `:1234–1243` | **Accepted** — criteria §1 out of fence; FR-011 / T3.2 follow-up |
| A3 | LOW | New test class name not mandated beyond Server.Tests path | **Accepted** — tasks suggest `OperatorGridKioskConnectivityRestartFenceTests.cs`; implement may rename within fence |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| AC-1 Pre-restart stale → false; raw lastSeen | US1 + FR-001 | §2 + mutant M-01/02/07 | T1.1, P2.2, V1/V2/V7 |
| AC-2 Post-restart fresh → true | US1 + FR-002 | §2 + M-03/05 | T1.2, V3/V5 |
| AC-3 Start boundary ±1 ms | US1 + FR-002 | §2 | T1.3 |
| AC-4 Window boundary 15 s ±1 ms | US1 + FR-002 | §2 + M-06 | T1.4, V6 |
| AC-5 null / no device / revoked | US1 + FR-003 | §2 + M-04 | T1.5, V4 |
| AC-6 Idle + playing paths | US2 + FR-004 | §3 + M-09 | T1.6, V9 |
| AC-7 Parity vs SessionInternetSupport | US2 + FR-005 | §5 | T1.8 |
| AC-8 Required DI + shared rule | US3 + FR-006 | §1–§2 + M-07 | P2.1–P2.2, T1.1, V7 |
| AC-9 Non-PC + other fields unchanged | US2 + FR-007 | §2 preserve + fence | T1.9, P2.3 |
| M-01..M-09 behavioural killers | FR-010 / SC-002 | §6 table | V1–V9 |
| No factory / ServerApplication edit | FR-009 | fence table | T003, P2.4, P2.7 |
| Zero PR #114 overlap | Preflight + FR-009 | fence | T003 |
| TDD red-first | FR-010 | phases | Phase 1 → Phase 2 |
| Free-use grid contact follow-up | FR-011 | §7 | T3.2 |

## Ground-truth symbol verification (`b7091734`)

| Symbol / claim | Verified |
|----------------|----------|
| `OperatorGridService` ctor `(db, sessions, clock, rates)` at `:1213` | Yes |
| `:1481` inline `AddSeconds(-15)` | Yes |
| `KioskLastSeenConnectivity.IsConnected` + `ConnectedWithinSeconds=15` | Yes |
| `IKioskServerProcessStartClock` / `KioskServerProcessStartClock` / `MutableKioskServerProcessStartClock` | Yes |
| DI singleton `:152` + scoped grid `:169` | Yes |
| Idle `:1297` / play `:1366` project `KioskConnected` | Yes |
| Device load `!IsRevoked` + `OrderByDescending(PairedAtUtc)` | Yes |
| Factory `ProcessStartClock` substitute + MinValue reset | Yes — **unchanged in Stage 3** |
| `SessionInternetSupport.IsKioskConnectedAsync` shared-rule parity reference | Yes |
| No `new OperatorGridService(` in src/tests | Yes |

## Clarify alignment

| Lock | Spec | Plan | Tasks |
|------|------|------|-------|
| 0 open business questions | Clarifications | Clarifications applied | T002 |
| No clarify-questions.md | Explicit | Explicit | N/A |
| No new operator copy | Product / UX | Summary | N/A |
| `[NEEDS CLARIFICATION]` remaining | **None** | **None** | **None** |

## Scope creep / fence check

| Risk | Status |
|------|--------|
| `GameClubWebApplicationFactory.cs` | **Forbidden** |
| `ServerApplication.cs` | **Forbidden** (DI already sufficient) |
| Migrations / UI / `.github/**` | **Forbidden** |
| `tests/GameClub.Shell.Windows.IntegrationTests/**` (PR #114) | **Forbidden** |
| Editing `OperatorBillService` billing class | **Forbidden** — grid class only |
| Changing 15 s window / heartbeat / middleware | Out of scope |
| Free-use open-row grid contact fence `:1234–1243` | Out of scope — follow-up |
| EF migration | None |
| Implementing product code in Stage 1 | **None** — specs only |
| Opening a PR this stage | **Forbidden** (user Stage 1 stop) |

## Spec ↔ plan ↔ tasks consistency

| Topic | Consistent? |
|-------|-------------|
| Inject required `IKioskServerProcessStartClock` into `OperatorGridService` | Yes |
| Delegate `:1481` to `KioskLastSeenConnectivity.IsConnected` | Yes |
| No `ServerApplication` / factory edits | Yes |
| AC-1..AC-9 via real `GET /api/operator/grid` | Yes |
| M-01..M-09 behavioural HTTP/DB killers; zero regex | Yes |
| Idle + play paths + PairedAtUtc selection preserved | Yes |
| Reset `ProcessStartedUtc` in `DisposeAsync` | Yes |
| Follow-up free-use grid contact documented | Yes |
| Task checkbox items (excl. headers) | **34** (T000–T003, T1.1–T1.9, P2.1–P2.7, V1–V10, T3.1–T3.4) |

## Spec Kit stage gate

| Step | Status |
|------|--------|
| `/speckit.specify` | Done — `spec.md` |
| `/speckit.clarify` | Done — **0 open business questions**; no stop |
| `/speckit.plan` | Done — `plan.md` |
| `/speckit.tasks` | Done — `tasks.md` |
| `/speckit.analyze` | Done — this file **PASS** |
| `/speckit.implement` | **STOPPED** — not started |

## Final verdict

**PASS.** Stage 1 artifacts are complete and internally consistent with locked criteria and verified `b7091734` ground truth. Next step after human/review GO: `/speckit.implement` (RED grid tests → GREEN `OperatorGridService` wiring → kill M-01..M-09). No product `src/**` or `tests/**` edits in this Stage 1 commit. **Do not open a PR in Stage 1.**
