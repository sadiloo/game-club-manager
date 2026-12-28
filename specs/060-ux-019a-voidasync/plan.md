# Implementation Plan: UX-019A — `VoidAsync` remediation (`060-ux-019a-voidasync`)

**Branch**: `cursor/batch01-pr-r1-voidasync` | **Date**: 2026-12-28 | **Spec**: [spec.md](./spec.md)

**Input**: Locked Batch 01 UX-019A spec (sha256 `9c51052b…`), decisions register, master report. **LD-04**, **LD-05**. **0 open clarify questions**.

**Stage 1**: `specify` + `clarify` + `plan` + `tasks` only. **STOP before implement.** **NO PR** this push. **NO product code.**

**Base**: `main` `8817b74fa4b80faac0e60fec2702bef6c01aef2b`.

## Summary

On base `8817b74f`, invoice void mutates state without row-level serialization, ignores `CloseRecordId`, never restocks buffet catalog stock, and can split wallet reversal into a nested committed transaction before audit — violating **INV-1..INV-7**.

Stage 3 (after `APPROVED: implement specs/060-ux-019a-voidasync`) will:

1. **RED** behavioural tests for **TC-V01..TC-V16** and the **four mandatory technical checks**.
2. Refactor void into **Option A**: one transaction, invoice `FOR UPDATE`, ordered guards, member/catalog locking, unified reversal without inner commit, optional restock, atomic audit.
3. Extend API/UI for **`restockBuffet` default ON** and **post-close void disable**.
4. Harden C2C confirm/reject vs void (**INV-5**) and align lock interaction with shift close (**INV-4**, **TC-V07**).

**EF migration**: **none** (Option A; no new tables).

## Technical context

| Item | Value |
| --- | --- |
| Runtime | ASP.NET Core / EF Core / PostgreSQL |
| Hot path | `OperatorInvoiceService.VoidAsync` (`OperatorBillService.cs`); `OperatorMemberBillingService.ReverseInvoiceEffectsAsync`; shift close `StampPeriodInvoicesAsync`; buffet `RemoveLineCoreAsync` stock pattern |
| API | `POST /api/operator/invoices/{number}/void`; invoice GET for panel |
| UI | `wwwroot/operator/app.js` void `cpForm` |
| Tests | xUnit + `GameClubWebApplicationFactory`; race helpers (`WalletLoyaltyFixRound5Tests.RaceAsync` pattern); isolated DB per test |
| Constraints | DDD — void orchestration in operator services; thin controllers; TDD; no regex mutant killers; locked Persian only |

## Engineering decisions (non-policy, locked for Stage 3)

| Topic | Choice | Rationale |
| --- | --- | --- |
| Option A vs B | **A** — tx + `FOR UPDATE` only | Locked spec: A sufficient for LD-04/LD-05; **no migration** |
| S8 missing member | **Fail** void (rollback) | Stronger than silent skip; matches “never silent” |
| Already void | Early return **204**; no new audit | **INV-6**; replay allowed even if later stamped |
| Closed period | **409** `invoice_in_closed_period` | Locked spec §2.1 |
| `restockBuffet` default | `null`/omitted ⇒ `true` | **LD-05**; backward compatible API |
| Lock order (void vs close) | Align with locked spec §3: shift/advisory → invoices (asc id) → payment_lines → customer_members → catalog_items (asc id) | **TC-V07** deadlock avoidance |
| UX-019B | Keep Manager/Owner guard on this PR; document that post-migration only Manager remains | Avoid coupling PR-R1 to migration PR-R3 |

## Constitution check

| Gate | Status |
| --- | --- |
| Stage 1 specs only | PASS |
| TDD RED→GREEN in tasks | PASS |
| DDD: logic in services | PASS |
| Behavioural mutant table (money code) | PASS — below |
| At most one EF migration | PASS — **zero** migrations |
| Four mandatory technical checks in plan/tasks/tests | PASS |
| NO PR / NO implement token | PASS |

---

## Architecture

### 1. Void transaction flow (Option A)

