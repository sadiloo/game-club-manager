# Feature Specification: UX-019A — `VoidAsync` financial remediation (PR-R1)

**Feature Branch (git)**: `cursor/batch01-pr-r1-voidasync` · **SpecKit dir**: `specs/060-ux-019a-voidasync`

**Created**: 2026-12-28

**Status**: Stage 1 Spec Kit — plan **r7** (stage-2 `REPORT-r6.md` `d5e0b8bc…`, **PLAN NO-GO** remediated in spec/plan/tasks only). **STOP before implement**. **NO product code**.

**Input (locked sources — verify sha256 before implement)**:

| File | sha256 |
| --- | --- |
| `/cursor/stores/bot/briefs/batch-01/locked/02-UX-019A-VOIDASYNC-LOCKED-SPEC.md` | `9c51052b975e1d7c1f56431dc8d8c563c125d6a48ec5e1d670d212a66af640a5` |
| `/cursor/stores/bot/briefs/batch-01/locked/01-LOCKED-DECISIONS-REGISTER.md` | `b674f4fc3c525e41eba4288e4c17821169d81b7d41ce9ec8722d68ee8b4c1a5e` |
| `/cursor/stores/bot/briefs/batch-01/locked/00-MASTER-LOCKED-REMEDIATION-SPECIFICATION-REPORT.md` | `ad3abacf61fa1d04a4709eedb8ea4605d6abc836ae9a44fc426228179b3cbbff` |
| `/cursor/stores/bot/briefs/batch-01/batch-01-pr-r1-copy-and-pr-r5-clarifications.md` (PR-R1 §1 — final UI copy) | `f6e4cfac151c9b70571cff5c4fe6b5abfbeede90f394a9d7597a7b3135bac010` |

