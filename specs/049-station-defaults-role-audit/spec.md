# Feature Specification: Station defaults role gate + audit (Issue #13)

**Feature Branch**: `cursor/station-defaults-role-audit` (git); SpecKit dir `specs/049-station-defaults-role-audit`

**Created**: 2026-12-22

**Status**: Stage 2 Spec Kit — **`specify` + `clarify` + `plan` + `tasks` + `analyze` complete**. **0 open clarify questions**. **STOP before implement**. **NO PR**. **NO implementation code**.

**Input**: Issue **#13** (`[PR5 review D8] PATCH station defaults has no role check and no audit`) — Lane A; **FULL gate**. Behavioural criteria AC-1..AC-5 below are binding. Closes deferred PR #5 review D8.

**Base commit (Stage 2 branch root)**: `daf6016d2efe85b1a91268ae214e42ddbb7737a9` (`main`).

**Classification (planned Stage 3)**: **FULL gate**. Behavioural `AC-*` + reachable mutants killed with zero survivors on app/product code. TDD (RED on base first). DDD (role + defaults + audit logic in service; thin controller). Exact-SHA `ci.yml` green. Zero source-regex / source-text proofs. Zero invented Persian copy. Zero migrations. `PackageRemoval*` untouched.

**Parallel Lane Fence (MANDATORY)**:

- Keep this lane strictly **OFF** `OperatorBillService.cs`, `CounterPaymentRecording.cs`, and `wwwroot/**`.
- Stage 2 (this push): touch **ONLY** `specs/049-station-defaults-role-audit/**`.

**Scope fence**:

### Stage 2 (this push) — ONLY

- `specs/049-station-defaults-role-audit/**`

### Stage 3 allow-list (planned; **not implemented this Stage 2 push**)

- `src/GameClub.Server/Controllers/OperatorControllers.cs` — `UpdateDefaults` / `UpdateDefaultsRequest` only (thin delegation)
- `src/GameClub.Server/Services/DomainServices.cs` — `StationService` only: inject `OperatorContext`, add defaults update (role gate + apply + no-op/audit)
- New targeted tests under `tests/GameClub.Server.Tests/**` (see `tasks.md`: `StationDefaultsRoleAuditTests.cs` + optional unit file)
- `specs/049-station-defaults-role-audit/**`

### Strictly forbidden

- `OperatorBillService.cs`, `CounterPaymentRecording.cs`, `wwwroot/**`
- `PackageRemoval*` (any path)
- `Data/Migrations/**`, `AppDbContext` model changes, middleware rewrites
- `.github/**`, `.cursor/**`, `scripts/**`, Kiosk / Guard / Shell / installer
- Invented Persian UI copy; source-regex proofs; new `Skip=`; sleeps/retries; weakened asserts
- Opening / closing / merging a PR in Stage 2

---

## Goal

On live `main` (`daf6016d`), `PATCH /api/operator/stations/{stationId}/defaults` (`OperatorPanelController.UpdateDefaults`) writes `DefaultPlayerCount` / `DefaultPlayMode` with **no role check** and **no audit row**.

Lock and (after clarify + Stage 3 GO) implement:

1. **Operator** → HTTP **403**, JSON `code == "forbidden"`, station row **unchanged**.
2. **Manager** and **Owner** may change defaults (existing success shape preserved).
3. A **successful change** writes **exactly one** audit row that includes the **actor** and the **station id**.
4. A **no-op** (request that changes nothing) writes **zero** audit rows.
5. **No migration**.

Prove with behavioural tests only (TDD RED→GREEN). DDD: keep the controller thin.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `daf6016d2efe85b1a91268ae214e42ddbb7737a9` |
| Feature dir | **PASS** — `specs/049-station-defaults-role-audit` |
| Git branch | **PASS** — `cursor/station-defaults-role-audit` |
| Goal already met on base? | **NO** — `UpdateDefaults` has no role gate and no audit |
| Spec Kit installed | **PASS** — `.specify/` present |
| Parallel fence vs bill/payment/wwwroot | **PASS** — Stage 2 + planned Stage 3 allow-list have **0** overlap with `OperatorBillService.cs` / `CounterPaymentRecording.cs` / `wwwroot/**` |
| Clarify | **PASS** — **0 open**; Q1=B / Q2=B locked 2026-12-22 (بن); see § Clarifications |

