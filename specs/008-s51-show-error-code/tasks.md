# Tasks: S51 show-error-code setting

**Input**: `specs/008-s51-show-error-code/` (spec + plan + clarify locked)  
**Branch**: `cursor/s51-show-code`  
**GO**: APPROVED: implement specs/008-s51-show-error-code (صادق via بن, 2026-12-16 23:39 Tehran, plain Auto)

## Format

`- [ ] Txxx [P?] [USx] Description` with exact paths. TDD: each behaviour has RED before GREEN.

---

## Phase 1: Locked mutants + scaffolding docs

- [x] T001 Write `specs/008-s51-show-error-code/mutants.md` with LOCKED M-DEFAULT-ON … M-LABEL-WRONG and killing tests
- [x] T002 [P] Create `specs/008-s51-show-error-code/red-green-log.md` header for this implement run

---

## Phase 2: Domain format helper (US2 / C2 C3 C7) — RED then GREEN

- [x] T010 [US2] RED: unit tests for `OperatorErrorDisplay.Format` — OFF identity, ON approved example byte-exact, C7 missing/empty code — `tests/GameClub.Server.Tests/S51_ShowErrorCodeFormatTests.cs`
- [x] T011 [US2] GREEN: add `src/GameClub.Server/Operator/OperatorErrorDisplay.cs` implementing SHOW_CODE_FORMAT + C7
- [x] T012 [US2] RED→GREEN: jsdom selftest BT-C2 / BT-C3 / BT-C7 via `api()` — `tests/GameClub.Server.Tests/Scripts/s51-show-error-code-selftest.mjs` + `S51_ShowErrorCodeJsTests.cs`; implement `formatOperatorErrorDisplay` + wire in `app.js` `api()`

---

## Phase 3: Persistence + auth (US1 US3) — RED then GREEN

- [x] T020 [US1] RED: entity default OFF — `tests/GameClub.Server.Tests/S51_ShowErrorCodeSettingsTests.cs`
- [x] T021 [US1] GREEN: `BranchCafeSettingsEntity.ShowErrorCode` default false + EF migration `008S51ShowErrorCode` with DB default false
- [x] T022 [US1][US3] RED→GREEN: GET `shift/state` includes `showErrorCode:false`; Manager PUT persists; Operator PUT 403 — extend service + `SettingsRequest`; controller delegates only
- [x] T023 [US2] RED→GREEN: BT-C4 API JSON unchanged ON vs OFF (no ApiMiddleware edits)

---

## Phase 4: Panel settings UI (US2 / Q4)

- [x] T030 [US2] RED→GREEN: checkbox label «نمایش کد خطا», no helper; load/save via state/settings — `index.html` + `app.js` `refreshCafeSettingsUi` / `saveCafeSettingsBtn`

---

## Phase 5: Free-idle regression + mutants

- [x] T040 RED→GREEN: free-idle fetch path unchanged when setting ON (M-FREEIDLE-TOUCHED) — extend js selftest or dedicated assert
- [x] T041 Run mutant kill script `specs/008-s51-show-error-code/run-mutants.sh` for all LOCKED mutants; record table

---

## Phase 6: Verification

- [x] T050 Merge `origin/main` (no rebase)
- [x] T051 Final-newline scan; Release builds net10 (+ net48 compile where applicable); full affected tests; PackageRemoval* 59/59
- [x] T052 Local commit + `/opt/cursor/artifacts/s51-show-code-impl.bundle` — no push/PR

## Checkpoint

Implement complete when T001–T052 done and report evidence pasted.
