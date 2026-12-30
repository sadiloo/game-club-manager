# Tasks: S51-07 Operator panel member & settings forms (F10, F11, F12, F13, F14, F17)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md) + clarify Q1–Q14 locked  
**Branch**: `cursor/s51-07-member-settings-forms`  
**Status**: tasks written — **do not implement** until `APPROVED: implement specs/015-s51-07-member-settings-forms` and review locks mutants from `plan.md`.  
**Rule**: TDD — **RED tests first**, then GREEN `cp-layer.js` + `app.js` + `index.html` CSS/label. Zero C# product / Billing / EF / Kiosk / Guard / Shell / CI / `package*.json`. Zero invented Persian. Zero push / PR this stage. Zero new Playwright (C11).

---

## Phase 0 — Gate (before any product edit)

- [ ] T000 Confirm `APPROVED: implement specs/015-s51-07-member-settings-forms` + review-locked mutant list present
- [ ] T001 [P] Re-read allow-list / forbidden list in `plan.md`; confirm working tree has no accidental `src/**` or `tests/**` edits from Stage 1–2

---

## Phase 1 — RED tests (no product green yet)

### T1 `cp-layer` gap selftests — `Scripts/s51-07-cp-layer-selftest.mjs` + `S51_07_CpLayerJsTests.cs`

- [ ] T1.1 Money `negative: true`: empty → `null`; `0` → `0`; positive digits → `-n`; typed `-` / format fail inline; fixed `U+2212` prefix present (C4 / Gap A) — expect RED
- [ ] T1.2 Radios F4 non-regression: no `value` → primary disabled until click; subtitle/id span still rendered (C9)
- [ ] T1.3 Radios F12-style: `value` preselect enables primary; group label/helper; `hideId`/no subtitle; `onChange`/`visibleWhen` toggles sibling fields (C5 / Gap B)
- [ ] T1.4 `options.validate` per-field: `{ debtToman: "…" }` → field `showError`; `{ _form: "…" }` → server-error box; blocks submit (Gap C)
- [ ] T1.5 Jalali date row: leading-zero month/day; leap/non-leap Esfand; Q2 A year out-of-range → `تاریخ درست نیست.`; >2-digit m/d rejected (C6 / Gap D)
- [ ] T1.6 `cpCustom`/`cpDialog`: busy locks inputs/cancel/Esc/scrim; cancel/Back resolve without success; F14-only wide class at ≥768 (Q7 A / Q10 A) — expect RED
- [ ] T1.7 XSS: hostile title/body/error → `textNode` only (C2 / SEC-U1)
- [ ] T1.8 Confirm Q11 A: selftests do **not** require a new ERROR_MAP

### T2 Flow selftests — `Scripts/s51-07-member-settings-flows-selftest.mjs` + `S51_07_MemberSettingsFlowsJsTests.cs`

Harness loads `cp-layer.js` + instrumented `app.js` / DOM. Assert fetch spies. Expect RED until Phase 2. Use `await until(...)` for post-close async.

- [ ] T2.1 F10 unlinked → `showError("عضو پیوسته نیست.")` + no sheet (C3)
- [ ] T2.2 F10 all empty / sole `debtToman=0` → `دست‌کم یک خانه را پر کنید.` + 0 POST (Q3 A)
- [ ] T2.3 F10 `realToman>0` + `debtToman>0` → debt field error + 0 POST; gift+debt both >0 **allowed** (Q14 A)
- [ ] T2.4 F10 omit blanks; omit `debtToman` when 0; positive debt sent positive; POST ints `typeof==="number"`; success → `refreshWalletBalance` **no toast**; cancel → 0 POST (C3 / Q3 A / Q6 A)
- [ ] T2.5 F11 empty → `{ floorToman: null }`; `0` → `0`; `۵۰٬۰۰۰` → `-50000`; toast `سقف نسیه ذخیره شد.`; cancel → 0 PUT (C4 / Q5 A)
- [ ] T2.6 F12 GET fail → page `showError` + no sheet (Q12 A)
- [ ] T2.7 F12 percent empty/range; `day_window` shows days/anchor; non-day_window PUT uses `windowDays ?? 1` / `anchor || "on_and_after"`; restore on switch back (Q4 A / Q8 A); toast; cancel 0
- [ ] T2.8 F13 `!linked` silent return + 0 HTTP (Q6 A); invalid/out-of-range year → `تاریخ درست نیست.` + 0 PUT (Q2 A); valid PUT ints + toast; cancel 0 (C6 / Q5 A)
- [ ] T2.9 F14 GET fail → load error + retry; primary disabled; empty state; add-row Q9 B defaults; all-errors-at-once + summary `{n}`; Enter does not submit; Ctrl/Cmd+Enter saves; PUT trimmed array ints; toast; cancel 0 (C7)
- [ ] T2.10 F17 prefill `0` + `selectOnFocus`; empty rejected `مبلغ را وارد کنید.`; accept `0`; cancel → 0 POST; POST `{ openingFloatToman }` int → `refreshShiftState`; **no toast** (Q1 B / C8)
- [ ] T2.11 Busy: F10/F11/F12/F13/F14/F17 double primary → 1 request; 4xx keeps layer + values (C2)
- [ ] T2.12 Native dialog spy: `prompt`/`alert`/`confirm` never called from F10–F14/F17 (C1)
- [ ] T2.13 SHF-11 / F16 / internet-confirm handlers untouched (spot-check still native where expected) (C10)

