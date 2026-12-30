# Implementation Plan: S51-07 panel level-ladder follow-ups FU-1..FU-4 (Issue #105)

**Branch**: `cursor/s51-07-panel-level-ladder-followups` | **Date**: 2026-12-21 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/036-s51-07-panel-level-ladder-followups/spec.md` (**AC-1..AC-12**, **A-01..A-07**, **QA-M2/M3/M4**; **0 open clarify questions**). Locked criteria sha256 `7d893aa03646bd756bff6d6180a5adb38d89adf7d7f25f52afed1fd20f2f3f5e`.

**Plan + tasks + analyze stage only.** Do **not** `/speckit.implement` until an explicit implement approval for `specs/036-s51-07-panel-level-ladder-followups`. Stage 1 may push this specs branch; **NO PR**.

**Base**: `main` `4f6551b738189da90df22888d92ca4ebf52aa8a1`.

**Clarify**: **0 open clarify questions** (recorded in `spec.md` § Clarifications). No `clarify-questions.md`.

## Stage 2 binding adjustments (ADJ-1..ADJ-4) — locked by `stage2-REPORT.md`

| ADJ | Binding implement rule |
| --- | --- |
| **ADJ-1** | Per-cell `input` handler lines are **`app.js:2869-2875`** (not `:2866-2872`). Keydown chord `:2877` unchanged. Use corrected lines in mutant table. |
| **ADJ-2** | Drop **A-03** (EQUIVALENT with `Number.isFinite` kept). Locked killer is **A-03b**: `return cpParseInt(h).value;` → AC-11 (`"NaN"`). |
| **ADJ-3** | Drop **A-06** (EQUIVALENT on integer domain). Locked replacement **A-06b**: fast path `return 0`. Stage 3 found **A-06b EQUIVALENT** on the add path because `readDomIntoRows()` always assigns `input.value` (string) before `lastHours()` — document; keep AC-10 numeric as regression. |
| **ADJ-4** | **AC-4** must assert `.cp-ladder-card .cp-ladder-card-head .cp-field-helper` texts `["سطح ۱","سطح ۲"]`, `.cp-ladder-card` count = rows, no `.cp-ladder-table`, and `[data-ladder-hours]` inside `.cp-ladder-card` (makes QA-M3b killable). |

## Summary

Close Issue #105 follow-ups from PR #104 / S51-07:

| FU | Nature | Stage 3 action |
| --- | --- | --- |
| **FU-4** | **Product bug** in `lastHours()` (`app.js:2808-2813`) | Replace `Number(h)` string path with `cpParseInt` **unwrap** (`p.ok` → `p.value`, else non-finite → 0); keep `typeof h === "number"` fast path |
| **FU-1** | QA-M2 — Ctrl/Cmd+Enter already implemented (`:2876-2882`) | New selftest ACs (AC-1..AC-3) |
| **FU-2** | QA-M3 — mobile cards already implemented (`:3032-3059`) | New selftest ACs (AC-4..AC-5) |
| **FU-3** | QA-M4 — per-cell clear already implemented (`:2866-2872`) | New selftest ACs (AC-6..AC-7) |

Gate: **FULL / `speed-1`** — zero surviving app mutants on changed behaviour + QA mutant kills + exact-SHA CI 5/5.

**Critical FU-4 design note (criteria §2):** `cpParseInt` returns `{ ok, value|reason }`, **not** a number. A literal swap `Number(h) → cpParseInt(h)` leaves `n` as an object → `Number.isFinite(n)` false → `0` → next hours `"1"` (same bug) and breaks ASCII M-31. Fix MUST unwrap.

## Technical context

| Item | Value |
| --- | --- |
| Product edit | `src/GameClub.Server/wwwroot/operator/app.js` — **only** `lastHours()` body `:2808-2813` |
| Parse helper (read-only) | `src/GameClub.Server/wwwroot/operator/cp-layer.js:102-116` (`cpParseInt`), export `:1708` |
| Consumer | Add-level click `:3068` `nextH = rows.length ? lastHours() + 1 : 0` |
| Tests | `tests/GameClub.Server.Tests/Scripts/s51-07-member-settings-flows-selftest.mjs` — append new blocks; optional small helpers |
| Wrapper (unchanged) | `tests/GameClub.Server.Tests/S51_07_MemberSettingsFlowsJsTests.cs` |
| Harness | Existing `boot(handler, opts)` + `matchMedia` stub (`opts.wide`); real `cp-layer.js` + `app.js` + `index.html` in jsdom |
| Local verify | `node tests/GameClub.Server.Tests/Scripts/s51-07-member-settings-flows-selftest.mjs` → `…: ok` |
| Build | `dotnet build tests/GameClub.Server.Tests -c Release -warnaserror` |
| Gate | FULL / `speed-1` — mutants + exact-SHA 5/5 CI |
| Constraints | Zero UI copy/class/aria; 0 `cp-layer.js`; 0 `S51_08_*`; 0 Skip; 0 regex tests |
| Scale | Tiny product hunk + additive selftest blocks |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Business / PO | **0 open** | Implement AC text as locked |
| UI copy | Zero changes | Never edit strings / classes / aria |
| FU-4 unwrap | `p.ok ? p.value :` non-finite → 0; keep number fast path | Concrete `lastHours()` body below |
| A-03 | Stage 2 reachability: document equivalent **or** kill via AC-11 | Do not invent a third parse API |
| Lane 2 | Overlap 0 | Never touch `S51_08_*` |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 1 only (no implement) | PASS |
| File fence: `lastHours()` + new selftest + specs; 0 cp-layer / index / other src / S51_08 | PASS |
| TDD RED→GREEN planned (AC-8/AC-9 on base) | PASS |
| FULL gate mutants A-* + QA-* planned | PASS |
| No fake-green / no Skip / no weaken existing asserts | PASS |
| Stage 1 push OK / **NO PR** | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/036-s51-07-panel-level-ladder-followups/
├── spec.md       # Feature spec + clarify (0 open Qs)
├── plan.md       # This file
├── tasks.md      # Ordered TDD / gate tasks
└── analyze.md    # Coverage / consistency verdict
```

