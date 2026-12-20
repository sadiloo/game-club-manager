# Tasks: S51-13 + S51-14 Financial panel settings

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md) + locks B1 A / Q2/PC-1 A / PC-2 B / PC-3 A / T1–T5 A (**2026-12-20 01:24 Tehran**, `ask-f22wwj`)  
**Branch**: `cursor/s51-13-14-financial-panel-settings`  
**Status**: Stage 3 implement complete — local commit only (no push / no PR).  
**Rule**: TDD — **RED tests first**, then GREEN allow-list only. **Zero** `cp-layer.js` (**T2 A**). **Zero** Billing / bill services / EF / CI / `package*.json`. Zero invented Persian. Zero push / PR this stage. Playwright only in **new** `S51_13_14_PaymentAndSettingsE2eTests.cs`.

---

## Phase 0 — Gate (before any product edit)

- [x] T000 Confirm `APPROVED: implement specs/019-s51-13-14-financial-panel-settings` + review-locked mutant list present
- [x] T001 [P] Re-read allow-list / forbidden list in `plan.md`; working tree has no accidental `src/**` / `tests/**` edits from Stage 1–2
- [x] T002 [P] Confirm B1/Q2/PC-*/T1–T5 still match `spec.md` § Clarifications (`ask-f22wwj`)

---

## Phase 1 — RED tests (no product green yet)

### T1 jsdom — `Scripts/s51-13-payment-selftest.mjs` (+ optional splits) + `S51_13_*JsTests.cs`

Harness loads `index.html` + `cp-layer.js` (unchanged) + instrumented `app.js`. Expect RED until Phase 2.

- [x] T1.1 [P] [US1] Wallet draft + `shortRemainderToman > 0` shows group under wallet line with labels `پرداخت نقد` / `نسیه` / `باقی‌مانده: {n} تومان` (C2, B1 A, PC-2 B)
- [x] T1.2 [P] [US1] `allowWalletShortBalanceDebt === false` → نسیه disabled + `aria-disabled` + `f11.help`; cash selected; `settleShortRemainderAsDebt === false` (C2, MI-04)
- [x] T1.3 [P] [US1] `shortRemainderToman <= 0` or wallet line removed → group hidden; flag reset false (C2)
- [x] T1.4 [US1] Session confirm body includes `previewToken` + `settleShortRemainderAsDebt` (C3, MI-02)
- [x] T1.5 [US1] Buffet-only confirm body includes same fields on `…/buffet-only/{id}/confirm` (Q1, C3)
- [x] T1.6 [US1] `409 stale_preview` → catalog warning text; extras applied; exactly one preview POST; no auto-confirm (C3, PC-3 A, T5 A, MI-03)
- [x] T1.7 [US1] Confirm busy-lock → double-click = 1 POST (C3)
- [x] T1.8 [US1] Draft add/delete ≤1 `POST …/bill/preview`; render-from-preview = 0; radio flip no loop (C4, MI-01)
- [x] T1.9 [P] [US1] Buffet render pass-through keeps `previewToken` / short-remainder fields (Q1)
- [x] T1.10 [P] [US1] XSS: warning / dynamic amounts via textContent only (C5, MI-11)

### T2 jsdom — `Scripts/s51-14-settings-selftest.mjs` (+ optional splits) + `S51_14_*JsTests.cs`

- [x] T2.1 [P] [US2] `#mgrRoundingBtn` then `#mgrDiscountCapBtn` immediately after `#mgrBirthdayBtn` (T4 A)
- [x] T2.2 [P] [US2] Operator: buttons hidden/unusable; 0 GET rounding; 0 GET discount-cap (C6/C7, MI-06)
- [x] T2.3 [US2] F20 prefill from GET; PUT sends all 6 fields; `stepToman`/`walletMinBillToman` typeof number; `direction` `Up`|`Down` (C6, T3 A, MI-05)
- [x] T2.4 [US2] F20 deps: enabled off disables 2–5; applyToWallet off disables 5; debt toggle stays enabled; toast `تنظیم رند کردن ذخیره شد.` (C6)
- [x] T2.5 [US3] Discount-cap form locked copy; PUT `{ maxCombinedPercent: number }` to `/api/operator/members/settings/discount-cap`; toast locked; client rejects out-of-range (C7, Q2, T1 A, MI-07)
- [x] T2.6 [P] [US2/US3] Server errors inline; Back/busy contract; `#error` clean when suppress path used (C5)
- [x] T2.7 [P] Diff/harness: `cp-layer.js` untouched (T2 A)
- [x] T2.8 [P] With PLL + kioskpw + users present, those sections still intact after manager form open/close (MI-12)