```mermaid
sequenceDiagram
    participant API
    participant VoidSvc as OperatorInvoiceService
    participant DB
    participant Audit

    API->>VoidSvc: VoidAsync(number, reason, restockBuffet?)
    VoidSvc->>DB: BEGIN
    VoidSvc->>DB: SELECT invoice FOR UPDATE
    alt not found
        VoidSvc->>DB: ROLLBACK
        VoidSvc-->>API: 404
    else status void
        VoidSvc->>DB: COMMIT (no-op)
        VoidSvc-->>API: 204 replay
    else CloseRecordId set
        VoidSvc->>DB: ROLLBACK
        VoidSvc-->>API: 409 invoice_in_closed_period
    else confirmed
        VoidSvc->>DB: lock payment lines / member / catalog (ordered)
        VoidSvc->>VoidSvc: reverse wallet + loyalty (no inner commit)
        opt restockBuffet true
            VoidSvc->>DB: stock += qty (Stocked only)
        end
        VoidSvc->>Audit: stage invoice.void payload
        VoidSvc->>DB: COMMIT
        VoidSvc-->>API: 204
    end
```

### 2. Restock

- Load `Invoice.CatalogLines` (include or query by `InvoiceId`).
- When `restockBuffet` effective **true**: distinct `CatalogItemId` sorted ascending; `FOR UPDATE` each `catalog_items` row; if current `Kind == Stocked`, `StockQuantity += Quantity`; record before/after in audit.
- Skip missing row or non-Stocked kind; record skip reason in audit (locked edge note).
- When **false**: audit `restockBuffet: false` only.

### 3. Reversal refactor

- Add overload or parameter to `ReverseInvoiceEffectsAsync` (or extract `ReverseInvoiceEffectsCore`) participating in **ambient** transaction — **no** `BeginTransactionAsync` inside void path.
- Non-wallet path: if member required and missing ⇒ throw (rollback), replacing silent return at `:1009-1012`.

### 4. Shift close interaction (**mandatory check #4**)

- Close already runs in transaction and stamps unstamped invoices (`CloseRecordId == null`, `Status != "void"`).
- Void must lock invoice before mutation; if close commits first, re-read shows `CloseRecordId` ⇒ block.
- Tests: race void vs `POST .../shift/close` (or working-day close) ≥50 iterations; assert partition (blocked vs excluded-from-close) and stable close totals.

### 5. C2C vs void (**INV-5**)

- In `ConfirmCardToCardAsync` / `RejectCardToCardAsync`, after loading payment line, verify parent invoice `Status != "void"` (under existing or extended tx/lock).

### 6. API + UI

- `VoidRequest`: add `bool? RestockBuffet`.
- Invoice GET: expose `closeRecordId` and signal for stocked buffet lines (e.g. `hasStockedBuffetLines` or catalog line kinds) for modal UX.
- Panel: checkbox default checked with locked label; disable void when closed; POST body includes `restockBuffet` when unchecked (and optionally when checked for client-default test).

---

## Four mandatory technical checks (traceability)

| # | Requirement | Test IDs | Implementation hooks |
| --- | --- | --- | --- |
| **1** | Concurrency double void; tx + row lock; idempotent | TC-V01, V02, V03, V10, V15 | `FOR UPDATE` invoice; single successful transition |
| **2** | Restock exactly once; default ON API + client | TC-V13, V14, V15, V16 | `restockBuffet` default; modal default; only on first void |
| **3** | Full rollback on restock/audit failure | TC-V04, V08 | Fault-inject audit (test double / wrapper); failed stock path rolls back status |
| **4** | Void vs shift close race; void blocked after close | TC-V05, V07 | `CloseRecordId` guard under lock; race test |

---

## Test matrix (Stage 3)