### Source & tests (Stage 3 allow-list ONLY)

```text
src/GameClub.Server/wwwroot/operator/app.js
  # EDIT ONLY lastHours() body :2808-2813

tests/GameClub.Server.Tests/Scripts/s51-07-member-settings-flows-selftest.mjs
  # ADD new AC blocks + optional helpers (keydown dispatcher)

# READ-ONLY (must NOT edit):
src/GameClub.Server/wwwroot/operator/cp-layer.js
src/GameClub.Server/wwwroot/operator/index.html
tests/GameClub.Server.Tests/S51_07_MemberSettingsFlowsJsTests.cs
tests/GameClub.Server.Tests/S51_08_*          # Lane 2 forbidden
```

**Forbidden**: `cp-layer.js`, `index.html`, other `src/**`, `installer/**`, `scripts/**`, `.github/**`, `package*.json`, Kiosk.Core tests, `S51_08_*`, other `.mjs` / wrappers, UI copy/class/aria, Skip, regex tests, committed mutants.

**Structure decision (minimal)**: One surgical `lastHours()` rewrite; append FU-1..FU-4 blocks to the existing F14 section of the selftest (after M-31 / M-36 as appropriate); reuse `boot`, `type`, `click`, `until`, `requests`.

---

## Detailed design

### 1. FU-4 — `lastHours()` product fix (only app.js edit)

**Today** (`app.js:2808-2813`):

```javascript
function lastHours() {
  if (!rows.length) return 0;
  const h = rows[rows.length - 1].minimumLifetimeHours;
  const n = typeof h === "number" ? h : Number(h);
  return Number.isFinite(n) ? n : 0;
}
```

**Target** (behavioural; exact whitespace may match file style):

```javascript
function lastHours() {
  if (!rows.length) return 0;
  const h = rows[rows.length - 1].minimumLifetimeHours;
  if (typeof h === "number") return Number.isFinite(h) ? h : 0;
  const p = cpParseInt(h);
  const n = p.ok ? p.value : NaN;
  return Number.isFinite(n) ? n : 0;
}
```

Notes:

- Preserves `typeof h === "number"` fast path (**A-06** / **AC-10** numeric server row).
- Uses `p.ok` before `p.value` (**A-02** / **A-03**).
- `!p.ok` → `NaN` → existing `Number.isFinite` → **0** fallback (**A-04** / **AC-11** → next prefill `"1"`).
- Do **not** change `:3068` (`+ 1`); guarded by **A-05**.
- `cpParseInt` is already in scope in operator panel scripts (global from `cp-layer.js`); submit path already calls it at `:3116`.

### 2. FU-1 — Ctrl/Cmd+Enter selftests (AC-1..AC-3)

Harness: `boot(..., { wide: true })`, load valid ladder, edit a field so body differs, ensure `[data-cp="primary"]` is enabled (post-load it is).

Optional helper:

```javascript
function keydown(win, el, init) {
  el.dispatchEvent(new win.KeyboardEvent("keydown", { bubbles: true, cancelable: true, ...init }));
}
```

| AC | Arrange / Act | Assert |
| --- | --- | --- |
| **AC-1** | Edit hours/name; `keydown` `{key:"Enter", ctrlKey:true}` on hours cell | Before: 0 PUTs; after: exactly 1 `PUT` `…/settings/level-ladder` whose body reflects the edit |
| **AC-2** | Separate block; `{key:"Enter", metaKey:true}` (no ctrlKey) | Exactly 1 PUT |
| **AC-3a** | Plain Enter (existing M-36 covers focus); **new** 0-PUT assert if not already strict enough | 0 PUTs; focus next |
| **AC-3b** | Primary disabled (`primary.disabled === true` — e.g. set disabled after load, or use load-error chrome where primary stays disabled) + Ctrl+Enter | 0 PUTs |

### 3. FU-2 — Mobile cards (AC-4..AC-5)

| AC | Arrange / Act | Assert |
| --- | --- | --- |
| **AC-4** | `boot(..., { wide: false })`, GET returns ≥2 rows | `.cp-ladder-cards` present; `.cp-ladder-card` count = rows; `.cp-ladder-card .cp-ladder-card-head .cp-field-helper` texts `["سطح ۱","سطح ۲"]` (**ADJ-4**); **no** `.cp-ladder-table`; `[data-ladder-hours]` inside `.cp-ladder-card`; name/pct present |
| **AC-5** | Edit a card field; click primary | One PUT reflecting edit; click «افزودن سطح» → row count +1, still cards (no table) |

### 4. FU-3 — Per-cell error clear (AC-6..AC-7)

| AC | Arrange / Act | Assert |
| --- | --- | --- |
| **AC-6** | Trigger save with bad hours (e.g. `"۱۰۱x"` or empty) → assert `.cp-field-error`, `aria-invalid="true"`, `[data-ladder-summary]` | Then `input` with valid value → **three separate asserts**: error gone, aria-invalid removed, summary gone |
| **AC-7** | Two cells in error; `input` on one | That cell cleared; the other keeps `.cp-field-error` + `aria-invalid` (proves not bulk `clearCellErrors`) |

### 5. FU-4 selftests (AC-8..AC-11) + preservation (AC-12)

| AC | Notes |
| --- | --- |
| **AC-8** | Empty ladder → add → name → hours `"۱۰"` → add → second hours `"11"` |
| **AC-9** | Table-driven or sequential: `"١٠"` → `"11"`; `" ۱۰ "` → `"11"` |
| **AC-10** | Keep M-31 ASCII; numeric server `minimumLifetimeHours: 20` → `"21"`; `"0"` → `"1"`; ≥2 rows ending in 20 → `"21"` (**A-07**) |
| **AC-11** | Invalid `"abc"` / `"-5"` / `"1.5"` / `""` → next `"1"`; no throw; layer still open |
| **AC-12** | Do not edit existing assert messages; success log line unchanged |

### 6. Forbidden tactics

No `cp-layer.js` edits; no `index.html`; no other `app.js` lines; no UI copy/class/aria; no Skip; no regex/source-text tests; no weakening M-31; no `S51_08_*`; no committed mutants.

---

