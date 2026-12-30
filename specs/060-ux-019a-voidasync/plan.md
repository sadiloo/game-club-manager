# Implementation Plan: UX-019A — `VoidAsync` remediation (`060-ux-019a-voidasync`)

**Branch**: `cursor/batch01-pr-r1-voidasync` | **Date**: 2026-12-28 | **Spec**: [spec.md](./spec.md)

**Input**: Locked UX-019A spec (`9c51052b…`), decisions register, master report; **final UI copy** `batch-01-pr-r1-copy-and-pr-r5-clarifications.md` (**sha256** `f6e4cfac151c9b70571cff5c4fe6b5abfbeede90f394a9d7597a7b3135bac010`). **LD-04**, **LD-05**. **0 open clarify questions**.

**Stage 1**: plan **r7** after stage-2 **PLAN NO-GO** (`REPORT-r6.md` `d5e0b8bccc9ec2cd397df45527881bf34d804189a45e90643ed21e4b0901b769`). **STOP before implement.** **NO product code.**

**Base**: `main` `8817b74fa4b80faac0e60fec2702bef6c01aef2b`.

## Summary

On base `8817b74f`, invoice void mutates state without row-level serialization, ignores `CloseRecordId`, never restocks buffet catalog stock, and can split wallet reversal into a nested committed transaction before audit — violating **INV-1..INV-7**.

Stage 3 (after `APPROVED: implement specs/060-ux-019a-voidasync`) will:

1. **RED** behavioural tests for **TC-V01..TC-V16** and the **four mandatory technical checks**.
2. Refactor void into **Option A**: one transaction, invoice `FOR UPDATE`, ordered guards, member/catalog locking, unified reversal without inner commit, optional restock, atomic audit.
3. Extend API/UI for **`restockBuffet` default ON** and **post-close void disable**.
4. Harden C2C confirm/reject (**BL-2**) and shift close invoice locking (**BL-1**) vs void (**INV-4**, **INV-5**, **TC-V07**).
5. Behavioural mutant table **M-V01..M-V28** (no M-V17) with deterministic DB barriers and `SaveChangesInterceptor` for **TC-V04**.

**EF migration**: **none** (Option A; no new tables).

## Technical context

| Item | Value |
| --- | --- |
| Runtime | ASP.NET Core / EF Core / PostgreSQL |
| Hot path | `OperatorInvoiceService.VoidAsync` (`OperatorBillService.cs`); `OperatorMemberBillingService.ReverseInvoiceEffectsAsync`; shift close `StampPeriodInvoicesAsync`; buffet `RemoveLineCoreAsync` stock pattern |
| API | `POST /api/operator/invoices/{number}/void`; invoice GET for panel |
| UI | `app.js` void flow; minimal `cp-layer.js` checkbox helper; `index.html` §1.الف + checkbox CSS |
| Tests | xUnit + `GameClubWebApplicationFactory`; **active Manager** HTTP clients for all server concurrency cases (never blocked by 401/403 before locks); **`InvoiceRowLockBarrier`** on invoice row for parallel voids/C2C; **shift/advisory external lock** + **`DbCommandInterceptor`** pause before void invoice lock for **M-V02**; `SaveChangesInterceptor` for **TC-V04**; **no sleeps** |
| Constraints | DDD — void orchestration in operator services; thin controllers; TDD; no regex mutant killers; locked Persian only |

## Engineering decisions (non-policy, locked for Stage 3)

| Topic | Choice | Rationale |
| --- | --- | --- |
| Option A vs B | **A** — tx + `FOR UPDATE` only | Locked spec: A sufficient for LD-04/LD-05; **no migration** |
| S8 missing member | **Fail** void (rollback) | Stronger than silent skip; matches “never silent” |
| Already void | Early return **204**; no new audit | **INV-6**; **ignore** conflicting `restockBuffet` on replay (Option A tradeoff) |
| Replay `restockBuffet` drift | No second restock | Void `false` then POST `true` → `204`, stock unchanged (**TC-V03** case b) |
| Fault injection | `SaveChangesInterceptor` on `AuditLogEntry` / `CatalogItemEntity` | `AuditService` is sealed; no factory substitute |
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

### 3. Reversal refactor (**BL-3**)

