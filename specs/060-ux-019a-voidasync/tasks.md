# Tasks: UX-019A — `VoidAsync` remediation (`060-ux-019a-voidasync`)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/batch01-pr-r1-voidasync`  
**Status**: Stage 1 — tasks written; **STOP before implement**.  
**Rule**: TDD RED→GREEN. DDD in operator services. **LD-04**, **LD-05**. Ui/Ux copy **sha256** `f6e4cfac151c9b70571cff5c4fe6b5abfbeede90f394a9d7597a7b3135bac010`. **Four mandatory technical checks** below. Mutants **M-V01..M-V18**. **Zero EF migrations.** Persian verbatim from Ui/Ux §1 only.

---

## Phase 0 — Gate (before any product or test edit)

- [ ] T000 Confirm explicit `APPROVED: implement specs/060-ux-019a-voidasync` from صادق
- [ ] T001 [P] Re-read Stage 3 allow-list / forbidden list in `plan.md`
- [ ] T002 [P] Confirm **0 open clarify questions**; locked + Ui/Ux copy hashes unchanged (`9c51052b…`, `f6e4cfac…`)
- [ ] T005 [P] Read `plan.md` § PR-R5 merge order — PR-R1 lands before PR-R5; keep `cp-layer.js` diff minimal
- [ ] T003 [P] Base `8817b74fa4b80faac0e60fec2702bef6c01aef2b` or merge latest `main` before product edits
- [ ] T004 [P] Confirm **no EF migration** for this PR (Option A)

**Checkpoint**: Implement unlocked only after T000.

---

## Phase 1 — RED tests first (TC-V + mandatory checks)

> Write tests FIRST on base `8817b74f`; they MUST FAIL until Phase 2–3 GREEN.

### Mandatory check #1 — concurrency / double void (tx + row lock; idempotent)

- [ ] T010 [P] **TC-V01** — 2 parallel voids then 10 parallel voids, wallet invoice: exactly 1 `InvoiceVoidReversal`, 1 loyalty `invoice_void`, 1 `invoice.void` audit
- [ ] T011 [P] **TC-V02** — parallel voids without wallet, ≥50 runs: single loyalty delta
- [ ] T012 **TC-V03** — duplicate POST after success: no extra mutation; same 204 semantics
- [ ] T013 **TC-V10** — walk-in void twice then parallel: first mutates once; replays non-mutating
- [ ] T015 **TC-V15** — parallel voids with buffet stocked lines + default restock: stock +Δ once

### Mandatory check #2 — buffet restock exactly once; default ON (API + client)

- [ ] T020 **TC-V13** — stocked invoice: POST `{ reason, restockBuffet: true }` → stock +qty; audit restock. Separate case: invoice **without** Stocked lines, omit `restockBuffet` → server default still restocks only Stocked (none) — stock unchanged
- [ ] T021 **TC-V14** — POST `{ reason, restockBuffet: false }` with Stocked lines: stock unchanged; audit `restockBuffet: false`
- [ ] T022 [P] jsdom **UI-γ** — checkbox rendered only when `hasStockedBuffetLines`; default `checked`; POST `true` when checked, `false` when unchecked; field absent when no Stocked lines

### Mandatory check #3 — full rollback (audit atomicity / restock failure)

- [ ] T030 **TC-V04** — fault-inject `AuditService` on void wallet path: assert invoice `confirmed`, wallet unchanged, no partial audit persisted
- [ ] T031 **TC-V08** — missing `customer_members` when reversal required: void fails; invoice stays `confirmed`; no silent skip

### Mandatory check #4 — void vs shift close race

- [ ] T040 **TC-V05** — invoice stamped with `CloseRecordId`: void ⇒ `409` `invoice_in_closed_period`; stock/wallet/audit unchanged (**TC-V16** stock unchanged on block)
- [ ] T041 **TC-V07** — race void vs shift close ≥50 runs: partition (void wins → excluded from stamp **or** close wins → void blocked); close record consistent; no deadlock hang

### Additional locked coverage

