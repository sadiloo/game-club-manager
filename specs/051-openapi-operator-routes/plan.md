# Implementation Plan: OpenAPI coverage for `/api/operator/*` (Issue #16)

**Branch**: `cursor/openapi-operator-routes` | **Date**: 2026-12-22 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/051-openapi-operator-routes/spec.md` (**0 open clarify questions**; locked **Q1=B / Q2=B / Q3=B / Q4=A / Q5=A** + Persian English/codes-only; بن, 2026-12-22 16:18 Tehran).

**Stage 2 only this push.** Stage 3 implement requires later explicit `APPROVED: implement 051-openapi-operator-routes`. **NO PR** this turn.

**Base**: `main` `37b8711285af306cc7ef26b0b7e5221cf66a5b43`.

**Coverage**: Live **122** = documented **119** + tombstones **3** (`122 = 119 + 3`).

## Summary

On base, committed `openapi.json` documents **6** `/api/operator/*` operations while MVC exposes **122**. Stage 3 (after implement approval) will:

1. Expand `openapi.json` to an **accurate contract** for **119** in-scope operator operations (**Q3=B**), omitting the **3** hourly-package tombstones (**Q1=B**).
2. Add `components.securitySchemes.OperatorSession` (cookie `gameclub_operator`); apply to authenticated operator ops; `security: []` on login; preserve document-level `ApiKey` for non-operator paths (**Q5=A**, **Q4=A**).
3. Add `tests/GameClub.Server.Tests/OpenApiOperatorRoutesDriftTests.cs` — bidirectional live↔openapi route/method guard, JSON/OpenAPI/`$ref` validation, tombstone exclusion list + assert tombstones absent from openapi (**Q2=B**, **Q1=B**).
4. TDD: RED on unmodified base → GREEN openapi update → mutant proofs (missing, wrong method, stale extra, tombstone documented, broken `$ref`) + Release `-warnaserror` 0W/0E.
5. **Zero** edits to `OperatorControllers.cs`, `DomainServices.cs`, `wwwroot/**`, migrations, `PackageRemoval*`, or any other `.cs` product file.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# — Server net10.0 + committed OpenAPI 3.0.1 JSON |
| Primary artifacts | `src/GameClub.Server/openapi.json`; `OpenApiOperatorRoutesDriftTests.cs` |
| Discovery | `GameClubWebApplicationFactory` + `IApiDescriptionGroupCollectionProvider` (preferred) and/or `EndpointDataSource` |
| Testing | xUnit via `scripts/agent/test.sh`; `[Collection("server")]` as needed for factory |
| Target | Linux ubuntu net10 CI proves Server.Tests |
| Gate profile | Contract/docs + automated drift — TDD; exact-SHA CI when PR opens later |
| Constraints | Stage 2 = specs only; Stage 3 = allow-list only; READ-ONLY controllers/services; zero invented Persian; English + error **codes** only |
| Scale | **119** operations to document; **3** tombstone exclusions; shared error + request schemas |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| **Q1 = B** | Omit 3 package tombstones; exclusion list in test; assert not in openapi | Documented set = 119; test constant + comments list the 3 paths |
| **Q2 = B** | Bidirectional missing + stale-extra; JSON/OpenAPI/`$ref` | Guard asserts both directions + ref resolve |
| **Q3 = B** | Accurate contract | Params, request schemas, success, auth, Manager\|Owner notes, error codes |
| **Q4 = A** | Non-operator paths untouched | Diff only operator `paths` + needed `components.schemas` / `securitySchemes` |
| **Q5 = A** | Cookie OperatorSession; login `security: []`; keep ApiKey | New scheme; per-op security overrides |
| Persian | English + codes only | No Persian strings in openapi descriptions/examples |
| Lane fence | READ-ONLY `OperatorControllers.cs` / `DomainServices.cs`; no wwwroot/migrations/PackageRemoval* | Stage 3 allow-list below |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 2 only (no implement) | PASS |
| File fence Stage 2 = `specs/051-*/**` only | PASS |
| Planned Stage 3 fence = allow-list; zero controller/service/wwwroot/migration edits | PASS |
| TDD RED→GREEN + mutants | PASS — tasks require RED first |
| Bidirectional drift + `$ref` (**Q2=B**) | PASS |
| Accurate contract (**Q3=B**) English/codes-only | PASS |
| Stage 2 push OK / **NO PR** | PASS |
| No `APPROVED: implement` token | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/051-openapi-operator-routes/
├── spec.md                 # Feature spec + locked clarifications
├── clarify-questions.md    # Resolved roster (0 open)
├── plan.md                 # This file
├── tasks.md                # Ordered TDD tasks + mutant matrix
└── analyze.md              # Coverage / consistency verdict
```