### Observed `main` (`daf6016d`) ground truth (read-only)

| Claim | Confirmed on `daf6016d` |
| --- | --- |
| Route | `OperatorControllers.cs` `[Route("api/operator")]` `:33`; `[HttpPatch("stations/{stationId}/defaults")]` `:163`; `UpdateDefaults` `:164–182`; DTO `UpdateDefaultsRequest(int? PlayerCount, string? Mode)` `:184` |
| Behaviour today | Normalize id → load station or **404** `not_found` → if `PlayerCount` in `1..4` set `DefaultPlayerCount` → if `Mode` parses to `PlayMode` set `DefaultPlayMode` → **always** `SaveChangesAsync` → **200** `{ id, defaultPlayerCount, mode }` — **no** role check, **no** audit |
| Station entity | `Entities.cs` `StationEntity` `:46–63` — `DefaultPlayerCount` (default 1), `DefaultPlayMode` (default `Offline`); `PlayMode` conversion string in `AppDbContext` |
| Role enum | `UserRole { Owner=0, Manager=1, Operator=2 }` (`Entities.cs:15–20`) |
| `RequireManager()` precedent | `OperatorUserService` / `DestinationCardService` (`OperatorAuthService.cs:358–362`, `:396–400`) and `RoundingSettingsService` (`:235–240`) — allow `Manager`+`Owner`; else `ApiException(403, "forbidden", "Manager role required.")` |
| 403 JSON shape | `ApiExceptionMiddleware` (`Middleware/ApiMiddleware.cs:66–69`, `MapOperatorMessage` `:143–152`) — for `/api/operator/*` (non-auth) substitutes `BillingExceptionUserMessages.ForCode(ex.Code)` |
| Unified `forbidden` Persian | `BillingExceptionUserMessages` `:37` — `["forbidden"] = "شما اجازهٔ این کار را ندارید."` |
| Distinct manager-ish code (not this endpoint) | `free_idle_forbidden` → `فقط مدیر یا مالک می‌تواند این را عوض کند.` (`:38`); criteria for #13 lock code **`forbidden`**, not `free_idle_forbidden` |
| Audit service | `AuditService` (`DomainServices.cs:24–41`) — `Stage`/`AppendAsync` set `Action`, `DetailsJson`, **`ActorUserId = operatorContext.UserId`**, `AtUtc` |
| Station audit naming family | `station.register` / `station.update` / `station.deactivate` (`DomainServices.cs:79`, `:126`, `:143`) — details always include `stationId` |
| No-op + audit precedent | `RoundingSettingsService.UpdateAsync` — `IsNoOp` → return without audit (`:99–102`); change → `audit.Stage(..., { before, after })` then one `SaveChanges` (`:111–113`). `StationService.DeactivateAsync` skips work/audit when already inactive (`:137–140`) |
| Operator context | `OperatorContext` scoped; cookie auth via `OperatorSessionMiddleware` — unauthenticated operator API → **401** plain `"Operator login required."` (unchanged; out of criteria but preserve) |
| Existing callers / tests | Factory helper patches defaults (`GameClubWebApplicationFactory.cs:507`); SS14 e2e patches defaults; **no** dedicated Operator-403 / audit coverage for this route today |
| Controller DI | `OperatorPanelController` already has `StationService stations` + `OperatorContext context` (`:34–48`) but `UpdateDefaults` bypasses both and uses raw `AppDbContext` |

---

## Clarifications

### Locked `@Ui/Ux` Persian copy — verbatim

| Token / code | Where it applies | Persian (verbatim) |
| --- | --- | --- |
| **`cp.err.forbidden.manager`** | Locked manager-role 403 copy from `@Ui/Ux` (UI/cp-layer token) | `فقط مدیر یا مالک می‌تواند این کار را انجام دهد.` |
| **`forbidden`** (S51-02 catalog) | Existing approved unified operator-API mapping in `BillingExceptionUserMessages` | `شما اجازهٔ این کار را ندارید.` |

**Consistency note (settled — not an open question):**

