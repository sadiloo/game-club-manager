# /speckit.analyze — Audit actor for sweep and machine-key close (`specs/053-audit-actor-sweep-machine-stop`)

**Date:** 2026-12-22  
**Inputs:** `spec.md`, `clarify-questions.md`, `plan.md`, `tasks.md`  
**Clarify lock:** **0 open**; Q1=B Q2=A Q3=A Q4=A Q5=A Q6=A Q7=A Q8=A Q9=A Q10=A Q11=A (بن, 2026-12-22 19:40 Tehran, `ask-fasfrv`)  
**Base:** `a55b3ea5145cb20a5efd8354985ae45373c02c91`  
**Verdict:** **PASS** — Stage 2 complete (`specify` + `clarify` + `plan` + `tasks` + `analyze`); **STOP before implement**; **NO PR** this turn

## Executive summary

Spec ↔ plan ↔ tasks match Issue **#14** and the locked Q1–Q11 rulings. In-scope rows are sweep `session.stop` (`auto-close`), machine-key `POST /api/sessions/{id}/stop` `session.stop` (`stop`), and companions `internet.auto_on` / `pc_overshoot`. Tokens are `"system"` / `"machine-key"` / `"operator"`. Schema is one nullable `ActorKind` varchar(32) plus unchanged `ActorUserId`. Sweep goes through `AuditService`. Operator presence wins. Forward-only. Read API and OpenAPI stay untouched. Login-lock and kiosk closes stay out of scope.

Companion audits are owned by `OperatorBillService.CreatePcPendingBillAsync` (`OperatorBillService.cs:855–911`). The plan keeps that file **100% untouched** by propagating `"system"` / `"machine-key"` through scoped `AuditActorContext` that `AuditService.Stage` already reads on every `AppendAsync`. Stage 2 fence is **`specs/053-audit-actor-sweep-machine-stop/**` only**. Planned Stage 3 allow-list has **zero** overlap with `OperatorBillService.cs`, `wwwroot/**`, `openapi.json`, and `OpenApiOperatorRoutesDriftTests.cs`. TDD RED→GREEN, DDD thin controller, and behavioural MI-1..MI-22 killers are present. **No CRITICAL / HIGH findings. No blockers. No `[NEEDS CLARIFICATION]`.**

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
| A1 | LOW | `pc_overshoot` fires only when `OvershootAlert` is present | **Accepted** — T1.4/T1.8 apply when the row exists; `internet.auto_on` is the always-on PC companion |
| A2 | LOW | RED tests need `ActorKind` on the entity to compile | **Accepted** — plan allows schema so tests compile; attribution asserts must still RED before writer GREEN |
| A3 | LOW | Hosted-sweep tests may poll like ScopeGap | **Accepted** — prefer deterministic `POST /api/internal/dead-pc-sweep`; hosted path still required by Q5 |
| A4 | LOW | Q7 stamps `"operator"` on **all** operator `AuditService` rows, not only closes | **Accepted** — locked Q7 text; T1.11 covers a non-close operator row |

**CRITICAL / HIGH / MEDIUM:** none.

## Criteria coverage matrix

| Criterion | Spec | Plan | Tasks |
|-----------|------|------|-------|
| Sweep `"system"` both entries | FR-001 US1 SC-001 | Q5/Q6 design | T1.1 T1.3 P2.4 |
| Machine-key `"machine-key"` | FR-002 US2 SC-002 | Q3 stop entry | T1.5 T1.7 P2.5 P2.6 |
| Companions inherit actor | FR-003 SC-004 | Ambient context | T1.2 T1.6 T1.4 T1.8 |
| `ActorKind` varchar(32) + one migration | FR-004 | §1 Schema | P2.1 |
| Operator pair / no mixed attribution | FR-005 US3 SC-003 | Q7 Stage rule | T1.10–T1.12 P2.3 |
| Kiosk + login-lock unchanged | FR-006 US4 SC-005 | Q3/Q10 fence | T1.13 T1.14 |
| Forward-only; trigger untouched | FR-007 SC-006 | Q8 | P2.1 P2.7 |
| GET `/api/audit` + OpenAPI untouched | FR-008 | Q9 | T1.16 P2.7 |
| Zero UI/Persian/wwwroot | FR-009 | Q11 | T004 T3.3 |
| Action/DetailsJson unchanged | FR-010 | Sweep payload | T1.9 |
| `OperatorBillService.cs` untouched | FR-011 | Ambient propagation | P2.7 T3.2 |
| TDD / DDD / mutants | FR-012 SC-007 | Phases A–D | Phase 1→2→3 |

