# Tasks: S51-17 Operator panel «رمزهای کیوسک» (kiosk-pw slice B)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md) + clarify Q1–Q7 locked (**بن**, 2026-12-19 20:06 Tehran, `ask-jbkrse`)  
**Branch**: `cursor/s51-17-panel-kiosk-passwords`  
**Status**: tasks written — **do not implement** until `APPROVED: implement specs/016-s51-17-panel-kiosk-passwords` and review locks mutants from `plan.md`.  
**Rule**: TDD — **RED tests first**, then GREEN `app.js` + `index.html` CSS only. **Zero** `cp-layer.js` (Q6 A). **Zero** C# product / EF / CI / `package*.json`. Zero invented Persian. Zero push / PR this stage. Playwright only in **new** `S51_17_KioskPasswordsPanelE2eTests.cs` (Q7 A).

---

## Phase 0 — Gate (before any product edit)

- [ ] T000 Confirm `APPROVED: implement specs/016-s51-17-panel-kiosk-passwords` + review-locked mutant list present
- [ ] T001 [P] Re-read allow-list / forbidden list in `plan.md`; confirm working tree has no accidental `src/**` or `tests/**` edits from Stage 1–2
- [ ] T002 [P] Confirm Q1–Q7 A still match `spec.md` § Clarifications (`ask-jbkrse`)

---

## Phase 1 — RED tests (no product green yet)

### T1 jsdom selftests — `Scripts/s51-17-kioskpw-selftest.mjs` (+ optional split files) + `S51_17_KioskpwJsTests.cs`

Harness loads `index.html` CSS + instrumented `app.js` (and existing `cp-layer.js` unchanged for panel boot if required by harness). Assert fetch spies / AbortController. Expect RED until Phase 2.

- [ ] T1.1 [P] [US1] Manager/Owner: `kioskpwRefreshForRole` mounts `#kioskPasswordsSection` after `#pllIpLocksSection` (else last child); one GET; Operator: no section + 0 GET (C1, Q1 A, Q3 A)
- [ ] T1.2 [P] [US4] GET loading hides cards + `kioskpw.loading`; offline → `offlinePanel` + retry; other HTTP → `readFail` + retry; retry → loading → GET (C2, Q5 A)
- [ ] T1.3 [P] [US1] All 4 `managerSet`/`operatorSet` badge/button combos; timestamps absent; no «رمز فعلی»; no confirm dialog; no chip row (C3, Q4 A)
- [ ] T1.4 [US3] Validation order empty→short→charset; reject-only spaces & Persian digits unchanged; repeat empty/mismatch; blur mismatch; dual errors; 0 PUT until valid (C4)
- [ ] T1.5 [P] [US3] Caps Lock advisory; Persian layout advisory; cross-card `mustDiffer` Warning does **not** block PUT (C4)
- [ ] T1.6 [P] [US1] Eye toggles + aria-labels; section/card a11y roles; badge icons `aria-hidden` (C5)
- [ ] T1.7 [US3] Busy: only saving card disabled; other card editable; double primary → 1 PUT; AbortError → `cp.err.timeout` keeps values (C6, Q2 A, Q5 A)
- [ ] T1.8 [US1] 204: payload `{ newPassword }` only; clear fields/eyes; badge Free; `kioskpw.saved`; no toast; focus button (C7)
- [ ] T1.9 [US4] PUT 400 `kiosk_passwords_must_differ` under «رمز تازه»; other 400 Persian/fallback; 401/500 → generic; badge unchanged; `#error` empty (`suppressError`) (C8, Q2 A)
- [ ] T1.10 [US4] GET/PUT 403 → wipe secrets + `kioskpw.err.role` + no retry (C1/C8)
- [ ] T1.11 [P] Secret hygiene spies: password never in URL / localStorage / sessionStorage / console (C7)
- [ ] T1.12 [P] XSS: server message `<img onerror=...>` rendered via textContent only (C9)

### T2 Playwright E2E — `S51_17_KioskPasswordsPanelE2eTests.cs` only (Q7 A)

- [ ] T2.1 [US1] Manager (and Owner if parameterised) create both passwords against real API → 204, badges Free, reload persistence (C10)
- [ ] T2.2 [US2] Replace existing password: no confirm dialog; no current-password field (C3)
- [ ] T2.3 [US4] Force same password both roles → UI shows `kiosk_passwords_must_differ` under «رمز تازه» (C8)
- [ ] T2.4 [US1] Operator login: zero `#kioskPasswordsSection`; API GET as Operator still 403 (C1)

**Checkpoint**: Phase 1 tests exist and fail for the right reasons (RED). No silent skip. `OperatorPanelE2eTests.cs` untouched.

---

## Phase 2 — GREEN product (allow-list only)

### P1 `index.html` CSS

- [ ] P1.1 Scoped `.kioskpw-*` (or equivalent) styles: section, cards, fields `dir=ltr`, eye 44×44, badges Free/Pause, spinner, Danger/Warning inline, result Free/Danger, busy disabled, desktop max-width 440 (Ui/Ux §5)
- [ ] P1.2 Confirm **no** chip-row markup/CSS for «کاربران» (Q4 A)

