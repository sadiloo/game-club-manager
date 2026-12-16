# Implementation Plan: S51-02 operator Persian server errors

**Branch**: `cursor/forms-s51-02` | **Date**: 2026-12-16 | **Spec**: [spec.md](./spec.md)

**Input**: Clarify-locked spec (بن relay 12:39 Tehran; scope rulings before plan). Implement only after `APPROVED: implement specs/004-forms-s51-02-errors`.

**Plan model**: plain Auto (صادق 14:53 Tehran, t1593s6306 «Auto معمولی») — plan stage only.

**Base**: `302fda0f37ce35ba12b41ff2b757bb4b3eb9c7ab` on `cursor/forms-s51-02` (same agent checkout; no restart needed).

## Summary

Map operator-facing errors to Persian in `ApiExceptionMiddleware` via one swappable catalog type (`BillingExceptionUserMessages.cs`): uncaught `BillingException` → 400 with catalog text (C1); every sweep-list `ApiException` code → catalog Persian with status/`code` unchanged (C2); abort vs unhandled logging/500 `internal_error` (C3); keep `{error,code,message}` and auth byte-for-byte (C4); no money-service files (C5). Align three `app.js` display sentences with the approved table. Do **not** build the operator “show code” setting (next slice).

## Technical context

| Item | Value |
| --- | --- |
| Language | C# / .NET 10 (`GameClub.Server`); panel JS is static `wwwroot/operator/app.js` |
| Testing | xUnit via `scripts/agent/test.sh`; catalog/mapper unit tests **without** HTTP host (R2a/R2b); middleware integration tests as needed for C1–C4 |
| Stack | No new dependencies (manifest / AGENTS.md) |
| Allowed (implement) | `ApiMiddleware.cs`; new `Services/BillingExceptionUserMessages.cs` (Q7 A — single type/file, all entries); `tests/GameClub.Server.Tests/**`; **only three** `app.js` sentence edits; `specs/004-forms-s51-02-errors/**` |
| Forbidden | Money-service files; `OperatorAuthService` / `LoginAttemptTracker` / login text; `PackageRemoval*`; `src/GameClub.Billing/**`; operator “show code” setting UI/API; any other `app.js` change |

