# Feature Specification: Audit actor for sweep and machine-key close (Issue #14)

**Feature Branch**: `cursor/audit-actor-sweep-machine-stop` (git); SpecKit dir `specs/053-audit-actor-sweep-machine-stop`

**Created**: 2026-12-22

**Status**: Stage 2 Spec Kit — **`specify` + `clarify` + `plan` + `tasks` + `analyze`**. Clarify **Q1–Q11 locked** (2026-12-22 19:40 Tehran, `ask-fasfrv` via بن). **0 open clarify questions**. **STOP before implement**. **NO PR**. **NO product / test / migration code this push**. Only `develop` writes `APPROVED: implement specs/053-audit-actor-sweep-machine-stop`.

**Input**: GitHub Issue **#14** (`[PR5 review D9] Sweep and machine-key close audit rows have no actor`) — Lane B.

**Base commit (branch root)**: `a55b3ea5145cb20a5efd8354985ae45373c02c91` (`main`, Merge PR #142).

**Classification (planned Stage 3)**: backend audit attribution. Behavioural tests. **One** EF migration named after this spec ID. TDD RED→GREEN. DDD (actor logic in `AuditService` / session-sweep services, not controllers). Zero invented Persian copy. `PackageRemoval*` untouched.

**Parallel Lane B fence (MANDATORY — zero overlap with Lane A Issue #24)**:

- **OFF** `OperatorBillService.cs` (100% untouched). Companion audits `internet.auto_on` / `pc_overshoot` stay inside `CreatePcPendingBillAsync`; actor is propagated by scoped ambient context read in `AuditService`.
- **OFF** `wwwroot/**` (`app.js`, `index.html`, …).
- **OFF** `openapi.json` and `OpenApiOperatorRoutesDriftTests.cs`.
- Do **not** add new `/api/operator/*` routes.
- `PackageRemoval*` untouched. Zero invented Persian copy anywhere.

**Scope fence**:

### Stage 2 (this push) — ONLY

- `specs/053-audit-actor-sweep-machine-stop/**`

### Stage 3 allow-list (planned; **not implemented this Stage 2 push**)

See `plan.md`. Summary: `AuditLogEntry`, `AppDbContext` audit mapping, one EF migration + snapshot/designer, `AuditService`, new scoped `AuditActorContext`, `DeadPcMonitor`, `SessionService` machine-key stop entry, thin `SessionsController.Stop`, `ServerApplication` DI, new Server.Tests, this feature dir.

### Strictly forbidden (Stage 3)

- `src/GameClub.Server/Operator/OperatorBillService.cs`
- `src/GameClub.Server/wwwroot/**`
- `src/GameClub.Server/openapi.json`
- `tests/GameClub.Server.Tests/OpenApiOperatorRoutesDriftTests.cs`
- `tests/GameClub.Server.Tests/PanelLoginLockTests.cs` (**Q10 = A**)
- `src/GameClub.Server/Program.cs` append-only trigger (**Q8 = A**)
- `src/GameClub.Server/Controllers/ApiControllers.cs` `AuditController` / `GET /api/audit` (**Q9 = A**)
- Kiosk `StopAsync` callers (`KioskServices.cs`, `KioskOperatorLockService.cs`, kiosk logout/grace/operator-lock) (**Q3 = A**)
- `PackageRemoval*`
- Invented Persian UI copy; source-regex proofs; new `Skip=`; sleeps/retries; weakened asserts
- Opening / closing / merging a PR in Stage 2

---

## Goal

On live `main` (`a55b3ea5`), dead-PC sweep closes and machine-key `POST /api/sessions/{id}/stop` write `audit_log` rows with no actor. After Stage 3 (post-GO):

1. In-scope sweep rows carry `ActorKind = "system"` and `ActorUserId = null`.
2. In-scope machine-key close rows carry `ActorKind = "machine-key"` and `ActorUserId = null`.
3. Operator-authenticated `AuditService` rows carry `ActorKind = "operator"` and the existing operator `ActorUserId`.
4. Companion `internet.auto_on` / `pc_overshoot` written during those same closes inherit the same actor, without editing `OperatorBillService.cs`.
5. Out-of-scope null-actor writers (kiosk closes, login-lock, other machine-key APIs) stay `ActorKind = null`.
6. Historical rows are not backfilled. `GET /api/audit` and `openapi.json` stay unchanged.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `a55b3ea5145cb20a5efd8354985ae45373c02c91` |
| Feature dir | **PASS** — `specs/053-audit-actor-sweep-machine-stop` |
| Git branch | **PASS** — `cursor/audit-actor-sweep-machine-stop` |
| Goal already met on base? | **NO** — no `ActorKind` column; sweep omits actor; machine-key close stores `ActorUserId = null` |
| Clarify | **PASS** — **0 open**; Q1=B Q2=A Q3=A Q4=A Q5=A Q6=A Q7=A Q8=A Q9=A Q10=A Q11=A locked 2026-12-22 19:40 Tehran (`ask-fasfrv` via بن) |
| Lane B fence vs #24 | **PASS** — planned Stage 3 allow-list has **0** overlap with `OperatorBillService.cs` / `wwwroot/**` / `openapi.json` |

### Observed `main` (`a55b3ea5`) ground truth (read-only)

| Claim | Confirmed on `a55b3ea5` |
| --- | --- |
| Entity | `AuditLogEntry` (`Entities.cs:439–450`): `Id`, `AtUtc`, `Action`, `DetailsJson`, `ActorUserId` (`Guid?`). **No** `ActorKind` |
| Table | `audit_log` (`AppDbContext.cs:309–312`); snapshot columns `Id`, `Action`, `ActorUserId`, `AtUtc`, `DetailsJson` |
| Writer | `AuditService.Stage` (`DomainServices.cs:32–41`) sets `ActorUserId = operatorContext.UserId` only |
| Sweep bypass | `DeadPcMonitor` (`DomainServices.cs:1256–1261`) `db.AuditLog.Add` `session.stop` `{ sessionId, reason = "auto-close" }` with **no** actor fields |
| Companion owner | `CreatePcPendingBillAsync` lives in **`OperatorBillService.cs:855–911`**. It `AppendAsync`s `pc_overshoot` when `OvershootAlert` is present and always `AppendAsync`s `internet.auto_on` |
| Machine-key stop | `SessionsController.Stop` (`ApiControllers.cs:118–122`) → `SessionService.StopAsync` → `session.stop` `{ sessionId, reason = "stop", pendingBillId }` |
| Shared `StopAsync` callers | machine-key stop; kiosk logout; kiosk grace; kiosk operator-lock; operator `force-logout` |
| Sweep entries | hosted `DeadPcSweepBackgroundService` and `POST /api/internal/dead-pc-sweep` both call `DeadPcMonitor.RunDueClosuresAsync` |
| Read API | `GET /api/audit` returns `{ Id, Action }` only |
| Append-only | EF `RejectAuditLogMutations` + Postgres trigger `audit_log_no_update` |
| Latest migration | `20261220140000_PcOvershootWriteOffCap` |
| Login-lock test | `PanelLoginLockTests.login_locked_audit_has_user_id_no_actor_no_pin` asserts `ActorUserId` is null |

`StopAsync` PC branch calls `CreatePcPendingBillAsync(..., "pc_stop", "logout")`. Sweep calls `CreatePcPendingBillAsync(..., "auto_close", "auto-close")`. Console machine-key stop uses `CreateMachineStopPendingBillAsync` and writes **no** `internet.auto_on`.

---

## User scenarios

### US1 — Sweep close is attributable (P1)

A dead PC session auto-closes via hosted sweep or `POST /api/internal/dead-pc-sweep`. In-scope rows (`session.stop` with `reason=auto-close`, plus `internet.auto_on` and `pc_overshoot` when written) have `ActorKind = "system"` and `ActorUserId = null`.

**Independent test**: force a due dead-PC close on both entry points; read EF `AuditLog`; assert actor fields. Do not use `GET /api/audit` as the actor oracle (**Q9 = A**).

### US2 — Machine-key close is attributable (P1)

`POST /api/sessions/{id}/stop` with `X-Api-Key` and **no** operator cookie writes `session.stop` (`reason=stop`) with `ActorKind = "machine-key"` and `ActorUserId = null`. PC close companions inherit `"machine-key"`. Console close writes `session.stop` only.

**Independent test**: machine-key client stop of an open PC session and an open console session.

### US3 — Operator attribution stays consistent (P1)

When `OperatorContext.UserId` is present, every `AuditService.Stage` row stores `ActorUserId = userId` and `ActorKind = "operator"`. Operator `force-logout` is **not** `"machine-key"`. A mixed request (API key + valid operator cookie) on `POST /api/sessions/{id}/stop` stays operator, never a non-operator kind with a real user id.

**Independent test**: operator `force-logout` and operator `POST /api/operator/stations/{id}/start`; mixed-cookie machine-key stop.

### US4 — Out-of-scope writers unchanged (P2)

Kiosk `StopAsync` callers, `user.login_locked`, and other non-close machine-key audits keep `ActorUserId` as today and `ActorKind = null`. `PanelLoginLockTests` is not edited.

**Independent test**: kiosk logout `session.stop`; machine-key `POST /api/sessions` `session.start`; login-lock row `ActorKind` null (new test file; do not edit `PanelLoginLockTests.cs`).

---

## Functional requirements

- **FR-001 (Q1=B, Q2=A, Q5=A, Q6=A)**: Sweep `session.stop` (`reason=auto-close`) MUST persist `ActorKind = "system"` and `ActorUserId = null` for both hosted sweep and `POST /api/internal/dead-pc-sweep`. The row MUST be written through `AuditService`, not a direct `AuditLog.Add` in `DeadPcMonitor`.
- **FR-002 (Q1=B, Q2=A, Q3=A)**: Machine-key `POST /api/sessions/{id}/stop` `session.stop` (`reason=stop`) MUST persist `ActorKind = "machine-key"` and `ActorUserId = null` when no operator user is present.
- **FR-003 (Q1=B)**: Companion audits written during those same closes (`internet.auto_on` always on PC close; `pc_overshoot` when `CreatePcPendingBillAsync` fires it) MUST carry the same `ActorKind` / `ActorUserId` pair as the close.
- **FR-004 (Q4=A)**: `audit_log` MUST gain a single nullable `ActorKind` string column with max length **32**, via **one** EF migration named after `053-audit-actor-sweep-machine-stop`. `ActorUserId` (`Guid?`) stays unchanged.
- **FR-005 (Q7=A)**: When `OperatorContext.UserId` is present, `AuditService.Stage` MUST write `ActorUserId = userId` **and** `ActorKind = "operator"`. A non-operator ambient kind MUST NOT erase a real operator `ActorUserId`. `ActorKind = "operator"` MUST NOT be written with a null `ActorUserId`.
- **FR-006 (Q3=A, Q10=A)**: Kiosk `StopAsync` callers and `user.login_locked` MUST remain `ActorKind = null` (and login-lock `ActorUserId = null`). Other out-of-scope null-actor writers MUST NOT receive `"system"` or `"machine-key"`.
- **FR-007 (Q8=A)**: Forward-only. MUST NOT backfill historical rows. MUST NOT alter the Postgres `audit_log_no_update` trigger.
- **FR-008 (Q9=A)**: `GET /api/audit` and `openapi.json` MUST stay untouched. Tests MUST assert actor fields from EF.
- **FR-009 (Q11=A)**: Zero UI, zero Persian copy, zero `wwwroot/**` edits.
- **FR-010**: Existing in-scope `Action` strings and `DetailsJson` shapes MUST stay (`session.stop` reasons `auto-close` / `stop`; companion payloads unchanged).
- **FR-011**: Lane B fence MUST hold: **zero** edits to `OperatorBillService.cs`. Companion attribution MUST use scoped ambient propagation read by `AuditService`.
- **FR-012**: Stage 3 MUST follow TDD (RED behavioural tests first) and DDD (controllers stay thin). Mutants MUST be killed by behavioural tests, never source regex.

### Worked examples

1. **Sweep PC, no overshoot**: last checkpoint 15:00, sweep at 15:10 → `session.stop` `{ reason: "auto-close" }` + `internet.auto_on` `{ reason: "auto_close" }` both `ActorKind="system"`, `ActorUserId=null`.
2. **Machine-key PC stop, no cookie**: `POST /api/sessions/{id}/stop` → `session.stop` `{ reason: "stop" }` + `internet.auto_on` `{ reason: "pc_stop" }` both `ActorKind="machine-key"`, `ActorUserId=null`.
3. **Machine-key console stop**: `session.stop` `{ reason: "stop" }` `ActorKind="machine-key"`; **no** `internet.auto_on`.
4. **Operator force-logout**: `session.stop` `ActorKind="operator"`, `ActorUserId=` operator user id.
5. **Kiosk logout**: `session.stop` `ActorKind=null`, `ActorUserId=null` (unchanged).
6. **Login lock**: `user.login_locked` `ActorUserId=null`, `ActorKind=null`.
7. **pc_overshoot companion**: when PC close produces `OvershootAlert`, that `pc_overshoot` row uses the same actor pair as the close (`system` or `machine-key`).

---

## Edge cases

- Hosted sweep and internal HTTP sweep share `DeadPcMonitor` → both `"system"` (**Q5 = A**). Internal sweep MUST NOT be labelled `"machine-key"` merely because it uses `X-Api-Key`.
- Sweep creates a **new DI scope** per due session. Ambient `"system"` MUST be set on **that** scope, not a parent request scope.
- `CreatePcPendingBillAsync` is in fenced `OperatorBillService.cs`. It already calls `AuditService.AppendAsync`. Scoped `AuditActorContext` set by `DeadPcMonitor` / machine-key stop entry is visible to those `AppendAsync` calls. **Zero** `OperatorBillService.cs` edits.
- If `CreatePcPendingBillAsync` finds an existing pending bill, it returns early and writes **no** companion audits. Tests that need companions MUST use a first close.
- Console machine-key stop has no `internet.auto_on`.
- Mixed API-key + operator cookie on machine-key stop: operator wins (**Q7 = A**).
- Ambient kind MUST be set only on in-scope close paths, **not** in `ApiKeyMiddleware` (that would stamp other machine-key APIs).
- `user.login_locked` and kiosk writers call `AuditService` with empty operator context and **no** ambient kind → `ActorKind` stays null.
- New column is nullable; existing rows stay null (**Q8 = A**).
- `GET /api/audit` still returns only `{ Id, Action }`.

---

## Out of scope

- Lane A Issue #24 / `OperatorBillService.cs` / `wwwroot/**`
- Kiosk close actor labels (**Q3 = A**)
- Login-lock actor labels (**Q10 = A**)
- Other machine-key APIs (`session.start`, station CRUD, checkpoints, …)
- Backfill / trigger changes (**Q8 = A**)
- `GET /api/audit` / `openapi.json` (**Q9 = A**)
- Persian copy / UI (**Q11 = A**)
- `PackageRemoval*`
- Stage 2 implementation or PR

---

## Clarifications

**LOCKED** 2026-12-22 19:40 Tehran, `ask-fasfrv` via بن. **0 open questions.**

- **Q1 = B:** Scope is dead-PC sweep `session.stop` (`reason=auto-close`) + machine-key `POST /api/sessions/{id}/stop` `session.stop` (`reason=stop`) **plus** companion audits written during those same closes (`internet.auto_on`, `pc_overshoot`).
- **Q2 = A:** Exact English code tokens: `"system"` (dead-PC sweep), `"machine-key"` (`POST /api/sessions/{id}/stop`), and `"operator"` (operator-authenticated rows with `ActorUserId != null`).
- **Q3 = A:** Only `POST /api/sessions/{id}/stop` counts as `"machine-key"`. Kiosk `StopAsync` callers (`logout`, `grace`, `operator-lock`) remain unchanged in this PR.
- **Q4 = A:** Add a single nullable `ActorKind` string column (max length 32) on `audit_log` via one clean EF migration (named after `053-audit-actor-sweep-machine-stop`; no migration conflict since Lane A `#24` has zero migrations). Keep `ActorUserId` (`Guid?`) unchanged for operator user IDs.
- **Q5 = A:** Both hosted `DeadPcSweepBackgroundService` and `POST /api/internal/dead-pc-sweep` write `ActorKind = "system"`.
- **Q6 = A:** Route `DeadPcMonitor` sweep `session.stop` through `AuditService.Stage`/`AppendAsync` with explicit `actorKind` support (remove the direct `db.AuditLog.Add` bypass in `DeadPcMonitor`).
- **Q7 = A:** When `OperatorContext.UserId` is present, `AuditService.Stage` writes both `ActorUserId = userId` and `ActorKind = "operator"`. Never allow a non-operator `actorKind` override to erase a real operator `ActorUserId` (or vice versa — keep operator vs non-operator attribution mutually consistent and explicit).
- **Q8 = A:** Forward-only. Do NOT backfill historical null rows and do NOT alter the Postgres `audit_log_no_update` append-only trigger.
- **Q9 = A:** Leave `GET /api/audit` and `openapi.json` completely untouched in this PR (DB schema + audit writers + tests only).
- **Q10 = A:** Leave `user.login_locked` and `PanelLoginLockTests` unchanged (`ActorUserId = null`, `ActorKind = null`).
- **Q11 = A:** Zero UI, zero Persian copy, zero `wwwroot/**` edits.

---

## Success criteria

- **SC-001**: In-scope sweep rows persist `ActorKind="system"`, `ActorUserId=null`.
- **SC-002**: In-scope machine-key close rows persist `ActorKind="machine-key"`, `ActorUserId=null`.
- **SC-003**: Operator-authenticated `AuditService` rows persist `ActorKind="operator"` and the operator `ActorUserId`.
- **SC-004**: Companion `internet.auto_on` / `pc_overshoot` on in-scope PC closes match the close actor, with `OperatorBillService.cs` untouched.
- **SC-005**: Out-of-scope writers remain `ActorKind=null`; login-lock test file unchanged.
- **SC-006**: One migration; no backfill; trigger unchanged; `GET /api/audit` and `openapi.json` unchanged.
- **SC-007**: Behavioural tests + mutant kill; zero regex proofs; fence holds.