### Source & tests (Stage 3 allow-list ONLY)

```text
src/GameClub.Server/openapi.json
tests/GameClub.Server.Tests/OpenApiOperatorRoutesDriftTests.cs   # NEW
specs/051-openapi-operator-routes/**                             # may update notes after implement
```

### Stage 3 file fence

| Allow | Forbidden (READ-ONLY / do not touch) |
| --- | --- |
| `src/GameClub.Server/openapi.json` | `src/GameClub.Server/Controllers/OperatorControllers.cs` |
| `tests/GameClub.Server.Tests/OpenApiOperatorRoutesDriftTests.cs` (NEW) | `src/GameClub.Server/Services/DomainServices.cs` |
| `specs/051-openapi-operator-routes/**` | Any other `.cs` product source |
| | `wwwroot/**` |
| | `Data/Migrations/**`, `AppDbContext` model |
| | `PackageRemoval*` |
| | Non-operator `paths` keys in openapi (**Q4=A**) |
| | Invented Persian; source-regex drift proofs; new `Skip=` |

**Evidence-only reads (no edits):** all Operator/Kiosk operator controllers, middleware (`OperatorMiddleware`, `ApiMiddleware`), `BillingExceptionUserMessages.cs`, member/auth services for Manager gates and error codes.

---

## OpenAPI design (Stage 3)

### Document root (preserve)

- Keep `"openapi": "3.0.1"`, existing `info`, existing document-level `security: [{ ApiKey: [] }]`.
- Do **not** rewrite non-`/api/operator/*` path entries (**Q4=A**).

### Security schemes (**Q5=A**)

Add under `components.securitySchemes`:

```json
"OperatorSession": {
  "type": "apiKey",
  "in": "cookie",
  "name": "gameclub_operator",
  "description": "Operator panel session cookie set by POST /api/operator/auth/login."
}
```

Preserve existing `ApiKey` (`X-Api-Key`) unchanged for non-operator paths.

Per-operation security:

| Class | Count (in-scope) | OpenAPI |
| --- | --- | --- |
| Anonymous | **1** — `POST /api/operator/auth/login` | `"security": []` |
| Authenticated operator session (non-manager) | **68** | `"security": [{ "OperatorSession": [] }]` |
| Manager\|Owner (still cookie auth; role noted) | **50** on base `37b87112` (**ADJ-1**; **51** if PR #140 merged — **ADJ-8**) | `"security": [{ "OperatorSession": [] }]` + description/note; 403 `forbidden` (or `free_idle_forbidden` / `correction_window_closed` as noted) |

**Anonymous on base:** only login. No other live anonymous `/api/operator/*` routes.

**Split of 119:** 1 anonymous + 50 Manager\|Owner + 68 other authenticated = 119 (**ADJ-1**).

### Manager|Owner gated operations (document role note + 403) — **50** on base (**ADJ-1**)

```text
PUT  /api/operator/stations/{stationId}/kiosk-profile
POST /api/operator/games
PUT  /api/operator/games/{id}
GET  /api/operator/kiosk-credentials
PUT  /api/operator/kiosk-credentials/{role}
PUT  /api/operator/destination-cards/{id}
GET  /api/operator/users
POST /api/operator/users
POST /api/operator/users/{id}/unlock
GET  /api/operator/panel-login-lock/client-ips
POST /api/operator/panel-login-lock/client-ips/unlock
GET  /api/operator/panel-login-lock/ip-settings
PUT  /api/operator/panel-login-lock/ip-settings
GET  /api/operator/game-titles
GET  /api/operator/game-titles/console-options
POST /api/operator/game-titles
PUT  /api/operator/game-titles/{id}
DELETE /api/operator/game-titles/{id}
PUT  /api/operator/members/settings/operator-gift-cap
PUT  /api/operator/members/settings/debt-floor
PUT  /api/operator/members/settings/level-ladder
PUT  /api/operator/members/settings/birthday
PUT  /api/operator/members/settings/discount-cap
PUT  /api/operator/members/settings/pc-writeoff-cap
GET  /api/operator/members/settings/discount-cap
GET  /api/operator/members/settings/pc-writeoff-cap
POST /api/operator/members/wallet/top-ups/{topUpGroupId}/correct
     # CONDITIONAL: any operator within correction window; Manager|Owner after close → 409 correction_window_closed
GET  /api/operator/members/wallet/corrections
POST /api/operator/members/customers/{customerId}/opening-balance
POST /api/operator/members/customers/{customerId}/wallet/gift
PUT  /api/operator/members/customers/{customerId}/birthday
GET  /api/operator/pc-rates
GET  /api/operator/pc-rates/{groupId}
PUT  /api/operator/pc-rates/{groupId}
PUT  /api/operator/settings/rounding
POST /api/operator/invoices/{number}/void
PUT  /api/operator/catalog/items/{id}
POST /api/operator/catalog/items/{id}/stock-adjust
PUT  /api/operator/shift/settings
PUT  /api/operator/shift/settings/kiosk-free-idle   # 403 code free_idle_forbidden
GET  /api/operator/reports/income/monthly-days
GET  /api/operator/reports/income/daily
GET  /api/operator/reports/income/monthly
GET  /api/operator/reports/income/yearly
GET  /api/operator/reports/history
GET  /api/operator/reports/history/export
GET  /api/operator/reports/usage
GET  /api/operator/reports/free-use
GET  /api/operator/reports/wallet/cu8
GET  /api/operator/reports/close/{closeRecordId}/income
```

**ADJ-8:** On base `37b87112`, `PATCH /api/operator/stations/{stationId}/defaults` has **no** role check (document as any authenticated). If PR #140 is on `main` before merge, document it as Manager\|Owner and set Manager = **51**.

(Gates live in controllers and/or services — document from read-only inspection; do not edit those files.)

### Tombstones — omit from openapi (**Q1=B**)

```text
GET  /api/operator/members/packages
PUT  /api/operator/members/packages/{productId}
POST /api/operator/members/customers/{customerId}/packages/sell
```

### Path / method coverage

- Merge multiple verbs under one path key (OpenAPI style).
- Path params: `{name}` without ASP.NET constraints; `schema.type` string/integer/format uuid as appropriate.
- Query params: document every `[FromQuery]` / unbound query from inventory (search `q`, reports filters, `sinceVersion` on kiosk catalog is **not** operator — skip; operator reports/history/usage/free-use/income queries as inventoried).

### Request bodies (**Q3=B**)

- Add `components.schemas` for each controller request record used by in-scope ops (see spec § Request DTO index).
- Nested/shared types needed for `$ref` (e.g. `PaymentWire` / payment line wire, `ManualSettleRequest` — already partially present, `WorkingDayInput`, `CloseSessionAction`, `LevelRow`, `RateRowBody`, `OpeningBalanceRequest`) — add only as referenced.
- Raw JSON bodies (`PUT .../settings/rounding`, `PUT .../pc-rates/{groupId}`, `PUT .../members/settings/pc-writeoff-cap`): document as `application/json` with `schema: { type: object }` (or explicit property bag where fields are stable from service DTO) and English description pointing to live field names from read-only service/controller inspection.
- Optional body (`ConsoleStartBody?`): still document schema; note optional.

### Primary success responses

Document the primary happy-path status from inventory (200 / 201 / 204 / 403-only for hard-forbidden customer PUT). Prefer:

- **200** + schema `type: object` (or specific schema when return shape is a stable anonymous/DTO object worth naming)
- **201** + `Location` description where `Created(...)` is used
- **204** empty body
- Export: **200** `text/csv` for history export

Exact response property trees for every large grid/bill payload may use `type: object` with English description rather than fully expanding every anonymous projection — **must** still list status + content type; prefer named schemas when a sealed record/DTO exists.

### Error responses / codes (**Q3=B**, English + codes only)

Shared schema:

```text
OperatorApiError:
  type: object
  properties:
    error: { type: string, description: "Error code (same as code)." }
    code:  { type: string, description: "Stable API error code." }
    message: { type: string, description: "Human-readable message (runtime may be localized; OpenAPI lists codes only)." }
  additionalProperties: true
```

Document on authenticated ops at least:

| Status | When | Codes (non-exhaustive; expand per-op from live throws) |
| --- | --- | --- |
| **401** | No/invalid operator session (middleware plain text **or** JSON `auth` on some paths) | `auth` when JSON; describe plain-text middleware body in English |
| **403** | Manager\|Owner required or hard-forbidden | `forbidden` (e.g. customer profile edit always 403) |
| **400** | Validation / billing / domain | Live `ApiException` / `BillingException` codes from that action’s call graph (e.g. `invalid_role`, `invalid_rate`, `not_pc_group`, `offline_pair_required`, `invalid_money`, `invalid_mode`, `target_required`, `command_required`, `destination_card_required`, `destination_card_invalid`, `payment_invalid`, …) — **codes only**, no Persian |
| **404** | Not found | `not_found` where used |
| **409** | Unique conflicts via middleware | `station_busy`, `already_paused`, `closed` on session-mutating ops that can hit those guards |
| **500** | Unhandled | `internal_error` |

Per-operation: include the statuses/codes that the action (or its thin-delegated service) commonly returns; shared billing catalog may be referenced from a short English components description listing known codes without Persian text.

### Tags

Use coherent tags (e.g. `OperatorAuth`, `OperatorPanel`, `OperatorMembers`, `OperatorShift`, `OperatorReports`, `OperatorRates`, `KioskOperator`, `OperatorSettings`) — prefer extending existing `KioskOperator` / `Sessions` where already used for the 6 legacy ops; do not churn non-operator tags.

### Existing 6 operator ops

Upgrade in place to accurate-contract depth (params/schemas/security/errors) rather than leaving sparse stubs, so the file is consistent under **Q3=B**.

---

## Drift-guard design (`OpenApiOperatorRoutesDriftTests.cs`)

### Discovery (**ADJ-9**)

Prefer **DB-free** compiled MVC reflection over `typeof(Program).Assembly` (`ControllerBase` + `HttpMethodAttribute`) — never source-text regex. Factory + `IApiDescriptionGroupCollectionProvider` remains acceptable but needs Postgres `:55432` / `[Collection("server")]`.

1. Discover live `/api/operator` endpoints → normalize template (strip `:guid`/`:int`/`:long`) + HTTP method upper-invariant.
2. Load committed **source** `src/GameClub.Server/openapi.json` by walking up from `AppContext.BaseDirectory` to the directory containing `GameClub.sln*` (**ADJ-4**). Never read `bin/` copies. Failure messages must print the resolved path.

### Expected set

```csharp
// Explicit commented exclusion list (Q1=B) — tombstones still live on host as 404 stubs
// but MUST NOT appear in openapi.json:
//   GET  /api/operator/members/packages
//   PUT  /api/operator/members/packages/{productId}
//   POST /api/operator/members/customers/{customerId}/packages/sell
private static readonly (string Method, string Path)[] PackageTombstones = { ... };
```

`expectedLiveForOpenApi = liveOperatorEndpoints.Except(PackageTombstones)`.

### Assertions (**Q2=B**, **Q1=B**)

1. `openapi.json` parses as JSON.
2. Root has `openapi` starting with `3.` and `paths` object.
3. Every `$ref` (recursive walk of the JSON) resolves within the document (`#/components/...`).
4. `openapiOperatorOps` = all path+method under `/api/operator`.
5. **Missing**: every `expectedLiveForOpenApi` ∈ `openapiOperatorOps`.
6. **Stale-extra**: every `openapiOperatorOps` ∈ `liveOperatorEndpoints` (tombstones must not be in openapi; if present → fail).
7. Explicit: foreach tombstone, assert **not** in `openapiOperatorOps` (and optionally assert still present in raw live set).
8. Count sanity: `live.Count == 122`, `openapiOperatorOps.Count == 119`, `PackageTombstones.Length == 3` on this base (assert equality `live.Count == openapiOperatorOps.Count + PackageTombstones.Length` when all tombstones are live).

**Not** asserted by the automated guard (docs-only under Q3; Q2=B chose route/method + structure/`$ref`, not deep schema equality): full schema field parity, Persian absence (manual/review), Manager notes text.

**Forbidden proof style:** source-regex over `.cs` controllers.

### TDD / mutants

| ID | Mutant | Expected |
| --- | --- | --- |
| **MI-1** | Unmodified base openapi (6 ops) | RED missing coverage |
| **MI-2** | Delete one in-scope op from openapi | RED missing |
| **MI-3** | Wrong verb on a documented path | RED missing and/or stale |
| **MI-4** | Add `/api/operator/__drift_probe` POST | RED stale-extra |
| **MI-5** | Document a package tombstone in openapi | RED tombstone-absent assert |
| **MI-6** | Break a `$ref` target | RED ref resolve |
| **MI-7** | Truncate / invalid JSON | RED parse |

---

## Phased approach (Stage 3)

### Phase A — RED

1. Add `OpenApiOperatorRoutesDriftTests` with full bidirectional + `$ref` + tombstone asserts → **RED** on base.
2. Record RED evidence (log path / filter).

### Phase B — GREEN

1. Add `OperatorSession` security scheme; shared `OperatorApiError` (+ optional `components.responses`).
2. Document all **119** in-scope ops (accurate contract); omit tombstones; leave non-operator paths untouched.
3. Tests GREEN; Release `-warnaserror` 0W/0E; CRLF=0; fence diff.

### Phase C — Mutants

Apply MI-2..MI-6 (and MI-7 if practical via temp file helper) one at a time → named RED → restore → GREEN. Full `scripts/agent/test.sh all` once at end.

## Risks

| Risk | Mitigation |
| --- | --- |
| ApiDescription templates differ from inventory | Normalize constraints; compare case-insensitive method; fix openapi to match **live** metadata (source of truth) |
| Large response shapes | Prefer status + object schema + English description; named schemas for request DTOs first |
| Accidental controller/service edit | Fence checklist; diff allow-list only |
| Persian leak into openapi | Grep openapi for Persian script in CI sense during implement review; codes-only policy |
| Tombstones removed from host later | Exclusion list still asserts absence from openapi; count equality may need soft assert if live drops — prefer assert exclusion + bidirectional among remaining |

## Complexity tracking

No new projects. No migrations. One new test class. OpenAPI JSON size will grow substantially (expected). No constitution violations for Stage 2 docs-only.