**Base commit**: `main` `8817b74fa4b80faac0e60fec2702bef6c01aef2b` (Merge PR #163 — Wave 2).

**Classification (Stage 3)**: **FULL financial gate** — money, loyalty, buffet stock, shift close stamping, audit atomicity, operator panel void modal. Behavioural xUnit (+ jsdom/Playwright for UI). TDD RED→GREEN. **Zero invented Persian** — every user-visible string verbatim from the Ui/Ux copy brief (below).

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

### Final user-visible copy (verbatim — `batch-01-pr-r1-copy-and-pr-r5-clarifications.md` §1)

**§1.الف — inline block (LD-04), in `#invoicePanel` below `#voidInvoiceBtn`, above `#invoiceDetail`:**

```text
این فاکتور قابل ابطال نیست، چون شیفت آن بسته شده است. حساب‌های شیفت بسته‌شده باید بدون تغییر بمانند. راه جایگزین یا استثنایی برای ابطال این فاکتور وجود ندارد.
```

**§1.الف-۲ — `409 invoice_in_closed_period` (inform-only `cp-layer`):**

- Title: `فاکتور باطل نشد`
- Body:

```text
شیفت این فاکتور بسته شده است و حساب‌های شیفت بسته‌شده باید بدون تغییر بمانند. با این درخواست هیچ تغییری ثبت نشد. راه جایگزین یا استثنایی برای ابطال این فاکتور وجود ندارد.
```

- Sole footer button: `بستن` (header close keeps existing accessible name «بستن»). On 409: remove reason field, checkbox, and «باطل کن»; focus message or «بستن». After close: show inline §1.الف; no duplicate toast/error.

**§1.ب — restock checkbox (LD-05):**

- Label: `اقلام بوفه به انبار برگردد`
- Helper (sibling `.cp-field-helper` below checkbox, **not** inside `label.cp-check`):

```text
این گزینه اختیاری است و فقط روی کالاهایی اثر دارد که موجودی آن‌ها ثبت می‌شود. اگر کالا مصرف یا خراب شده است، تیک را بردارید.
```

Form order: title/body → «دلیل باطل» → checkbox + helper → `.cp-server-error` → «باطل کن» / «انصراف».

---

## Functional requirements

### Server — void pipeline (Option A baseline)

- **FR-001**: `VoidAsync` runs in **one database transaction** from lock through commit (or full rollback).
- **FR-002**: Lock invoice row `FOR UPDATE` (by internal `Id` or stable key), re-read, then checks in order: **404** → **already void** (idempotent replay, **INV-6**) → **`CloseRecordId != null`** ⇒ `409` `invoice_in_closed_period` (**LD-04**, **INV-4**) → proceed.
- **FR-003**: Resolve `restockBuffet` from request: `restockBuffet == null || restockBuffet == true` ⇒ restock ON (**LD-05**); `false` ⇒ skip stock mutation (**INV-7**).
- **FR-004**: On successful transition `confirmed → void`: set `Status`, `VoidReason`; reverse wallet/loyalty via member billing (**exactly once**, **INV-1**, **INV-3**); if restock ON, for each `InvoiceCatalogLine` whose current catalog item is `Kind == Stocked`, lock catalog rows ascending `CatalogItemId`, add `line.Quantity` to `StockQuantity` (**INV-7**); skip deleted/`Unstocked` items with skip recorded in audit payload.
- **FR-005**: Append audit `invoice.void` in the **same** transaction with payload including `restockBuffet`, wallet/loyalty reversal facts, and per-item stock `before/after` (and skips). **INV-2**.
- **FR-006**: **Remove** inner commit from wallet reversal path used by void; reversal participates in outer void transaction (**INV-2**).
- **FR-007 (S8 / BL-3):** In `ReverseInvoiceEffectsAsync` (void path, ambient tx): **both** branches `SELECT "CustomerId" FROM customer_members WHERE "CustomerId" = {0} FOR UPDATE`; `FirstOrDefaultAsync`; if `null` ⇒ throw (rollback); then **`ReloadAsync`** on the tracked member (same as `ReloadMemberForUpdateAsync` `:64`). **Do not** call `EnsureMemberAsync` / `ReloadMemberForUpdateAsync` (no silent INSERT).
- **FR-008 (BL-2):** `ConfirmCardToCardAsync` / `RejectCardToCardAsync`: in one tx, resolve `InvoiceId`, **lock parent `invoices` row `FOR UPDATE` first**, re-read `Status`; if `"void"` ⇒ `409 invoice_voided`; **then** lock/update `payment_lines`. Never `ExecuteUpdateAsync` on `payment_lines` before invoice lock (**INV-5**, **TC-V06**).
- **FR-009 (BL-1 / R3-1 / R4-1):** `OperatorShiftCloseService.CloseCoreAsync` (in close tx):
  1. After shift row `FOR UPDATE` or `pg_advisory_xact_lock(WorkingDayCloseAdvisoryLock)` (`:318` / `:330`), **before** the settle loop (`:347`), lock period invoices with the **same predicates as `StampPeriodInvoicesAsync`** (`:501-508`): `SELECT "Id" FROM invoices WHERE … ORDER BY "Id" FOR UPDATE`.
  2. Run settle-during-close loop (`SettleSessionDuringCloseAsync`); invoices inserted here belong to **this** transaction.
  3. `BuildExpectedAsync` / `StampPeriodInvoicesAsync`: stamp query **unchanged** — stamp **every** matching non-void row (including settle-created). **Never** stamp `Status == "void"`. **No** post-settle invoice re-lock step (dropped per **R4-1**).
  Lock DAG: `shift/advisory → invoices (asc) → settle → customer_members → stamp` — same global order as void `invoices → payment_lines → customer_members → catalog_items` (**TC-V07**, **INV-4**).
- **FR-009c (R4-1 / R5-1 / R6-1, working-day):** When `ShiftsEnabled == false`, **`pg_advisory_xact_lock(WorkingDayCloseAdvisoryLock)`** (shared constant — **FR-009d**) must be acquired **inside an open database transaction**, **before** any `sessions`, `open_sales`, or `customer_members` row lock on checkout (global order: **`advisory` → `sessions` / `open_sales` → `customer_members`** → insert invoice). **Never** call `pg_advisory_xact_lock` in autocommit — the lock is released at statement end and does not serialize.
  1. **`OperatorShiftGate.EnsureOpenShiftForMoneyAsync`**: when `!ShiftsEnabled`, take the advisory lock inside the caller’s ambient tx. Session confirm calls this at the start of `WithSessionBillLockAsync` (`OperatorBillService.cs:1149`, tx already open) **before** `sessions FOR UPDATE` — re-acquire inside close’s tx via `FinalizeFromPendingAsync` is re-entrant.
  2. **Buffet-only confirm (`OperatorBuffetServices`)**: `ConfirmBuffetOnlyAsync` has **no** tx of its own; the tx starts in `WithOpenSaleLockAsync` (`:884`). Call `EnsureOpenShiftForMoneyAsync` **inside that transaction** — **after** `BeginTransactionAsync` (`:884`) and **before** `open_sales FOR UPDATE NOWAIT` (`:887`) (e.g. first step in `WithOpenSaleLockAsync` on the confirm path, or equivalent pre-lock hook). **Not** in `ConfirmBuffetOnlyAsync` before entering `WithOpenSaleLockAsync`.
  Invoice insert remains only in **`DomainServices.FinalizeFromPendingAsync`** (`:351`) and **`FinalizeBuffetOnlyAsync`** (`:407`); C2C inserts no invoice. Dropping close step-3 re-lock is safe once advisory precedes session/sale/member locks. Shift mode unchanged (open `shifts` row `FOR UPDATE` in `EnsureOpenShiftForMoneyAsync`).
- **FR-009d (R7 shared key):** Move `WorkingDayCloseAdvisoryLock` from private `OperatorShiftCloseService` (`:27`) to a **single shared definition** referenced by `OperatorShiftGate`, `OperatorShiftCloseService`, and wallet top-up (`OperatorMemberServices` — replace hard-coded `884_2002` at `:264`) so keys cannot drift.
- **FR-009b:** `VoidAsync` follows same invoice/member/catalog lock order after acquiring invoice row lock (no shift lock required when void only touches one invoice).
- **FR-010**: Role guard remains Manager/Owner on base; note **UX-019B** will remove stored `Owner` — no Owner migration in this PR.

### API / OpenAPI

- **FR-011**: Extend `VoidRequest` with optional `restockBuffet` (`bool?`); document in `openapi.json`. Server: omitted/null ⇒ **`true`**. Client when checkbox **shown**: always send explicit `restockBuffet: true` or `false` (Ui/Ux §1.ب — omitting field means restock). When checkbox **hidden** (no `Stocked` lines): omit `restockBuffet` from body; server default applies.
- **FR-012**: Invoice GET for the void flow: `closeRecordId`, `hasStockedBuffetLines` (≥1 catalog line whose current item `Kind == Stocked`). Refresh state for the **exact** `#invoiceNumber` before opening void form; on number change, clear stale message/disabled state.

### Operator panel UI

- **FR-013**: Show restock checkbox **only** when `hasStockedBuffetLines`; default **checked** each open; preserve manager choice on retryable errors while form stays open. Unchecking does not disable «باطل کن». During submit, checkbox disabled via existing `cpForm` **`setBusy`** (all panel inputs); initial focus remains «انصراف».
- **FR-014**: **LD-04 UI**: `#voidInvoiceBtn` **`disabled`** (not hidden) when `closeRecordId != null`; `aria-describedby` → inline §1.الف (`.cp-warning`). Do not open void form. Operator: button stays hidden; no inline message.
- **FR-015**: On `409 invoice_in_closed_period` during submit, morph layer to §1.الف-۲ inform-only; then inline §1.الف.
- **FR-016**: Double-submit / double-click «باطل کن» ≤1 effective void (**TC-V12**).
- **FR-017**: Checkbox field uses `cpForm` `kind: "checkbox"`, `name: "restockBuffet"`, `value: true`, `wrapClass: "cp-field-void-restock"`; styles target `.cp-field-void-restock` in `index.html` (layer is under `body`, not `#invoicePanel`).
- **FR-018 (follow-up):** `ListPendingCardToCardAsync` excludes lines whose parent invoice `Status == "void"`.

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
| TC-V03 | Retry after success; conflicting `restockBuffet` on replay | `204`; no second wallet/loyalty/stock/audit mutation; replay with different `restockBuffet` **ignored** (Option A) |
| TC-V04 | `SaveChangesInterceptor` throws on `invoice.void` audit and/or `CatalogItemEntity` restock save | Fresh `DbContext`: `invoice.Status == "confirmed"`; wallet/loyalty/stock/audit unchanged |
| TC-V05 | Void `CloseRecordId != null` | `409 invoice_in_closed_period`; nothing changes |
| TC-V06 | Void vs C2C confirm/reject | Sequential: void then C2C → `409 invoice_voided`, line `Pending`. Barrier: winner-dependent (void first → 409/Pending; C2C first → C2C success then void `204`); never confirm/reject **after** `invoice.void` audit |
| TC-V07 | Void vs shift close | M-V02: shift/advisory-lock + void pause before invoice `FOR UPDATE`. **T041b (shift):** pre-existing invoice same member. **T041c (working-day):** Manager; **`pg_locks`** (no sleeps); assert **no Postgres `40P01` deadlock** and no spurious **`409 shift_busy` / `session_busy` / `sale_busy`** from deadlock (`WithSessionBillLockAsync` maps deadlock → `session_busy`). **(a)** M-V27 — omitted/late advisory: **(b)** session checkout blocked on advisory without M; **separate buffet-only run:** buffet checkout waits on **same** advisory in `pg_locks`, does **not** hold `open_sales` or M (**M-V28**). Post-release outcomes per plan |
| TC-V08 | Cancellation / missing member row | All-or-nothing; no silent skip |
| TC-V09 | Operator void; legacy Owner (post-019B note) | Operator `403`; document interaction with 019B separately |
| TC-V10 | Walk-in void twice + parallel | First succeeds, 1 audit; repeats non-mutating |
| TC-V11 | Existing financial integration suite | No regression |
| TC-V12 | UI double-click «باطل کن» | ≤1 effective void |
| TC-V13 | Stocked buffet; omitted `restockBuffet` | Stock +qty; audit records restock |
| TC-V14 | Same; `restockBuffet: false` | Stock unchanged; audit `restockBuffet: false` |
| TC-V15 | Parallel voids with restock default | Stock increased exactly once |
| TC-V16 | Blocked by close + restock default | Stock unchanged |
| TC-V17 | Wallet void with gift + real draw (incl. debt) | `InvoiceVoidReversal` + member `RealToman`/`GiftToman` exact restore (**M-V20**) |
| TC-V18 | Mixed-payment invoice in open shift; void | Shift preview + income report totals drop by exact payment splits (**M-V22**) |

### Four mandatory technical checks (PR-R1 gate)

These MUST appear in **plan**, **tasks**, and **tests**:

1. **Concurrency / double void** — transaction + invoice row lock; **deterministic external `NpgsqlConnection` `FOR UPDATE` barrier** (no sleep timing); idempotent replay (**TC-V01**, **TC-V02**, **TC-V03**, **TC-V10**, **TC-V15**).
2. **Buffet restock exactly once; default ON** in API and client — checkbox default checked when shown; explicit `true`/`false` when shown; omit field when hidden (**TC-V13**, **TC-V14**, **TC-V15**, **TC-V16**, **FR-013**).
3. **Full rollback** when restock or audit save fails — EF **`SaveChangesInterceptor`** fault injection (**TC-V04**, **M-V26**; not sealed-`AuditService` substitution).
4. **Deterministic void vs shift close race** — void blocked after close (**TC-V05**, **TC-V07**).

---

## Clarifications

### Final Ui/Ux copy — `batch-01-pr-r1-copy-and-pr-r5-clarifications.md`

**sha256** `f6e4cfac151c9b70571cff5c4fe6b5abfbeede90f394a9d7597a7b3135bac010` · dated 2026-12-29 (Tehran). Replaces all prior **متن موقت** for PR-R1 void UI.

| Ref | Requirement |
| --- | --- |
| **(الف)** | Inline `.cp-warning` under `#voidInvoiceBtn` with verbatim §1.الف text; `disabled` void button + `aria-describedby`. |
| **(الف-۲)** | On `409 invoice_in_closed_period`: inform-only layer — title «فاکتور باطل نشد», body §1.الف-۲, sole «بستن»; strip form controls. |
| **(ب)** | Checkbox «اقلام بوفه به انبار برگردد» + helper §1.ب; under «دلیل باطل», above action buttons; default ON; **visible only** when `hasStockedBuffetLines`. |

**cp-layer checkbox helper (engineering):** Ui/Ux allows helper via `app.js` **or** additive `cp-layer.js` support. **Plan choice:** extend `cp-layer.js` `checkbox` field with optional `helper` + `aria-describedby` (mirror input fields) — minimal additive block; see `plan.md` § PR-R5 merge order.

### `/speckit.clarify` — 2026-12-28 (policy) + 2026-12-29 (copy)

**0 open clarify questions.**

Owner policy **LD-04** / **LD-05** closed 2026-12-28. Final Persian UI for PR-R1 locked in Ui/Ux brief above (design UX; not re-escalated to owner per that document). Engineering choices in `plan.md`. No `clarify-questions.md`.

| Engineering decision | Stage 3 resolution (plan) |
| --- | --- |
| Option A vs B | **Option A** — single tx + `FOR UPDATE`; **no EF migration** |
| S8 missing member | **Fail void** (rollback) |
| Already-void replay | **204**; no new audit (**INV-6**) |
| Replay payload drift (Option A) | If invoice already `void`, **ignore** new `restockBuffet` / reason; **no** second restock — test: void `false` then replay `true` → stock unchanged |
| Post-close error | **`409` `invoice_in_closed_period`** + UI §1.الف-۲ |
| C2C on voided invoice | **`409 invoice_voided`** after invoice `FOR UPDATE` |
| Client `restockBuffet` | Explicit `true`/`false` when checkbox shown; omit when hidden |
| Concurrency test harness | External connection holds invoice `FOR UPDATE` until N waiters block; **no** `ManualResetEventSlim`-only overlap |
| PR-R2 (`UX-021`) | Also edits `OperatorShiftCloseService` / working-day close — **rebases after PR-R1** and **must preserve** **FR-009c** (`EnsureOpenShiftForMoneyAsync` advisory + buffet confirm ordering) |

**STOP before implement.** Await **PLAN GO** and `APPROVED: implement specs/060-ux-019a-voidasync`.

---

## Scope fence

### Stage 1 (this push) — ONLY

- `specs/060-ux-019a-voidasync/**`

### Stage 3 allow-list (planned — see `plan.md`)

- `OperatorBillService` (void, C2C confirm/reject, `ListPendingCardToCardAsync` filter)
- `OperatorMemberServices` void reversal (S8 lock; no `EnsureMemberAsync`)
- `OperatorShiftCloseService` (invoice `FOR UPDATE` before settle; stamp all matching non-void)
- Shared **`WorkingDayCloseAdvisoryLock`** definition (**FR-009d**; new file if needed, e.g. `Operator/WorkingDayAdvisoryLocks.cs`)
- `OperatorShiftGate.cs` (**FR-009c**: advisory in `EnsureOpenShiftForMoneyAsync` inside ambient tx)
- `OperatorBuffetServices.cs` (**FR-009c** / **R6-1**: gate inside `WithOpenSaleLockAsync` tx before `open_sales`)
- `OperatorMemberServices.cs` (top-up: use shared advisory constant, not literal `884_2002`)
- `DomainServices.cs` (`FinalizeFromPendingAsync` `:351`, `FinalizeBuffetOnlyAsync` `:407` — insert only)
- `OperatorControllers` + `openapi.json`
- `wwwroot/operator/app.js`, `cp-layer.js` (minimal checkbox helper), `index.html` (§1.الف markup + void-checkbox CSS)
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
- All Persian UI matches Ui/Ux brief §1 verbatim (§1.الف, §1.الف-۲, §1.ب).
- Acceptance spot-checks from Ui/Ux §4 (manager closed-shift + stocked vs non-stocked checkbox visibility).
