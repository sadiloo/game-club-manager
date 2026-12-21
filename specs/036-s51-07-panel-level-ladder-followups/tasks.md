# Tasks: S51-07 panel level-ladder follow-ups FU-1..FU-4 (Issue #105)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/s51-07-panel-level-ladder-followups`  
**Status**: Stage 1 — tasks authored; **STOP before implement.**  
**Rule**: TDD — **RED** AC-8/AC-9 on base first, then **GREEN** `lastHours()` unwrap, then FU-1..FU-3 coverage + mutants. Fence: `app.js` **only** `lastHours()` body (`:2808-2813`) + new blocks/helpers in `tests/GameClub.Server.Tests/Scripts/s51-07-member-settings-flows-selftest.mjs` + `specs/036-s51-07-panel-level-ladder-followups/**`. **Forbidden**: `cp-layer.js`, `index.html`, other `src/**`, `installer/**`, `scripts/**`, `.github/**`, `package*.json`, `tests/GameClub.Kiosk.Core.Tests/**`, `S51_08_*`, other `.mjs`/wrappers, UI copy/class/aria, Skip, regex tests. Specs-only push this stage; **no PR** until parent GO for implement. Cover **AC-1..AC-12**, **A-01..A-07**, **QA-M2/M3/M4**. Gate: **FULL / `speed-1`**.

---

## Phase 0 — Gate (before any src/test edit)

- [ ] T000 Confirm explicit `APPROVED: implement specs/036-s51-07-panel-level-ladder-followups` (or parent GO) before writing product/test code
- [ ] T001 [P] Re-read allow-list / forbidden list in `plan.md`; working tree has no accidental `cp-layer.js` / `index.html` / other `src/**` / `S51_08_*` / installer / scripts / `.github/**` edits from Stage 1
- [ ] T002 [P] Confirm **0 open clarify questions** still holds; criteria sha256 `7d893aa03646bd756bff6d6180a5adb38d89adf7d7f25f52afed1fd20f2f3f5e` unchanged
- [ ] T003 [P] Confirm base SHA `4f6551b738189da90df22888d92ca4ebf52aa8a1` ancestry; reconfirm `lastHours()` still `Number(h)` at `:2811`; `cpParseInt` still returns `{ok,value|reason}` at `cp-layer.js:102-116`; Lane 2 overlap 0

---

## Phase 1 — RED (FU-4 proof on base)

**Purpose**: Prove Probe 4 on unfixed `lastHours()`. Test additions only in this phase (product still broken).

- [ ] T1.1 [US1] Add AC-8 selftest: empty ladder → add → name → hours `"۱۰"` → add → assert second hours === `"11"` (expect **RED** on base: actual `"1"`)
- [ ] T1.2 [P] [US1] Add AC-9 cases: `"١٠"` → `"11"`; `" ۱۰ "` → `"11"` (expect **RED** on base)
- [ ] T1.3 [P] Capture RED evidence (assertion messages); do **not** “fix” by changing expected value to `"1"`
- [ ] T1.4 [P] Confirm existing M-31 ASCII `"10"` → `"11"` still green on base (**AC-10** non-regression baseline)

**Checkpoint**: Deterministic RED on AC-8/AC-9; M-31 still green. No product edit yet.

---

## Phase 2 — GREEN product fix (FU-4 / FR-001)

**Allow-list**: `lastHours()` body only.

- [ ] T2.1 [US1] Rewrite `lastHours()` to: number fast path → `cpParseInt(h)` → `n = p.ok ? p.value : NaN` → `Number.isFinite(n) ? n : 0` (**FR-001**; kills A-01/A-02 trap)
- [ ] T2.2 [US1] Confirm **no** other `app.js` line changed (incl. `:3068` add-level `+ 1` untouched)
- [ ] T2.3 [US1] Re-run AC-8/AC-9 → **GREEN**
- [ ] T2.4 [US1] Add/confirm AC-10: ASCII M-31; numeric server `20` → `"21"`; hours `"0"` → `"1"`; ≥2 rows (5, 20) → `"21"` (**A-06**, **A-07**)
- [ ] T2.5 [US1] Add AC-11: invalid `"abc"` / `"-5"` / `"1.5"` / `""` → next `"1"`; no exception; editor stays open (**A-04**)

**Checkpoint**: FU-4 green; product hunk is only `lastHours()` body.

---

## Phase 3 — FU-1 Ctrl/Cmd+Enter (AC-1..AC-3)

- [ ] T3.1 [P] [US2] Optional helper: `keydown(win, el, init)` KeyboardEvent dispatcher
- [ ] T3.2 [US2] **AC-1**: wide ladder, valid edit, primary enabled, Ctrl+Enter on F14 cell → exactly one ladder PUT with edited body; 0 PUTs before keydown
- [ ] T3.3 [US2] **AC-2**: separate block, Cmd+Enter (`metaKey`, no ctrl) → exactly one PUT
- [ ] T3.4 [US2] **AC-3**: plain Enter → 0 PUTs (+ focus next; M-36 may assist); Ctrl+Enter with disabled primary → 0 PUTs (**QA-M2d**)

**Checkpoint**: QA-M2a..d killable by AC-1..AC-3.

---

## Phase 4 — FU-2 mobile cards (AC-4..AC-5)

