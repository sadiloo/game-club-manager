# Tasks: S51-02 operator Persian server errors

**Input**: [spec.md](./spec.md), [plan.md](./plan.md), [mutants.md](./mutants.md)  
**Prerequisites**: Clarify locked; plan at `39b5f66`; mutants **LOCKED**. **No coding** until `APPROVED: implement specs/004-forms-s51-02-errors`.  
**TDD**: R2a — every behavioural task is **RED then GREEN**; record in `red-green-log.md` at implement.  
**Model note**: tasks stage = plain Auto (صادق 14:59 Tehran, t1594s6314). Does not cover implement.

## Allow-list (implement)

| Path | Notes |
| --- | --- |
| `src/GameClub.Server/Middleware/ApiMiddleware.cs` | Map exceptions; logging; keep `error` key |
| `src/GameClub.Server/Services/BillingExceptionUserMessages.cs` | **NEW** — single catalog type/file (Q7 A) |
| `tests/GameClub.Server.Tests/**` | Catalog, middleware, C1–C4, node/jsdom panel scripts |
| `src/GameClub.Server/wwwroot/operator/app.js` | **Only three** display sentences (plan §3) |
| `specs/004-forms-s51-02-errors/**` | Feature dir |

**Forbidden**: money-service files; `OperatorAuthService` / `LoginAttemptTracker` / login text; `PackageRemoval*`; `src/GameClub.Billing/**`; operator “show code” setting; any other `app.js` change; six money-slice codes as C2 implement claims (`payment_invalid`, `wallet_requires_member`, `invalid_amount`, `prepaid_exists`, `below_minimum`, `invalid_minutes`).

## Mutant → killer map (locked)

| Mutant | Killer (behavioural / response — not source scan) |
| --- | --- |
| M-CAT-FALLBACK | Catalog unknown-code unit |
| M-C1-MSG | C1 BillingException → catalog Persian `message` |
| M-C1-STATUS | C1 HTTP 400 |
| M-C2-PASS | C2 operator ApiException → catalog Persian `message` |
| M-C2-CODE | C2 status + `code`/`error` unchanged |
| M-C3-ABORT | Abort: no Error log, not 500 |
| M-C3-500 | 500 `internal_error` + generic Persian; no leak |
| M-C4-ERROR | Operator JSON keeps `error` |
| M-C4-AUTH | `/api/operator/auth` message not remapped |
| M-Q5-CONFLICT | Conflict codes Persian via catalog |
| M-JS-NOTPENDING | node/jsdom visible `not_pending` text |
| M-JS-FORB-3688 | node/jsdom visible 403 form text |
| M-JS-FORB-3859 | node/jsdom visible `pllShowForbidden` text |

---

## Phase 0: Ledger

- [x] **T000** Create `specs/004-forms-s51-02-errors/red-green-log.md` (R2a ledger; link each RED/GREEN + locked-mutant kill run).

---

## Phase 1: Catalog — failing tests first (C1 / Q3 / Q4 / Q7)

### RED

