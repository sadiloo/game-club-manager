# Feature Specification: UX-019A — `VoidAsync` financial remediation (PR-R1)

**Feature Branch (git)**: `cursor/batch01-pr-r1-voidasync` · **SpecKit dir**: `specs/060-ux-019a-voidasync`

**Created**: 2026-12-28

**Status**: Stage 1 Spec Kit — **`specify` + `clarify` + `plan` + `tasks`**. Locked Batch 01 policy applied (**LD-04**, **LD-05**). **0 open clarify questions**. **STOP before implement**. **NO PR** this push. **NO product / test / migration code** this push.

**Input (locked sources — verify sha256 before implement)**:

| File | sha256 |
| --- | --- |
| `/cursor/stores/bot/briefs/batch-01/locked/02-UX-019A-VOIDASYNC-LOCKED-SPEC.md` | `9c51052b975e1d7c1f56431dc8d8c563c125d6a48ec5e1d670d212a66af640a5` |
| `/cursor/stores/bot/briefs/batch-01/locked/01-LOCKED-DECISIONS-REGISTER.md` | `b674f4fc3c525e41eba4288e4c17821169d81b7d41ce9ec8722d68ee8b4c1a5e` |
| `/cursor/stores/bot/briefs/batch-01/locked/00-MASTER-LOCKED-REMEDIATION-SPECIFICATION-REPORT.md` | `ad3abacf61fa1d04a4709eedb8ea4605d6abc836ae9a44fc426228179b3cbbff` |