### T3 Server xUnit — `S51_14_DiscountCapTests.cs`

- [x] T3.1 [P] [US3] Operator GET → 403; Operator PUT → 403 (C8, MI-08)
- [x] T3.2 [P] [US3] Reject `"50"`, `50.5`, `-1`, `101`, `null`, missing field → 400 `invalid_cap` (C8, MI-09)
- [x] T3.3 [P] [US3] Accept `0` and `100`; GET returns value; audit `settings.discount_cap` (C8)
- [x] T3.4 [US3] After PUT lowering cap, member bill with level+birthday discounts respects new cap (C8, MI-10)

### T4 Playwright — `S51_13_14_PaymentAndSettingsE2eTests.cs` only

- [x] T4.1 [US2/US3] Manager saves F20 rounding + discount-cap; values persist (C9)
- [x] T4.2 [US1] Operator settles short-wallet remainder (cash vs debt) (C9)
- [x] T4.3 [US1] `409` settings-changed warning + recompute + confirm updated bill; zero preview loop (C9)

**Checkpoint**: Phase 1 tests exist and fail for the right reasons (RED). No silent skip. `OperatorPanelE2eTests.cs` / `cp-layer.js` untouched.

---

## Phase 2 — GREEN product (allow-list only)

### P1 `index.html`

- [x] P1.1 Insert `#mgrRoundingBtn` («رند کردن مبلغ») and `#mgrDiscountCapBtn` («سقف مجموع تخفیف») immediately after `#mgrBirthdayBtn` (T4 A)
- [x] P1.2 Minimal CSS for remainder group / warn host if needed (390 wrap, ≥44px); **no** `content:` Persian; **no** PLL/kioskpw/users edits

### P2 `app.js` — S51-13 payment

- [x] P2.1 State: `lastPreviewToken`, `settleShortRemainderAsDebt`, short-remainder meta, `confirmBillInFlight`, preview-from-response guard (C3/C4)
- [x] P2.2 `storeBillPreviewMeta` + fix `renderBuffetOnlyCheckoutBill` pass-through (Q1)
- [x] P2.3 `renderPaymentLines` + `renderShortRemainderGroup` (B1 A, PC-2 B, C2); U9-safe preview calls (C4)
- [x] P2.4 `confirmBillPayments` session + buffet bodies; busy-lock (C3, Q1)
- [x] P2.5 `handleStalePreview409` catalog text + extras + one preview (PC-3 A, T5 A)
- [x] P2.6 Safe text helpers only — audit zero dynamic `innerHTML` on bill warn/remainder (C5)

### P3 `app.js` — S51-14 forms

- [x] P3.1 `F20_COPY` / `CAP_COPY` constants = locked Persian only
- [x] P3.2 F20 open/prefill/deps binder/PUT/toast (C6, T2 A, T3 A)
- [x] P3.3 Discount-cap open/prefill/validate/PUT/toast on members path (C7, Q2, T1 A)
- [x] P3.4 Role gating: Operator 0 GET / buttons unusable (C6/C7, MI-06)
- [x] P3.5 Wire `bindClick` for new buttons beside existing mgr handlers

### P4 Server O10

- [x] P4.1 `DiscountCapBody(JsonElement MaxCombinedPercent)` in `OperatorMemberControllers.cs` (C8)
- [x] P4.2 `GetCombinedDiscountCapAsync` → `EnsureManager()` (C8)
- [x] P4.3 `UpdateCombinedDiscountCapAsync(JsonElement)` strict parse via `ParseBirthdayPercent` (or equivalent) + persist + audit (C8)