- `ReverseInvoiceEffectsAsync` participates in **ambient** void transaction — **no** inner `BeginTransactionAsync` / commit on wallet branch.
- **Both** branches: `SELECT "CustomerId" FROM customer_members WHERE "CustomerId" = {0} FOR UPDATE`; `FirstOrDefaultAsync`; if `null` ⇒ throw; **`await db.Entry(member).ReloadAsync(ct)`** (or equivalent) before applying reversal — same refresh as `:64`, without `EnsureMemberAsync`.
- Replace non-wallet silent return (`:1009-1012`) and wallet `ReloadMemberForUpdateAsync` (`:973`).

### 4. Shift close interaction (**BL-1 / R3-1 / R4-1**, mandatory check #4)

Inside `CloseCoreAsync` tx (`OperatorShiftCloseService.cs`):

1. **After** shift row `FOR UPDATE` or `pg_advisory_xact_lock(WorkingDayCloseAdvisoryLock)` (`:318` / `:330`), **before** settle loop (`:347-349`):
   - Lock period invoices: same WHERE as `StampPeriodInvoicesAsync` (`:501-508`) → `ORDER BY "Id" FOR UPDATE`.
2. Run `SettleSessionDuringCloseAsync` (inserts invoices in **this** tx; updates `customer_members`).
3. `BuildExpectedAsync` / `StampPeriodInvoicesAsync`: stamp **every** matching non-void row. **Never** stamp void. **Drop** the former step-3 post-settle invoice re-lock (**R4-1**): with checkout serialization (below), no outside invoice can appear after step 1.

**R4-1 / R5-1 — working-day checkout serialization (`ShiftsEnabled == false`):**

- **R4-1 (keep):** Only invoice inserts are `DomainServices.FinalizeFromPendingAsync` (`:351`) and `FinalizeBuffetOnlyAsync` (`:407`); drop close post-settle invoice re-lock once checkout is serialized with close.
- **R5-1 (lock order):** Placing the advisory lock **inside** `Finalize*` is **too late** — session confirm locks `sessions` then M (`OperatorBillService.cs:1149-811`) before `:849`; buffet-only locks `open_sales` then M (`OperatorBuffetServices.cs:887, :535`) before `FinalizeBuffetOnlyAsync` (`:577`). That inverts order vs close (`advisory` → … → M) and deadlocks (close: advisory→M; checkout: sessions/M→advisory).
- **Fix:**
  1. In **`OperatorShiftGate.EnsureOpenShiftForMoneyAsync`**, when `!ShiftsEnabled`, `pg_advisory_xact_lock(WorkingDayCloseAdvisoryLock)` using **shared constant** (**FR-009d**). Call only when ambient tx is open (re-entrant in same tx when close settles via `FinalizeFromPendingAsync`).
  2. **Buffet-only (R6-1):** **Inside** `WithOpenSaleLockAsync` — **after** `BeginTransactionAsync` (`:884`), **before** `open_sales FOR UPDATE NOWAIT` (`:887`) — call `EnsureOpenShiftForMoneyAsync`. `ConfirmBuffetOnlyAsync` must **not** call the gate before `WithOpenSaleLockAsync` (autocommit = immediate unlock).
  3. **FR-009d:** Centralize `WorkingDayCloseAdvisoryLock`; update close (`:330`), gate, and member top-up (`OperatorMemberServices.cs:264` literal `884_2002`).
- **Rule:** `pg_advisory_xact_lock` is **only** taken inside an open transaction (session path, close tx, buffet `WithOpenSaleLockAsync` tx, top-up tx).
- **Global checkout order (working-day):** `advisory` → `sessions` **or** `open_sales` → `customer_members` → `FinalizeFromPendingAsync` / `FinalizeBuffetOnlyAsync` insert.
- Shift mode: unchanged (open `shifts` `FOR UPDATE` in `EnsureOpenShiftForMoneyAsync`).

**`VoidAsync`:** invoice `FOR UPDATE` first; re-read `CloseRecordId` under lock.

**TC-V07 / M-V02 killer (R3-2)** — **no invoice-row barrier**:

| Step | Action |
| --- | --- |
| a | External conn: `FOR UPDATE` on **open `shifts` row** or hold **working-day advisory** lock |
| b | Start close; wait until blocked on shift/advisory (`pg_locks` / `pg_stat_activity`) |
| c | Start void; `DbCommandInterceptor` **pauses** immediately before void's `invoices … FOR UPDATE` SQL |
| d | Release shift lock; wait for close **200** and commit |
| e | Resume void → correct code: `409 invoice_in_closed_period`; mutant early-read: would mutate |

Assert: `409`, `Status==confirmed`, `CloseRecordId==closeId`, 0 `invoice.void` audits; wallet/stock unchanged.

**TC-V07 variant T041b (shift mode):** close with settle ∥ void on **pre-existing** invoice same member. Assert: no deadlock; all period invoices stamped; voided invoice never stamped.

**TC-V07 variant T041c (working-day, R5-2):** `ShiftsEnabled == false`; **active Manager** HTTP clients; **no sleeps** — synchronize with **`pg_locks`** / `pg_stat_activity`. Kills **M-V27** (omitted advisory or advisory after `customer_members`).

**(a) Omitted advisory lock (reproduces mid-close invoice race; behavioural stand-in for M-V27):**

| Step | Action |
| --- | --- |
| 1 | External conn: `FOR UPDATE` on `customer_members` M |
| 2 | Start working-day close settling M's session |
| 3 | Assert via `pg_locks`: close holds `WorkingDayCloseAdvisoryLock` and **waits** on M |
| 4 | Start checkout for M (session or buffet-only creating J); assert via `pg_locks`: checkout **blocked on advisory**, has **not** committed J |
| 5 | Release M |
| 6 | Close → `200`. Checkout then commits J with `CloseRecordId == null`. Void J → `204`. Assert: no `40P01`; not `409 shift_busy` / `session_busy` / `sale_busy` from deadlock; voided invoice never stamped |

**(b) Lock-order / in-tx advisory killers (M-V27 session path, M-V28 buffet-only):**

| Step | Action |
| --- | --- |
| 1 | Same: external `FOR UPDATE` on M; close started; close holds advisory, blocked on M (`pg_locks`) |
| 2a | **Session** wallet checkout for M — assert `pg_locks`: waiting on **advisory**, does **not** hold M or `sessions` row yet beyond wait state |
| 2b | **Buffet-only** wallet checkout for M (separate run) — assert `pg_locks`: waiting on **same** advisory lock; does **not** hold `open_sales` or M (if gate were autocommit, checkout would hold `open_sales`/M and wait on M instead) |
| 3 | Release M |
| 4 | Close and checkout both → `200`; no `40P01`; not spurious `shift_busy` / `session_busy` / `sale_busy` |

### 5. C2C vs void (**BL-2 / R3-3**, **INV-5**)

- `ConfirmCardToCardAsync` / `RejectCardToCardAsync`:
  1. Resolve `paymentLine` → `InvoiceId`.
  2. `BeginTransactionAsync`.
  3. **`SELECT … FROM invoices WHERE … FOR UPDATE`** (parent row).
  4. If `invoice.Status == "void"` → `409 invoice_voided` (rollback).
  5. Atomic `ExecuteUpdateAsync` on `payment_lines` only **after** invoice `FOR UPDATE` (never `ExecuteUpdate` before parent lock; never load/save line without atomic pending check).
- **TC-V06 (sequential killer):** void commits → confirm/reject → `409 invoice_voided`, line stays `Pending`, 0 terminal C2C side rows/audits.
- **TC-V06 (barrier):** external invoice `FOR UPDATE`; queue void + C2C; record **winner** by **HTTP response completion order**, cross-checked with **committed `AuditLog` timestamps** (`invoice.void` vs `payment.card_to_card_*`) so ties cannot make asserts ambiguous:
  - Void finished first: C2C `409`, `Pending`.
  - C2C finished first: C2C success, void `204`.
  - **Invariant:** no confirm/reject audit timestamp **after** `invoice.void` audit; no deadlock.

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
- Apply `f.wrapClass: "cp-field-void-restock"` on void checkbox field; style **`.cp-field-void-restock`** in `index.html` (cpForm renders under `body.cp-layer`, **not** inside `#invoicePanel`).
- If `f.helper`, append sibling `div.cp-field-helper` with `id` `{fieldId}-help`, **outside** `label`; set `inp2.setAttribute("aria-describedby", helpId)`.
- **Do not** push checkbox `inp2` into `ctls` — breaks `validateFieldControls` (`:1168-1183`) for void and existing checkbox forms (`app.js:2012`, `:2929`, `:2998`). Submit-disable uses existing **`setBusy`** / `runWithBusy` (`:613-631`, `:653`).