### P2 `app.js` — lifecycle + transport

- [ ] P2.1 Add state + `KIOSKPW_COPY` constants (plan boundaries)
- [ ] P2.2 `kioskpwIsMgrRole` / `kioskpwEnsureUi` / `kioskpwDestroyUi` / `kioskpwRefreshForRole` (Q1 A / Q3 A / C1)
- [ ] P2.3 `kioskpwShowForbidden` mid-session 403 wipe (C1)
- [ ] P2.4 `kioskpwTimeoutMs` / `kioskpwWithTimeout` / `kioskpwApi` (`suppressError: true`, signal) (Q2 A)
- [ ] P2.5 `kioskpwClassifyError` + local `kioskpwIsPersianText` (Q5 A / C8; **no** `cp-layer.js`)
- [ ] P2.6 Hook `kioskpwRefreshForRole` beside `pllRefreshForRole` at login + `refreshCafeSettingsUi`

### P3 `app.js` — cards, validation, save

- [ ] P3.1 `kioskpwLoadStatus` loading / error / retry / render (C2)
- [ ] P3.2 `kioskpwRenderCards` / badges / fields / eyes / a11y (C3 / C5) — **no** current-password, **no** timestamps, **no** confirm
- [ ] P3.3 `kioskpwValidateNew` / `ValidateRepeat` / `ValidateCard` / blur / cross-card / caps / persian advisories / clear-on-input (C4)
- [ ] P3.4 `kioskpwSaveRole` busy independence + PUT `{ newPassword }` (C6 / C7)
- [ ] P3.5 `kioskpwApplyPutSuccess` / `kioskpwApplyPutError` (C7 / C8)
- [ ] P3.6 Safe text helpers only — audit zero dynamic `innerHTML` in kioskpw paths (C9)

### P4 Tests green

- [ ] P4.1 All `s51-17-*.mjs` green via `NodeScriptRunner`
- [ ] P4.2 Prior `s51-02` / `s51-04-*` / `s51-05-*` / `s51-06-*` / `s51-07-*` / `s51-show-error-code` selftests green
- [ ] P4.3 Playwright `S51_17_KioskPasswordsPanelE2eTests` green (Linux CI Chromium path)
- [ ] P4.4 `dotnet build tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj` — 0 warnings / 0 errors (C10)
- [ ] P4.5 Diff allow-list check: only `app.js` + `index.html` + new tests + specs; **no** `cp-layer.js`, **no** `src/**/*.cs`, **no** `OperatorPanelE2eTests.cs`, **no** `package*.json`

**Checkpoint**: Phase 1 killers green; allow-list-only diff.

---

## Phase 3 — Full verification + mutant kill

- [ ] V1 `scripts/agent/build.sh` relevant projects / Release as CI would
- [ ] V2 Targeted: `s51-17` jsdom + Playwright filter for `S51_17_KioskPasswordsPanelE2eTests`
- [ ] V3 Full: `scripts/agent/test.sh all` (net10.0) once at end
- [ ] V4 Empirically apply each **review-locked** mutant → killer RED → restore; record when Stage 3 runs
- [ ] V5 LF hygiene on touched files; local commit; **no push** until develop/GO says so

---

## Mutant → killer map (fill after review locks IDs)

| Locked mutant (from plan candidates) | Killer task |
| --- | --- |
| _(review fills)_ | _(map to T1.*/T2.*)_ |

---

## `/speckit.analyze` checklist (Stage 2 — completed in this commit)

| Check | Result |
| --- | --- |
| C1–C12 still verbatim; Q1–Q7 only fill slots | PASS |
| Q1 A ↔ plan insertAfter `#pllIpLocksSection` ↔ tasks T1.1 / P2.2 | PASS |
| Q2 A ↔ `suppressError` + AbortController GET/PUT ↔ T1.7 / T1.9 / P2.4 | PASS |
| Q3 A ↔ dynamic ensure/destroy; CSS in `index.html` ↔ P1 / P2.2 | PASS |
| Q4 A ↔ no chip row ↔ T1.3 / P1.2 | PASS |
| Q5 A ↔ AbortError/timeout, TypeError/offline, HTTP/readFail|C8 ↔ T1.2 / T1.7 / P2.5 | PASS |
| Q6 A ↔ zero `cp-layer.js` ↔ allow-list / P4.5 | PASS |
| Q7 A ↔ new E2E file only ↔ T2.* | PASS |
| No «رمز فعلی» / no confirm / timestamps hidden | PASS |
| Persian table matches Ui/Ux v2.2 §14 + criteria | PASS |
| Server endpoints read-only; zero C# product | PASS |
| Mutant candidates name exact `kioskpw*` boundaries | PASS |
| Blockers / contradictions | **0** |

---

## Stop

**HARD STOP before implement in this Stage 2 commit.** Phase 0–3 execute only after `APPROVED: implement` + locked mutants.
