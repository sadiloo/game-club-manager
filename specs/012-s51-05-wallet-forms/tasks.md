# Tasks: S51-05 Panel wallet forms

**Spec**: [spec.md](./spec.md) | **Plan**: [plan.md](./plan.md)  
**Status**: implement complete locally (Stage 3). Do not push / open PR.

## T1 — Plan-fix B1 + review notes
- [x] Record B1 Enter/Back/pick-row, multi-field all-errors, E2E primary-retry in `plan.md`

## T2 — `cp-layer.js` primitives (Q3 A + B1)
- [x] Field kinds: `money` / `number` / `text` / `textarea` / `select`
- [x] Multi-field validate-all + inline `aria-invalid` / `aria-describedby` + focus first
- [x] Real `cpPrompt`, real `cpPick` + U5 single-entry step/Back
- [x] `onDocKeyDown` B1; `setBusy` includes `[data-cp="back"]`
- [x] Zero S51-04 regression

## T3 — `index.html` CSS
- [x] `.cp-field`, suffix, error, select, pick-row, `.cp-back` only

## T4 — `app.js` migrations
- [x] F2 `walletTopUp` (C6, Q2/Q5/Q7/Q8)
- [x] F3 `walletCorrectTopUp` (C7–C9, Q4/Q9)
- [x] F9 `#mgrGiftBtn` (C10, Q1)
- [x] F15 `#mgrGiftCapBtn` (C11, Q6/Q9/Q10)

## T5 — Tests
- [x] `Scripts/s51-05-*.mjs` + `S51_05_*JsTests.cs`
- [x] `S51_05_WalletFormsHistoryE2eTests.cs` (M-14..M-18)
- [x] Update two `OperatorPanelE2eTests` wallet idempotency tests (primary retry after 503)

## T6 — Verify
- [x] Build Release
- [x] All jsdom (S51-04 + S51-05)
- [x] Playwright S51_05 + S51_04 + OperatorPanelE2eTests
- [x] PackageRemoval* 59/59
- [x] Empirical M-01..M-48 kill table
- [x] LF hygiene; local commit; no push
