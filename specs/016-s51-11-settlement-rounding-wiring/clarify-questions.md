# /speckit.clarify — 016-s51-11-settlement-rounding-wiring (unanswered)

**Feature dir**: `specs/016-s51-11-settlement-rounding-wiring`  
**Spec**: `spec.md` (draft until answers land in § Clarifications)  
**Round**: clarify — **do not answer here**. Only صادق answers **BUSINESS** / **PERSIAN UI COPY**; بن answers **TECHNICAL**. Record verbatim answers (msg id + time) into `spec.md` § Clarifications in a later turn.

LOCKED criteria C1–C13 and E1–E20 are frozen. These questions only choose API/shape/wiring details that C1–C13 leave open. Nothing here adds or weakens a criterion. Agent must not pick an option.

**Settled (do not re-ask)** — see `spec.md` § Settled clarifications:

- **O9**, **O11**, **O12**, **O13**, **O13.5**, **O14**, **O14.1**, **O15** (Q-A, Q-B), **O16 F2**, **O18**, **O19**, **O24 / CSH-14 A**, **B5**, **B8**, **M1–M5**
- **Business ambiguities for صادق: none** for S51-11 (locked criteria §6)

Sources: locked criteria §6 clarify candidates Q1–Q5 + ambiguities found on `main` `460da4e0` during P1 orientation (Q6–Q8).

---

## BUSINESS

None.

---

## TECHNICAL

### 1. previewToken contract (optional vs required & exact 409 payload)

**Tag**: TECHNICAL (بن)

**Context**: C4 / E17 lock HTTP 409 with code `stale_preview` and recomputed `{ unroundedPayableToman, roundingToman, collectibleToman, previewToken }`. Untouched `wwwroot/operator/app.js` posts only `{ payments }` (`:483–493`, `:1631–1633`). On `460da4e0`, `ConfirmRequest` is `ConfirmRequest(IReadOnlyList<PaymentWire> Payments)` only (`OperatorControllers.cs:275`). `ApiException.Extras` already exists for structured error bodies (`DomainServices.cs:1213–1220`).

**Options**

- **A)** Confirm: `previewToken` on ConfirmRequest is **optional** (null/omitted allowed until S51-13/S51-14). When supplied and mismatched → HTTP 409, code `stale_preview`, Extras contain recomputed `unroundedPayableToman`, `roundingToman`, `collectibleToman`, and fresh `previewToken`; zero DB mutation. Omitted token → confirm with live settings. *(Locked criteria recommended.)*
- **B)** Same optional semantics as A, but بن names additional Extras keys required in the 409 body (e.g. also `shortRemainderToman` / `allowWalletShortBalanceDebt`) — answer must list exact keys.
- **C)** بن supplies an exact ConfirmRequest shape + 409 JSON schema (property names + nesting); agent must not invent.

**Trade-off**: A matches C4/C11 and panel compatibility; B/C only if Extras need more than the four C4 fields.

---

### 2. previewToken computation without EF migration

**Tag**: TECHNICAL (بن)

**Context**: `BranchRoundingEntity` has **no** Version/Token column (`Entities.cs:459–473`). C4 forbids EF migration. Token must be deterministic and bound to live settings + bill state so a manager PUT to `/api/operator/settings/rounding` after preview invalidates the token (E17).

**Options**

- **A)** Canonical SHA-256 (hex) over a stable serialization of live `RoundingSettingsDto` (all 6 fields) + bill identity + `frozenAtUtc` + `unroundedPayableToman` (stateless; zero DB schema). *(Locked criteria recommended.)*
- **B)** Same as A but also include surchargeToman and/or a canonical tender fingerprint in the hash input (بن lists exact fields).
- **C)** بن names the exact hash input field list + encoding (UTF-8 string format / separator / field order) and output encoding; agent must not invent.

**Trade-off**: A is smallest and meets E17 settings-change detection; B catches more bill mutations; C removes encoding ambiguity before implement.

---

### 3. Short-wallet remainder debt choice wire shape (O11 / O13.5)

**Tag**: TECHNICAL (بن)

**Context**: C8 / E14–E16 require operator choice: settle short remainder as **cash** (Wallet + Cash tenders) or as **debt** when `AllowWalletShortBalanceDebt == true`. Today's ConfirmRequest has only `Payments`. Cash path can be expressed as Wallet 49,700 + Cash 300 without a new field. Debt path needs an explicit confirm signal that existing `{ payments }` callers do not send (default = not debt).