### P5 Tests green

- [x] P5.1 All `s51-13-*.mjs` / `s51-14-*.mjs` green via `NodeScriptRunner`
- [x] P5.2 `S51_14_DiscountCapTests` green
- [x] P5.3 Prior panel selftests green (s51-04…s51-17 / login-lock as applicable)
- [x] P5.4 Playwright `S51_13_14_PaymentAndSettingsE2eTests` green
- [x] P5.5 `dotnet build tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj` — 0 warnings / 0 errors
- [x] P5.6 Diff allow-list check: only allowed product + new tests + specs; **no** `cp-layer.js`, **no** Billing/bill services, **no** `OperatorPanelE2eTests.cs`, **no** `package*.json`

**Checkpoint**: Phase 1 killers green; allow-list-only diff.

---

## Phase 3 — Full verification + mutant kill

- [x] V1 `scripts/agent/build.sh` relevant projects / Release as CI would
- [x] V2 Targeted: s51-13/14 jsdom + `S51_14_DiscountCapTests` + Playwright filter
- [x] V3 Full: `scripts/agent/test.sh all` (net10.0) once at end
- [x] V4 Empirically apply each **review-locked** mutant → killer RED → restore; record matrix
- [x] V5 Behavioural mutant self-enumeration vs MI-01..MI-12 + plan candidates; each locked mutant has a killer
- [x] V6 LF hygiene on touched files; local commit; **no push** until GO

---

## Mutant → killer map (fill after review locks IDs)

| Locked mutant | Killer |
| --- | --- |
| MI-01 / M-U9-RENDER | T1.8 |
| MI-02 / M-CONFIRM-OMIT | T1.4–T1.5 |
| MI-03 / M-409-AUTO | T1.6 |
| MI-04 / M-DEBT-ENABLE | T1.2 |
| MI-05 / M-F20-STRING | T2.3 |
| MI-06 / M-OP-GET | T2.2 |
| MI-07 / M-CAP-CLIENT | T2.5 |
| MI-08 / M-CAP-ROLE | T3.1 |
| MI-09 / M-CAP-STRICT | T3.2 |
| MI-10 / M-CAP-ENFORCE | T3.4 |
| MI-11 / M-XSS | T1.10 |
| MI-12 / M-REGRESS-ADMIN | T2.8 |
| T2 A / M-CP-LAYER | P5.6 |
| Evidence | M-01..M-20 empirical 20/20 KILLED (see Stage 3 report) |

---

## Task count summary

| Phase | Count (checkbox items) |
| --- | --- |
| Phase 0 | 3 |
| Phase 1 T1.* | 10 |
| Phase 1 T2.* | 8 |
| Phase 1 T3.* | 4 |
| Phase 1 T4.* | 3 |
| Phase 2 P1–P5 | 2 + 6 + 5 + 3 + 6 = 22 |
| Phase 3 V* | 6 |
| **Total** | **56** |

---

## `/speckit.analyze` checklist (Stage 2 — see [analyze.md](./analyze.md))

| Check | Result |
| --- | --- |
| C1–C10 intact; locks only fill slots | PASS |
| B1 A ↔ remainder always when short > 0 | PASS |
| Q2/PC-1 A ↔ locked cap copy | PASS |
| PC-2 B ↔ `پرداخت نقد` | PASS |
| PC-3 A ↔ catalog `stale_preview` | PASS |
| T1 A ↔ members discount-cap path | PASS |
| T2 A ↔ zero `cp-layer.js` | PASS |
| T3 A ↔ `Up`/`Down` | PASS |
| T4 A ↔ after `mgrBirthdayBtn` | PASS |
| T5 A ↔ extras + one preview | PASS |
| Blockers / contradictions | **0** (see analyze.md) |

---

## Stop

Stage 3 product + tests committed locally. **Do not push. Do not open a PR** until develop GO.