**Justification:** Matches existing input-field helper pattern (`renderInputField`, `~1048-1110`); satisfies WCAG wiring without DOM hacks from `app.js`; ~15–25 lines, no moves/reformat elsewhere — **trivial rebase** for PR-R5.

**Not in PR-R1:** changing `cpForm` sheet handle, bottom nav, or global `.cp-check` rules (PR-R5 scope).

### 9. File overlap / merge order (PR-R5 BottomNav, PR-R2 UX-021)

| Item | Decision |
| --- | --- |
| **PR-R5 branch** | `cursor/batch01-pr-r5-mobile-bottomnav` — also edits `cp-layer.js`, `app.js`, `index.html` |
| **PR-R2 branch** | `UX-021` — also edits **`OperatorShiftCloseService.cs`** |
| **Merge order** | **PR-R1 merges first** (urgent money fix). **PR-R5** and **PR-R2** each **rebase onto `main` after PR-R1 lands.** |
| **PR-R2 constraint** | `UX-021` must **preserve** **FR-009c** serialization (`EnsureOpenShiftForMoneyAsync` advisory + buffet ordering) when rebasing `OperatorShiftCloseService` / `OperatorShiftGate` / `OperatorBuffetServices` |
| **PR-R1 discipline** | Small **additive** edits only in shared files; no reformatting, no unrelated moves. |

**Exact PR-R1 touch regions (base `8817b74f`):**

| File | Region | Change |
| --- | --- | --- |
| `cp-layer.js` | `cpForm` checkbox branch (`~1371-1382`) | Optional `helper` + `aria-describedby`; `f.wrapClass` only (**no** `ctls` entry) |
| `OperatorShiftCloseService.cs` | `CloseCoreAsync` `:330`→`:347` | Invoice lock **before settle** only; stamp all matching non-void (**R3-1**, **R4-1** no re-lock) |
| `OperatorShiftGate.cs` | `EnsureOpenShiftForMoneyAsync` `:82-85` | When `!ShiftsEnabled`: `pg_advisory_xact_lock(WorkingDayCloseAdvisoryLock)` (**R5-1**) |
| `WithOpenSaleLockAsync` / `OperatorBuffetServices.cs` | `:884-887` | After `BeginTransactionAsync`, `EnsureOpenShiftForMoneyAsync` **before** `open_sales FOR UPDATE` (**R6-1**) |
| Shared advisory constant (**FR-009d**) | new or `OperatorShiftGate` | `WorkingDayCloseAdvisoryLock` for gate, close, top-up |
| `OperatorMemberServices.cs` | top-up `:242-264` | Replace literal `884_2002` with shared constant |
| `OperatorBillService.cs` | `ConfirmCardToCardAsync`, `RejectCardToCardAsync`, `VoidAsync`, `ListPendingCardToCardAsync` | Invoice lock first (**BL-2**); pending list excludes voided parents (**follow-up**) |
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
| **3** | Full rollback on restock/audit failure | TC-V04, V08, M-V26 | `SaveChangesInterceptor` on audit save + catalog save; fresh `DbContext` asserts |
| **4** | Void vs shift close race; void blocked after close | TC-V05, V07 | `CloseRecordId` guard under lock; race test |

---

## Test matrix (Stage 3)