**Base commit**: `main` `8817b74fa4b80faac0e60fec2702bef6c01aef2b` (Merge PR #163 — Wave 2).

**Classification (Stage 3)**: **FULL financial gate** — money, loyalty, buffet stock, shift close stamping, audit atomicity, operator panel void modal. Behavioural xUnit (+ optional jsdom/Playwright where UI is in scope). TDD RED→GREEN. Zero invented Persian copy (only strings from locked UX-019A spec / existing panel patterns).

---

## Goal

Remediate `OperatorInvoiceService.VoidAsync` so void is **safe under concurrency**, **blocked after shift close** (`CloseRecordId != null`), **optionally restocks buffet stock** (checkbox default ON), and **commits wallet/loyalty/restock/audit in one transaction** — matching locked invariants **INV-1..INV-7** and test rows **TC-V01..TC-V16**.

On base `8817b74f`, `VoidAsync` (`OperatorBillService.cs:1619-1644`) loads the invoice without row lock or transaction, does not check `CloseRecordId`, does not restock catalog stock, calls `ReverseInvoiceEffectsAsync` which may **commit its own nested transaction** for wallet reversals, then audits and `SaveChangesAsync` separately.

---

## Preflight (Stage 1)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `8817b74fa4b80faac0e60fec2702bef6c01aef2b` |
| Locked spec hashes | **PASS** — table above |
| Feature dir | **PASS** — `specs/060-ux-019a-voidasync` |
| Git branch | **PASS** — `cursor/batch01-pr-r1-voidasync` |
| Business / product clarify | **PASS** — **0** open (`LD-04`, `LD-05` closed 2026-12-28) |
| EF migration | **PASS** — **none** required (Option A; no `commandId` persistence table) |
| Spec Kit | **PASS** — `.specify/` present |

### Observed `main` (`8817b74f`) ground truth (read-only)

| Claim | Location |
| --- | --- |
| Void entry | `OperatorBillService.cs:1619-1644` — role guard Manager/Owner; `reason` required; early return if already `void`; no `CloseRecordId`; no tx/lock |
| Nested wallet reversal tx | `OperatorMemberServices.cs:957-1026` — `ReverseInvoiceEffectsAsync` begins/commits inner tx when `hasWallet`; non-wallet path may **silent return** if member missing (`:1009-1012`) |
| Buffet restock pattern | `OperatorBuffetServices.cs:788-797` — `FOR UPDATE` on `catalog_items`, increment `StockQuantity` for `Stocked` |
| Shift close stamps invoices | `OperatorShiftCloseService.cs:499-518` — `CloseRecordId == null && Status != "void"`; runs inside close transaction `:313+` |
| API void body | `OperatorControllers.cs:420-436` — `VoidRequest(string? Reason)` only |
| OpenAPI `VoidRequest` | `openapi.json` — `reason` only |
| Panel void modal | `app.js:2460-2487` — `cpForm` + POST `{ reason }` only; no restock checkbox; no `CloseRecordId` disable |
| Invoice GET | `OperatorControllers.cs:370-417` — no `closeRecordId`; no catalog line hints for stocked buffet |

---

## Locked owner policy (binding)

| ID | Rule |
| --- | --- |
| **LD-04** | Void is **completely blocked** when `invoice.CloseRecordId != null` (shift/working-day already closed). Server: `409` `invoice_in_closed_period`, no mutation. |
| **LD-05** | Void modal: optional **return buffet to stock** checkbox, **default ON**. API: `restockBuffet: bool?` — omitted/null ⇒ **`true`**. |

Proposed user-visible copy (from locked spec only — **متن موقت**):

- Post-close block (inline when void disabled): «این فاکتور در شیفت بسته‌شده ثبت شده و قابل ابطال نیست.»
- Restock checkbox label: «اقلام بوفه به موجودی برگردد»

---

## Functional requirements

### Server — void pipeline (Option A baseline)

- **FR-001**: `VoidAsync` runs in **one database transaction** from lock through commit (or full rollback).
- **FR-002**: Lock invoice row `FOR UPDATE` (by internal `Id` or stable key), re-read, then checks in order: **404** → **already void** (idempotent replay, **INV-6**) → **`CloseRecordId != null`** ⇒ `409` `invoice_in_closed_period` (**LD-04**, **INV-4**) → proceed.
- **FR-003**: Resolve `restockBuffet` from request: `restockBuffet == null || restockBuffet == true` ⇒ restock ON (**LD-05**); `false` ⇒ skip stock mutation (**INV-7**).
- **FR-004**: On successful transition `confirmed → void`: set `Status`, `VoidReason`; reverse wallet/loyalty via member billing (**exactly once**, **INV-1**, **INV-3**); if restock ON, for each `InvoiceCatalogLine` whose current catalog item is `Kind == Stocked`, lock catalog rows ascending `CatalogItemId`, add `line.Quantity` to `StockQuantity` (**INV-7**); skip deleted/`Unstocked` items with skip recorded in audit payload.
- **FR-005**: Append audit `invoice.void` in the **same** transaction with payload including `restockBuffet`, wallet/loyalty reversal facts, and per-item stock `before/after` (and skips). **INV-2**.
- **FR-006**: **Remove** inner commit from wallet reversal path used by void; reversal participates in outer void transaction (**INV-2**).
- **FR-007**: Missing `customer_members` row when reversal requires it ⇒ **fail void** (rollback), not silent skip (**S8** engineering lock in plan).
- **FR-008**: C2C confirm/reject must not succeed on a voided parent invoice — conditional check and/or lock on parent invoice `Status != "void"` (**INV-5**, **TC-V06**).
- **FR-009**: Void vs shift close: shared lock ordering so close stamping and void serialize; void blocked if close commits first (**TC-V07**, **INV-4**).
- **FR-010**: Role guard remains Manager/Owner on base; note **UX-019B** will remove stored `Owner` — no Owner migration in this PR.

### API / OpenAPI

- **FR-011**: Extend `VoidRequest` with optional `restockBuffet` (`bool?`); document in `openapi.json`. Omitted/null server default **`true`**.
- **FR-012**: Extend invoice detail GET (or dedicated fields) so the client can disable void when `closeRecordId != null` and show stocked buffet lines for checkbox visibility (**LD-04**, **LD-05**).

### Operator panel UI

- **FR-013**: Void `cpForm`: add checkbox (default **checked**) with locked label «اقلام بوفه به موجودی برگردد» when invoice has ≥1 stocked buffet catalog line; POST includes `restockBuffet` (omit field when default ON is acceptable if server treats omitted as `true` — **both** paths must be tested: omitted and explicit `true`).
- **FR-014**: When `closeRecordId` present, disable/hide void action with locked explanation string above; server remains authority.
- **FR-015**: Double-submit / double-click «باطل کن» must yield at most one effective void (**TC-V12**).

---

## Invariants (locked)

| ID | Statement |
| --- | --- |
| INV-1 | Exactly-once reversal (wallet, loyalty, restock) under concurrency/retries |
| INV-2 | Void + reversals + restock + `invoice.void` audit commit together or not at all |
| INV-3 | `LifetimePlayMinutes` delta equals sum of `invoice_void` loyalty rows |
| INV-4 | Invoice with `CloseRecordId != null` is never voided |
| INV-5 | No C2C confirm/reject on voided invoice |
| INV-6 | Repeated void after success is deterministic and non-mutating |
| INV-7 | Restock follows checkbox (default ON) and only for `Stocked` items |

---

## Test plan (locked rows — implement as behavioural tests)

| ID | Scenario | Expected |
| --- | --- | --- |
| TC-V01 | 2 and 10 parallel voids, `hasWallet = true` | Wallet credited once; 1 `InvoiceVoidReversal`; 1 loyalty reversal; 1 audit |
| TC-V02 | Parallel voids, `hasWallet = false`, ≥50 runs | 1 loyalty row; minutes decremented once |
| TC-V03 | Retry after lost response; in-flight retry | No second mutation; deterministic response |
| TC-V04 | Audit fault injection (wallet branch) | Full rollback; invoice stays `confirmed` |
| TC-V05 | Void `CloseRecordId != null` | `409 invoice_in_closed_period`; nothing changes |
| TC-V06 | Void ∥ C2C confirm/reject, ≥50 runs | Serialized; no confirmed/rejected C2C on voided invoice |
| TC-V07 | Void ∥ shift close, ≥50 runs | Void before stamp **or** blocked after close; reports agree; no deadlock |
| TC-V08 | Cancellation / missing member row | All-or-nothing; no silent skip |
| TC-V09 | Operator void; legacy Owner (post-019B note) | Operator `403`; document interaction with 019B separately |
| TC-V10 | Walk-in void twice + parallel | First succeeds, 1 audit; repeats non-mutating |
| TC-V11 | Existing financial integration suite | No regression |
| TC-V12 | UI double-click «باطل کن» | ≤1 effective void |
| TC-V13 | Stocked buffet; omitted `restockBuffet` | Stock +qty; audit records restock |
| TC-V14 | Same; `restockBuffet: false` | Stock unchanged; audit `restockBuffet: false` |
| TC-V15 | Parallel voids with restock default | Stock increased exactly once |
| TC-V16 | Blocked by close + restock default | Stock unchanged |

### Four mandatory technical checks (PR-R1 gate)

These MUST appear in **plan**, **tasks**, and **tests**:

1. **Concurrency / double void** — transaction + invoice row lock; idempotent replay (**TC-V01**, **TC-V02**, **TC-V03**, **TC-V10**, **TC-V15**).
2. **Buffet restock exactly once; default ON** in API and client (**TC-V13**, **TC-V14**, **TC-V15**, **TC-V16**, **FR-013**).
3. **Full rollback** when restock or audit write fails (**TC-V04**, **TC-V08**).
4. **Deterministic void vs shift close race** — void blocked after close (**TC-V05**, **TC-V07**).

---

## Clarifications

### `/speckit.clarify` — 2026-12-28

**0 open clarify questions.**

Rationale: Owner policy **LD-04** and **LD-05** are closed (`OWNER_APPROVED_PRODUCT_RULE`, 2026-12-28). Remaining items in the locked UX-019A spec are **engineering choices** (Option A vs B, S8 fail vs audited skip, replay HTTP code) and are **resolved in `plan.md` for Stage 3** without new owner input. Register §C lists Option A vs B as non-policy. No `[NEEDS CLARIFICATION]` markers. No `clarify-questions.md` required.

| Engineering decision | Stage 3 resolution (plan) |
| --- | --- |
| Option A vs B | **Option A** — single tx + `FOR UPDATE`; no `commandId` table; **no EF migration** |
| S8 missing member | **Fail void** (rollback); never silent skip |
| Already-void replay | **204** No Content; no additional audit/mutation (**INV-6**) |
| Post-close error code | **`409` `invoice_in_closed_period`** per locked spec |

Proceed through `plan` → `tasks`. **STOP before implement.** Do **not** write `APPROVED: implement specs/060-ux-019a-voidasync` until صادق authorizes.

---

## Scope fence

### Stage 1 (this push) — ONLY

- `specs/060-ux-019a-voidasync/**`

### Stage 3 allow-list (planned — see `plan.md`)

- `OperatorBillService` / `OperatorMemberServices` void + reversal
- C2C confirm/reject guards as needed
- `OperatorControllers` + `openapi.json`
- `wwwroot/operator/app.js` (+ `index.html` only if markup needed for checkbox/disable)
- New/updated tests under `tests/GameClub.Server.Tests/`
- `specs/060-ux-019a-voidasync/**`

### Out of scope

- **UX-019B** Owner→Manager migration (separate PR-R3)
- **UX-021** working-day derivation / soft-block changes
- Corrections to closed-period figures by means other than void (explicitly out of scope per locked spec)
- Option B `commandId` persistence table

---

## Success criteria

- All **TC-V01..TC-V16** behavioural tests GREEN on authorized commit.
- Four mandatory technical checks evidenced in CI logs.
- Existing void permission tests (`s3_scenario_14`, wallet round5 races) remain GREEN or updated only with documented oracle change.
- **Zero** EF migrations in this PR.
- No new Persian strings except the two locked **متن موقت** lines above.