### T3 Playwright

- [ ] T3.1 [P] **No Playwright changes** — confirm `OperatorPanelE2eTests` still has zero drivers for the six buttons; leave `#confirmBtn` Dialog alone (C11)

**Checkpoint**: Phase 1 tests exist and fail for the right reasons (RED). No silent skip.

---

## Phase 2 — GREEN product (allow-list only)

### P2 `cp-layer.js` gaps

- [ ] P2.1 Gap A: `negative: true` money parse/render (C4)
- [ ] P2.2 Gap B: radios label/helper/preselect/`onChange`/`visibleWhen`/`hideId` without breaking F4 (C5 / C9)
- [ ] P2.3 Gap C: per-field + `_form` from `options.validate` (C3 / C6)
- [ ] P2.4 Gap D: Jalali date row + Q2 A year bounds (C6)
- [ ] P2.5 Gap E: `cpCustom`/`cpDialog` host + busy/history/focus-trap (Q7 A)
- [ ] P2.6 Confirm Q11 A: **no** new ERROR_MAP
- [ ] P2.7 Re-run `s51-02` / `s51-04-*` / `s51-05-*` / `s51-06-*` / `s51-show-error-code` — green (C9)

### P3 `app.js` migrations

- [ ] P3.1 F10 `mgrOpeningBtn` → `cpForm` (C3 / Q3 A / Q6 A / Q14 A)
- [ ] P3.2 F11 `mgrFloorBtn` → `cpPrompt` negative (C4 / Q5 A)
- [ ] P3.3 F12 `mgrBirthdayBtn` → GET + `cpForm` radios/visibleWhen (C5 / Q4 A / Q8 A / Q12 A)
- [ ] P3.4 F13 `mgrCustBirthdayBtn` → silent !linked + jalali row (C6 / Q2 A / Q5 A / Q6 A)
- [ ] P3.5 F14 `mgrLadderBtn` → `cpCustom` editor (C7 / Q7 A / Q9 B / Q10 A)
- [ ] P3.6 F17 `openShiftBtn` → `cpPrompt` required prefill 0 (C8 / Q1 B); leave `:2086+` alone
- [ ] P3.7 Verify zero `window.prompt` remain in the six handlers; F16 / internet confirm unchanged

### P4 `index.html`

- [ ] P4.1 Scoped CSS: `.cp-neg-prefix`, `.cp-date-row`, `.cp-ladder-*`, F14-only `@media (min-width: 768px)` width 560 (Q7 A / Q10 A)
- [ ] P4.2 Q13 A: `#mgrLadderBtn` label → `جدول سطح‌ها` (drop `(JSON)`)

### P5 Tests green

- [ ] P5.1 All `s51-07-*.mjs` green via `NodeScriptRunner`
- [ ] P5.2 Prior S51-02/04/05/06/show-error-code selftests green
- [ ] P5.3 `dotnet build tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj` — 0 warnings / 0 errors (C11)

**Checkpoint**: Phase 1 killers green; allow-list-only diff.

---

## Phase 3 — Full verification + mutant kill

- [ ] V1 `scripts/agent/build.sh` relevant projects / Release as CI would
- [ ] V2 Targeted: `s51-04` + `s51-05` + `s51-06` + `s51-07` jsdom
- [ ] V3 Full: `scripts/agent/test.sh all` (net10.0) once at end
- [ ] V4 Empirically apply each **review-locked** mutant → killer RED → restore; record in `red-green-log.md` / mutant table when Stage 3 runs
- [ ] V5 LF hygiene on touched files; local commit; **no push** until develop/GO says so

---

## Mutant → killer map (fill after review locks IDs)

| Locked mutant (from plan candidates) | Killer task |
| --- | --- |
| _(review fills)_ | _(map to T1.*/T2.*)_ |

---

## Stop

**HARD STOP before implement in this Stage 2 commit.** Phase 0–3 execute only after `APPROVED: implement` + locked mutants.
