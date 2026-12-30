# Tasks: S51-06 Panel bill & payment-line forms (F1, F5, F6, F7, F8)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md) + clarify Q1–Q13 locked  
**Branch**: `cursor/s51-06-bill-payment-forms`  
**Status**: tasks written — **do not implement** until `APPROVED: implement specs/014-s51-06-bill-payment-forms` and review locks mutants from `plan.md`.  
**Rule**: TDD — **RED tests first**, then GREEN `cp-layer.js` + `app.js` (+ minimal `index.html` CSS if needed). Zero C# product / Billing / Lane 2 / EF / Kiosk / Guard / Shell / CI / `package*.json`. Zero invented Persian. Zero push / PR this stage.

---

## Phase 0 — Gate (before any product edit)

- [ ] T000 Confirm `APPROVED: implement specs/014-s51-06-bill-payment-forms` + review-locked mutant list present
- [ ] T001 [P] Re-read allow-list / forbidden list in `plan.md`; confirm working tree has no accidental `src/**` or `tests/**` edits from Stage 1–2

---

## Phase 1 — RED tests (no product green yet)

### T1 `cp-layer` gap selftests — `Scripts/s51-06-cp-layer-selftest.mjs` + `S51_06_CpLayerJsTests.cs`

- [ ] T1.1 Optional `select` + empty `items` + `required: false` → primary **enabled**; submit yields blank/omitted value (Q2 A / Q13 A) — expect RED on current `ctl.empty`
- [ ] T1.2 Optional `select` with items + blank option `بدون انتخاب` / `""` default → submit omits card id (Q2 A / Q12 C)
- [ ] T1.3 Required `select` empty items still disables primary (F2 non-regression)
- [ ] T1.4 Danger `cpForm`: initial focus is `[data-cp="cancel"]` (Q6 A) — expect RED on current `focusFormInitial`
- [ ] T1.5 Danger `cpForm`: Enter in textarea = newline; Enter on primary submits; Enter on non-primary input does **not** submit (Q6 A)
- [ ] T1.6 `selectOnFocus: true` selects prefilled input text once on initial focus (Q9 A) — expect RED
- [ ] T1.7 XSS: hostile `body` / option / error → `textContent` only (SEC-U1)

### T2 Flow selftests — `Scripts/s51-06-bill-flows-selftest.mjs` + `S51_06_BillFlowsJsTests.cs`

Harness loads shipped `cp-layer.js` + instrumented `app.js` patterns (or equivalent DOM harness). Assert fetch spies / draft state. Expect RED until Phase 2.

- [ ] T2.1 F1 `ServiceCustom`: opens layer (no `prompt`); invalid/`0`/cancel → 0 POST; valid → POST `{ catalogItemId, customAmountToman }` with `typeof === "number"` (C5, C3, C4)
- [ ] T2.2 F1 non-custom: still immediate POST, no layer (C5)
- [ ] T2.3 F5 Cash/Card: `positive: true`; `0` → inline `مبلغ باید عدد صحیح مثبت باشد.` + 0 draft push (Q1 B)
- [ ] T2.4 F5 remaining: `lastBillCollectibleToman` set by `renderBill`; prefill + Persian helper when `> 0`; helper hidden when `0` (Q4 B / Q8 A / Q9 A)
- [ ] T2.5 F5 Wallet: no-link → `showError` + no layer; GET wallet then body `موجودی کیف پول: {fa} تومان`; no cap; GET fail → no layer / 0 push (Q3 B / Q10 A)
- [ ] T2.6 F5 C2C: blank default; empty cards primary enabled; omit `destinationCardId` / `reference` when blank (Q2 / Q12 / Q13)
- [ ] T2.7 F5 anti-U9: add → ≤1 `/bill/preview`; delete → ≤1; empty draft → 0; `renderBill` does not call `renderPaymentLines` (C8 / Q7 A)
- [ ] T2.8 F5 cancel any method → 0 push + 0 preview (C4)
- [ ] T2.9 F6: empty invoice → `شمارهٔ فاکتور را وارد کنید.` + no layer; danger focus cancel; empty reason 0 POST; valid → POST `{ reason }` trimmed; success text `باطل شد.` (C9 / Q5 / Q6)
- [ ] T2.10 F7: empty/format/tooLong/`0` exact errors; POST `{ minutes }` number; cancel 0 POST (C10)
- [ ] T2.11 F8: positive money; POST `{ amountToman }` number; cancel 0 POST (C11)
- [ ] T2.12 F1/F6/F7/F8 busy: double primary → 1 request; 4xx keeps layer + input (C2)
- [ ] T2.13 Native dialog spy: `prompt`/`alert`/`confirm` never called from F1/F5/F6/F7/F8 (C1)