## Mutant coverage matrix (MI-1..MI-22)

| MI | Reachable? | Killer task(s) |
|----|------------|----------------|
| MI-1 | Yes | V1 ← T1.1 |
| MI-2 | Yes | V2 ← T1.1 |
| MI-3 | Yes | V3 ← T1.1 |
| MI-4 | Yes | V4 ← T1.3 |
| MI-5 | Yes | V5 ← T1.5 |
| MI-6 | Yes | V6 ← T1.7 |
| MI-7 | Yes | V7 ← T1.5 |
| MI-8 | Yes | V8 ← T1.2 |
| MI-9 | Yes | V9 ← T1.6 |
| MI-10 | Yes | V10 ← T1.4/T1.8 |
| MI-11 | Yes | V11 ← T1.10 |
| MI-12 | Yes | V12 ← T1.11 |
| MI-13 | Yes | V13 ← T1.12 |
| MI-14 | Yes | V14 ← T1.11 |
| MI-15 | Yes | V15 ← T1.13 |
| MI-16 | Yes | V16 ← T1.14 |
| MI-17 | Yes | V17 ← T1.15 |
| MI-18 | Yes | V18 ← T1.9 |
| MI-19 | Yes | V19 ← T1.16 |
| MI-20 | Yes | V20 ← T1.14/T1.15 |
| MI-21 | Yes | V21 ← T1.15 |
| MI-22 | Yes | V22 ← T1.13/T1.10 |

**Zero source-regex killers planned.**

## Ground-truth symbol verification (`a55b3ea5`)

| Symbol / claim | Verified |
|----------------|----------|
| `AuditService.Stage` sets only `ActorUserId` (`DomainServices.cs:32–41`) | Yes |
| `DeadPcMonitor` direct `AuditLog.Add` `session.stop` (`:1256–1261`) | Yes |
| `CreatePcPendingBillAsync` in `OperatorBillService.cs:855–911`; companions `pc_overshoot` / `internet.auto_on` | Yes |
| `SessionsController.Stop` → `StopAsync` (`ApiControllers.cs:118–122`) | Yes |
| Shared `StopAsync` callers include kiosk logout/grace/operator-lock and operator force-logout | Yes |
| Both sweep entries call `RunDueClosuresAsync` | Yes |
| `GET /api/audit` returns `{ Id, Action }` only | Yes |
| Latest migration `20261220140000_PcOvershootWriteOffCap` | Yes |
| `PanelLoginLockTests` requires login-lock `ActorUserId` null | Yes |
| Planned Stage 3 paths disjoint from `OperatorBillService.cs` / `wwwroot/**` / `openapi.json` / drift tests | Yes |

## Fence confirmation (Stage 3 planned)

Allow-list does **not** include:

- `OperatorBillService.cs`
- `wwwroot/**`
- `openapi.json`
- `OpenApiOperatorRoutesDriftTests.cs`
- `PanelLoginLockTests.cs`
- `Program.cs`
- `PackageRemoval*`

Companion attribution does **not** require editing the companion writer file.

## Stage 2 file list (this push)

- `specs/053-audit-actor-sweep-machine-stop/spec.md`
- `specs/053-audit-actor-sweep-machine-stop/clarify-questions.md`
- `specs/053-audit-actor-sweep-machine-stop/plan.md`
- `specs/053-audit-actor-sweep-machine-stop/tasks.md`
- `specs/053-audit-actor-sweep-machine-stop/analyze.md`

## Stop

**PASS.** Stage 2 complete. **STOP before implement.** Do not write `APPROVED: implement specs/053-audit-actor-sweep-machine-stop`. No PR.
