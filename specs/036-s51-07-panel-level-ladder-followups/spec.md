# Feature Specification: S51-07 panel level-ladder follow-ups FU-1..FU-4 (Issue #105)

**Feature Branch**: `cursor/s51-07-panel-level-ladder-followups` (git); SpecKit dir `specs/036-s51-07-panel-level-ladder-followups`

**Created**: 2026-12-21

**Status**: Stage 1 — specify + clarify + plan + tasks + analyze complete. **STOP before `implement`.** Single push of specs only; **no PR**.

**Input**: Locked Pre-Spec Criteria (`/cursor/stores/bot/s51-07-panel-level-ladder-followups/criteria.md`, sha256 `7d893aa03646bd756bff6d6180a5adb38d89adf7d7f25f52afed1fd20f2f3f5e`) — non-blocking follow-ups **FU-1..FU-4** from PR #104 / S51-07 (QA report §4 rows QA-M2/M3/M4/Probe 4, §5). Issue **#105**. Gate: **FULL gate / `speed-1`**.

**Base commit (Stage 1 branch root)**: `4f6551b738189da90df22888d92ca4ebf52aa8a1` (`main`, Merge PR #125).

**Classification (Stage 3)**: **FULL gate / `speed-1`** — one product behaviour change in `lastHours()` (FU-4) plus behavioural selftest coverage for FU-1..FU-4 (QA-M2/M3/M4 + Persian/Indic hours parse). Exact-SHA `pull_request` CI **5/5** green + zero surviving app mutants on the changed behaviour + QA mutant kills → `speed-1` auto-merge.

**Scope fence (Stage 3 — planned)**:
- **Allow**:
  - `src/GameClub.Server/wwwroot/operator/app.js` — **only** the body of `lastHours()` (`:2808-2813`). No other line in `app.js`.
  - `tests/GameClub.Server.Tests/Scripts/s51-07-member-settings-flows-selftest.mjs` — **new** test blocks only; small helpers OK (e.g. keydown dispatcher).
  - `specs/036-s51-07-panel-level-ladder-followups/**`
- **Forbidden**:
  - `cp-layer.js`, `index.html`, any other `src/**` (incl. `*.cs`)
  - `installer/**`, `scripts/**`, `.github/**`, `package*.json`
  - `tests/GameClub.Kiosk.Core.Tests/**`
  - Lane 2: `tests/GameClub.Server.Tests/S51_08_*` (PR #126)
  - All other selftest `.mjs` and xUnit wrappers (the existing `S51_07_MemberSettingsFlowsJsTests.cs` wrapper stays **unchanged**)
  - Zero `Skip =`, zero regex/source-text tests, zero UI copy / class / aria / layout changes

**Product / UX**: **Zero** operator-facing copy, label, message, aria, class, or layout change. The only product change is how `lastHours()` parses the last row’s hours value before add-level prefill (`:3068` `lastHours() + 1`). Existing Persian ordinals (`سطح ۱` via `toFaDigits`) and validation messages stay as already shipped.

**Stage 3 Gate Profile (`speed-1` / FULL)**:
- Exact-SHA **5/5 `pull_request` CI green**
- App mutants **A-01..A-07** killed (0 survivors on changed behaviour)
- QA mutants **QA-M2a..d**, **QA-M3a..b**, **QA-M4a..d** killed by new ACs
- RED proof: AC-8/AC-9 fail on base `4f6551b7` (`"1"`), GREEN after `lastHours()` unwrap fix
- All existing selftest asserts preserved; file still prints `s51-07-member-settings-flows-selftest: ok`

---

## Goal

Close S51-07 non-blocking follow-ups **FU-1..FU-4** for the F14 level-ladder editor:

1. **FU-1 (QA-M2)**: Prove Ctrl+Enter and Cmd+Enter submit a valid ladder (exactly one `PUT …/settings/level-ladder`); prove plain Enter and disabled-primary Ctrl+Enter send **0** PUTs.
2. **FU-2 (QA-M3)**: Prove the mobile (`wide: false`) card branch renders `.cp-ladder-cards` (not table), Persian ordinals, editable fields, save, and add-level.
3. **FU-3 (QA-M4)**: Prove per-cell `input` clears that cell’s `.cp-field-error`, `aria-invalid`, and `[data-ladder-summary]` — and that another cell’s errors stay (locality vs `clearCellErrors()`).
4. **FU-4 (Probe 4)**: Fix `lastHours()` so string hours go through `cpParseInt` with **`.ok` / `.value` unwrap** (not raw `Number(h)`, not a bare `cpParseInt(h)` object), preserving the `typeof h === "number"` fast path, so Persian / Arabic-Indic / trimmed hours prefill the next add-level hours as `last+1`.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `4f6551b738189da90df22888d92ca4ebf52aa8a1` |
| Criteria hash | **PASS** — sha256 `7d893aa03646bd756bff6d6180a5adb38d89adf7d7f25f52afed1fd20f2f3f5e` |
| Feature dir | **PASS** — `specs/036-s51-07-panel-level-ladder-followups` |
| Git branch | **PASS** — `cursor/s51-07-panel-level-ladder-followups` |
| Goal already met on base? | **NO** — `lastHours()` still uses `Number(h)` (`app.js:2811`); Persian `"۱۰"` → `NaN` → fallback `0` → next hours `"1"` (Probe 4). FU-1..FU-3 behaviours exist in product but lack dedicated AC kills for QA-M2/M3/M4 |
| Lane 2 / S51_08 overlap | **PASS** — Stage 3 allow-list has **0** `S51_08_*` |
| Business / UI clarify | **PASS** — **0** open (criteria locked; zero new copy) |

### Observed `main` (`4f6551b7`) ground truth (read-only)

| Claim | Confirmed |
| --- | --- |
| `cpParseInt(raw)` | `cp-layer.js:102-116` — returns `{ ok: true, value }` / `{ ok: false, reason }`; exported `:1708`; `isDigit` `:39-41`; `digitToAscii` `:45-49` |
| `openLevelLadderEditor` | `app.js:2804` (opened from `:2721` `#mgrLadderBtn`) |
| `lastHours()` (BUG) | `app.js:2808-2813` — `:2811` `Number(h)`; `:2812` `Number.isFinite(n) ? n : 0` |
| Critical unwrap edge | Literal `n = cpParseInt(h)` makes `n` an object → `Number.isFinite` false → `0` → next `"1"`; also breaks ASCII `"10"` → `"1"` (M-31) |
| `clearCellErrors()` (bulk) | `app.js:2836-2841` |
| Per-cell `input` (QA-M4) | `app.js:2869-2875` (**ADJ-1**; was mis-cited as `:2866-2872`) — removes parent `.cp-field-error`, `aria-invalid`, `[data-ladder-summary]` |
| Ctrl/Cmd+Enter (QA-M2) | `app.js:2876-2882` — `ev.key==="Enter" && (ev.ctrlKey \|\| ev.metaKey)` → click non-disabled `.cp-panel:not(.hidden) [data-cp="primary"]` |
| Plain Enter → `focusNext` | `app.js:2883-2887` |
| Wide/mobile (QA-M3) | `app.js:3032` `isWide = matchMedia("(min-width: 768px)").matches`; table `:3033-3053`; cards `:3054-3059` (`.cp-ladder-cards`, `buildRow(row,i,false)`) |
| Card ordinals | `buildRow` non-table: `lab.textContent = \`سطح ${toFaDigits(i + 1)}\`` (`:2971`); `toFaDigits` `:2796-2802` |
| Add-level | `app.js:3061-3074`; `:3068` `const nextH = rows.length ? lastHours() + 1 : 0;` |
| Submit uses `cpParseInt(...).ok` | `app.js:3116` (hours), `:3140` (pct) |
| jsdom selftest | `tests/GameClub.Server.Tests/Scripts/s51-07-member-settings-flows-selftest.mjs` (655 lines); `matchMedia` stub `:62-68` (`opts.wide`); M-31 add-level `:436-460` (ASCII `"10"` → `"11"`); plain-Enter `:557-567` |
| xUnit wrapper | `tests/GameClub.Server.Tests/S51_07_MemberSettingsFlowsJsTests.cs` — expects `s51-07-member-settings-flows-selftest: ok` (**unchanged**) |

`cpParseInt` behaviour (verified):

| Input | Result |
| --- | --- |
| `"۱۰"` / `"١٠"` / `"1۰"` / `"10"` / `"0"` / `"010"` | `{ok:true, value: 10\|0\|10}` (no leading-zero rejection) |
| `" ۱۰ "` | `{ok:true, value:10}` (trims) |
| `""` / whitespace / null | `{ok:false, reason:"empty"}` |
| `"-5"` / `"1.5"` / `"abc"` / `"1,000"` | `{ok:false, reason:"format"}` |
| >15 digits | `{ok:false, reason:"tooLong"}` |

---

## Clarifications

### `/speckit.clarify` — 2026-12-21

**0 open clarify questions.**

Rationale (locked criteria; status: locked after clarify):

- FU-1..FU-4, **AC-1..AC-12**, file fence, UI = zero copy/class/aria, and mutant intents **A-01..A-07** + **QA-M2/M3/M4** are fully locked.
- The only product change is `lastHours()` parse unwrap; Persian UI strings already exist in product (`سطح ۱`, validation messages) — **no new copy decisions**.
- Critical FU-4 edge (object return vs number) is locked: check `p.ok`, read `p.value`, fallback `0` when `!p.ok`, keep `typeof h === "number"` fast path.
- No business, Persian UI copy, or non-obvious technical ambiguity remains.
- No `[NEEDS CLARIFICATION]` markers remain.
- No `clarify-questions.md` produced.

Proceed through `plan` → `tasks` → `analyze`. **STOP before implement.**

---

## Gaps addressed

| ID | Defect | Spec response |
| --- | --- | --- |
| **FU-4 / Probe 4** | `lastHours()` uses `Number(h)` → Persian/Indic hours → `NaN` → `0` → next `"1"` | **AC-8..AC-11** + product fix unwrap via `cpParseInt` |
| **FU-4 unwrap trap** | Naive `cpParseInt(h)` without `.ok`/`.value` still returns 0 / breaks M-31 | Plan TDD + **A-02**; AC-8 + AC-10 |
| **FU-1 / QA-M2** | Ctrl/Cmd+Enter submit unproven; disabled guard unproven | **AC-1..AC-3** |
| **FU-2 / QA-M3** | Mobile cards branch unproven | **AC-4..AC-5** |
| **FU-3 / QA-M4** | Per-cell error clear / locality unproven | **AC-6..AC-7** |
| **Preservation** | Temptation to weaken M-31 or rewrite harness | **AC-12** — no deletion / message weakening |
| **Lane 2** | Overlap with S51_08 | Fence excludes `S51_08_*` |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — FU-4 Persian/Indic add-level prefill (Priority: P1)

As an operator editing the level ladder, after typing Persian or Arabic-Indic hours on the last row and clicking «افزودن سطح», the new row’s hours field MUST prefill to `last+1` (e.g. `"۱۰"` → `"11"`), matching ASCII behaviour (M-31). Invalid last hours fall back to prefill `"1"` without throwing; the editor stays open.

**Why this priority**: Only product defect; Probe 4; FULL gate mutants A-01..A-07.

**Independent test**: jsdom selftest blocks AC-8..AC-11 against real `cp-layer.js` + `app.js`.

**Acceptance Scenarios**:

1. **Given** empty ladder, **When** add → name → hours `"۱۰"` → add, **Then** second hours value === `"11"` (**AC-8**).
2. **Given** hours `"١٠"` or `" ۱۰ "`, **When** add next, **Then** hours === `"11"` (**AC-9**).
3. **Given** ASCII `"10"` / numeric server `20` / `"0"` / rows (5,20), **When** add next, **Then** `"11"` / `"21"` / `"1"` / `"21"` (**AC-10**); M-31 stays.
4. **Given** invalid last hours (`"abc"`, `"-5"`, `"1.5"`, `""`), **When** add next, **Then** prefill `"1"`, no exception, editor open (**AC-11**).

---

### User Story 2 — FU-1 Ctrl/Cmd+Enter submit (Priority: P1)

As an operator on a loaded valid ladder (`wide: true`) with primary enabled, Ctrl+Enter or Cmd+Enter on an F14 cell MUST send exactly one `PUT …/settings/level-ladder` with the edited body. Plain Enter must send 0 PUTs (focus next). Ctrl+Enter while primary is disabled must send 0 PUTs.

**Why this priority**: QA-M2 kill; existing product path `:2876-2882` lacks dedicated PUT proof.

**Independent test**: AC-1..AC-3; existing M-36 may cover focus; 0-PUT asserts are new.

---

### User Story 3 — FU-2 mobile cards (Priority: P1)

As an operator on a narrow viewport (`boot(..., { wide: false })`) with ≥2 loaded rows, the editor MUST render `.cp-ladder-cards` with one `.cp-ladder-card` per row (first `سطح ۱`, second `سطح ۲`), **no** `.cp-ladder-table`, with working name/hours/pct inputs; save and add-level must work in card view.

**Why this priority**: QA-M3 kill.

**Independent test**: AC-4..AC-5.

---

### User Story 4 — FU-3 per-cell error clear (Priority: P1)

As an operator who triggered validation errors, typing into a bad hours cell MUST clear that cell’s `.cp-field-error`, remove `aria-invalid`, and remove `[data-ladder-summary]` (three separate asserts). With two errored cells, editing one MUST leave the other’s error markers.

**Why this priority**: QA-M4 kill; proves per-cell handler not `clearCellErrors()`.

**Independent test**: AC-6..AC-7.

---

### User Story 5 — Preservation + gate (Priority: P2)

All existing selftest assertions stay unchanged; file still prints `s51-07-member-settings-flows-selftest: ok`; S51/SHF11 jsdom suite + S51 xUnit JS wrappers stay green; fence clean; mutants killed; exact-SHA CI 5/5 (**AC-12** + gate).

---

### Edge Cases

- `cpParseInt` returns an **object** — never treat return value as `n` directly (**A-02**).
- Number rows from server / add button keep numeric fast path (**A-06**, **AC-10**).
- `lastHours()` reads **last** row, not first (**A-07**; ≥2 loaded rows e.g. 5 then 20 → next 21).
- Fallback `0` (not `1` / `NaN`) so add prefill is `"1"` (**A-04**, **AC-11**).
- Whitespace-trimmed Indic hours (`" ۱۰ "`) (**AC-9**).

---

## Requirements *(mandatory)*

### Functional requirements

- **FR-001**: `lastHours()` MUST preserve `typeof h === "number"` fast path; for non-numbers MUST call `cpParseInt(h)`, use `p.value` only when `p.ok`, otherwise treat as non-finite / fallback **0** (**FU-4**, **AC-8..AC-11**).
- **FR-002**: Add-level prefill remains `rows.length ? lastHours() + 1 : 0` at `:3068` (line not edited; behaviour guarded by ACs).
- **FR-003**: Ctrl+Enter on enabled primary → exactly one ladder PUT with edited body (**AC-1**).
- **FR-004**: Cmd+Enter (meta, no ctrl) → exactly one ladder PUT (**AC-2**).
- **FR-005**: Plain Enter → 0 PUTs + focus next; Ctrl+Enter with disabled primary → 0 PUTs (**AC-3**).
- **FR-006**: `wide: false` → cards branch only; Persian ordinals; editable fields (**AC-4**).
- **FR-007**: Mobile save PUT reflects edit; add-level works in card view (**AC-5**).
- **FR-008**: After validation error, `input` clears that cell’s error + aria-invalid + summary (**AC-6**).
- **FR-009**: Two-cell errors: editing one clears only that cell (**AC-7**).
- **FR-010**: Existing selftest asserts unchanged; success banner preserved (**AC-12**).
- **FR-011**: Fence: only allow-listed `lastHours()` body + new selftest blocks + this specs dir; **0** `cp-layer.js` / `index.html` / other `src/**` / `S51_08_*` / other wrappers.
- **FR-012**: Mutants **A-01..A-07** and **QA-M2/M3/M4** variants killed; 0 app survivors.
- **FR-013**: Exact-SHA `pull_request` CI 5/5 green.

### Non-weakening / forbidden

- Do not delete, skip, or loosen existing asserts (incl. M-31).
- Do not change UI copy, classes, aria, or layout.
- Do not edit `cp-layer.js` (reuse exported `cpParseInt`).
- No regex/source-text “tests”; behavioural DOM / fetch asserts only.
- No `Skip =`; no committed mutant leftovers.

### Locked product mutants (concrete; Stage 2 may pin hunks)

| ID | Intent | Must kill |
| --- | --- | --- |
| **A-01** | Revert to `Number(h)` (string path) | AC-8/AC-9 |
| **A-02** | Literal swap without unwrap (`n = cpParseInt(h)`) | AC-8 + AC-10 ASCII |
| **A-03** | Use `.value` without `.ok` (guard kept) | **EQUIVALENT (ADJ-2)** — dropped |
| **A-03b** | `return cpParseInt(h).value` (no `.ok`, no `Number.isFinite`) | AC-11 (shows `"NaN"`) |
| **A-04a/b** | Fallback `: 0` → `: 1` / `: NaN` | AC-11 (expects `"1"`; gets `"2"` / `"NaN"`) |
| **A-05a/b** | `+ 1` → `+ 0` / `- 1` at `:3068` (guard; line unchanged) | AC-8/AC-10 / M-31 |
| **A-06** | Delete numeric fast path | **EQUIVALENT (ADJ-3)** — dropped |
| **A-06b** | Fast path `return 0` | Stage 3: **EQUIVALENT** on add path (`readDomIntoRows` stringifies before `lastHours`); AC-10 numeric retained as regression |
| **A-07** | Read first row instead of last | AC-10 with ≥2 rows (5, 20 → 21) |

### Locked QA mutants (test-kill)

| ID | Intent | Must kill |
| --- | --- | --- |
| **QA-M2a** | Remove `ctrlKey` operand | AC-1 |
| **QA-M2b** | Remove `metaKey` | AC-2 |
| **QA-M2c** | Delete whole Ctrl/Cmd branch | AC-1/2 |
| **QA-M2d** | Drop `!primary.disabled` guard | AC-3 disabled case |
| **QA-M3a** | Force `isWide = true` | AC-4 |
| **QA-M3b** | Rename/remove `cp-ladder-cards` or build cards with `asTable=true` | AC-4/5 |
| **QA-M4a** | Remove `err.remove()` in input handler | AC-6 |
| **QA-M4b** | Remove `removeAttribute("aria-invalid")` | AC-6 |
| **QA-M4c** | Remove summary removal | AC-6 |
| **QA-M4d** | Replace per-cell handler body with `clearCellErrors()` | AC-7 |

Each mutant: unique target, restored after use; kill evidence = first failing assertion message.

---

## Success criteria *(mandatory)*

- **SC-001**: `lastHours()` unwraps `cpParseInt` correctly; AC-8..AC-11 green; RED→GREEN proved on base vs fix.
- **SC-002**: AC-1..AC-7 green (FU-1..FU-3 coverage).
- **SC-003**: AC-12 — existing asserts + success banner preserved; S51 wrappers green.
- **SC-004**: A-01..A-07 + QA-M2/M3/M4 mutants killed; 0 app survivors.
- **SC-005**: Diff fence clean; exact-SHA CI 5/5 → `speed-1`.
- **SC-006**: Stage 1 ships specs only; **no implement**, **no PR** this stage.

---

## Out of scope (this lane)

- Any change to `cp-layer.js` / `index.html` / CSS / Persian strings.
- Lane 2 S51_08 / PR #126.
- Rewriting F14 editor structure or validation messages.
- Opening a PR in Stage 1.