### T3 Playwright RED updates — `OperatorPanelE2eTests.cs` (6× `#addC2cLineBtn`)

- [ ] T3.1 Replace `page.Dialog` handlers with cp-layer fill/submit for each of the six tests (lines ~159–170, 1272–1283, 1435–1446, 1628–1639, 1743–1754, 1869–1906); keep prior billing asserts; expect RED until F5 C2C green
- [ ] T3.2 [P] Optional: add F5/F6 390/≥600 layout + Back cancel Chromium checks **only if** C13 optional path is taken

**Checkpoint**: Phase 1 tests exist and fail for the right reasons (RED). No silent skip.

---

## Phase 2 — GREEN product (allow-list only)

### P2 `cp-layer.js` gaps

- [ ] P2.1 Gap 1: optional select empty/blank does not disable primary; blank value → omit (Q2 A / Q13 A); required empty still disables
- [ ] P2.2 Gap 2: `focusFormInitial` + `onDocKeyDown` form+danger matrix (Q6 A)
- [ ] P2.3 Gap 3: `selectOnFocus: true` → `input.select()` once (Q9 A)
- [ ] P2.4 Confirm Q11 A: **no** new ERROR_MAP / §5.6الف port
- [ ] P2.5 Re-run `s51-04-*.mjs` + `s51-05-*.mjs` — green (non-regression)

### P3 `app.js` migrations

- [ ] P3.1 Add `lastBillCollectibleToman` assign in `renderBill` (Q8 A)
- [ ] P3.2 F1 `addCatalogLine` → `cpPrompt` (C5)
- [ ] P3.3 F5 Cash/Card/Wallet/C2C → `cpPrompt`/`cpForm`; remove `promptAmount`; Q1 B `positive: true`; remaining helper/prefill; wallet GET+body (C6–C7 / Q3–Q4 / Q9–Q10 / Q12)
- [ ] P3.4 F5 `del.onclick`: remove duplicate `refreshBillPreview()` (Q7 A)
- [ ] P3.5 F6 void danger `cpForm` (C9 / Q5 / Q6)
- [ ] P3.6 F7 prepaid duration `cpPrompt` number (C10)
- [ ] P3.7 F8 prepaid amount `cpPrompt` money (C11)
- [ ] P3.8 Verify zero `window.prompt`/`alert`/`confirm` remain in F1/F5/F6/F7/F8 call sites

### P4 CSS (only if needed)

- [ ] P4.1 Minimal `.cp-*` tweak in `index.html` if gap UI needs it; **do not** add `cp-layer.css` unless review requires

### P5 Tests green

- [ ] P5.1 All `s51-06-*.mjs` green via `NodeScriptRunner`
- [ ] P5.2 Six updated `OperatorPanelE2eTests` C2C green (zero `page.Dialog`)
- [ ] P5.3 Optional Chromium F5/F6 checks green if added

**Checkpoint**: Phase 1 killers green; allow-list-only diff.

---

## Phase 3 — Full verification + mutant kill

- [ ] V1 `scripts/agent/build.sh` relevant projects / Release as CI would
- [ ] V2 Targeted: `s51-04` + `s51-05` + `s51-06` jsdom + updated Playwright set
- [ ] V3 Full: `scripts/agent/test.sh all` (net10.0) once at end
- [ ] V4 Empirically apply each **review-locked** mutant → killer RED → restore; record in `red-green-log.md` / mutant table when Stage 3 runs
- [ ] V5 LF hygiene on touched files; local commit; **no push** until develop/GO says so

---

## Mutant → killer map (fill after review locks IDs)

| Locked mutant (from plan candidates) | Killer task |
| --- | --- |
| _(review fills)_ | _(map to T1.*/T2.*/T3.*)_ |

---

## Stop

**HARD STOP before implement in this Stage 2 commit.** Phase 0–3 execute only after `APPROVED: implement` + locked mutants.
