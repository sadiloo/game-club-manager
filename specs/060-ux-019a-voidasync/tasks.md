# Tasks: UX-019A — `VoidAsync` remediation (`060-ux-019a-voidasync`)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md) · `REPORT-r5.md` **sha256** `fe8532b9b5dbc3de14cc300832d1ccbcc6fbd191b89b05db96b46ee3b8eea06e`  
**Branch**: `cursor/batch01-pr-r1-voidasync` · **Plan r6**  
**Status**: Stage 1 — **STOP before implement**.  
**Rule**: TDD RED→GREEN. Server concurrency requests use **active Manager** session (401/403 must not block before locks). **M-V02:** external **shift/advisory** lock + **`DbCommandInterceptor`** pause before void invoice `FOR UPDATE` (not invoice barrier). **Parallel void/C2C:** `InvoiceRowLockBarrier` on invoice row. **No sleeps** — **T041c** uses **`pg_locks`**. **TC-V04:** `SaveChangesInterceptor`. Mutants M-V01..M-V27 (no M-V17).

---

## Phase 0 — Gate (before any product or test edit)

- [ ] T000 Confirm explicit `APPROVED: implement specs/060-ux-019a-voidasync` from صادق
- [ ] T001 [P] Re-read allow-list (`OperatorShiftCloseService`, **`OperatorShiftGate.cs`**, **`OperatorBuffetServices.cs`**, `DomainServices.cs` per FR-009c)
- [ ] T002 [P] Confirm locked + Ui/Ux hashes; stage-2 blockers mapped in this revision
- [ ] T003 [P] Base `8817b74fa4b80faac0e60fec2702bef6c01aef2b` or merge latest `main` before product edits
- [ ] T004 [P] Confirm **no EF migration** (Option A)
- [ ] T005 [P] Merge order: PR-R1 → `main`; PR-R5 + **PR-R2** rebase after PR-R1

**Checkpoint**: Implement unlocked only after T000.

---

## Phase 1 — RED tests first (TC-V + mandatory checks)

> Write tests FIRST. **Manager-authenticated** clients for concurrency. Helpers: `InvoiceRowLockBarrier`, `ShiftCloseLockBarrier`, `VoidInvoiceLockPauseInterceptor`, `SaveChangesInterceptor`.

### Mandatory check #1 — concurrency / double void

- [ ] T010 [P] **TC-V01** — Manager; invoice barrier; 2 then 10 voids wallet (**M-V01**)
- [ ] T011 [P] **TC-V02** — Manager; invoice barrier; parallel voids no-wallet (**M-V21**)
- [ ] T012 **TC-V03** — (a) replay `204` no extra mutation; (b) void `restockBuffet:false` then replay `true` → stock unchanged (**M-V05**)
- [ ] T013 **TC-V10** — barrier parallel + double void walk-in
- [ ] T015 **TC-V15** — barrier; stocked qty 3 stock 10 → final stock 13 (**M-V06**)

### Mandatory check #2 — restock default ON (API + client)

- [ ] T020 **TC-V13** — **stocked** invoice: POST `{ reason }` **and** `{ reason, restockBuffet: null }` → stock +qty; audit `restockBuffet:true` (**M-V07**). Also explicit `true`; multi-line qty (**M-V24**); non-stocked-only invoice omit field
- [ ] T021 **TC-V14** — `{ reason, restockBuffet: false }` → stock unchanged (**M-V19**)
- [ ] T022 [P] **UI-γ** — checkbox only if `hasStockedBuffetLines`; default checked; POST `true`/`false` (**M-V13**, **M-V14**, **M-V16**)

### Mandatory check #3 — full rollback (`SaveChangesInterceptor`)

- [ ] T030 **TC-V04** — interceptor throws on `AuditLogEntry` `Action=="invoice.void"`: fresh `DbContext` → `confirmed`, wallet/loyalty/stock/audit unchanged (**M-V04**, **M-V09**, **M-V10**)
- [ ] T032 **TC-V04b** — interceptor throws on `CatalogItemEntity` stock update during void (**M-V26**)
- [ ] T031 **TC-V08** — SQL-delete `customer_members` for (a) non-wallet and (b) wallet invoices → fail; no recreate (**M-V11**)

### Mandatory check #4 — void vs shift close (R3-1, R3-2)

- [ ] T040 **TC-V05** — stamped invoice → `409` (**M-V03**, **TC-V16**)
- [ ] T041 **TC-V07 / M-V02** — Manager; external shift/advisory lock; close blocked; void paused **before** invoice `FOR UPDATE`; release shift → close 200 → void `409`; `confirmed`, `CloseRecordId`, 0 void audits
- [ ] T041b **TC-V07 variant (shift mode)** — Manager; close with settle ∥ void **pre-existing** invoice same member
- [ ] T041c **TC-V07 variant (working-day, R5-2)** — Manager; `pg_locks` (no sleep). **(a)** Hold M; close holds advisory, waits M; checkout blocks advisory; release M → close `200`, J commits `CloseRecordId==null`, void J `204`. **(b)** Close holds advisory on M; wallet session **and** buffet-only checkout blocked on advisory **without** M; release M → both `200`; no deadlock/`shift_busy` (**M-V27**)
- [ ] T041d Partition void-wins vs close-wins (non-M-V02)