## TDD RED→GREEN design (mandatory)

### RED (base `4f6551b7`, before product fix)

1. Add AC-8 (and AC-9) selftest blocks **first** against unfixed `lastHours()`.
2. Expect RED: second hours value is `"1"` (because `Number("۱۰")` is `NaN` → fallback 0 → `+1`), assertion message names AC-8/AC-9.
3. Optionally show AC-10 ASCII M-31 still green on base (proves ASCII path).

### GREEN

1. Apply **only** the `lastHours()` unwrap body.
2. AC-8/AC-9 turn GREEN; AC-10/AC-11 green; existing M-31 still green.
3. Add FU-1..FU-3 blocks (may be green on base for product paths — they are coverage/kills for QA mutants, not RED product proofs).
4. `git diff` shows only fenced files.

### Mutant loop (after GREEN)

Run each **A-01..A-07** and **QA-M2/M3/M4** variant on a scratch tree; expect named assertion failure; restore. Document A-03 equivalence if Stage 2 finds `.value` without `.ok` indistinguishable under AC-11 (both yield fallback 0 for failed parses). **Zero app survivors. Never commit mutants.**

---

## Concrete product mutants A-01..A-07 (scratch)

| ID | Needle (concrete edit intent) | Expected RED signal |
| --- | --- | --- |
| **A-01** | Restore `Number(h)` string path | AC-8/AC-9 fail (next `"1"`) |
| **A-02** | `const n = cpParseInt(h);` without unwrap | AC-8 + M-31/AC-10 ASCII fail |
| **A-03** | `.value` without `.ok`, guard kept | **EQUIVALENT (ADJ-2)** |
| **A-03b** | `return cpParseInt(h).value;` | AC-11 (`"NaN"`) |
| **A-04a/b** | Fallback `0` → `1` / `NaN` | AC-11 (`"2"` / `"NaN"`) |
| **A-05a/b** | At add `:3068`, `+ 1` → `+ 0` / `- 1` | M-31 / AC-8/AC-10 |
| **A-06** | Delete fast path | **EQUIVALENT (ADJ-3)** |
| **A-06b** | Fast path `return 0` | **EQUIVALENT** on add path (Stage 3: `readDomIntoRows` stringifies first); document |
| **A-07** | `rows[0]` instead of last | AC-10 (5,20 → expected 21) |

## Concrete QA mutants (scratch product tree; restore)

| ID | Needle | Kill AC |
| --- | --- | --- |
| **QA-M2a** | Remove `ctrlKey` from Enter chord | AC-1 |
| **QA-M2b** | Remove `metaKey` | AC-2 |
| **QA-M2c** | Delete Ctrl/Cmd branch | AC-1/2 |
| **QA-M2d** | Drop `!primary.disabled` guard | AC-3 disabled |
| **QA-M3a** | Force `isWide = true` | AC-4 |
| **QA-M3b** | Break `.cp-ladder-cards` / `asTable=true` for cards | AC-4/5 |
| **QA-M4a** | Remove `err.remove()` | AC-6 |
| **QA-M4b** | Remove `removeAttribute("aria-invalid")` | AC-6 |
| **QA-M4c** | Remove summary removal | AC-6 |
| **QA-M4d** | Replace per-cell body with `clearCellErrors()` | AC-7 |

---

## Complexity tracking

| Topic | Decision |
| --- | --- |
| Product surface | Single function body — no editor refactor |
| Test helpers | Minimal keydown helper only if it reduces duplication |
| A-03 | Stage 2 reachability check; do not expand fence |
| Wrapper CS | Unchanged — banner string already expected |

---

## Implementation phases (Stage 3 preview)

1. **Gate** — explicit implement approval; reconfirm criteria hash + fence.
2. **RED** — AC-8/AC-9 on base → `"1"`.
3. **GREEN** — `lastHours()` unwrap; AC-8..AC-11 green.
4. **Coverage** — AC-1..AC-7 blocks; AC-12 preservation.
5. **Mutants** — A-* + QA-* scratch kills; restore.
6. **Prove** — node selftest ok; dotnet build/tests; full agent test run; exact-SHA 5/5 CI; fence diff.
