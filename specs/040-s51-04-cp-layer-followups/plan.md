# Implementation Plan: S51-04 cp-layer follow-ups Items 1–7 (Issue #95)

**Branch**: `cursor/s51-04-cp-layer-followups` | **Date**: 2026-12-21 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/040-s51-04-cp-layer-followups/spec.md` (**AC-1..AC-10**, Items 1–7, mutants A-*/T-*; **0 open clarify questions**; **OC-1..OC-4** locked). Locked criteria sha256 `cf9edcf678e9a5de29f6b06abe5fe9cc0195c7d3227640cca1c5d52e947b94f6`.

**Stage 3 implement** under Stage 2 **PLAN GO WITH ADJUSTMENTS (ADJ-1..ADJ-4)**. **NO PR** this stage (single push to feature branch).

**Base**: `main` `fd5a4f9705f6a0edd296e94ef7f2d7ada6cb5ee2`.

**Clarify**: **0 open clarify questions** (recorded in `spec.md` § Clarifications). **OC-1..OC-4** locked. No `clarify-questions.md`.

## Stage 2 binding adjustments (ADJ-1..ADJ-4)

| ADJ | Binding |
| --- | --- |
| **ADJ-1** | AC-4 same-turn probe after `cpAlert` (no panel / title ≠ during-drop) + owns `cpLayer` while open / none after Back |
| **ADJ-2** | Success `refreshGrid()` **after** try/catch (not inside try) |
| **ADJ-3** | AC-5 timeout ≥5000; distinct raw; exact TIMEOUT_MSG; control plain Error shows raw |
| **ADJ-4** | AC-7 three fixtures: login+app, app-only, no-app (open+close) |

## Summary

Close Issue #95 follow-ups from PR #93 / S51-04:

| Item | Nature | Stage 3 action |
| --- | --- | --- |
| **1** | **Product** — F4 double `refreshGrid` on error | **OC-1**: keep catch `:1653`; move `:1665` refresh to success path only |
| **2** | Assertion-only RTL | Extend E2E title vs close boxes (**AC-2**) |
| **3** | Assertion-only `cpConfirm` w/o `onConfirm` | New selftest (**AC-3**); no `cpConfirm` edit |
| **4** | Assertion-only during-`pendingDrop` handoff | New Chromium E2E (**AC-4**); wording ≤500 ms (**OC-4**); no `enqueueOrRun` edit |
| **5** | **Product** — keep AbortError map; delete dead abortController | **OC-2**: keep `:652`; remove `:621–623`; unit test (**AC-5**) |
| **6** | Dead code delete | Delete `app.js:4054–4082` (**AC-6**) |
| **7** | **Product** — remove body inert fallback | **OC-3**: remove `:292–294` + `var app`; test (**AC-7**) |

Gate: **FULL / `speed-1`** — zero surviving app mutants on changed behaviour + QA mutant kills + exact-SHA CI 5/5.

## Technical context

| Item | Value |
| --- | --- |
| Product paths (verified) | `src/GameClub.Server/wwwroot/operator/app.js`, `…/operator/cp-layer.js` |
| F4 edit | `app.js` try/catch/finally `:1640–1666` only |
| Dead helper delete | `app.js:4054–4082` only |
| cp-layer edits | `setPageInert` `:286–305` + `runWithBusy` `:610–656` **only** |
| TIMEOUT_MSG | `cp-layer.js:6` — `زمان درخواست تمام شد؛ دوباره تلاش کنید.` |
| awaitDrop window | 500 ms timer `:432–437` (**OC-4** — not 180 ms) |
| Tests (add only) | `tests/GameClub.Server.Tests/Scripts/s51-04-cp-layer-selftest.mjs`, `…/s51-04-flows-selftest.mjs` |
| E2E (additions only) | `tests/GameClub.Server.Tests/S51_04_CpLayerHistoryE2eTests.cs` |
| Local verify (Linux) | `cd tests/GameClub.Server.Tests/Scripts && npm ci` then `node` each `s51-*.mjs`; mutant runs on jsdom items locally |
| Chromium E2E + warnaserror | Via CI / `agent/scratch/*` if needed; never touch `:55432`, `gameclub_test`, `gameclub_test_ci`, `gameclub_mig_test_*` |
| Scratch CI rule (if ever used) | Separate script file; **no** code embedded in `run: \|`; `yaml.safe_load` check — **this lane forbids `.github/**`** so prefer local node + existing PR CI |
| Gate | FULL / `speed-1` — mutants + exact-SHA 5/5 CI |
| Constraints | Zero UI copy/layout; 0 Lane 1; 0 Skip; fence strict |
| Scale | Tiny product hunks + additive tests |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| **OC-1** | Keep catch refresh; success-only second refresh | Concrete F4 body below |
| **OC-2** | Keep `:652`; delete `:621–623`; unit-test AbortError | AC-5 |
| **OC-3** | Remove body fallback + `var app`; never inert body/root | AC-7 |
| **OC-4** | Window = `awaitDrop`/`pendingDrop` ≤500 ms | AC-4 wording + E2E |
| Business / PO | **0 open** | Implement AC text as locked |
| UI copy | Zero changes | Never edit `index.html` / CSS / strings (except deleting dead never-rendered panel) |
| Lane 1 | Overlap 0 | Never touch `*RoundingSettings*` / `S51_09_*` |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 1 only (no implement) | PASS |
| File fence: allow-list only; 0 index.html / Lane 1 / other selftests | PASS |
| TDD RED→GREEN planned (AC-1 count=2, AC-7 body inert on base) | PASS |
| FULL gate mutants A-* + T-* planned | PASS |
| No fake-green / no Skip / no weaken existing asserts | PASS |
| Stage 1 push OK / **NO PR** | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/040-s51-04-cp-layer-followups/
├── spec.md       # Feature spec + clarify (0 open Qs; OC-1..OC-4)
├── plan.md       # This file
├── tasks.md      # Ordered TDD / gate tasks
└── analyze.md    # Coverage / consistency verdict
```

### Source & tests (Stage 3 allow-list ONLY)

```text
src/GameClub.Server/wwwroot/operator/app.js
  # EDIT ONLY: F4 onSubmit try/catch/finally :1640-1666
  # DELETE ONLY: :4054-4082 dead ss14 transfer confirm helpers

src/GameClub.Server/wwwroot/operator/cp-layer.js
  # EDIT ONLY: setPageInert :286-305 and runWithBusy :610-656

tests/GameClub.Server.Tests/Scripts/s51-04-cp-layer-selftest.mjs   # ADD tests
tests/GameClub.Server.Tests/Scripts/s51-04-flows-selftest.mjs      # ADD tests
tests/GameClub.Server.Tests/S51_04_CpLayerHistoryE2eTests.cs       # ADD asserts/fact

# READ-ONLY (must NOT edit):
src/GameClub.Server/wwwroot/operator/index.html
enqueueOrRun / cpConfirm / awaitDrop / buildHeader (behaviour covered by tests only)
*RoundingSettings* / S51_09_* / other selftests / .github/**
```

**Forbidden**: `index.html` + any CSS/copy; all other `src/**`; Lane 1 files; other selftests/E2E; `.github/**`; `package*.json`; `specs/010-*`; `specs/039-*`; Skip; weakened asserts; committed mutants.

**Structure decision (minimal)**: Surgical product hunks per OC-*; append AC blocks to existing selftests; extend existing RTL E2E + add one during-drop fact; reuse existing `boot` / `requests` / Playwright helpers.

---

## Detailed design

### 1. Item 1 — F4 refresh (**OC-1**, AC-1)

**Today** (`app.js:1640–1666` excerpt):

```javascript
try {
  await api(/* transfer POST */);
  document.getElementById("sessionActions").classList.add("hidden");
  if (showFault && faultChk) faultChk.checked = markSourceBroken;
} catch (e) {
  await refreshGrid();
  if (e && F4_TARGET_ERROR_CODES.has(e.code) && sheetApi) {
    /* rebuildRadios from lastGridTiles */
  }
  throw e;
} finally {
  await refreshGrid();
}
```

**Target** (behavioural; **ADJ-2**):

```javascript
try {
  await api(/* transfer POST */);
  document.getElementById("sessionActions").classList.add("hidden");
  if (showFault && faultChk) faultChk.checked = markSourceBroken;
} catch (e) {
  await refreshGrid(); // keep — load-bearing for rebuild
  if (e && F4_TARGET_ERROR_CODES.has(e.code) && sheetApi) {
    /* rebuildRadios unchanged */
  }
  throw e;
}
await refreshGrid(); // success path only — AFTER try/catch (ADJ-2)
```

Notes:

- Catch refresh stays (**A-F4-NO-CATCH-REFRESH**).
- Success refresh once (**A-F4-NO-SUCCESS-REFRESH**).
- No finally → error path count 1 (**A-F4-DOUBLE**).
- Keep `throw e` (**A-F4-SWALLOW**).

**Selftest (`s51-04-flows-selftest.mjs`)**: count `requests.filter(r => r.url.includes("/grid") && r.method === "GET")` **after** primary click minus before; assert `=== 1` for success, target-error, and non-target-error cases. Existing rebuild assert (`ids === "C"`) remains. **T-COUNT**: test must fail if count is 2 or 0.

### 2. Item 7 — `setPageInert` (**OC-3**, AC-7)

**Today**:

```javascript
function setPageInert(on) {
  var doc = global.document;
  var app = doc.getElementById("app") || doc.body; // unused
  var targets = [];
  if (doc.getElementById("app")) {
    targets.push(doc.getElementById("login"), doc.getElementById("app"));
  } else {
    targets.push(doc.body);
  }
  /* forEach inert / aria-hidden; skip t === root */
}
```

**Target**:

```javascript
function setPageInert(on) {
  var doc = global.document;
  var targets = [];
  if (doc.getElementById("app")) {
    targets.push(doc.getElementById("login"), doc.getElementById("app"));
  }
  /* same forEach; never push body; never inert root */
}
```

**Selftest**: fixture **without** `#app` (and optionally without `#login`); open `cpConfirm`; assert `document.body.inert !== true`, no `aria-hidden` on body; `#cpLayerRoot` never inert/aria-hidden; no throw. Existing M-FOCUS-TRAP with `#app` remains. **RED on base**: body gets inert.