| ID | Layer | Notes |
| --- | --- | --- |
| TC-V01 | Server integration | `Task.WhenAll` 2+10 voids; count wallet ledger / loyalty / audit |
| TC-V02 | Server integration | No-wallet member; 50× parallel |
| TC-V03 | Server integration | Same `HttpClient` retry or duplicate POST after 204 |
| TC-V04 | Server integration | Substitute throwing audit in factory scope |
| TC-V05 | Server integration | Seed invoice; close shift; void ⇒ 409 |
| TC-V06 | Server integration | Race void vs C2C confirm/reject |
| TC-V07 | Server integration | Race void vs close; ≥50 |
| TC-V08 | Server integration | Missing member + cancellation |
| TC-V09 | Server integration | Operator 403 (existing scenarios) |
| TC-V10 | Server integration | Double + parallel void walk-in |
| TC-V11 | Server integration | Run related wallet/shift suites |
| TC-V12 | jsdom or Playwright | Double confirm on void modal |
| TC-V13–V16 | Server + optional UI | Restock/default/close block |

New fixture file建议: `tests/GameClub.Server.Tests/Ux019aVoidAsyncTests.cs` (name final at implement).

---

## Behavioural mutant table (app / money)

Reachable single-line intents — Stage 3 tests must kill survivors (no source-regex proofs).

| ID | Surface | Mutant intent |
| --- | --- | --- |
| M-V01 | VoidAsync | Omit `FOR UPDATE` on invoice |
| M-V02 | VoidAsync | Check `CloseRecordId` before lock (TOCTOU) |
| M-V03 | VoidAsync | Skip `CloseRecordId` check |
| M-V04 | VoidAsync | Commit wallet reversal in inner tx |
| M-V05 | VoidAsync | Restock on replay when already `void` |
| M-V06 | VoidAsync | Restock twice under parallel voids |
| M-V07 | VoidAsync | Treat omitted `restockBuffet` as `false` |
| M-V08 | VoidAsync | Restock `Unstocked` lines |
| M-V09 | VoidAsync | Audit after commit |
| M-V10 | VoidAsync | Set `void` before reversal (partial state on failure) |
| M-V11 | ReverseInvoiceEffects | Silent return when member missing |
| M-V12 | C2C confirm | Confirm C2C on voided invoice |
| M-V13 | Panel | Omit `restockBuffet: false` when unchecked |
| M-V14 | Panel | Default checkbox unchecked |
| M-V15 | Panel | Allow void when `closeRecordId` set |

---

## Project structure

### Documentation (Stage 1)

```text
specs/060-ux-019a-voidasync/
├── spec.md
├── plan.md
└── tasks.md
```

### Stage 3 allow-list (planned)

```text
src/GameClub.Server/Operator/OperatorBillService.cs
src/GameClub.Server/Operator/OperatorMemberServices.cs   # reversal participation in outer tx
src/GameClub.Server/Controllers/OperatorControllers.cs   # VoidRequest, invoice GET fields
src/GameClub.Server/openapi.json
src/GameClub.Server/wwwroot/operator/app.js
src/GameClub.Server/wwwroot/operator/index.html            # only if checkbox markup required
tests/GameClub.Server.Tests/Ux019aVoidAsyncTests.cs        # NEW (name may adjust)
tests/GameClub.Server.Tests/Scripts/ux019a-void-modal-selftest.mjs   # NEW if jsdom for TC-V12/V13 UI
tests/GameClub.Server.Tests/*JsTests.cs                    # wrapper if jsdom added
specs/060-ux-019a-voidasync/**
```

### Forbidden Stage 3

- EF migrations / new command-id tables (Option B)
- UX-019B migration code
- Invented Persian copy
- Weakening existing void 403 / reason-required checks
- `Skip=` or regex-only assertions on production source

---

## Risks

| Risk | Mitigation |
| --- | --- |
| Deadlock void vs close vs wallet top-up | Fixed lock order; follow close’s advisory lock pattern where needed; TC-V07 stress |
| Nested tx regression in other callers of `ReverseInvoiceEffectsAsync` | Default behaviour for non-void callers unchanged; void uses explicit ambient-tx path |
| OpenAPI drift | Update `openapi.json` + drift test |
| Panel copy | Only locked **متن موقت** strings |

## Complexity tracking

| Item | Why | Simpler rejected |
| --- | --- | --- |
| Refactor reversal instead of only void-local wallet fix | Inner commit today breaks INV-2 | Duplicating reversal in void only doubles logic |
| Invoice GET extensions | Client cannot disable void or show checkbox without close/catalog facts | Server-only UX fails LD-04/LD-05 acceptance |