- [x] **T001** **RED** Add catalog unit tests (new file under `tests/GameClub.Server.Tests/`, no HTTP host): unknown code → «کار انجام نشد. دوباره تلاش کنید.» (kills **M-CAT-FALLBACK**).
- [x] **T002** **RED** One test per `BillingErrors` code: `ForCode` returns the locked Persian (C1 / PR #51 + approved table where overlapping).
- [x] **T003** **RED** Sweep-code catalog Contains/equals for in-scope sweep list codes (exclude six money-slice-later codes from C2 claims); approved-table texts where named; `forbidden` → «شما اجازهٔ این کار را ندارید.»; `already_paused` → PR #51 seed «جلسه از قبل متوقف شده است.»; `station_busy` / `closed` from approved table.

### GREEN

- [x] **T004** **GREEN** Add `src/GameClub.Server/Services/BillingExceptionUserMessages.cs` — single type/file, `ForCode`, fallback; seed per plan (approved table > Persian throw sites > PR #51); no invented copy.

**Checkpoint**: T001–T003 GREEN; apply **M-CAT-FALLBACK** alone → T001 RED.

---

## Phase 2: Middleware — BillingException + abort + 500 + shape (C1, C3, C4, Q5, Q6)

### RED

- [x] **T010** **RED** Middleware/unit or host-light test: uncaught `BillingException` on `/api/operator/*` (non-auth) → **400**, `code`/`error` preserved, `message` = catalog, never `ex.Message` (**M-C1-MSG**, **M-C1-STATUS**). Prefer one representative code plus theory over all billing codes if Phase 1 already covers copy.
- [x] **T011** **RED** `OperationCanceledException` when `RequestAborted` → not logged at Error, not written as 500 (**M-C3-ABORT**).
- [x] **T012** **RED** Unhandled exception → 500 JSON `{error,code,message}` with `internal_error` and «کار انجام نشد. دوباره تلاش کنید.»; no stack/`ex.Message` leak (**M-C3-500**).
- [x] **T013** **RED** Operator error JSON always includes `error` key; no problem+json (**M-C4-ERROR**).
- [x] **T014** **RED** `/api/operator/auth` error `message` unchanged vs thrown / main behaviour (catalog not applied) (**M-C4-AUTH**).
- [x] **T015** **RED** `DbUpdateException` conflict paths `station_busy`, `already_paused`, `closed` → 409 with catalog Persian messages (**M-Q5-CONFLICT**).

### GREEN

- [x] **T016** **GREEN** Update `src/GameClub.Server/Middleware/ApiMiddleware.cs` (`ApiExceptionMiddleware`): inject logger; catch `BillingException`; map `ApiException` on operator non-auth via catalog; auth path passthrough; conflict messages from catalog; abort rethrow; catch-all 500 `internal_error`; keep `error` key.

**Checkpoint**: T010–T015 GREEN; kill M-C1-MSG, M-C1-STATUS, M-C3-ABORT, M-C3-500, M-C4-ERROR, M-C4-AUTH, M-Q5-CONFLICT alone each → matching test RED.

---

## Phase 3: Middleware — ApiException sweep mapping (C2)

### RED

- [x] **T020** **RED** Operator non-auth `ApiException`: `message` from catalog (not `ex.Message`) for representative + theory sweep codes in-scope (**M-C2-PASS**). Status and `code`/`error` unchanged (**M-C2-CODE**). Exclude auth path and six money-slice codes from required C2 matrix.

### GREEN

- [x] **T021** **GREEN** Ensure middleware operator non-auth path always uses `BillingExceptionUserMessages.ForCode` for `message`; extras preserved.

**Checkpoint**: T020 GREEN; M-C2-PASS / M-C2-CODE alone → RED.

---

## Phase 4: Panel — three `app.js` sentences (behavioural jsdom)

### RED

- [x] **T030** **RED** Add node/jsdom selftest under `tests/GameClub.Server.Tests/Scripts/` + xUnit wrapper using `NodeScriptRunner`: 409 `not_pending` through `api()` → operator-visible «این مورد قبلاً انجام شده است. صفحه را تازه کنید.» (**M-JS-NOTPENDING**).
- [x] **T031** **RED** Same runner: 403 form-error path (~L3688) → visible «شما اجازهٔ این کار را ندارید.» (**M-JS-FORB-3688**).
- [x] **T032** **RED** Same runner: `pllShowForbidden` (~L3859) → visible «شما اجازهٔ این کار را ندارید.» (**M-JS-FORB-3859**).

### GREEN

- [x] **T033** **GREEN** Edit **only** the three sentences in `src/GameClub.Server/wwwroot/operator/app.js` to the approved texts. No other `app.js` change.

**Checkpoint**: T030–T032 GREEN; each M-JS-* alone → matching jsdom test RED.

---

## Phase 5: Verification (before GO / push)

- [x] **T040** `scripts/agent/build.sh` Server; targeted tests then `scripts/agent/test.sh all` on **net10.0** (do not add net48 Server-test requirement).
- [x] **T041** Confirm PackageRemoval* **59/59**; diff allow-list only (C5 — no money-service files).
- [x] **T042** Paste locked-mutant kill evidence into `red-green-log.md`.
- [ ] **T043** Exact-SHA CI all **5** jobs green + review GO + QA GO (C6) — after authorized push in a later run.

---

## Out of scope (do not task)

- Operator setting show-code (next slice).
- Money-service / `OperatorPaymentErrors` / six money-slice C2 claims.
- Login text / auth services.
- Invented Persian copy.

## STOP

Tasks written. Locked mutants in `mutants.md`. **No implementation in this stage.** No push. No PR.