**Options**

- **A)** Optional boolean `settleShortRemainderAsDebt` on ConfirmRequest (default `false` / omitted). Debt path: wallet-only tender of spendable balance + `settleShortRemainderAsDebt=true`. Cash path: Wallet + Cash tenders; flag omitted/false.
- **B)** Optional string `shortRemainderMode` = `"cash"` | `"debt"` (default `"cash"` / omitted). Same payment shapes as A.
- **C)** بن names the exact ConfirmRequest property name(s), types, defaults, and which payment list shapes are valid for each mode; agent must not invent.

**Trade-off**: A is a single boolean and keeps `{ payments }` compatible; B is more explicit for future UI; C if neither matches an existing house convention.

---

### 4. KioskPcPrepaidService.cs — zero edits?

**Tag**: TECHNICAL (بن)

**Context**: On `460da4e0`, `KioskPcPrepaidService` only books prepaid duration/amount via `PrepaidPlanner` (`KioskPcPrepaidService.cs:1–93`) — no payment rounding. PC member session settlement flows `CreatePcPendingBillAsync` → `BillCalculator` → `MemberBillComposer` (M2 lives in composer / BillCalculator). Criteria allow-list permits touching the file “only if needed.”

**Options**

- **A)** Confirm **zero edits** to `KioskPcPrepaidService.cs` in S51-11; M2 / O15 Q-A are fixed entirely in `MemberBillComposer` + `OperatorBillService` (+ tests). *(P1 recommended.)*
- **B)** Touch `KioskPcPrepaidService.cs` for a specific prepaid-session billing consistency reason بن names in the answer (must stay server-side; no kiosk client).
- **C)** بن lists the exact methods/lines in `KioskPcPrepaidService.cs` that must change (if any); agent must not invent.

**Trade-off**: A keeps the diff smallest and matches P1 audit; B/C only if prepaid booking somehow must participate in payment-time rounding.

---

### 5. Pre-S51-11 PA-8 Server tests — intentional behaviour transitions

**Tag**: TECHNICAL (بن)

**Context**: Two Server tests on `460da4e0` assert pre-wiring PA-8 / S51-09 “flags inert” behaviour:

- `WalletLoyaltyFixRound1Tests.round1_b1_bill_preview_matches_planned_wallet_payable` (`:88–105`) — Wallet 91,667 → collectible **91_667**
- `S51_09_RoundingSettingsPaymentRegressionTests.defaults_and_non_default_flags_leave_bill_amounts_unchanged` (`:39–70`) — non-default S51-09 flags leave bill amounts unchanged

Under S51-11 + O9/O11/O13 defaults, full wallet 91,667 must become **95,000**, and `Enabled=false` must leave bills exact (flags become live). PackageRemoval* tests must stay untouched.

**Options**

- **A)** Confirm updating those two tests to the S51-11 oracles (91,667 → 95,000; Enabled=false disables rounding / exact) as expected behaviour transitions. Do **not** touch PackageRemoval* tests. *(Locked criteria recommended.)*
- **B)** Keep the two tests’ file names but replace/split into characterization + new S51-11 asserts بن names; still no PackageRemoval* edits.
- **C)** بن lists every Server test method that may be edited in this slice (exact FullyQualifiedName list); agent must not invent beyond the two named above.

**Trade-off**: A is the minimum intentional update set; B/C only if more regressions must be renamed rather than edited in place.

---

### 6. 409 error code string vs existing catalog key `stale_rounding_preview`

**Tag**: TECHNICAL (بن)

**Context**: C4 / E17 name the HTTP error code **`stale_preview`**. On `460da4e0`, `BillingExceptionUserMessages` already maps **`stale_rounding_preview`** → Persian «تنظیمات گرد کردن عوض شده؛ پیش‌نمایش را دوباره بگیرید.» (`BillingExceptionUserMessages.cs:122`). No `stale_preview` catalog entry exists today. Middleware resolves operator-facing messages via this catalog (`ApiExceptionMiddleware`). Choosing the code string affects catalog lookup and Lane 1 / S51-13 consumers.

**Options**

- **A)** Use code **`stale_preview`** exactly as C4/E17 write; add a catalog entry (Persian string choice → see PERSIAN UI COPY Q1) or temporarily reuse the existing Persian text under the new code key.
- **B)** Use existing code **`stale_rounding_preview`** for the 409 (treat C4’s `stale_preview` as descriptive, not the wire code) so the current Persian catalog entry applies unchanged.
- **C)** بن names the exact wire `code` string and whether one or both catalog keys must exist; agent must not invent.