### 3. Item 5 — `runWithBusy` (**OC-2**, AC-5)

- **Keep** `:652` `if (err && err.name === "AbortError") msg = TIMEOUT_MSG;`
- **Delete** `:621–623` `if (layer.abortController) { … abort … }`
- **Unit test**: `cpConfirm({ onConfirm: () => Promise.reject(Object.assign(new Error("x"), { name: "AbortError" })), /* timeout ≫ */ })` → after primary: server-error text === `TIMEOUT_MSG`, panel open, primary not aria-busy; later cancel → `false`.

Existing timeout tests must stay green (prove abortController removal is equivalent-by-deletion).

### 4. Item 6 — dead helpers (AC-6)

Delete `app.js:4054–4082` entirely. `git grep` for `ss14ConfirmTransferIfGame|ss14EnsureTransferConfirm|ss14TransferConfirmEl` over `src/` and `tests/` = 0. Do not touch `specs/010-*`. F4 flows unchanged and green.

### 5. Item 3 — no-`onConfirm` (AC-3)

Additive selftest only (product already closes with `"success"`). Cover: primary → `true`; cancel / Esc / scrim / × → `false`; resolve-once; focus restore; `#app.inert` cleared. Kill **A-CONFIRM-NOCB-FALSE** / **T-NOCB**.