| ID | Layer | Barrier / setup | Key assertions |
| --- | --- | --- | --- |
| TC-V01 | Server | External `FOR UPDATE` on invoice; 2 then 10 concurrent voids | 1 `InvoiceVoidReversal`, 1 `invoice_void`, 1 `invoice.void`; exact wallet pockets |
| TC-V02 | Server | Same barrier; no-wallet play invoice | 1 loyalty row; `LifetimePlayMinutes` −Δ once (**M-V21**) |
| TC-V03 | Server | (a) Replay after success omitted/`true` (b) void `false` then replay `true` | `204`; no extra rows; (b) stock unchanged |
| TC-V04 | Server | `SaveChangesInterceptor` → audit and/or catalog path | Fresh ctx: `Status==confirmed`, 0 reversal, stock/wallet unchanged |
| TC-V05 | Server | Pre-stamped `CloseRecordId` | `409 invoice_in_closed_period`; no mutation |
| TC-V06 | Server | Sequential void→C2C; barrier with winner asserts | See §5 R3-3; Manager session |
| TC-V07 | Server | Shift-lock + void interceptor pause (M-V02); settle∥void variant; partitions | `409` TOCTOU; all period invoices stamped; Manager session |
| TC-V08 | Server | SQL-delete `customer_members` (wallet + non-wallet cases) | Error; `confirmed`; row not re-created |
| TC-V09 | Server | Active Operator POST void | `403`; `confirmed`; 0 audits |
| TC-V10 | Server | Double void + barrier parallel | 1 audit; replays `204` |
| TC-V11 | Server | Regression suites | No oracle drift |
| TC-V12 | jsdom | Double «باطل کن» | ≤1 void POST |
| TC-V13 | Server | Stocked: `{reason}`, `{reason,null}`, `{reason,true}`; multi-qty lines | `StockQuantity == before+qty`; audit `restockBuffet:true` |
| TC-V14 | Server | `{reason, restockBuffet:false}` | Stock unchanged; audit `false` |
| TC-V15 | Server | Barrier; parallel void + restock | `StockQuantity == before+qty` once (not 2×) |
| TC-V16 | Server | Closed + default restock | Stock unchanged |
| TC-V17 | Server | Wallet gift+real (+ debt) invoice void | Exact ledger + member pockets (**M-V20**) |
| TC-V18 | Server | Mixed cash/card/wallet + discount/rounding; preview/report | Totals drop by payment split (**M-V22**) |
| UI-α | jsdom | `closeRecordId` | §1.الف + `disabled` + `aria-describedby` |
| UI-β | jsdom | Mock 409 closed period | §1.الف-۲ + sole «بستن» |
| UI-γ | jsdom | `hasStockedBuffetLines` | Checkbox visibility + default + POST body |

Fixtures: `Ux019aVoidAsyncTests.cs`; helpers `InvoiceRowLockBarrier`, `ShiftCloseLockBarrier`, `VoidInvoiceLockPauseInterceptor`, `SaveChangesInterceptor`; `Scripts/ux019a-void-modal-selftest.mjs`.

### Lock-order summary (required after R3-1)

| Path | Order |
| --- | --- |
| Void | `invoices` → `payment_lines` → `customer_members` → `catalog_items` (asc) |
| Close | `shift/advisory` → `invoices` (asc) → settle → `customer_members` → stamp all matching non-void |
| Checkout (working-day) | **`advisory`** (`EnsureOpenShiftForMoneyAsync`) → **`sessions` or `open_sales`** → **`customer_members`** → `FinalizeFromPendingAsync` / `FinalizeBuffetOnlyAsync` insert |
| C2C | `invoices` → `payment_lines` |

---

## Behavioural mutant table (locked — killer mapping)

Stage 3 **T200** must kill every row. No source-regex proofs. **`M-V17` removed** (duplicate of `M-V13`).

