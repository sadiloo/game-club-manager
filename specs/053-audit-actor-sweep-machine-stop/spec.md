# Feature Specification: Audit actor for sweep and machine-key close (Issue #14)

**Feature Branch**: `cursor/audit-actor-sweep-machine-stop` (git); SpecKit dir `specs/053-audit-actor-sweep-machine-stop`

**Created**: 2026-12-22

**Status**: Stage 1 Spec Kit — **`specify` + `clarify` only**. Clarify questions are **OPEN**. **STOP at clarify.** Do **not** write `plan.md`, `tasks.md`, or `analyze.md`. Do **not** implement. Do **not** open / close / merge a PR. Only `develop` writes `APPROVED: implement specs/053-audit-actor-sweep-machine-stop`.

**Input**: GitHub Issue **#14** (`[PR5 review D9] Sweep and machine-key close audit rows have no actor`) — Lane B. Issue body: sweep and machine-key close audit rows should carry a clear actor (system / machine key / similar).

**Base commit (Stage 1 branch root)**: `a55b3ea5145cb20a5efd8354985ae45373c02c91` (`main`, Merge PR #142).

**Classification (planned later stages; not this push)**: backend audit attribution. Behavioural tests. At most one EF migration if clarify requires a schema change, named after this spec ID. Zero invented Persian copy. `PackageRemoval*` untouched.

**Parallel Lane B fence (MANDATORY — zero overlap with Lane A Issue #24)**:

- Stay **OFF** `OperatorBillService.cs` (grid/tile), **OFF** `app.js`, **OFF** `index.html`.
- Stay strictly in backend audit / sweep / machine-key stop paths.
- Do **not** add new `/api/operator/*` routes.
- Do **not** touch `openapi.json` unless clarify later marks that strictly required.
- `PackageRemoval*` untouched. Zero invented Persian copy anywhere.

**Scope fence**:

### Stage 1 (this push) — ONLY

- `specs/053-audit-actor-sweep-machine-stop/spec.md`
- `specs/053-audit-actor-sweep-machine-stop/clarify-questions.md`

### Strictly forbidden this Stage 1 push

- Any product / test / migration / OpenAPI / UI change
- `plan.md`, `tasks.md`, `analyze.md`
- Opening / closing / merging a PR
- Answering clarify questions in this spec

---

## Goal

On live `main` (`a55b3ea5`), automated dead-PC sweep closes and machine-key session closes write `audit_log` rows whose actor is missing. `AuditService.Stage` always copies `OperatorContext.UserId`, which is `null` when no operator cookie is present. Dead-PC sweep writes `session.stop` **without** `AuditService` and omits `ActorUserId` entirely.

Issue #14 expected behaviour: audit rows for sweep and machine-key close should carry a clear actor (system / machine key / similar).

This Stage 1 spec records the live writers, the missing-actor problem, a candidate scope, functional requirements that stay blocked on clarify, edge cases, and the Lane B fence. Design choices are **not** decided here.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `a55b3ea5145cb20a5efd8354985ae45373c02c91` |
| Feature dir | **PASS** — `specs/053-audit-actor-sweep-machine-stop` |
| Git branch | **PASS** — `cursor/audit-actor-sweep-machine-stop` |
| Goal already met on base? | **NO** — sweep `session.stop` omits `ActorUserId`; machine-key close `AuditService.Stage` stores `ActorUserId = null` |
| Spec Kit installed | **PASS** — `.specify/` present |
| Parallel fence vs Lane A #24 | **PASS** — Stage 1 touches only this feature dir; planned later work stays off `OperatorBillService.cs` / `app.js` / `index.html` |
| Clarify | **OPEN** — questions listed in `clarify-questions.md`; this spec does **not** answer them |

---

## Live state (`a55b3ea5`, read-only)

### Schema and writer

| Claim | Confirmed on `a55b3ea5` |
| --- | --- |
| Entity | `AuditLogEntry` (`Entities.cs:439–450`): `Id` (`long`), `AtUtc`, `Action`, `DetailsJson`, `ActorUserId` (`Guid?`) |
| Table | `audit_log` (`AppDbContext.cs:309–312`). Snapshot columns: `Id`, `Action`, `ActorUserId`, `AtUtc`, `DetailsJson` |
| Original table | `20261104133321_Step2Initial` created `audit_log` **without** `ActorUserId` |
| Actor column added | `20261105050352_S3OperatorPanel` added nullable `ActorUserId` |
| No actor-kind column | Live schema has **no** `ActorKind` / `ActorLabel` / machine-key id column |
| Append-only (EF) | `AppDbContext.RejectAuditLogMutations` throws `AuditLogAppendOnlyException` on Modified/Deleted `AuditLogEntry` |
| Append-only (Postgres) | `Program.ApplyAuditImmutabilityAsync` installs trigger `audit_log_no_update` — `BEFORE UPDATE OR DELETE` raises `audit_log is append-only` |
| Central writer | `AuditService` (`DomainServices.cs:24–42`): `Stage` / `AppendAsync` set `ActorUserId = operatorContext.UserId` |
| Direct writer | `DeadPcMonitor.RunDueClosuresAsync` (`DomainServices.cs:1256–1261`) `db.AuditLog.Add` with `Action = "session.stop"` and `DetailsJson = { sessionId, reason = "auto-close" }` and **no** `ActorUserId` assignment |
| Historical SQL writer | Migration `20261118175351_PcInternetRates` `INSERT INTO audit_log (... "ActorUserId")` with `NULL` for `rate.migrate_pc_online` |
| DI | `AuditService` and `OperatorContext` are **scoped** (`ServerApplication.cs:154`, `:160`) |

### Operator identity source

| Claim | Confirmed on `a55b3ea5` |
| --- | --- |
| `OperatorContext` | `UserId` (`Guid?`), `Role`, `IsAuthenticated => UserId.HasValue` (`OperatorPolicies.cs:24–31`) |
| Cookie fill | `OperatorSessionMiddleware` sets `UserId` / `Role` only when cookie `gameclub_operator` parses to an **active** operator user |
| Machine-key auth | `ApiKeyMiddleware` checks header `X-Api-Key` against `GAMECLUB_API_KEY` / `ApiKey` / `"dev-key"`. It does **not** set `OperatorContext` |
| Operator API gate | `/api/operator/*` (except login) requires `OperatorAuthenticated` |
| Machine-key routes | `/api/stations`, `/api/rates`, `/api/sessions`, `/api/audit`, `/api/internal/dead-pc-sweep` require API key and typically have **no** operator cookie, so `OperatorContext.UserId` stays `null` |
| Kiosk routes | `/api/kiosk/*` skip API-key middleware; `KioskDeviceAuthMiddleware` uses `X-Device-Id` / `X-Device-Key`. Device auth does **not** set `OperatorContext.UserId` |
| Sweep scope | `DeadPcSweepBackgroundService` and `DeadPcMonitor` create a **new** DI scope per run/item, so `OperatorContext` is empty even if some other request had a cookie |

### Issue-named close paths

| Path | Live behaviour | Actor today |
| --- | --- | --- |
| Hosted sweep | `DeadPcSweepBackgroundService` every `DeadPc:SweepIntervalSeconds` (default 30) calls `IDeadPcMonitor.RunDueClosuresAsync` | `session.stop` row has **null** `ActorUserId` |
| Internal sweep HTTP | `POST /api/internal/dead-pc-sweep` (`SessionsController`, API key) calls the same `RunDueClosuresAsync` | same direct insert; **null** actor |
| Sweep companion audits | Sweep calls `OperatorBillService.CreatePcPendingBillAsync(..., "auto_close", "auto-close")`, which may `AppendAsync` `pc_overshoot` and always `AppendAsync` `internet.auto_on` | `AuditService` stores `ActorUserId = null` |
| Machine-key close | `POST /api/sessions/{id}/stop` → `SessionService.StopAsync` → `AppendAsync("session.stop", { sessionId, reason = "stop", pendingBillId })` | `ActorUserId = null` |
| Machine-key PC stop companions | PC branch of `StopAsync` also calls `CreatePcPendingBillAsync(..., "pc_stop", "logout")` | `pc_overshoot` / `internet.auto_on` with **null** actor |
| Machine-key console stop | `StopAsync` calls `CreateMachineStopPendingBillAsync` (no extra audit in that helper) then `session.stop` | `session.stop` with **null** actor |

`StopAsync` (`DomainServices.cs:834–862`) is shared. Live callers:

| Caller | Auth surface | Typical `OperatorContext.UserId` |
| --- | --- | --- |
| `POST /api/sessions/{id}/stop` | machine key | `null` |
| `POST /api/kiosk/sessions/{sessionId}/logout` | kiosk device | `null` |
| Kiosk heartbeat grace stop (`KioskServices.cs:681`) | kiosk device | `null` |
| Kiosk operator-lock (`KioskOperatorLockService.LockOpenSessionAsync`) | kiosk device | `null`; also writes `kiosk.operator_lock` |
| `POST /api/operator/sessions/{sessionId}/force-logout` | operator cookie | operator user id |

There is **no** `POST /api/operator/sessions/{id}/stop`. Console operator close uses `POST /api/operator/sessions/{id}/bill/open` (`bill.open`), which is a different action.

### Read / expose surfaces

| Surface | Live behaviour |
| --- | --- |
| `GET /api/audit` | `AuditController.List` returns `{ Id, Action }` only. Does **not** return `ActorUserId`, `AtUtc`, or `DetailsJson` |
| `openapi.json` | `/api/audit` GET documents 200 OK only |
| Operator UI | `wwwroot` has **no** `/api/audit` consumer on this SHA |
| `/api/operator/audit` | **does not exist** |
| Tests reading actor | Operator-path tests assert `ActorUserId` from EF (`S3OperatorPanelAcceptanceTests` `session.start`; rounding / station-defaults tests). `PanelLoginLockTests.login_locked_audit_has_user_id_no_actor_no_pin` asserts `ActorUserId` **is null** |
| Sweep tests | `AcceptanceScenarioTests.scenario_13_*` and `ScopeGapIntegrationTests.hosted_dead_pc_sweep_*` assert `session.stop` `DetailsJson` contains `auto-close`. They do **not** assert actor |

### `AuditService.Stage` / `AppendAsync` inventory

Live `src/GameClub.Server` has **102** `audit.AppendAsync(` / `audit.Stage(` call sites, plus the two `db.AuditLog.Add(new AuditLogEntry` sites (`AuditService.Stage` and `DeadPcMonitor`).

`AppendAsync` always calls `Stage`, then `SaveChangesAsync`. `Stage` is also used directly when the caller saves later (`GameTariffService`, `RoundingSettingsService`, `PanelLoginIpLockSettingsService`).

#### A. Shared session / station / rate writers (operator cookie **or** machine key / kiosk, depending on caller)

| File | Lines | Actions |
| --- | --- | --- |
| `DomainServices.cs` `StationService` | 92, 135, 182, 199 | `settings.station_defaults`, `station.register`, `station.update`, `station.deactivate` |
| `DomainServices.cs` `SessionService` | 761, 801, 831, 854, 860, 901, 920, 954, 961, 1026, 1103 | `session.start`, `session.pause`, `session.resume`, `session.stop` (PC + console), `session.manual_settle` (2), `session.checkpoint` (2), `session.player_count`, `session.manual_settle_resolve` |
| `RateConfigService.cs` | 95 | `rate.change` |
| `SessionGameSupport.cs` | 164 | `session.game` |
| `SessionInternetSupport.cs` | 155, 180 | `prepaid.duration_converted`, `session.internet` |
| `SessionTransfer.cs` | 185, 211 | `prepaid.duration_converted`, `session.transfer` |
| `OperatorBillService.cs` | 876, 887 | `pc_overshoot`, `internet.auto_on` (also reached from sweep / machine-key / kiosk `StopAsync`) |

Station defaults (`settings.station_defaults`) is operator-only (Manager/Owner). Other `StationService` / `SessionService` / `RateConfigService` methods are reachable from machine-key controllers in `ApiControllers.cs`.

#### B. Operator-authenticated writers (cookie normally present)

| File | Count | Actions (representative) |
| --- | --- | --- |
| `OperatorBillService.cs` | 10 besides the 2 companions above | `bill.open`, `bill.cancel`, `bill.surcharge`, `bill.confirm`, `invoice.operator_note`, `invoice.void`, `payment.card_to_card_*` |
| `OperatorBuffetServices.cs` | 9 | catalog / sale / buffet-only |
| `OperatorCustomerService.cs` | 3 | `customer.create`, `customer.link` / `unlink` |
| `OperatorMemberServices.cs` | 12 | wallet / member settings |
| `OperatorMemberWalletGiftCorrection.cs` | 2 | `settings.operator_gift_cap`, `wallet.topup.correction` |
| `OperatorPrepaidService.cs` | 2 | `prepaid.duration`, `prepaid.amount` |
| `OperatorAuthService.cs` | 4 besides login-lock | `operator.user_create`, `user.unlocked`, `user.unlock_noop`, `settings.destination_card` |
| `OperatorShiftCloseService.cs` | 4 | `cafe.settings`, `cafe.settings.kiosk_free_idle`, `shift.open`, `shift.close` / `working_day.close` |
| `PanelLoginIpLockSettingsService.cs` | 1 | `panel_login_ip_lock.settings_changed` (also echoes `actorUserId` in JSON) |
| `PanelLoginLockAdminService.cs` | 2 | `panel_login_ip_lock.client_ip_unlocked`, `..._noop` |
| `GameTariffService.cs` | 4 | `game_title.*`, `game_rate.change` |
| `RoundingSettingsService.cs` | 1 | `rounding.settings` |
| `OperatorPcRatesController.cs` | 1 | `rate.change` (echoes `actor` in JSON) |
| `KioskControllers.cs` `KioskOperatorController` | 1 | `kiosk.profile` (echoes `actor = op.UserId`) |
| `KioskCredentialService.cs` | 1 | `kiosk.credential_set` |
| `KioskServices.cs` `GameCatalogService` | 2 | `game_catalog.create`, `game_catalog.update` |

#### C. Non-operator writers that also persist `ActorUserId = null` today

| File | Lines | Actions | Why actor is null |
| --- | --- | --- | --- |
| `OperatorAuthService.cs` | 168, 194 | `user.login_locked` | login is unauthenticated; tests **require** null actor |
| `KioskServices.cs` pairing / customer login | 69, 119 | `kiosk.pair`, `kiosk.login_locked` | kiosk / customer, no operator cookie |
| `KioskServices.cs` heartbeat | 598 | `internet.applied` / `internet.apply_failed` | kiosk device |
| `KioskServices.cs` guest start | 820 | `kiosk.guest_start` | kiosk device |
| `KioskServices.cs` reconcile | 1003, 1030, 1038, 1045–1047, 1053, 1066, 1082 | `process_violation`, `client_lock_grace_exhausted`, `kiosk.offline_*`, `pc_offline_after_autoclose`, `kiosk.offline_free_use_end` | kiosk device |
| `KioskOperatorLockService.cs` | 37, 64, 84 | `kiosk.operator_lock`, `kiosk.free_use.start`, `kiosk.free_use.end` | kiosk device; free-use JSON already has `actorRole` |
| `KioskPcPrepaidService.cs` | 38, 91 | `kiosk.prepaid.duration`, `kiosk.prepaid.amount` | kiosk device |
| `DeadPcMonitor` | 1256 | `session.stop` `reason=auto-close` | direct insert; actor omitted |

`KioskCredentialService.GetCredentialsVersionAsync` counts `kiosk.credential_set` rows. Actor attribution must not change that action string or count semantics.

Wallet / loyalty `ActorUserId` columns on **other** entities (`WalletLedger`, `LoyaltyHourLedger`, pending top-ups) are **not** `audit_log` and are out of this issue unless clarify expands scope.

---

## Problem

1. Sweep close is invisible as a system actor: `session.stop` with `reason=auto-close` has `ActorUserId` null, and the row never goes through `AuditService`.
2. Machine-key `POST /api/sessions/{id}/stop` writes `session.stop` through `AuditService`, which stores `ActorUserId = OperatorContext.UserId` = `null`.
3. `null` currently means several different live situations: unauthenticated login-lock, machine-key API, kiosk device, background sweep, and historical migration inserts. A reader cannot tell those apart from `ActorUserId` alone.
4. `GET /api/audit` does not return actor fields at all, so even a stored operator `ActorUserId` is not visible on that HTTP list.

Issue #14 names **sweep** and **machine-key close**. Live inspection found additional null-actor writers. Whether those extra writers are in this change is a clarify question.

---

## User scenarios (draft; blocked on clarify)

### US1 — Sweep close is attributable (P1)

A dead PC session is auto-closed by the hosted sweep or by `POST /api/internal/dead-pc-sweep`. The resulting audit row(s) identify a non-operator actor instead of a blank actor.

**Independent test**: force a due dead-PC close; read the `session.stop` row (`reason=auto-close`) and any in-scope companion rows; assert the clarified actor representation.

### US2 — Machine-key close is attributable (P1)

A client with `X-Api-Key` calls `POST /api/sessions/{id}/stop`. The `session.stop` row identifies a machine-key actor, distinct from a logged-in operator.

**Independent test**: machine-key stop of an open session; assert the clarified actor representation on `session.stop`.

### US3 — Operator close / operator actions stay attributable to the operator (P1)

An authenticated operator action that already stores `ActorUserId` continues to identify that operator user. Operator `force-logout` remains distinguishable from machine-key stop.

**Independent test**: operator `force-logout` (or another existing operator audit) still yields the operator user id.

### US4 — Existing login-lock null-actor contract (P2)

`user.login_locked` currently **must** have `ActorUserId` null (`PanelLoginLockTests`). Whether this feature may change that row is a clarify question.

---

## Functional requirements

Requirements that depend on unanswered clarify questions are marked **NEEDS CLARIFICATION**. This spec does **not** choose among the options.

- **FR-001**: Sweep-produced close audit rows MUST carry a clear non-operator actor. **NEEDS CLARIFICATION**: Q1 (which rows), Q2 (actor values), Q4 (schema), Q5 (hosted vs internal HTTP), Q6 (`DeadPcMonitor` write path).
- **FR-002**: Machine-key close audit rows MUST carry a clear non-operator actor. **NEEDS CLARIFICATION**: Q1, Q2, Q3 (which `StopAsync` callers), Q4.
- **FR-003**: A reader MUST be able to distinguish operator vs sweep vs machine-key actors for in-scope rows. **NEEDS CLARIFICATION**: Q2, Q4, Q7.
- **FR-004**: Operator-authenticated in-scope writes MUST remain attributable to the acting operator user. Exact representation **NEEDS CLARIFICATION**: Q7.
- **FR-005**: Persistence of the new actor representation MUST respect `audit_log` append-only rules. Historical-row treatment **NEEDS CLARIFICATION**: Q8.
- **FR-006**: HTTP exposure of actor fields on `GET /api/audit` (or any other read API) is **NEEDS CLARIFICATION**: Q9. No new `/api/operator/*` route is assumed.
- **FR-007**: `openapi.json` stays untouched unless Q9 makes a contract change strictly required.
- **FR-008**: Lane B fence MUST hold: no `OperatorBillService.cs` grid/tile edits, no `app.js`, no `index.html`, no `PackageRemoval*`, no invented Persian copy.
- **FR-009**: Existing `Action` strings and `DetailsJson` shapes for in-scope closes MUST stay unless clarify explicitly changes them. **NEEDS CLARIFICATION** only if Q4 stores actor solely inside JSON.
- **FR-010**: Behavioural tests MUST cover the clarified in-scope sweep and machine-key close rows. Exact asserts wait for clarify.

---

## Edge cases (live; resolution blocked on clarify)

- Hosted sweep and `POST /api/internal/dead-pc-sweep` share `DeadPcMonitor`. Same actor vs different actors: Q5.
- Sweep `DeadPcMonitor` uses a fresh scope: `OperatorContext.UserId` is empty even if an operator is logged in elsewhere.
- A machine-key request that also sends a valid operator cookie would currently populate `OperatorContext.UserId`. Whether that mixed request is in scope: Q3 / Q7.
- PC `StopAsync` writes companion `internet.auto_on` and maybe `pc_overshoot` in addition to `session.stop`. Companion inclusion: Q1.
- Console machine-key stop writes `session.stop` only (no `internet.auto_on` in `CreateMachineStopPendingBillAsync`).
- Kiosk logout, kiosk grace stop, and kiosk operator-lock all call `StopAsync` and today look like machine-key close at the audit-actor layer (`ActorUserId` null, `reason=stop`). Inclusion / distinct kiosk actor: Q3.
- Operator `force-logout` also calls `StopAsync` but with an operator cookie, so `ActorUserId` is the operator today.
- `user.login_locked` tests require null `ActorUserId`. Changing all null actors globally would break that test: Q1 / Q10.
- `audit_log` UPDATE/DELETE is rejected in EF and by Postgres trigger. Any backfill is not a normal EF update: Q8.
- `GET /api/audit` currently hides actor even for operator rows: Q9.
- `kiosk.credential_set` row count is the kiosk credentials version. Attribution work must not change that count rule.
- Historical `rate.migrate_pc_online` inserts used `ActorUserId` NULL.

---

## Out of scope (unless clarify expands)

- Lane A Issue #24 tile / grid / `OperatorBillService.cs` / `app.js` / `index.html`
- New `/api/operator/*` routes
- Persian UI copy and `wwwroot/**`
- `PackageRemoval*`
- Wallet / loyalty ledger `ActorUserId` columns
- Changing billing, stop pricing, or sweep timeout
- Stage 1 implementation, plan, tasks, analyze, PR

---

## Assumptions (non-binding; clarify may replace)

- Issue #14 is the product request: sweep and machine-key close rows need a clear non-operator actor.
- Live code, not older PR #5 notes, is the inspection source.
- This Stage 1 push writes only the two spec files named above.

---

## Clarifications

**OPEN.** See `clarify-questions.md`. Do not treat any option as selected. Answers, when given by the product owners, will be recorded here in a later round.

---

## Success criteria (Stage 1)

- Live writers, schema, read APIs, and tests are described from `a55b3ea5`.
- Clarify questions are numbered, unanswered, and each has 2–3 concrete options.
- No product code changed. No PR opened.