### 6. Item 2 — RTL (AC-2)

In `e2e_s51_04_overflow_and_rtl_and_toast_phone`, after existing titleBox width assert, get close box and assert:

- `title.X >= close.X + close.Width - 1`
- `title.X + title.Width > close.X + close.Width`

No CSS / `index.html` change. **T-RTL** fails if order flipped in scratch.

### 7. Item 4 — during-drop handoff (AC-4, OC-4)

New fact (name e.g. `e2e_s51_04_history_during_drop_handoff`) in `S51_04_CpLayerHistoryE2eTests.cs`:

1. `pushState({marker:'pre'})`
2. Open `cpConfirm`
3. **One** `EvaluateAsync` turn: click cancel **and** immediately `cpAlert({ title: 'during-drop', … })`
4. Assert first promise `false`
5. `WaitForFunction` title === `during-drop` (no sleeps)
6. `GoBack` → panel closed; `history.state.marker === 'pre'`; no `cpLayer` token; path still `/operator`

Spec/plan wording: window = Back/`popstate` **`awaitDrop`/`pendingDrop` (up to 500 ms)**, not 180 ms. Existing `e2e_s51_04_history_queue_handoff` unchanged. Product `enqueueOrRun` already has `|| pendingDrop` — **do not edit**; AC-4 kills **A-DROP-GUARD** if removed in scratch.

### 8. Forbidden tactics

No `index.html`/CSS/copy; no edits outside allow-list hunks; no Lane 1; no Skip; no weakened asserts; no committed mutants; no Stage 1 PR; no `.github/**` (scratch CI only via existing mechanisms / separate script if parent later expands fence — not this Stage 1).