| ID | Surface | Mutant intent | Killer test | Deterministic barrier / setup | Exact observable assertion |
| --- | --- | --- | --- | --- | --- |
| M-V01 | VoidAsync | Omit `FOR UPDATE` on invoice | TC-V01, TC-V02 | External conn holds `FOR UPDATE` until N void tasks block | Exactly 1 reversal row; 1 audit; wallet/loyalty counts |
| M-V02 | VoidAsync | Check `CloseRecordId` before lock (TOCTOU) | TC-V07 | External **shift/advisory** lock blocks close; void **paused before** invoice `FOR UPDATE` (interceptor); release shift → close 200 → resume void | `409 invoice_in_closed_period`; `Status==confirmed`; `CloseRecordId==closeId`; 0 void audits |
| M-V03 | VoidAsync | Skip `CloseRecordId` check | TC-V05, `sr_scenario_08_manager_void_after_close_is_blocked_keeps_entered_actual` | Pre-stamped invoice; or real shift close then void | `409 invoice_in_closed_period`; `confirmed`; income unchanged; no void audit |
| M-V04 | VoidAsync | Commit wallet reversal in inner tx | TC-V04 | Interceptor on audit save after reversal staged | Fresh ctx: `confirmed`; 0 `InvoiceVoidReversal` |
| M-V05 | VoidAsync | Restock on replay / ignore replay policy | TC-V03 | Void `restockBuffet:false` then replay `true` | `204`; `StockQuantity==before`; still 1 audit |
| M-V06 | VoidAsync | Restock twice under parallel voids | TC-V15 | Barrier + 2+ voids; qty 3 stock 10 | `StockQuantity==13` (not 16); 1 audit |
| M-V07 | VoidAsync | Treat omitted/null `restockBuffet` as `false` | TC-V13 | Stocked invoice POST `{reason}` and `{reason, restockBuffet:null}` | `StockQuantity==before+qty`; audit `restockBuffet:true` |
| M-V08 | VoidAsync | Restock `Unstocked` catalog lines | TC-V13 | Invoice with only `Unstocked` buffet line | Stock unchanged; audit records skip/no stocked deltas |
| M-V09 | VoidAsync | Persist audit after commit (non-atomic) | TC-V04 | Interceptor on `AuditLogEntry` `invoice.void` | Rollback: `confirmed`; 0 audit rows |
| M-V10 | VoidAsync | **Commit `Status=void` before reversal/restock** (split tx) | TC-V04, TC-V08 | Interceptor or forced failure mid-flow | Fresh ctx: `Status==confirmed`; `VoidReason==null` |
| M-V11 | ReverseInvoiceEffects | Silent skip / recreate member | TC-V08 | SQL delete member (wallet + non-wallet) | Non-success; `confirmed`; member not inserted |
| M-V12 | C2C confirm | Confirm on voided invoice | TC-V06 | **Sequential:** void then confirm `409`, `Pending`. **Barrier:** if void won → `409`/`Pending`; if confirm won → success then void `204`; never confirm audit after void audit |
| M-V13 | Panel | Omit `restockBuffet:false` when unchecked | T022 / UI-γ | jsdom submit unchecked | POST body contains `restockBuffet:false` |
| M-V14 | Panel | Default checkbox unchecked | UI-γ | Open void form stocked invoice | `checked===true` |
| M-V15 | Panel | Allow void when `closeRecordId` | UI-α, TC-V05 | Load closed invoice | `voidInvoiceBtn.disabled`; form not opened |
| M-V16 | Panel | Show checkbox without Stocked lines | UI-γ | Time-only invoice | No checkbox field in DOM |
| M-V18 | cp-layer | Helper inside `label` | UI-γ / a11y test | Render void form | Helper sibling of `label`; `aria-describedby` on input |
| M-V19 | VoidAsync | Ignore `restockBuffet:false` (always restock) | TC-V14 | POST `false` on stocked | `StockQuantity==before`; audit `false` |
| M-V20 | ReverseInvoiceEffects | Mis-sign wallet gift/real reversal | TC-V17 | Gift+real (+debt) wallet invoice | Member pockets + ledger deltas exact |
| M-V21 | ReverseInvoiceEffects | Skip/mis-sign loyalty minutes | TC-V02 | Billed minutes > 0 | `LifetimePlayMinutes` + ledger sum match **INV-3** |
| M-V22 | Shift close / reports | Voided invoice still in preview/income | TC-V18 | Mixed payment; preview before/after void | Expected totals − payment splits |
| M-V23 | VoidAsync | Operator may void | TC-V09 | Operator session POST void | `403`; unchanged invoice |
| M-V24 | VoidAsync | Wrong restock qty / merge lines | TC-V13 | Qty 3 item A + qty 2 item B | Per-item `before+line.Quantity` in DB + audit |
| M-V25 | RejectCardToCardAsync | Reject on voided invoice | TC-V06 | Same pattern as M-V12 for reject / `RejectedCardToCard` rows |
| M-V26 | VoidAsync | Restock failure does not roll back | TC-V04 | Interceptor on `CatalogItemEntity` update | Fresh ctx: wallet/loyalty/`confirmed`/stock unchanged |
| M-V27 | `OperatorShiftGate.EnsureOpenShiftForMoneyAsync` / working-day confirm | Omit `pg_advisory_xact_lock(WorkingDayCloseAdvisoryLock)` **or** acquire advisory **after** `customer_members` lock when `!ShiftsEnabled` | **T041c** (a)(b) session | External M lock + close; `pg_locks` on advisory vs M vs checkout | Checkout blocks on advisory without M; no `40P01`; (a) post-release void path |
| M-V28 | Buffet-only gate placement | Call `EnsureOpenShiftForMoneyAsync` **outside** `WithOpenSaleLockAsync` tx (autocommit) | **T041c** (b) buffet-only | Close holds advisory on M; buffet checkout in flight | `pg_locks`: buffet waits on advisory; no `open_sales`/M held; else mutant exposes inversion |
| M-V29 | C2C confirm/reject | Under invoice lock, load/save `payment_lines` instead of conditional `ExecuteUpdateAsync` | `R21CardToCardRaceTests` | Two concurrent confirm/reject on same pending line | Exactly one `204` (or reject success) and one `409 not_pending`; reject path `auditDelta==1` |
| M-V30 | Panel LD-04 inline | Static `#voidInvoiceClosedWarning` with class `.cp-warning` in `index.html` while hidden | `S51_04_CpLayerJsTests` | jsdom F4 transfer sheet (no game): `.cp-warning` must be absent | Selftest `M-F4-WARNING absent` passes |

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
src/GameClub.Server/Operator/OperatorBillService.cs        # VoidAsync, C2C, pending list filter
src/GameClub.Server/Operator/OperatorMemberServices.cs     # S8 reversal; FR-009d top-up shared advisory key (not 884_2002)
src/GameClub.Server/Operator/OperatorShiftCloseService.cs  # invoice lock before settle; stamp all non-void
src/GameClub.Server/Operator/WorkingDayAdvisoryLocks.cs   # FR-009d shared WorkingDayCloseAdvisoryLock (if new file)
src/GameClub.Server/Operator/OperatorShiftGate.cs         # FR-009c advisory in EnsureOpenShiftForMoneyAsync (ambient tx only)
src/GameClub.Server/Operator/OperatorBuffetServices.cs    # FR-009c R6-1: gate inside WithOpenSaleLockAsync before open_sales
src/GameClub.Server/Services/DomainServices.cs            # FinalizeFromPendingAsync :351; FinalizeBuffetOnlyAsync :407
src/GameClub.Server/Controllers/OperatorControllers.cs   # VoidRequest, invoice GET fields
src/GameClub.Server/openapi.json
src/GameClub.Server/wwwroot/operator/app.js
src/GameClub.Server/wwwroot/operator/cp-layer.js           # checkbox helper only (~1371-1382)
src/GameClub.Server/wwwroot/operator/index.html            # §1.الف markup + scoped CSS
tests/GameClub.Server.Tests/Ux019aVoidAsyncTests.cs        # NEW
tests/GameClub.Server.Tests/Ux019aVoidAsyncSupport/*.cs    # barrier + SaveChangesInterceptor (names may adjust)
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
| PR-R2 on same service file | PR-R1 merges first; PR-R2 rebases after (**§9**) |

## Non-blocking follow-ups (in this PR, low cost)

1. **CSS:** `.cp-field-void-restock` via `f.wrapClass`, not `#invoicePanel …` (**§8**).
2. **Submit disable:** `setBusy` only — jsdom: void checkbox `disabled` in-flight; transfer/settings checkbox forms still submit (**T127a**).
3. **`ListPendingCardToCardAsync`:** exclude voided parent invoices (**T112**).
4. **Member reload:** `ReloadAsync` after `FOR UPDATE` (**§3**, FR-007).

## Complexity tracking

| Item | Why | Simpler rejected |
| --- | --- | --- |
| Refactor reversal instead of only void-local wallet fix | Inner commit today breaks INV-2 | Duplicating reversal in void only doubles logic |
| Invoice GET extensions | Client cannot disable void or show checkbox without close/catalog facts | Server-only UX fails LD-04/LD-05 acceptance |