### Additional coverage — C2C (R3-3)

- [ ] T050 **TC-V06 sequential** — void commits then confirm/reject → `409 invoice_voided`, `Pending` (**M-V12**, **M-V25** killer)
- [ ] T050b **TC-V06 barrier** — Manager; invoice barrier; winner = **HTTP completion order** verified against **`AuditLog` timestamps** (`invoice.void` vs C2C confirm/reject); void-first vs C2C-first; invariant: no C2C terminal audit after void audit
- [ ] T051 **TC-V09** — active Operator void → `403` (**M-V23**)
- [ ] T052 **TC-V11** — regression suites
- [ ] T053 **TC-V12** — UI double-submit
- [ ] T054 [P] **UI-α** — §1.الف + disabled void (**M-V15**)
- [ ] T055 [P] **UI-β** — 409 closed-period inform layer
- [ ] T062 **TC-V17** — wallet gift+real (+debt) void exact reversal (**M-V20**)
- [ ] T063 **TC-V18** — sequential shift preview/report after void (**M-V22**)
- [ ] T127a **R3-4** jsdom — void POST in flight: checkbox `disabled` (`setBusy`); existing checkbox forms (`:2012`, `:2929`, `:2998`) still submit

### RED gate

- [ ] T060 Run new tests on base; record RED
- [ ] T061 Ban `Skip=`, sleeps, invoice-barrier for **M-V02**. Concurrency barrier list: **M-V01, M-V06, M-V12, M-V25** only (**M-V22** sequential — not listed)

**Checkpoint**: Tests FAIL for missing BL-1/2/3 implementation.

---

## Phase 2 — Server GREEN (void + close + C2C)

- [ ] T099 **R5-1** `OperatorShiftGate.EnsureOpenShiftForMoneyAsync`: when `!ShiftsEnabled`, advisory lock before any session/sale/member lock; **`ConfirmBuffetOnlyAsync`**: `EnsureOpenShiftForMoneyAsync` before `open_sales` + member locks
- [ ] T100 **R3-1** `CloseCoreAsync`: invoice `ORDER BY "Id" FOR UPDATE` **after shift/advisory, before settle**; **no** post-settle re-lock; stamp all matching non-void
- [ ] T101 `VoidAsync`: single tx; invoice `FOR UPDATE`; guards 404 → void replay `204` → `CloseRecordId` `409`
- [ ] T102 `restockBuffet`: null/omitted ⇒ `true`; honor `false`
- [ ] T103 **BL-3** `ReverseInvoiceEffectsAsync`: ambient tx; `customer_members FOR UPDATE`; throw if null; **`ReloadAsync`** after lock; **no** `EnsureMemberAsync`
- [ ] T104 Remove inner wallet reversal commit on void path
- [ ] T105 Restock: catalog `FOR UPDATE` asc id; Stocked only; audit payload
- [ ] T106 Single commit: void + reversal + restock + audit
- [ ] T107 `VoidRequest` + OpenAPI
- [ ] T108 **BL-2** `ConfirmCardToCardAsync` / `RejectCardToCardAsync`: tx → invoice `FOR UPDATE` → if void `409 invoice_voided` → payment_lines
- [ ] T109 OpenAPI error code `invoice_voided` if new surface
- [ ] T112 **Follow-up** `ListPendingCardToCardAsync`: filter `Invoice.Status != "void"`

**Checkpoint**: T010–T063 server tests GREEN (UI pending Phase 4).

---

## Phase 3 — API surface for panel

- [ ] T120 Invoice GET: `closeRecordId`, `hasStockedBuffetLines`
- [ ] T121 `409 invoice_in_closed_period` → §1.الف-۲ layer

---

## Phase 4 — Operator panel GREEN

- [ ] T125 `index.html`: §1.الف warning; CSS **`.cp-field-void-restock`** (not `#invoicePanel …`)
- [ ] T126 `cp-layer.js` checkbox: `helper`, `wrapClass` only (**R3-4:** do **not** add `inp2` to `ctls`; use `setBusy`)
- [ ] T127 `app.js`: prefetch invoice; `refreshVoidInvoiceUi`; clear on number change
- [ ] T130–T134 Void form, explicit `restockBuffet`, 409 morph, double-submit guard

**Checkpoint**: UI tests GREEN.

---

## Phase 5 — Mutants + full verification

- [ ] T200 Kill **M-V01..M-V27** per `plan.md` mutant table (document mapping in PR); **M-V17 absent**; **M-V27** → **T041c**
- [ ] T201 `scripts/agent/build.sh` Server
- [ ] T202 `scripts/agent/test.sh` filtered runs
- [ ] T203 `scripts/agent/test.sh all` before PR (post-approval)

---

## Phase 6 — HARD STOP

- [ ] T300 No product code until T000
- [ ] T301 Spec-only commits until approval
- [ ] T302 PR after implement phase only
