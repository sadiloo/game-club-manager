# Implementation Plan: UX-019A — `VoidAsync` remediation (`060-ux-019a-voidasync`)

**Branch**: `cursor/batch01-pr-r1-voidasync` | **Date**: 2026-12-28 | **Spec**: [spec.md](./spec.md)

**Input**: Locked UX-019A spec (`9c51052b…`), decisions register, master report; **final UI copy** `batch-01-pr-r1-copy-and-pr-r5-clarifications.md` (**sha256** `f6e4cfac151c9b70571cff5c4fe6b5abfbeede90f394a9d7597a7b3135bac010`). **LD-04**, **LD-05**. **0 open clarify questions**.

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
| UI | `app.js` void flow; minimal `cp-layer.js` checkbox helper; `index.html` §1.الف + checkbox CSS |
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
- Invoice GET: `closeRecordId`, `hasStockedBuffetLines`.
- Void flow fetches fresh invoice for `#invoiceNumber` before `cpForm`; clears §1.الف / disabled state on number change.

### 7. Final Ui/Ux copy (PR-R1 §1 — verbatim strings in `spec.md`)

| Ref | Behaviour |
| --- | --- |
| **(الف)** | `#invoicePanel`: insert hidden-by-default `.cp-warning` between `#voidInvoiceBtn` (`index.html:855`) and `#invoiceDetail` (`:856`). Show when loaded invoice has `closeRecordId`; set `#voidInvoiceBtn.disabled = true`; link via `aria-describedby`. Tokens: existing `.cp-warning`, `--cp-warning-*`, disabled button tokens per Ui/Ux. |
| **(الف-۲)** | In `voidInvoiceBtn.onclick` / `onSubmit`: on API `409` + `invoice_in_closed_period`, re-open or morph active `cp-layer` to inform-only — title «فاکتور باطل نشد», body §1.الف-۲, single confirm «بستن» (use `cpForm` empty fields + `cancelOnly` or existing inform pattern in `cp-layer.js`). No toast duplicate. |
| **(ب)** | `cpForm` fields after reason textarea: optional `{ kind: "checkbox", name: "restockBuffet", label: "اقلام بوفه به انبار برگردد", value: true, helper: "…" }` only if `hasStockedBuffetLines`. POST `{ reason, restockBuffet: true|false }` when shown; omit `restockBuffet` when hidden. |

### 8. `cp-layer.js` checkbox helper (minimal additive)

**Options in Ui/Ux brief:** (1) inject helper from `app.js` after render, or (2) add helper support to `cp-layer.js`.

**Choice: (2) extend `cp-layer.js`** — in `cpForm` field loop, `f.kind === "checkbox"` branch (`~1371-1382`):

- Wrap in `div.cp-field` (optional) for layout only if needed for void-specific CSS in `index.html`.
- Keep `label.cp-check` with checkbox + label text (RTL: 18×18 checkbox, 8px gap, min 44px row — styled in `index.html` under a void-scoped selector e.g. `#invoicePanel .cp-field-void-restock` to avoid changing global `.cp-check`).
- If `f.helper`, append sibling `div.cp-field-helper` with `id` `{fieldId}-help`, **outside** `label`; set `inp2.setAttribute("aria-describedby", helpId)`.

**Justification:** Matches existing input-field helper pattern (`renderInputField`, `~1048-1110`); satisfies WCAG wiring without DOM hacks from `app.js`; ~15–25 lines, no moves/reformat elsewhere — **trivial rebase** for PR-R5.

**Not in PR-R1:** changing `cpForm` sheet handle, bottom nav, or global `.cp-check` rules (PR-R5 scope).

### 9. File overlap / merge order (PR-R5 BottomNav)

| Item | Decision |
| --- | --- |
| **PR-R5 branch** | `cursor/batch01-pr-r5-mobile-bottomnav` — also edits `cp-layer.js`, `app.js`, `index.html` |
| **Merge order** | **PR-R1 merges first** (urgent money fix). **PR-R5 rebases onto `main` after PR-R1 lands.** |
| **PR-R1 discipline** | Small **additive** edits only in shared files; no reformatting, no unrelated moves. |

**Exact PR-R1 touch regions (base `8817b74f`):**

| File | Region | Change |
| --- | --- | --- |
| `cp-layer.js` | `cpForm` → `fields.forEach` → `else if (f.kind === "checkbox")` (`~1371-1382`) | Optional `helper` + `aria-describedby`; optional `wrap` class via `f.wrapClass` only if needed (prefer `index.html` descendant selectors) |
| `app.js` | `#voidInvoiceBtn` handler (`~2460-2487`) | Prefetch invoice; §1.الف state; conditional checkbox field; 409 → §1.الف-۲; explicit `restockBuffet`; invoice number change hook near `#invoiceNumber` / `#loadInvoiceBtn` |
| `app.js` | `refreshVoidInvoiceUi` (new small helper) | Manager-only: toggle disabled void + inline warning from `closeRecordId` |
| `index.html` | `#invoicePanel` (`~851-856`) | e.g. `<div id="voidInvoiceClosedWarning" class="cp-warning hidden" role="status">` + verbatim §1.الف text |
| `index.html` | `<style>` block (panel CSS ~300-400) | Void restock checkbox row + helper (§1.ب appearance); reuse existing tokens only |

---

## Four mandatory technical checks (traceability)

| # | Requirement | Test IDs | Implementation hooks |
| --- | --- | --- | --- |
| **1** | Concurrency double void; tx + row lock; idempotent | TC-V01, V02, V03, V10, V15 | `FOR UPDATE` invoice; single successful transition |
| **2** | Restock exactly once; default ON API + client | TC-V13, V14, V15, V16, UI visibility | Checkbox default checked when shown; explicit `true`/`false`; hidden when !`hasStockedBuffetLines` |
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
| TC-V13–V16 | Server + UI | Restock/default/close block |
| UI-α | jsdom | §1.الف visible + button disabled when `closeRecordId`; absent for Operator |
| UI-β | jsdom | 409 → §1.الف-۲ copy + sole «بستن»; no duplicate error |
| UI-γ | jsdom | Checkbox visible iff `hasStockedBuffetLines`; default checked; absent for time-only invoice |

New fixture: `tests/GameClub.Server.Tests/Ux019aVoidAsyncTests.cs`; jsdom `Scripts/ux019a-void-modal-selftest.mjs`.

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
| M-V16 | Panel | Show checkbox when no Stocked lines |
| M-V17 | Panel | Omit `restockBuffet: false` when unchecked |
| M-V18 | cp-layer | Helper inside `label` (a11y violation) |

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
src/GameClub.Server/wwwroot/operator/cp-layer.js           # checkbox helper only (~1371-1382)
src/GameClub.Server/wwwroot/operator/index.html            # §1.الف markup + scoped CSS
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
| PR-R5 rebase conflict | Minimal `cp-layer` diff; merge order R1 before R5 |
| Panel copy | Only Ui/Ux brief §1 verbatim strings |

## Complexity tracking

| Item | Why | Simpler rejected |
| --- | --- | --- |
| Refactor reversal instead of only void-local wallet fix | Inner commit today breaks INV-2 | Duplicating reversal in void only doubles logic |
| Invoice GET extensions | Client cannot disable void or show checkbox without close/catalog facts | Server-only UX fails LD-04/LD-05 acceptance |