- Behavioural criterion **AC-1** locks the HTTP error **code** to **`forbidden`**.
- Live `RequireManager()` throws `ApiException(403, "forbidden", …)`.
- For `/api/operator/*` (non-auth), `ApiExceptionMiddleware` **replaces** the thrown English message with `BillingExceptionUserMessages.ForCode("forbidden")` → **`شما اجازهٔ این کار را ندارید.`**
- Therefore this endpoint’s Operator 403 **API response message** MUST stay on the **unified `forbidden` catalog string**. Do **not** invent a new error code, do **not** add a new `BillingExceptionUserMessages` key, and do **not** change the existing `forbidden` catalog entry to the manager-specific sentence.
- Record `cp.err.forbidden.manager` = `فقط مدیر یا مالک می‌تواند این کار را انجام دهد.` verbatim for UI/cp-layer reference. **This lane does not touch `wwwroot/**`**; wiring that token into panel copy is **out of scope** here.
- Contrast only: `free_idle_forbidden` is a **different** code with different copy; Issue #13 criteria do **not** use it.

### Settled from brief + codebase (do not re-ask)

| Topic | Lock |
| --- | --- |
| Operator | **403** + `code == "forbidden"`; station `DefaultPlayerCount` / `DefaultPlayMode` unchanged; **0** audit rows for that attempt |
| Manager / Owner | May change defaults; keep existing **200** success JSON shape `{ id, defaultPlayerCount, mode }` |
| Audit on real change | Exactly **one** new `AuditLog` row; `Action == "settings.station_defaults"`; `ActorUserId` via `AuditService`; `DetailsJson` = Q2-B shape |
| No-op | If applied fields leave both defaults equal to their pre-request values (including empty/partial/invalid bodies that apply nothing under today’s silent-ignore rules) → **0** new audit rows; values unchanged |
| Validation behaviour | Keep today’s silent ignore for out-of-range `PlayerCount` and unparsable `Mode` (not part of #13); do not expand into new validation codes in this slice |
| Migration | **None** |
| TDD / DDD | RED behavioural tests first; `StationService` owns role+mutate+audit; controller thin |
| Mutants | Zero-survivor behavioural bar on app/product code; zero regex/source-text |
| Fence | Off bill/payment/wwwroot; `PackageRemoval*` untouched |
| Persian invent | Forbidden |

### Locked clarify answers (بن, 2026-12-22 14:20 Asia/Tehran) — verbatim

| ID | Answer | Lock |
| --- | --- | --- |
| **Q1** | **B** | Audit `Action` string is **`settings.station_defaults`**. |
| **Q2** | **B** | Audit `DetailsJson` shape is **`{ stationId, before: { playerCount, mode }, after: { playerCount, mode } }`**, with actor stored on **`ActorUserId`** as standard in `AuditService.AppendAsync`. |

`mode` values in `before`/`after` MUST be the stored `PlayMode` string form (same as API success field `mode`, e.g. `Offline` / `Online`). Property names in `DetailsJson` MUST match the locked camelCase keys above (`stationId`, `before`, `after`, `playerCount`, `mode`).

### `/speckit.clarify` — 2026-12-22 (resolved)

**0 open clarify questions.**

| Group | Open count |
| --- | --- |
| BUSINESS | **0** |
| TECHNICAL | **0** (Q1=B, Q2=B locked) |
| PERSIAN UI COPY | **0** |

Rationale: Issue #13 behavioural criteria + `@Ui/Ux` Persian consistency note + Q1/Q2 answers fully freeze role gate, audit action/shape, no-op, no migration, TDD/DDD, and lane fence. [`clarify-questions.md`](./clarify-questions.md) marked **resolved**. No `[NEEDS CLARIFICATION]` markers remain.

Proceed through `plan.md` → `tasks.md` → `analyze.md`. **STOP before implement.** Do **not** write `APPROVED: implement 049-station-defaults-role-audit`.

---

## Gaps addressed

| ID | Defect | Spec response |
| --- | --- | --- |
| **G-role** | Any authenticated Operator can PATCH station defaults | **AC-1** — 403 `forbidden`; row unchanged |
| **G-audit** | Successful defaults changes leave no audit trail | **AC-3** — one audit row with actor + station id |
| **G-noop** | Need clear no-audit on no-op (today always SaveChanges; never audited) | **AC-4** — no audit when nothing changes |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Operator cannot change defaults (Priority: P1)

As an Operator with a valid cookie, `PATCH /api/operator/stations/{stationId}/defaults` MUST return **403** with JSON `code == "forbidden"` (catalog message `شما اجازهٔ این کار را ندارید.`). `DefaultPlayerCount` and `DefaultPlayMode` MUST remain unchanged. **Zero** new audit rows for that attempt.

**Why this priority**: Closes the privilege gap called out in Issue #13 / PR #5 D8.

**Independent Test**: Real HTTP via `GameClubWebApplicationFactory` + `CreateOperatorClientAsync()` (default Operator). Seed/read a station’s defaults; PATCH a different `playerCount`/`mode`; assert status, JSON `code`, DB unchanged, audit count for the chosen action unchanged.

**Acceptance Scenarios**:

1. **Given** an Operator cookie and a known station, **When** `PATCH …/defaults` with a value that would change defaults, **Then** **403** and JSON `code == "forbidden"` (**AC-1**).
2. **Given** that 403 response, **When** reloading the station row, **Then** `DefaultPlayerCount` / `DefaultPlayMode` equal the pre-request values (**AC-1**).
3. **Given** that attempt, **When** counting audit rows for this feature’s action, **Then** count is unchanged (**AC-1** / **AC-4** family).

---

### User Story 2 — Manager and Owner may change defaults (Priority: P1)

As a Manager or Owner, the same PATCH MUST succeed (**200**) with the existing response shape, persist the new defaults, and (when values actually change) write exactly one audit row.

**Why this priority**: Preserves legitimate admin workflow and Owner parity with `RequireManager`.

**Independent Test**: HTTP with `("manager","1234")` and `("owner","5678")`; change one or both fields; assert 200 shape + DB + one audit with actor + station id (**AC-2**, **AC-3**).

**Acceptance Scenarios**:

1. **Given** a Manager cookie, **When** PATCH changes `playerCount` and/or `mode`, **Then** **200** `{ id, defaultPlayerCount, mode }` and DB matches (**AC-2**).
2. **Given** an Owner cookie, **When** PATCH changes defaults, **Then** same success behaviour (**AC-2**).
3. **Given** a successful change, **When** inspecting the newest matching audit row, **Then** exactly one new row exists with `Action == "settings.station_defaults"`, `ActorUserId` equal to the acting user, and `DetailsJson` matching Q2-B `{ stationId, before: { playerCount, mode }, after: { playerCount, mode } }` (**AC-3**).

---

### User Story 3 — No-op writes no audit (Priority: P1)

As a Manager/Owner, a PATCH that does not change stored defaults MUST return success (existing shape) and MUST NOT append an audit row.

**Why this priority**: Matches Issue #13 criterion 4 and rounding/settings no-op precedent.

**Independent Test**: PATCH the same values already stored (and/or a body that applies no field under today’s rules); assert audit count unchanged (**AC-4**).

**Acceptance Scenarios**:

1. **Given** Manager and station defaults already `(playerCount=X, mode=Y)`, **When** PATCH sends the same applied values, **Then** **200**, DB unchanged, **0** new audit rows (**AC-4**).
2. **Given** Manager, **When** PATCH body applies no field (e.g. empty / out-of-range-only / unparsable mode-only under today’s silent ignore), **Then** DB unchanged and **0** new audit rows (**AC-4**).

---

### User Story 4 — Thin controller + no migration + fence (Priority: P1)

As a maintainer, role check + mutate + audit/no-op live in service logic (DDD); controller stays thin; **no** EF migration; parallel-lane files and `PackageRemoval*` untouched.

**Why this priority**: FULL-gate architecture + lane safety.

**Independent Test**: Service-level behavioural test for Operator throw before mutate where feasible; diff fence review; migration folder untouched (**AC-5**, fence).

**Acceptance Scenarios**:

1. **Given** Stage 3 implementation, **When** reviewing `UpdateDefaults`, **Then** it delegates to service logic and does not embed role/audit rules inline beyond thin call (**DDD**).
2. **Given** the Stage 3 diff, **When** inspecting migrations / forbidden paths, **Then** zero migration files and zero edits to `OperatorBillService.cs` / `CounterPaymentRecording.cs` / `wwwroot/**` / `PackageRemoval*` (**AC-5**, fence).

---

### Edge Cases

- Unknown station still **404** `not_found` (existing); prefer role check **before** mutate; 404 vs 403 order for Operator+missing station is acceptable either as today-after-auth or role-first — must not leak a successful write.
- Partial body that changes only one field → **one** audit row (not two).
- Unauthenticated → still **401** plain text from middleware (unchanged).
- Do not weaken `RequireManager` semantics elsewhere.
- Mutating validation to new 400 codes is out of scope for #13.

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001 (AC-1)**: Authenticated Operator `PATCH /api/operator/stations/{stationId}/defaults` MUST return HTTP **403** with JSON `code == "forbidden"`. Station defaults MUST be unchanged. No audit row for that attempt. Client-visible message is the unified catalog string `شما اجازهٔ این کار را ندارید.`
- **FR-002 (AC-2)**: Authenticated Manager and Owner MAY change defaults and receive **200** with existing JSON shape `{ id, defaultPlayerCount, mode }` reflecting stored values.
- **FR-003 (AC-3)**: Each request that actually changes `DefaultPlayerCount` and/or `DefaultPlayMode` MUST append **exactly one** `AuditLog` row with `Action == "settings.station_defaults"`, `ActorUserId` = acting operator user (`AuditService`), and `DetailsJson` = `{ stationId, before: { playerCount, mode }, after: { playerCount, mode } }` (**Q1=B**, **Q2=B**).
- **FR-004 (AC-4)**: If the request changes nothing (applied result equals pre-request defaults), MUST write **zero** audit rows for that action.
- **FR-005 (AC-5)**: **No** EF Core migration; no `AppDbContext` model change required for this feature.
- **FR-006 (DDD)**: Role gate + apply defaults + audit/no-op MUST live in service logic; `UpdateDefaults` remains a thin HTTP adapter.
- **FR-007 (TDD / mutants)**: Failing behavioural tests first on base, then green. Kill reachable mutants with behavioural HTTP/DB (and service) proofs only — **zero** regex/source-text. Release `-warnaserror` 0W/0E.
- **FR-008 (fence)**: Stage 3 MUST NOT edit `OperatorBillService.cs`, `CounterPaymentRecording.cs`, `wwwroot/**`, or any `PackageRemoval*` path.
- **FR-009 (Persian)**: Zero invented Persian. API 403 uses existing `forbidden` catalog entry. `cp.err.forbidden.manager` recorded verbatim for UI reference only (out of Stage 3 allow-list).

### Key Entities

- **StationEntity**: `DefaultPlayerCount`, `DefaultPlayMode`.
- **AuditLogEntry**: `Action`, `DetailsJson`, `ActorUserId`, `AtUtc`.
- **AuditService**: stages/appends rows; sets actor from `OperatorContext`.
- **OperatorContext.Role / UserId**: request identity for gate + actor.
- **ApiException / ApiExceptionMiddleware / BillingExceptionUserMessages**: 403 `forbidden` mapping.
- **StationService** (Stage 3 home): role gate + defaults mutate + `settings.station_defaults` audit/no-op.

---

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: AC-1..AC-5 proven by real behavioural tests under `tests/GameClub.Server.Tests/**`.
- **SC-002**: Reachable mutants on the new role/audit/no-op paths killed with behavioural proofs; zero survivors; zero regex/source-text killers.
- **SC-003**: Release `-warnaserror` 0W/0E; full `scripts/agent/test.sh all` (net10.0) green once at end of Stage 3.
- **SC-004**: Diff fence holds; CRLF=0; trailing LF; no new `Skip=`; no migration.
- **SC-005**: Exact-SHA CI green on the reviewed Stage 3 SHA — Stage 3 gate, not Stage 2.

---

## Assumptions

- Seeded logins `"manager"/"1234"`, `"owner"/"5678"`, and default `CreateOperatorClientAsync()` Operator remain valid in the test factory.
- Existing silent-ignore validation for `PlayerCount` / `Mode` remains until a future spec says otherwise.
- `AuditService` continues to populate `ActorUserId` from `OperatorContext.UserId`.
- Q1=B / Q2=B freeze audit `Action` + `DetailsJson` for plan/tasks/analyze and Stage 3.

---

## Out of scope

- Any `wwwroot/**` / cp-layer wiring of `cp.err.forbidden.manager`
- Changing the unified `forbidden` catalog string
- New validation error codes for invalid player count / mode
- Migrations / model changes
- `OperatorBillService.cs`, `CounterPaymentRecording.cs`, `PackageRemoval*`
- `/speckit.implement` in Stage 2 (needs explicit Stage 3 GO)
- Opening a PR in Stage 2
