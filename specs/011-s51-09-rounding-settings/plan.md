# Implementation Plan: S51-09 rounding settings (domain + migration + manager-only API + change log)

**Branch**: `cursor/s51-09-rounding-settings` | **Date**: 2026-12-18 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/011-s51-09-rounding-settings/spec.md` (LOCK-1 C1–C13 + clarify Q1–Q17 locked).

**Plan stage only.** Do not tasks/implement until `APPROVED: implement specs/011-s51-09-rounding-settings`.

**Base**: git tip after this plan commit on `cursor/s51-09-rounding-settings` (ancestor `main` `3d7a9b76a60b51191b36cf05450a957956fbcc45`). File:line citations are for that main tree unless noted.

**Clarify answers source**: sha256 `56e5ff8165f14ccb849ad95619a0384625f9e4af6478fbe9fe6e97ab118f078a` (LOCKED 2026-12-19 01:05 Tehran).

## Summary

Extend the existing per-branch `branch_rounding` singleton with O13 fields (`Enabled`, `ApplyToWallet`, `WalletMinBillToman`, `AllowWalletShortBalanceDebt`), one EF migration `011S51RoundingSettings`, a DDD `RoundingSettingsService` (strict S51-03 input, manager-only PUT, PA-8 before/after audit, live payment-time read helper), and a thin `OperatorRoundingSettingsController` at `GET`/`PUT /api/operator/settings/rounding`. Do **not** change Billing, `/api/rates`, session bill payment paths, or panel UI. Non-default new flags must not change bill/preview/invoice amounts in this slice.

## Technical context

| Item | Value |
| --- | --- |
| Language | C# / .NET 10 (`GameClub.Server`); Linux CI runs net10.0 |
| Storage | PostgreSQL via EF Core — new columns on existing `branch_rounding` only |
| Testing | xUnit via `scripts/agent/test.sh`; domain/service unit tests **without** HTTP host; HTTP + migration + payment regression in `GameClub.Server.Tests` |
| Stack | No new NuGet dependencies |
| Migration name | `011S51RoundingSettings` (Q17 A) |
| Routes | `GET` + `PUT /api/operator/settings/rounding` (Q3 A, full replace) |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Q1 A | Defaults Enabled/ApplyToWallet/AllowWalletShortBalanceDebt=true; WalletMinBillToman=5000; Step/Direction preserved | Migration + entity CLR defaults + seed-if-missing match |
| Q2 A | AllowWalletShortBalanceDebt=true; stored setting only | Persist flag; no payment behaviour in S51-09 |
| Q3 A | GET+PUT `/api/operator/settings/rounding` full replace | Controller routes; no PATCH |
| Q4 A | Any authenticated op may GET; PUT Manager/Owner | Service role gates; middleware still 401 unauth |
| Q5 A | direction on GET/PUT (Up/Down); Scope not exposed | Six-field contract; no Scope property |
| Q6 A | All 6 fields required on PUT | Missing field → 400 |
| Q7 A | WalletMinBillToman ≥ 0 (0 allowed); ≤ MaxToman | Range tests include 0 |
| Q8 A | Reuse only `invalid_money`, `invalid_rounding`, `forbidden` | Locked code→case map below; zero invented Persian |
| Q9 A | No audit on no-op | Compare normalized values; skip `Stage` when unchanged |
| Q10 A | Live-read helper only; no OperatorBillService switch | No payment-path file edits |
| Q11 A | `/api/rates` byte-identical | Zero edits `RateConfigService` / `ApiControllers` |
| Q12 A | JSON + CLR names listed | Entity property names match table |
| Q13 A | Last write wins | No concurrency column |
| Q14 A | Action `rounding.settings`; `{ before, after }` | `AuditService.Stage` + same SaveChanges |
| Q15 B | Normalize direction to `"Up"`/`"Down"` | Store/return canonical casing |
| Q16 A | No stale_rounding_preview | Do not call/wire that code |
| Q17 A | Migration `011S51RoundingSettings` | Class/file name after SpecKit dir 011 |

## Locked error codes & Persian (Q8 A — zero invented copy)

| Case | `code` | Exact `message` (catalog) |
| --- | --- | --- |
| Strict JSON type / MaxToman / missing field / bad boolean / WalletMinBill out of range (incl. negative) / non-integer money | `invalid_money` | `مبلغ را درست وارد کنید.` (`BillingExceptionUserMessages.cs:67`) |
| `stepToman` ≤ 0 or direction not Up/Down (after case-insensitive check) | `invalid_rounding` | `گام گرد کردن باید بیشتر از صفر باشد.` (`BillingExceptionUserMessages.cs:76`) |
| Operator PUT (not Manager/Owner) | `forbidden` | `شما اجازهٔ این کار را ندارید.` (`BillingExceptionUserMessages.cs:36`; C4) |

Response shape: `{ error, code, message }` via existing `ApiMiddleware.WriteJsonErrorAsync` (`ApiMiddleware.cs:175–199`). Controllers must pass raw `JsonElement` so rejects never fall through to ASP.NET `problem+json` (`ServerApplication.cs:124–140` only special-cases game-titles).

---

## Constitution check

| Gate | Status |
| --- | --- |
| Spec LOCK-1 C1–C13 unchanged | PASS — plan does not rewrite criteria |
| DDD / TDD (C12) | PASS — parse/validate/role/audit/live-read in service; controller delegates |
| No invented Persian (C7/Q8) | PASS — only three catalog codes above |
| Scope guard (C11) | PASS — allow-list + hard forbids below |
| Billing / amounts (C9/C10) | PASS — Billing untouched; Q10=A helper only |
| One migration named after spec (Q17) | PASS — `011S51RoundingSettings` |
| Complexity | No extra projects; one service + controller + entity columns |

---

## Exact file allow-list (C11) — later implement

### Product / server (allowed)

| Path | Change |
| --- | --- |
| `src/GameClub.Server/Data/Entities/Entities.cs` | Extend `BranchRoundingEntity` with `Enabled`, `ApplyToWallet`, `WalletMinBillToman`, `AllowWalletShortBalanceDebt` |
| `src/GameClub.Server/Data/Migrations/<timestamp>_011S51RoundingSettings.cs` (+ Designer if tooling emits) | One migration adding new columns with C1 defaults |
| `src/GameClub.Server/Data/Migrations/AppDbContextModelSnapshot.cs` | Snapshot for new columns |
| `src/GameClub.Server/Data/AppDbContext.cs` | Mapping only if needed beyond current `HasKey` (prefer migration defaults) |
| `src/GameClub.Server/Services/RoundingSettingsService.cs` | **New** — parse/validate/role/GET/PUT/audit/live-read |
| `src/GameClub.Server/Controllers/OperatorRoundingSettingsController.cs` | **New** — thin GET/PUT |
| `src/GameClub.Server/ServerApplication.cs` | DI `AddScoped<RoundingSettingsService>()` |
| `src/GameClub.Server/Services/DomainServices.cs` | Seed-if-missing BranchRounding must set C1 defaults on **new** columns (existing block `:1275–1283`) |
| `src/GameClub.Server/Services/BillingExceptionUserMessages.cs` | **Only if** a code is missing from catalog — Q8 says reuse existing three; **expect no catalog edits** |
| `src/GameClub.Server/Operator/OperatorStrictMoneyJson.cs` (or sibling helper in service) | Strict bool parse / shared money parse reuse — prefer extend/reuse here rather than inventing a second money parser |
| `tests/GameClub.Server.Tests/**` | Domain, HTTP, migration, payment-regression tests (C13) |
| `specs/011-s51-09-rounding-settings/**` | Spec kit artifacts only |

### Hard forbids (zero edits)

- `src/GameClub.Server/wwwroot/operator/**` (Lane 1 / S51-04)
- `src/GameClub.Billing/**`
- `RateConfigService.cs`, `ApiControllers.cs` (`PUT /api/rates` — Q11 A)
- `OperatorBillService.cs` and other payment/bill confirm/preview wiring (Q10 A)
- Kiosk / Shell / CI workflows / installer
- `PackageRemoval*`
- Invented Persian copy

---

## Approach

### 1. Entity + migration (`011S51RoundingSettings`)

`BranchRoundingEntity` (`Entities.cs:459–466`) becomes:

| CLR / DB | Type | Default |
| --- | --- | --- |
| `Id` | `int` | `1` (singleton, existing) |
| `Enabled` | `bool` | `true` |
| `StepToman` | `long` | existing (seeded `5000`) |
| `Direction` | `string` | existing (seeded `"Up"`) |
| `ApplyToWallet` | `bool` | `true` |
| `WalletMinBillToman` | `long` | `5000` |
| `AllowWalletShortBalanceDebt` | `bool` | `true` |

Migration Up:

- `AddColumn` for the four new fields with `nullable: false` and `defaultValue` matching C1/Q1.
- Must **not** alter existing `StepToman` / `Direction` values (byte-for-byte preserve on upgrade from `20261216201505_008S51ShowErrorCode`).
- Fresh DB through full chain yields seed Step=5000 Direction=Up plus new defaults.
- Re-running migrate is a no-op; Down drops **only** the four new columns.

Update `DomainServices` seed-if-missing (`:1275–1283`) so a newly created singleton includes the four defaults (not only Step/Direction).

### 2. Domain / service — `RoundingSettingsService` (DDD, TDD-first)

Dependencies: `AppDbContext`, `AuditService`, `OperatorContext` (same pattern as `PanelLoginIpLockSettingsService`).

#### 2a. Pure parse / validate (testable without HTTP)

Reuse `OperatorStrictMoneyJson.ParseMoney` for `stepToman` and `walletMinBillToman` (S51-03 rules: JSON integer only; strings/decimals/exponents/bools/null/objects/>15 digits/\|v\|>MaxToman → `invalid_money`).

Add strict boolean parse (JSON `true`/`false` only; reject `"true"`, `1`, `null`, …) → `invalid_money` (Q8 A reuse).

Direction: require JSON string; accept case-insensitive `Up`/`Down`; normalize to canonical `"Up"` / `"Down"` (Q15 B); else `invalid_rounding`.

Full-replace body (Q6): all six JSON properties required — `enabled`, `stepToman`, `direction`, `applyToWallet`, `walletMinBillToman`, `allowWalletShortBalanceDebt`. Missing → `invalid_money`.

Ranges after parse:

- `stepToman`: must be `>= 1` and `<= MaxToman`; `<= 0` → `invalid_rounding` (same rule as main `/api/rates` / C6).
- `walletMinBillToman`: must be `>= 0` and `<= MaxToman` (Q7 A allows 0); negative or > MaxToman → `invalid_money`.

Malformed / non-object body: service/controller path must throw `ApiException` 400 `{code,error,message}` (not problem+json). Prefer controller receiving `JsonElement` body and service validating `ValueKind == Object` + required properties.

#### 2b. Role check (in service)

| Op | Auth |
| --- | --- |
| GET | Any authenticated operator (`Owner`/`Manager`/`Operator`). Unauthenticated blocked by `OperatorMiddleware` → 401 plain text (existing). |
| PUT | `Manager` or `Owner` only; else `ApiException(403, "forbidden", …)` — catalog message applied by middleware (C4). |

#### 2c. GET / PUT / no-op / audit

- Ensure singleton row exists (seed defaults if missing).
- GET: map entity → DTO (canonical direction casing).
- PUT: RequireManager; parse+validate; if all six normalized values equal current row → return DTO **without** `Stage` / without audit (Q9 A); still HTTP 200.
- If any field changes: capture `before` (all 6), apply values, `audit.Stage("rounding.settings", new { before, after })`, then **one** `SaveChangesAsync` (C8; mirror `PanelLoginIpLockSettingsService.cs:35–43`).
- Actor via `AuditLogEntry.ActorUserId` from `AuditService.Stage` — do not require duplicating actor inside DetailsJson (Q14 A).

#### 2d. Live payment-time read helper (O14.1, Q10 A)

Public method e.g. `GetLiveAsync` / `LoadLiveSettingsAsync` returning the live singleton DTO (or a dedicated read model). **Not** the session-start rate-card snapshot. Callers in S51-09 tests may invoke it; production bill paths stay on snapshot (`OperatorBillService` untouched). Saving non-default new flags must not change preview/confirm/invoice amounts (C9).

### 3. Thin controller — `OperatorRoundingSettingsController`

```text
[Route("api/operator/settings/rounding")]
GET  → service.Get… → 200 JSON
PUT  → body as JsonElement → service.Update… → 200 JSON
```

Controller does not re-check roles, does not parse money/bools beyond handing `JsonElement` to the service.

### 4. DI

Register `builder.Services.AddScoped<RoundingSettingsService>()` in `ServerApplication.cs` near sibling settings services (`:173+`).

### 5. Dual writers note (Q11 A)

`PUT /api/rates` continues to write `StepToman`/`Direction` with its existing validation/audit (`rate.change` new-step-only). S51-09 is the PA-8 path. No consistency bridge in this slice. Direction via `/api/rates` remains **as-sent**; direction via S51-09 normalizes (Q15 B) — document in tests that GET after rates PUT may still show non-canonical casing until a rounding PUT normalizes.

---

## Exact test matrix (C13) — write red before green in implement

### A. Domain / service unit tests (no HTTP host)

| Focus | Assert |
| --- | --- |
| Defaults | New/missing row → Enabled/ApplyToWallet/AllowDebt=true; WalletMinBill=5000; Step=5000; Direction=`Up` |
| step boundaries | 0 / negative → `invalid_rounding`; 1 OK; MaxToman OK; MaxToman+1 → `invalid_money` (or magnitude reject via ParseMoney) |
| walletMinBill | -1 → `invalid_money`; 0 OK; 1 OK; MaxToman OK; MaxToman+1 reject |
| Strict money JSON | `"5000"`, `5000.5`, `5e3`, bool, null, object → `invalid_money` |
| Strict bool JSON | `"true"`, `1`, `null` → `invalid_money`; `true`/`false` OK |
| Missing field | Any of 6 omitted → 400 `invalid_money`; no store |
| Direction | `up`/`DOWN` → store `"Up"`/`"Down"`; `Nearest`/`Sideways` → `invalid_rounding` |
| Role | Operator Update → 403 `forbidden`; Manager/Owner OK |
| No-op | Identical values → 200 DTO; **zero** audit staged |
| Change | One field flip → exactly one staged `rounding.settings` with before/after all 6 fields |
| Live read | Helper returns live row values independent of any session snapshot |

### B. HTTP integration tests

| Focus | Assert |
| --- | --- |
| Auth matrix | Anonymous GET/PUT → 401; Operator GET 200; Operator PUT 403 shape; Manager/Owner GET+PUT 200 |
| Round-trip | PUT then GET returns same stored values (canonical direction) |
| Strict rejects | Bad tokens → 400 `{code,error,message}`; DB + audit unchanged |
| Audit | Changing PUT → one `audit_log` row action `rounding.settings`, ActorUserId set, before/after; fail/403/no-op → zero new rows |
| Error shape | Never problem+json on in-scope rejects |

### C. Migration tests

| Focus | Assert |
| --- | --- |
| Fresh DB | All migrations → GET/defaults match C1 |
| Upgrade | DB at `008S51ShowErrorCode` with StepToman≠5000 and Direction=`Down` → after Up, Step/Direction preserved; new columns = defaults |
| Idempotent | Migrate twice → no-op / still healthy |
| Down | Removes only the four new columns; Step/Direction remain |

### D. Payment regression tests

| Focus | Assert |
| --- | --- |
| Defaults | With C1 defaults, session/buffet preview/confirm/invoice amounts **equal** characterization on base main behaviour |
| Non-default flags | After saving non-default Enabled/ApplyToWallet/WalletMinBill/AllowDebt (and keeping Step/Direction as main), amounts **unchanged** vs defaults (flags not wired into billing yet) |
| Billing untouched | Diff review / no Billing project edits; existing rounding amount tests stay green |

DB-backed tests run in CI on the exact SHA; local reviewers may run non-DB subset only (C13).

---

## Project structure (feature)

```text
specs/011-s51-09-rounding-settings/
├── spec.md
├── clarify-questions.md
├── follow-ups.md
├── plan.md                 # this file
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   └── operator-rounding-settings.md
└── tasks.md                # NOT this run (/speckit.tasks later)

# Later implement (not this run) — allow-list only:
src/GameClub.Server/Data/Entities/Entities.cs
src/GameClub.Server/Data/Migrations/*_011S51RoundingSettings.cs
src/GameClub.Server/Data/Migrations/AppDbContextModelSnapshot.cs
src/GameClub.Server/Data/AppDbContext.cs                    # if mapping needed
src/GameClub.Server/Services/RoundingSettingsService.cs     # new
src/GameClub.Server/Controllers/OperatorRoundingSettingsController.cs  # new
src/GameClub.Server/ServerApplication.cs                    # DI
src/GameClub.Server/Services/DomainServices.cs              # seed defaults
src/GameClub.Server/Operator/OperatorStrictMoneyJson.cs     # optional bool helper
tests/GameClub.Server.Tests/**
```

**Structure decision**: extend existing Server singleton-settings pattern (entity + service + thin operator controller + one migration), matching panel-login IP lock / cafe settings DDD style — not a Billing change and not a panel form (S51-14).

## Complexity tracking

No constitution violations requiring extra projects or patterns beyond the established singleton-settings + Stage audit approach.

## Stop line

Plan complete. Next coordinator gate: clarify already locked → **await `APPROVED: implement`** before `/speckit.tasks` / implement. Mutants locked after plan review and before implement (not this run).
