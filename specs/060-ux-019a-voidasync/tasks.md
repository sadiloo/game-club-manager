# Tasks: UX-019A — `VoidAsync` remediation (`060-ux-019a-voidasync`)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md) · Stage-2 review: `REPORT.md` **sha256** `d47698d065b14d05545a1ad498e77f5637c8f4a440d3c8836089ff9ea815ad17`  
**Branch**: `cursor/batch01-pr-r1-voidasync`  
**Status**: Stage 1 (plan r3) — **STOP before implement**.  
**Rule**: TDD RED→GREEN. DDD in operator services. **BL-1..BL-6** addressed in plan. Mutants **M-V01..M-V26** (no M-V17). Concurrency: **deterministic DB `FOR UPDATE` barrier** on a **second `NpgsqlConnection`** — **no sleeps**, **no `RaceAsync`-only** overlap. **TC-V04:** `SaveChangesInterceptor`. **Zero EF migrations.** Ui/Ux copy **f6e4cfac…** verbatim.

---

## Phase 0 — Gate (before any product or test edit)

- [ ] T000 Confirm explicit `APPROVED: implement specs/060-ux-019a-voidasync` from صادق
- [ ] T001 [P] Re-read Stage 3 allow-list (`OperatorShiftCloseService` included) / forbidden list
- [ ] T002 [P] Confirm locked + Ui/Ux hashes; stage-2 blockers mapped in this revision
- [ ] T003 [P] Base `8817b74fa4b80faac0e60fec2702bef6c01aef2b` or merge latest `main` before product edits
- [ ] T004 [P] Confirm **no EF migration** (Option A)
- [ ] T005 [P] Merge order: PR-R1 → `main`; PR-R5 + **PR-R2** rebase after PR-R1

**Checkpoint**: Implement unlocked only after T000.

---

## Phase 1 — RED tests first (TC-V + mandatory checks)

> Write tests FIRST. Concurrency cases **must** use `InvoiceRowLockBarrier` (or equivalent): external connection `SELECT … FROM invoices WHERE "Number"=@n FOR UPDATE`, signal when app requests are blocked, then release.

### Mandatory check #1 — concurrency / double void

- [ ] T010 [P] **TC-V01** — barrier; 2 then 10 voids (wallet): exact counts reversal/loyalty/audit/wallet (**M-V01**)
- [ ] T011 [P] **TC-V02** — barrier; parallel voids no-wallet: single loyalty delta (**M-V21**)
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

### Mandatory check #4 — void vs shift close

- [ ] T040 **TC-V05** — stamped invoice → `409 invoice_in_closed_period` (**M-V03**, **TC-V16**)
- [ ] T041 **TC-V07** — deterministic TOCTOU close stamp vs void (**M-V02**) + partition void-wins vs close-wins

### Additional coverage

- [ ] T050 **TC-V06** — void→confirm/reject `409 invoice_voided`; barrier void∥confirm/reject (**M-V12**, **M-V25**)
- [ ] T051 **TC-V09** — active Operator void → `403` (**M-V23**)
- [ ] T052 **TC-V11** — regression suites
- [ ] T053 **TC-V12** — UI double-submit
- [ ] T054 [P] **UI-α** — §1.الف + disabled void (**M-V15**)
- [ ] T055 [P] **UI-β** — 409 closed-period inform layer
- [ ] T062 **TC-V17** — wallet gift+real (+debt) void exact reversal (**M-V20**)
- [ ] T063 **TC-V18** — shift preview/report totals after void mixed payment (**M-V22**)

### RED gate

- [ ] T060 Run new tests on base; record RED
- [ ] T061 Ban `Skip=`, **sleep-based** sync, and **barrier-free** `RaceAsync`-only concurrency for M-V01/02/06/12/22/25

**Checkpoint**: Tests FAIL for missing BL-1/2/3 implementation.

---

## Phase 2 — Server GREEN (void + close + C2C)

- [ ] T100 **BL-1** `OperatorShiftCloseService.CloseAsync`: before `BuildExpectedAsync`, `ORDER BY "Id" FOR UPDATE` on unstamped non-void period invoices; `StampPeriodInvoicesAsync` stamps only those rows
- [ ] T101 `VoidAsync`: single tx; invoice `FOR UPDATE`; guards 404 → void replay `204` → `CloseRecordId` `409`
- [ ] T102 `restockBuffet`: null/omitted ⇒ `true`; honor `false`
- [ ] T103 **BL-3** `ReverseInvoiceEffectsAsync`: ambient tx; both branches `customer_members FOR UPDATE`; throw if null; **no** `EnsureMemberAsync`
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
- [ ] T126 `cp-layer.js` checkbox: `helper`, `wrapClass`, **`inp2` in `ctls`** for submit-disable
- [ ] T127 `app.js`: prefetch invoice; `refreshVoidInvoiceUi`; clear on number change
- [ ] T130–T134 Void form, explicit `restockBuffet`, 409 morph, double-submit guard

**Checkpoint**: UI tests GREEN.

---

## Phase 5 — Mutants + full verification

- [ ] T200 Kill **M-V01..M-V26** per `plan.md` mutant table (document mapping in PR); **M-V17 absent**
- [ ] T201 `scripts/agent/build.sh` Server
- [ ] T202 `scripts/agent/test.sh` filtered runs
- [ ] T203 `scripts/agent/test.sh all` before PR (post-approval)

---

## Phase 6 — HARD STOP

- [ ] T300 No product code until T000
- [ ] T301 Spec-only commits until approval
- [ ] T302 PR after implement phase only