- [ ] T050 **TC-V06** — void ∥ C2C confirm and ∥ reject ≥50 each: no terminal C2C state on voided invoice
- [ ] T051 **TC-V09** — Operator POST void ⇒ 403 (extend or keep `s3_scenario_14`)
- [ ] T052 **TC-V11** — run targeted financial suites (`WalletLoyaltyFixRound5*`, shift void reports) — no regression
- [ ] T053 **TC-V12** — UI double-click «باطل کن»: at most one void POST (jsdom/Playwright)
- [ ] T054 [P] jsdom **UI-α** — §1.الف inline text verbatim; `#voidInvoiceBtn` disabled + `aria-describedby`; hidden for Operator
- [ ] T055 [P] jsdom **UI-β** — mock 409 `invoice_in_closed_period`: title «فاکتور باطل نشد», body §1.الف-۲, sole «بستن»; no duplicate `showError` toast

### RED gate

- [ ] T060 Run new tests on base / pre-green commit; record RED
- [ ] T061 No `Skip=`, no sleep-based flakes; use barriers/`RaceAsync` patterns from existing tests

**Checkpoint**: New tests exist and FAIL for the right reasons.

---

## Phase 2 — Server GREEN (void core)

- [ ] T100 Wrap `VoidAsync` in single `BeginTransactionAsync`; `SELECT … FROM invoices … FOR UPDATE` by invoice key
- [ ] T101 Ordered guards: 404 → already `void` (204, no mutation) → `CloseRecordId != null` ⇒ `409 invoice_in_closed_period`
- [ ] T102 Parse `restockBuffet`: null/omitted ⇒ `true`; honor `false`
- [ ] T103 Refactor `ReverseInvoiceEffectsAsync` for ambient transaction (void path); remove inner commit on wallet branch
- [ ] T104 Fail when member row missing and reversal required (replace silent return)
- [ ] T105 Implement restock: lock catalog items ascending id; `Stocked` only; audit before/after + skips
- [ ] T106 Stage `invoice.void` audit in same transaction; commit once
- [ ] T107 Extend `VoidRequest` + controller; default binding treats omitted as true
- [ ] T108 Update `openapi.json` + `OpenApiOperatorRoutesDriftTests` if needed
- [ ] T109 C2C confirm/reject: reject when parent invoice `void` (locks/checks)

**Checkpoint**: T010–T041 server tests GREEN except UI (T053/T022 if split).

---

## Phase 3 — API surface for panel

- [ ] T120 Invoice GET (or detail DTO): expose `closeRecordId` and stocked-buffet hint for void modal
- [ ] T121 Wire API errors: `409 invoice_in_closed_period` → §1.الف-۲ layer (not generic toast)

---

## Phase 4 — Operator panel GREEN

- [ ] T125 `index.html`: `#voidInvoiceClosedWarning` (`.cp-warning`) between `#voidInvoiceBtn` and `#invoiceDetail` with verbatim §1.الف; scoped checkbox/helper CSS (§1.ب tokens)
- [ ] T126 `cp-layer.js` (~1371-1382): optional `helper` on `kind: "checkbox"`; sibling `.cp-field-helper` + `aria-describedby` (not inside `label`)
- [ ] T127 `app.js`: prefetch invoice for void; `refreshVoidInvoiceUi` — disabled void + §1.الف when `closeRecordId`; clear on `#invoiceNumber` change
- [ ] T130 Void `cpForm`: reason → checkbox «اقلام بوفه به انبار برگردد» + helper §1.ب only if `hasStockedBuffetLines`; default checked each open
- [ ] T131 Do not open void form when `closeRecordId` (pre-check after fetch)
- [ ] T132 POST: explicit `restockBuffet: true|false` when checkbox shown; omit when hidden
- [ ] T133 On 409 during submit: inform-only layer §1.الف-۲; then show §1.الف inline
- [ ] T134 Disable checkbox during submit; focus «انصراف» on open; double-submit guard on «باطل کن»

**Checkpoint**: TC-V12, UI-α/β/γ, T022 GREEN.

---

## Phase 5 — Mutants + full verification

- [ ] T200 Kill **M-V01..M-V18** with behavioural tests (document mapping in PR)
- [ ] T201 `scripts/agent/build.sh` Server project
- [ ] T202 `scripts/agent/test.sh` new filter + related financial filters
- [ ] T203 `scripts/agent/test.sh all` once before PR (after PLAN GO + implement approval)

---

## Phase 6 — HARD STOP rules

- [ ] T300 No commit containing product code until T000
- [ ] T301 Stage 1 pushes: only `specs/060-ux-019a-voidasync/**` (+ store mirror)
- [ ] T302 PR opened only after implement phase and صادق workflow (not Stage 1)