# /speckit.analyze — Station defaults role gate + audit (`specs/049-station-defaults-role-audit`)

**Date:** 2026-12-22  
**Inputs:** `spec.md`, `clarify-questions.md`, `plan.md`, `tasks.md`  
**Clarify lock:** **0 open clarify questions**; **Q1=B** / **Q2=B** (بن, 2026-12-22 14:20 Asia/Tehran); `@Ui/Ux` Persian notes locked  
**Base:** `daf6016d2efe85b1a91268ae214e42ddbb7737a9`  
**Verdict:** **PASS** — Stage 2 complete (`specify` + `clarify` + `plan` + `tasks` + `analyze`); **STOP before implement**; **NO PR** this turn

## Executive summary

Spec ↔ plan ↔ tasks are consistent with Issue **#13** behavioural criteria **AC-1..AC-5**, locked audit **Q1=B** (`settings.station_defaults`) / **Q2=B** (before/after details + `ActorUserId`), unified `forbidden` API Persian (no catalog edit), and the parallel-lane fence (off `OperatorBillService.cs` / `CounterPaymentRecording.cs` / `wwwroot/**` / `PackageRemoval*`). Classification (**FULL gate**) is respected: Stage 2 fence is **`specs/049-station-defaults-role-audit/**` only**; planned Stage 3 fence is thin `UpdateDefaults` + `StationService` + new Server.Tests. TDD RED→GREEN and DDD (service owns role/mutate/audit) are mandatory in plan/tasks. Reachable **MI-1..MI-12** map to named behavioural killers. Symbols verified on `daf6016d`. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

## Severity rubric

| Level | Meaning |
|-------|---------|
| CRITICAL | Missing criterion mapping, open ambiguity, or Stage 3 fence breach planned |
| HIGH | Doc inconsistency that could cause wrong implement behaviour |
| MEDIUM | Naming drift / optional ambiguity |
| LOW | Style / future nits |

## Findings

| ID | Sev | Finding | Resolution |
|----|-----|---------|------------|
| A1 | LOW | `StationService` unit construction needs `OperatorContext` + `AuditService` stubs | **Accepted** — tasks mark unit file optional; HTTP AC-1/AC-3 required either way |
| A2 | LOW | `AppendAsync` vs `Stage`+single `SaveChanges` both allowed | **Accepted** — plan allows either if one audit row commits with the mutation; rounding vs station precedents both exist |
| A3 | LOW | Operator+unknown station: 403 vs 404 order | **Accepted** — spec edge case; must not leak a successful write; prefer RequireManager first |
| A4 | LOW | AC-4 “no audit” already true on base (never audited) | **Accepted** — T1.7 may be green on base; T1.4 audit-on-change must RED; MI-5 still killed after green |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix (AC-1..AC-5)

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| AC-1 Operator → 403 `forbidden`; row unchanged; 0 audit | US1 + FR-001 | §1 Role gate | T1.1–T1.3, P2.1–P2.3, V1/V2/V4/V11 |
| AC-2 Manager/Owner may change; 200 shape | US2 + FR-002 | §1 + §4 | T1.4, T1.6, P2.3 |
| AC-3 One audit; actor; Q1/Q2 shape | US2 + FR-003 | §3 Audit + Q1/Q2 | T1.4–T1.6, P2.2, V6–V10 |
| AC-4 No-op → 0 audit | US3 + FR-004 | §2 Apply/no-op | T1.7–T1.8, P2.2, V5/V12 |
| AC-5 No migration | US4 + FR-005 | Constraints + fence | T004, P2.4, T3.3 |
| DDD thin controller | US4 + FR-006 | Structure decision | P2.3, T1.10, T3.1 |
| TDD / mutants / zero regex | FR-007 / SC-002 | §6–§7 + phases | Phase 1→2→3 |
| Fence bill/wwwroot/PackageRemoval | FR-008 | Fence table | T001, T004, P2.4, P2.7, T3.3 |
| Persian / no invent | FR-009 | Clarifications applied | T005, P2.4 |

## Mutant coverage matrix (MI-1..MI-12)