## Clarifications applied (locked)

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Q4 A | Always catalog text; seed from Persian throw sites; approved table wins where named | One `ForCode` path; no pass-through of `ex.Message` for operator-mapped paths |
| Q5 A | Map DbUpdateException `station_busy`, `already_paused`, `closed` through catalog | `WriteConflictAsync` uses catalog messages |
| Q6 A | 500 uses `internal_error` | Catch-all JSON `{error,code,message}` with that code |
| Q7 A | One type/file | `BillingExceptionUserMessages` holds billing + sweep (+ conflict) entries |
| Q3 | «کار انجام نشد. دوباره تلاش کنید.» | Unknown-code fallback **and** 500 `message` |
| Q2 | «شما اجازهٔ این کار را ندارید.» | Single `forbidden` catalog + matching `app.js` 403 sentences |
| Digits | Persian in operator messages | Catalog strings use Persian digits where numbers appear (approved table / PR #51 seed) |
| Money codes | Six approved texts not implemented this slice | Catalog may omit implement claims / tests for: `payment_invalid`, `wallet_requires_member`, `invalid_amount`, `prepaid_exists`, `below_minimum`, `invalid_minutes` (still may seed later; **no** C2 claim this slice) |

## Approach

### 1. Catalog (`src/GameClub.Server/Services/BillingExceptionUserMessages.cs`) — new

- Single public static type: dictionary `code → Persian text` + `ForCode(string? code)` returning mapped text or fallback «کار انجام نشد. دوباره تلاش کنید.»
- **Populate:**
  - All `BillingErrors.*` from PR #51 `BillingExceptionUserMessages` (reference) / C1 table in spec.
  - Every sweep-list code **except** the six money-slice-later codes (out of implement claims). Prefer approved-table text when the code is named there; else seed from main Persian throw-site text when already FA; else PR #51 server throw-site Persian; **do not invent**.
  - Conflict codes used by middleware: `station_busy`, `already_paused`, `closed` (approved texts for `station_busy` / `closed`; `already_paused` not in approved table → PR #51 DomainServices seed «جلسه از قبل متوقف شده است.»).
  - `forbidden` → «شما اجازهٔ این کار را ندارید.»
  - `billing_error` → approved generic / table text «کار انجام نشد. دوباره تلاش کنید.»
  - `internal_error` optional alias for 500 message lookup (or hardcode same fallback string at catch-all).
- Unit-testable with zero HTTP host: `ForCode` known / unknown / approved-table Contains.

### 2. Middleware (`ApiMiddleware.cs` — `ApiExceptionMiddleware`)

| Catch | Behaviour |
| --- | --- |
| `ApiException` | Status = `ex.Status`; `code`/`error` = `ex.Code`; `message` = catalog on `/api/operator/*` **except** `/api/operator/auth/*` (auth: keep `ex.Message`, byte-for-byte shape). Extras unchanged. |
| `BillingException` | On `/api/operator/*` (non-auth): **400**, `code`/`error` = billing code, `message` = `ForCode` (**never** `ex.Message`). Log Warning with code/method/path only (no English billing detail). |
| `DbUpdateException` filters (existing) | Same 409 codes; `message` from catalog (Q5 A). |
| `OperationCanceledException` when `RequestAborted` | Rethrow; **no** Error log; **no** 500 body. |
| Other abort-shaped I/O when aborted (optional parity with PR #51) | Rethrow if `RequestAborted`; do not Error-log as unhandled. |
| `Exception` (catch-all) | If response started → rethrow. Else LogError with exception; **500** JSON `{ "error":"internal_error", "code":"internal_error", "message":"کار انجام نشد. دوباره تلاش کنید." }`. No stack / `ex.Message` in body. |

Keep `Content-Type: application/json`. Keep `error` key always (C4). No problem+json.

Inject `ILogger<ApiExceptionMiddleware>` for C3 logging asserts.

### 3. Panel (`app.js`) — three sentences only

| Site (main) | From | To (approved) | Test |
| --- | --- | --- | --- |
| ~L129–130 (`api()` 409 `not_pending`) | «این مورد قبلاً انجام شده است.» | «این مورد قبلاً انجام شده است. صفحه را تازه کنید.» | Source Contains assert (Server.Tests wwwroot / string probe) — mutant removes “صفحه را تازه کنید” |
| ~L3688 (PLL settings 403) | «فقط مدیر یا مالک می‌تواند این کار را انجام دهد.» | «شما اجازهٔ این کار را ندارید.» | Source Contains assert for approved forbidden; DoesNotContain old sentence at that site |
| ~L3859 (`pllShowForbidden`) | same old 403 sentence | «شما اجازهٔ این کار را ندارید.» | Same / dedicated Contains on `pllShowForbidden` body |

Do **not** change `free_idle_forbidden`, network/timeout strings, or other `showError` client validation.

### 4. Tests (later implement — TDD)

- **Catalog unit**: one test per billing code (C1); Contains per sweep code in-scope for C2 (mutant-killable); unknown → fallback + preserved code at middleware layer.
- **Middleware unit** (no full host where possible): abort not Error-logged; unhandled → 500 `internal_error` + generic Persian; BillingException mapping; auth path leaves message untouched.
- **Integration** as needed for C4 auth shape and operator JSON keys.
- **app.js**: three string tests above.
- Never skip/loosen; PackageRemoval* 59/59 unchanged.

### 5. Out of this plan / FOLLOW-UP slices

- Operator setting “show error code” (default OFF) — next slice after S51-02.
- Money-coded catalog claims / `OperatorPaymentErrors` dynamic amounts.
- Broader panel ERROR_MAP / `cp-layer.js` (not on main).

## Project structure (feature)

```text
specs/004-forms-s51-02-errors/
├── spec.md                 # clarify + scope rulings
├── clarify-questions.md    # historical options
└── plan.md                 # this file

# Later implement (not this run):
src/GameClub.Server/Middleware/ApiMiddleware.cs
src/GameClub.Server/Services/BillingExceptionUserMessages.cs   # NEW
src/GameClub.Server/wwwroot/operator/app.js                    # 3 sentences only
tests/GameClub.Server.Tests/…                                  # catalog + middleware + app.js probes
```

## Constitution / gates

- R2a TDD / R2b DDD: mapper without HTTP host; middleware only maps.
- MONEY: no money/billing/lease edits; PackageRemoval* 59/59.
- Invented UI text = defect (approved table + PR #51 seed only).
- Mutants: **proposed below; not locked** — بن locks after plan review.

## Proposed mutants (app code only — NOT LOCKED)

Propose for review; do **not** treat as locked until بن says so.

| ID | Target | Alone change | Killed by |
| --- | --- | --- | --- |
| M-CAT-FALLBACK | Catalog | Unknown code returns English or empty instead of «کار انجام نشد. دوباره تلاش کنید.» | Catalog unknown-code unit test |
| M-C1-MSG | Middleware BillingException | Writes `ex.Message` (or English) instead of catalog | Per-code C1 test (any billing code) |
| M-C1-STATUS | Middleware BillingException | Uses non-400 status | C1 status assert |
| M-C2-PASS | Middleware ApiException (operator non-auth) | Passes `ex.Message` through instead of catalog for a sweep code | C2 Contains test for that code |
| M-C2-CODE | Middleware ApiException | Alters `code`/`error` or HTTP status while mapping | C2 status/`code` unchanged assert |
| M-C3-ABORT | Middleware | Logs Error and/or writes 500 on `OperationCanceledException` when RequestAborted | Abort unit test |
| M-C3-500 | Middleware catch-all | Leaks `ex.Message`/stack or non-Persian / wrong code (not `internal_error`) | Unhandled 500 test |
| M-C4-ERROR | Middleware | Drops `error` key on operator JSON | C4 shape test |
| M-C4-AUTH | Middleware | Remaps `/api/operator/auth` message via catalog | Auth byte-for-byte / message-unchanged test |
| M-Q5-CONFLICT | WriteConflictAsync | Leaves English conflict `message` | Conflict catalog Contains tests (`station_busy` / `already_paused` / `closed`) |
| M-JS-NOTPENDING | app.js ~L130 | Reverts to old sentence without «صفحه را تازه کنید.» | app.js not_pending string test |
| M-JS-FORB-3688 | app.js ~L3688 | Restores old manager/owner 403 sentence | app.js PLL 403 string test |
| M-JS-FORB-3859 | app.js ~L3859 | Restores old sentence in `pllShowForbidden` | app.js `pllShowForbidden` string test |

## Verification (implement phase; not this run)

1. Build Server + targeted tests, then full `scripts/agent/test.sh all` (net10.0).
2. Diff allow-list only; no money-service paths (C5).
3. PackageRemoval* 59/59.
4. Exact-SHA CI all 5 jobs + review/QA GO (C6) after push (later run with GO).

## STOP

Plan complete. Mutants proposed, **not locked**. No tasks.md. No implementation. No push.
