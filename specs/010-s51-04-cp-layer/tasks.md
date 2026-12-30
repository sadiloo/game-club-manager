# Tasks: S51-04 cp-layer + Back/history + non-money flows

**Input**: `specs/010-s51-04-cp-layer/` (spec + plan with B1–B4/N1–N9 + clarify Q1–Q15)  
**Branch**: `cursor/s51-04-cp-layer`  
**APPROVED**: implement  
**Locked mutants**: `uploads/mutants.md` sha256 `4540a38cb9306eff0fdb6c0de5a4092859748f788530e02588d5cd5dfc35682c` — **83** instances.

## Format

Strict TDD: **RED** before **GREEN**. Zero invented Persian. Behavioural proof only (C17).

### Locked copy (assert verbatim)

See `spec.md` § Clarifications Q2 + C13 F19 + C6/C12/C14 strings in `plan.md`.

---

## Phase 0 — Docs

- [x] T001 Tighten `plan.md` for B1–B4 + N1–N9
- [x] T002 Write `mutants.md` (83 ids) + `red-green-log.md` header

---

## Phase 1 — Pure helpers RED → GREEN (C10/C11)

Target: `tests/GameClub.Server.Tests/Scripts/s51-04-helpers-selftest.mjs` + `S51_04_HelpersJsTests.cs`  
Prod: `cp-layer.js` helpers

- [x] T010 **RED/GREEN** money table → kill **M-MONEY-GROUPING**, **M-MONEY-DIGITS**, **M-MONEY-LEADING-ZERO**, **M-MONEY-15**, **M-MONEY-REASON**, **M-MONEY-ZERO-POSITIVE**
- [x] T011 **RED/GREEN** int table → **M-INT-LEADING-ZERO**, **M-INT-SEPARATOR**
- [x] T012 **RED/GREEN** Jalali leap/Esfand incl. ≥1497 (N1) → **M-JALALI-LEAP**, **M-JALALI-ESFAND**

---

## Phase 2 — Layer chrome / a11y / busy / toast / history RED → GREEN (C1–C9, C15)

Target: `Scripts/s51-04-cp-layer-selftest.mjs` + Playwright `S51_04_CpLayerHistoryE2eTests.cs`  
Prod: `cp-layer.js` + `index.html` CSS/container

- [x] T020 Layout 600 / sheet / RTL / overflow → **M-BP-600**, **M-BP-SHEET-ALL**, **M-OVERFLOW-390**, **M-RTL-PRIMARY-SIDE**, **M-TOAST-POSITION**
- [x] T021 Safe text XSS → **M-XSS-TEXT**, **M-TOAST-A11Y-SAFE**
- [x] T022 Keyboard one listener / Esc / Enter danger / Enter field → **M-KEY-LISTENER-STACK**, **M-ESC-NOOP**, **M-ENTER-DANGER-CONFIRMS**, **M-ENTER-FIELD-SUBMIT**
- [x] T023 Focus danger/alert/trap/restore → **M-FOCUS-DANGER-PRIMARY**, **M-FOCUS-ALERT-OK**, **M-FOCUS-TRAP**, **M-FOCUS-RESTORE**
- [x] T024 Cancel/scrim/scroll → **M-CANCEL-SENDS** (partial), **M-SCRIM-NOCLOSE**, **M-SCROLL-LOCK** (+ N4 queued scroll)
- [x] T025 Busy double/close/aria/timeout (N7 hook) → **M-BUSY-DOUBLE**, **M-BUSY-CLOSE-PATHS**, **M-BUSY-ARIA**, **M-BUSY-TIMEOUT**
- [x] T026 Errors hybrid → **M-ERR-IN-LAYER**, **M-ERR-ENGLISH**, **M-ERR-PERSIAN-PASS**, **M-ERR-STAY-OPEN** (+ N9)
- [x] T027 One layer queue → **M-ONE-LAYER-QUEUE**
- [x] T028 History Chromium (B1–B3) → **M-HIST-PUSH**, **M-HIST-BACK-LEAVE**, **M-HIST-DEAD-ENTRY**, **M-HIST-FLAG-RACE**, **M-HIST-BUSY-BACK**, **M-HIST-CYCLES**, **M-HIST-QUEUE-HANDOFF**, **M-HIST-RELOAD-REOPEN**, **M-HIST-FORWARD-REOPEN**, **M-TOAST-HISTORY**, **M-PAIR-HISTORY**
- [x] T029 Toast lifetime/replace (N6) → **M-TOAST-LIFETIME**, **M-TOAST-REPLACE**
- [x] T030 Stubs no history (N8) → covered under history/toast (no push)

---

## Phase 3 — Flow wiring RED → GREEN (C12–C14)

Target: `Scripts/s51-04-flows-selftest.mjs` + E2E F4 updates  
Prod: `app.js` (named flows only)

- [x] T040 F4 prompt gone / warning / filters / empty / fault / payload / success / errors → **M-F4-*** (all F4 mutants incl. N2/N3)
- [x] T041 OQ-15 five confirms copy/routes/cancel/success → **M-CONF-MISSING**×5, **M-CONF-COPY**, **M-CONF-NAME**, **M-CONF-ROUTE**, **M-DEL-ID** (N5), **M-CONF-CANCEL-STATE**, **M-CONF-SUCCESS-REFRESH**, **M-CONF-NOT-ADDED**
- [x] T042 Reject confirm-first + guard + layer timeout (B4) → **M-REJ-CONFIRM-FIRST**, **M-REJ-GUARD-KEPT**, **M-REJ-TIMEOUT-LAYER**
- [x] T043 Pairing alert → **M-PAIR-ERROR-LINE**, **M-PAIR-CONTENT**, **M-PAIR-STAYS**, **M-PAIR-FAIL**
- [x] T044 Update `OperatorPanelE2eTests.cs:906,:937` sheet pick (keep asserts)

---

## Phase 4 — Mutant kill + verify

- [x] T050 Inject each of 83 mutants; killer fails; revert; record in `mutants.md` (0 survivors)
- [x] T051 Build + full `GameClub.Server.Tests` + PackageRemoval 59/59 + LF scan
- [x] T052 Local commit only — **NO PUSH / NO PR**

---

## Mutant → task map (83)

| Mutants | Task |
| --- | --- |
| M-MONEY-* (6) | T010 |
| M-INT-* (2) | T011 |
| M-JALALI-* (2) | T012 |
| M-BP-*, M-OVERFLOW-390, M-RTL-*, M-TOAST-POSITION | T020 |
| M-XSS-TEXT, M-TOAST-A11Y-SAFE | T021 |
| M-KEY-*, M-ESC-*, M-ENTER-* | T022 |
| M-FOCUS-* | T023 |
| M-CANCEL-SENDS, M-SCRIM-*, M-SCROLL-* | T024 |
| M-BUSY-* | T025 |
| M-ERR-* | T026 |
| M-ONE-LAYER-QUEUE | T027 |
| M-HIST-*, M-TOAST-HISTORY, M-PAIR-HISTORY | T028 |
| M-TOAST-LIFETIME, M-TOAST-REPLACE | T029 |
| M-F4-* | T040 |
| M-CONF-*, M-DEL-ID | T041 |
| M-REJ-* | T042 |
| M-PAIR-* (except history) | T043 |
)