**Trade-off**: A matches the locked criteria spelling; B reuses the seeded catalog key without a new Persian decision; C removes ambiguity for S51-13.

---

### 7. Preview JSON placement for `previewToken` / short-remainder fields (session vs buffet)

**Tag**: TECHNICAL (بن)

**Context**: Session `PreviewBillAsync` returns amounts at the **top level** (`unroundedPayableToman`, `roundingToman`, `collectibleToman`, …) (`OperatorBillService.cs:791–813`). Buffet-only preview nests amounts under a **`bill`** object (`OperatorBuffetServices.cs:529–543`). C4/C8 require adding `previewToken`, `shortRemainderToman`, and allow-debt visibility without breaking existing field names (C11).

**Options**

- **A)** Session: add `previewToken`, `shortRemainderToman`, `allowWalletShortBalanceDebt` at **top level** beside existing amount fields. Buffet-only: add the same three keys on the nested **`bill`** object (alongside its amount fields). Omit/null short-remainder fields when N/A (0 / false as appropriate).
- **B)** Both routes expose the three keys at **top level** of the preview response (buffet keeps nested `bill` amounts as today but duplicates or only places new fields top-level — بن clarifies).
- **C)** بن supplies exact JSON examples for session preview and buffet-only preview success bodies; agent must not invent nesting.

**Trade-off**: A keeps new fields next to amounts on each route; B maximises one shape for future UI; C if nesting must match a house DTO convention.

---

### 8. No-tender open / GetBillDetail / close-settle — CounterOnly live policy

**Tag**: TECHNICAL (بن)

**Context**: C1/C2 require bill **open**, preview, and confirm (and close-settle) to use the unified engine with live settings. On `460da4e0`, `OpenConsoleBillAsync`, `GetBillDetailAsync`, and close-settle call `ComputeAsync` / `ComputeCoreAsync` with **empty tenders**, which today hits `InvoiceCalculator.Calculate` via legacy `rates.Rounding` (`MemberBillComposer.cs:130–131`; `OperatorBillService.cs:414–437`, `:512–525`, `:816–836`). S51-10 settled that unified behaviour without tenders is CounterOnly whole-bill rounding. Confirm how Server maps empty tenders / open-detail paths.

**Options**

- **A)** Empty-tender open / detail / close-settle use live `PaymentRoundingPolicy` in **CounterOnly** mode (S51-10 C4 / unified Collect or equivalent), so open collectible already reflects live Enabled/Step/Direction before any tender preview.
- **B)** Open / no-tender detail may keep displaying pending-bill stored amounts until the first tender preview; only preview/confirm with tenders (and close-settle confirm) must use live unified Collect — بن accepts temporary open≠preview until tenders.
- **C)** بن names the exact call matrix (open / get-detail / preview / confirm / close-settle × with/without tenders) and which overload each uses; agent must not invent.

**Trade-off**: A maximises C2 “open reads live” and preview==confirm from first paint; B minimises open-path churn but risks open UI showing stale collectible vs later preview.

---

## PERSIAN UI COPY

### 1. Persian message for the stale-preview 409

**Tag**: PERSIAN UI COPY (صادق)

**Context**: Operator-visible Persian for rounding-stale preview already exists under catalog key `stale_rounding_preview`: «تنظیمات گرد کردن عوض شده؛ پیش‌نمایش را دوباره بگیرید.» (`BillingExceptionUserMessages.cs:122`). TECHNICAL Q6 decides the wire `code`. If the wire code is new (`stale_preview`) or a second key is added, Persian text must not be invented by the agent.

**Options**

- **A)** Reuse the existing Persian sentence unchanged for whichever wire code TECHNICAL Q6 selects (same user-facing text).
- **B)** صادق supplies a different exact Persian sentence for the S51-11 409 (agent pastes verbatim; no paraphrase).
- **C)** No new/changed Persian in S51-11: keep catalog as-is and only emit a code that already has a catalog entry (pairs with TECHNICAL Q6 option B).

**Trade-off**: A/C avoid new copy; B only if product wants different wording for the new settlement 409.

---

## End of clarify round

Agent stops here. Do not answer. Do not run `/speckit.plan`. Await بن / صادق / `develop`.