- [ ] T4.1 [US3] **AC-4**: `boot(..., { wide: false })`, ≥2 rows → `.cp-ladder-cards`, cards per row, `سطح ۱` / `سطح ۲`, no `.cp-ladder-table`, working `[data-ladder-name|hours|pct]`
- [ ] T4.2 [US3] **AC-5**: edit card field + primary → one PUT reflecting edit; add-level → count +1, still cards

**Checkpoint**: QA-M3a..b killable.

---

## Phase 5 — FU-3 per-cell error clear (AC-6..AC-7)

- [ ] T5.1 [US4] **AC-6**: save with bad hours → error + `aria-invalid` + summary present; `input` valid value → three **separate** asserts clear error / aria / summary
- [ ] T5.2 [US4] **AC-7**: two cells errored; edit one → only that cell cleared; other keeps error + aria-invalid

**Checkpoint**: QA-M4a..d killable (esp. M4d vs `clearCellErrors`).

---

## Phase 6 — Preservation + local verify (AC-12)

- [ ] T6.1 [P] [US5] Confirm no existing assert deleted/weakened; success banner still `s51-07-member-settings-flows-selftest: ok`
- [ ] T6.2 [US5] Run `node tests/GameClub.Server.Tests/Scripts/s51-07-member-settings-flows-selftest.mjs` → ok
- [ ] T6.3 [P] [US5] Run sibling S51/SHF11 jsdom selftests (all 12) green
- [ ] T6.4 [US5] `dotnet build tests/GameClub.Server.Tests -c Release -warnaserror`; `S51_07_MemberSettingsFlowsJsTests` green
- [ ] T6.5 [P] `scripts/agent/test.sh all` once at end (Linux net10.0)

**Checkpoint**: AC-12 + local suite green.

---

## Phase 7 — Mutants + CI fence (`speed-1`)

- [ ] V1 **A-01**: restore `Number(h)` → AC-8/9 red → revert → green
- [ ] V2 **A-02**: literal `cpParseInt(h)` without unwrap → AC-8 + M-31/AC-10 red → revert → green
- [ ] V3 **A-03b** (**ADJ-2**): `return cpParseInt(h).value` → AC-11 `"NaN"` → revert → green (A-03 equivalent dropped)
- [ ] V4 **A-04a/b**: fallback `0` → `1`/`NaN` → AC-11 red → revert → green
- [ ] V5 **A-05a/b**: add `+1` → `+0`/`-1` → M-31/AC-8/10 red → revert → green
- [ ] V6 **A-06b** (**ADJ-3**): fast path `return 0` → kill **or** document EQUIVALENT if `readDomIntoRows` stringifies first → revert
- [ ] V7 **A-07**: `rows[0]` instead of last → AC-10 (≥2 rows) red → revert → green
- [ ] V8 **QA-M2a..c**: ctrl/meta/branch → AC-1..2 red → revert; **QA-M2d**: kill **or** document jsdom disabled-`.click()` EQUIVALENT
- [ ] V9 **QA-M3a..b**: force wide / `asTable=true` → AC-4 (**ADJ-4**) red → revert
- [ ] V10 **QA-M4a..d** at `:2869-2875` (**ADJ-1**): err/aria/summary/`clearCellErrors` → AC-6/7 red → revert
- [ ] C1 Diff fence: only `lastHours()` hunk + selftest additions + `specs/036-*/**`; **0** `cp-layer.js` / `index.html` / other `src/**` / `S51_08_*` / installer / scripts / `.github/**`
- [ ] C2 Grep: no Skip; no weakened asserts; no committed mutant; no UI copy/class/aria churn
- [ ] C3 Trailing LF / `CRLF=0` on touched text files
- [ ] C4 `pull_request` CI: **5/5 green** on exact Stage 3 SHA → `speed-1`

**Checkpoint**: 0 app survivors; QA kills documented; fence clean; CI 5/5.

---

## Phase 8 — Polish / close

- [ ] T8.1 [P] Record RED→GREEN + mutant kill evidence as parent requires (bot store / PR body in implement stage)
- [ ] T8.2 [P] Reconfirm zero UI copy/class/aria diff
- [ ] T8.3 No implement PR from Stage 1 coding agent; Stage 3 PR only after parent GO

---

## Dependencies & execution order

- Phase 0 blocks all src/test work.
- Phase 1 RED before Phase 2 GREEN.
- Phases 3–5 may follow GREEN (coverage); may be authored after RED tests exist.
- Phase 6 after all ACs present.
- Phase 7 after GREEN; C4 needs full PR CI; V* scratch then restore.
- **A-01..A-07** and **QA-M*** are mandatory behavioural kills (empirical).

## Implementation strategy

1. Gate → RED AC-8/AC-9 on base (`"1"`).
2. GREEN: unwrap `cpParseInt` in `lastHours()` only; AC-8..AC-11.
3. Add AC-1..AC-7 coverage; preserve AC-12.
4. Mutants + fence + 5/5 CI.
5. Never commit mutants; never touch `cp-layer.js` / Lane 2 / UI copy.

## Notes

- `cpParseInt` object return is the #1 implement footgun — plan §1 and T2.1 encode the unwrap explicitly.
- Linux runs net10.0 selftests via node + Server.Tests; Windows CI covers full matrix.
- Existing M-36 plain-Enter focus may remain; AC-3 still needs explicit 0-PUT + disabled-primary cases.