| MI | Reachable? | Killer task(s) | Notes |
|----|------------|----------------|-------|
| MI-1 | Yes | V1 ← T1.1 / T1.10 | Drop gate |
| MI-2 | Yes | V2 ← T1.1 | Allow Operator |
| MI-3 | Yes | V3 ← T1.6 | Reject Owner |
| MI-4 | Yes | V4 ← T1.1 | Wrong status/code |
| MI-5 | Yes | V5 ← T1.7/T1.8 | Audit on no-op |
| MI-6 | Yes | V6 ← T1.4 | Skip audit on change |
| MI-7 | Yes | V7 ← T1.4/T1.5 | Wrong Action |
| MI-8 | Yes | V8 ← T1.5 | Bad stationId |
| MI-9 | Yes | V9 ← T1.5 | Bad ActorUserId |
| MI-10 | Yes | V10 ← T1.5 | Bad before/after |
| MI-11 | Yes | V11 ← T1.2 | Mutate before gate |
| MI-12 | Yes | V12 ← T1.7 | Append on no-op path |

**Zero source-regex killers planned.** All MIs map to HTTP/DB (and optional unit) behavioural asserts.

## Ground-truth symbol verification (`daf6016d`)

| Symbol / claim | Verified |
|----------------|----------|
| `UpdateDefaults` route `:163`; method `:164–182`; DTO `:184` | Yes |
| Ungated: raw `AppDbContext`, silent apply, always `SaveChanges`, no audit | Yes |
| `StationService` ctor `(AppDbContext, AuditService)` `:44`; DI `AddScoped` in `ServerApplication.cs:161` | Yes |
| `AuditService` sets `ActorUserId = operatorContext.UserId` (`DomainServices.cs:24–41`) | Yes |
| `RequireManager` precedent → 403 `"forbidden"` (`OperatorAuthService.cs:358–362`; `RoundingSettingsService.cs:235–240`) | Yes |
| Middleware operator path → `BillingExceptionUserMessages.ForCode` (`ApiMiddleware.cs:143–152`) | Yes |
| Catalog `["forbidden"] = "شما اجازهٔ این کار را ندارید."` (`BillingExceptionUserMessages.cs:37`) | Yes |
| No-op audit precedent in `RoundingSettingsService.UpdateAsync` | Yes |
| Factory/SS14 already PATCH defaults (Manager-capable clients) | Yes |
| Planned Stage 3 paths disjoint from `OperatorBillService.cs` / `CounterPaymentRecording.cs` / `wwwroot/**` / `PackageRemoval*` | Yes |

## Clarify alignment

| Lock | Spec | Plan | Tasks |
|------|------|------|-------|
| 0 open clarify questions | Clarifications (resolved) | Clarifications applied | T002 |
| Q1=B `settings.station_defaults` | Locked answers table | §3 + constants | Audit constants + T1.4/T1.5 |
| Q2=B before/after + ActorUserId | Locked answers table | §3 details | T1.5, V8–V10 |
| Unified `forbidden` API message | Persian section | No catalog edit | T005, P2.4 |
| `cp.err.forbidden.manager` out of fence | Recorded; wwwroot forbidden | Out of scope | Fence tasks |
| `[NEEDS CLARIFICATION]` remaining | **None** | **None** | **None** |

## Scope creep / fence check

| Risk | Status |
|------|--------|
| `OperatorBillService.cs` / `CounterPaymentRecording.cs` | **Forbidden** |
| `wwwroot/**` / Persian invent / catalog edit | **Forbidden** |
| `PackageRemoval*` | **Forbidden** |
| Migrations / `AppDbContext` model / Middleware | **Forbidden** |
| Stage 2 product code / PR | **Forbidden this turn** |
| Controller role/audit logic (anti-DDD) | **Forbidden** — service owns it |

## Consistency checks

| Check | Result |
|-------|--------|
| AC text ↔ FR ↔ plan phases ↔ task IDs | **Aligned** |
| Q1/Q2 strings identical across spec/plan/tasks/clarify roster | **Aligned** |
| Success JSON shape unchanged (`id`, `defaultPlayerCount`, `mode`) | **Aligned** |
| Silent-ignore validation preserved | **Aligned** |
| TDD order RED → GREEN → mutants | **Aligned** |
| Analyze stops before implement | **Aligned** |

## Verdict

**PASS** — Stage 2 Spec Kit artifacts for `049-station-defaults-role-audit` are complete and internally consistent. Ready for human review and an explicit Stage 3 implement GO (`APPROVED: implement 049-station-defaults-role-audit`). **Do not implement or open a PR from this Stage 2 push.**