---

## TDD RED→GREEN design (mandatory)

### RED (base `fd5a4f97`, before product fixes)

1. **AC-1**: Add exact grid-GET count asserts (`=== 1`) on error path **first** against unfixed F4 → expect **RED** (actual **2** because catch+finally). Record assertion message. Also prove count fails at **0** under intentional drop (T-COUNT) in mutant loop later.
2. **AC-7**: Add no-`#app` inert asserts **first** → expect **RED** (body gets `inert` / `aria-hidden` via fallback).
3. Assertion-only items (AC-2, AC-3, AC-4, AC-5 mapping): show **RED under their mutants** (not necessarily RED on base product).

### GREEN

1. Apply F4 success-only refresh (**OC-1**) → AC-1 green.
2. Apply `setPageInert` remove body fallback (**OC-3**) → AC-7 green.
3. Keep `:652`; delete `:621–623`; add AC-5 test → green; timeout tests green.
4. Delete dead helpers → AC-6.
5. Add AC-2 / AC-3 / AC-4 coverage.
6. `git diff` only fenced paths.

### Mutant loop (after GREEN)

Scratch-apply each A-* / verify T-*; expect named assertion failure; restore. **Zero app survivors. Never commit mutants.**

---

## Concrete product mutants (scratch)

| ID | Needle (concrete edit intent) | Expected RED signal |
| --- | --- | --- |
| **A-F4-DOUBLE** | Restore `finally { await refreshGrid(); }` | AC-1 count 2 |
| **A-F4-NO-CATCH-REFRESH** | Remove catch `await refreshGrid()` | AC-1 count 0 / stale radios (B still listed) |
| **A-F4-NO-SUCCESS-REFRESH** | Remove success-path refresh | AC-1 success count 0 |
| **A-F4-SWALLOW** | Remove `throw e` | sheet closes / existing+AC-1 |
| **A-ABORT-MAP** | Delete `:652` or map to other string | AC-5 |
| **A-INERT-BODY** | Re-add `targets.push(doc.body)` else branch | AC-7 |
| **A-INERT-APP** | Drop `#app` push / skip clear | M-FOCUS-TRAP + AC-7 |
| **A-DROP-GUARD** | Remove `\|\| pendingDrop` in `enqueueOrRun` | AC-4 |
| **A-CONFIRM-NOCB-FALSE** | `closeActive("cancel")` in no-onConfirm branch | AC-3 primary≠true |

## Concrete QA / test mutants

| ID | Needle | Kill AC |
| --- | --- | --- |
| **T-RTL** | Swap close/title DOM order or flip `row-reverse` in scratch CSS | AC-2 |
| **T-COUNT** | Weak assert `> 0` only / accept 2 | AC-1 must still fail at 2 and 0 |
| **T-DROP** | Sleeps instead of state; or miss marker/cpLayer asserts | AC-4 + A-DROP-GUARD |
| **T-NOCB** | Only test cancel; miss primary→true | AC-3 |
| **T-ABORT** | Soft assert on message / miss stay-open | AC-5 |
| **T-BODY** | Skip body/root checks | AC-7 |

---

## Complexity tracking

| Topic | Decision |
| --- | --- |
| Product surface | Three surgical hunks (F4 refresh, setPageInert, runWithBusy) + one deletion block |
| Tests | Additive only in three allow-listed test files |
| enqueueOrRun / cpConfirm | **No product edit** — covered by AC-3/AC-4 |
| Scratch CI | Not required for Stage 1; Stage 3 uses local node + PR CI; if scratch ever needed: separate script, no inline `run: \|`, `yaml.safe_load` — but **`.github/**` forbidden** in this fence |

---

## Implementation phases (Stage 3 preview)

1. **Gate** — explicit implement approval; reconfirm criteria hash + fence + OC-1..OC-4.
2. **RED** — AC-1 count=2 + AC-7 body inert on base.
3. **GREEN** — F4 OC-1; setPageInert OC-3; runWithBusy OC-2; delete helpers.
4. **Coverage** — AC-2, AC-3, AC-4, AC-5, AC-6 proof.
5. **Mutants** — A-* + T-* scratch kills; restore.
6. **Prove** — all s51-*.mjs ok; `dotnet build -warnaserror`; full agent test run; exact-SHA 5/5 CI; fence diff; Server test count > baseline.
