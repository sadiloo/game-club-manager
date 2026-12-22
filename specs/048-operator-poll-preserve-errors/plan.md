# Implementation Plan: Operator poll / background paths preserve `#error` (Issue #25)

**Branch**: `cursor/operator-poll-preserve-errors` | **Date**: 2026-12-22 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/048-operator-poll-preserve-errors/spec.md` (**AC-1..AC-17**; **MI-1..MI-13**; **0 open clarify questions**; locked **OC-1..OC-7**). Locked criteria sha256 `2634623a834fad5bddb838aa258079b4186cd376f8545577c9d3fdd0c8ea22b5`.

**Stage 3 implement** under Stage 2 **PLAN GO WITH ADJUSTMENTS (`ADJ-1..ADJ-3`)**. **NO PR** this turn (`develop` opens PR).

**Base**: `main` `2b41baa5a90ec79f8cbc28d370d638f980d4a275`.

**Clarify**: **0 open clarify questions**. **OC-1..OC-7** locked verbatim (بن). No `clarify-questions.md`.

**Locked mutants (REPORT):** **M1..M17, M19** (18/18). M18 not locked.

## Summary

**FULL gate** for Issue #25 (PR #5 re-review I1). On base `2b41baa5`:

1. **Primary success leak (P2):** `refreshServerStatusChip` calls `api("/api/operator/server-status")` without `{ background: true }`, so every 60 s tick clears `#error` at `api():301` even when the chip succeeds.
2. **Failure overwrite (P1/P3/P4):** Grid / prepaid / SignalR paths already use `{ background: true }` (success preserves), but `api():322–324` still paints failures over a non-empty `#error` unless `suppressError: true`.
3. **Locked empty paint:** `income-month-table-selftest.mjs` N6/r6c-1c / N6/r6c-3 require empty `#error` + grid background HTTP 500 to still paint.

Stage 3 (after explicit implement approval) will:

1. Change `refreshServerStatusChip` to `api(..., { background: true, suppressError: true })` (**OC-4 = A**) so chip success never clears and chip failure never paints `#error`.
2. Gate background failure painting in `api()` (**OC-2 = A**): if `isBackground && !skipErrorPaint` and `#error.textContent` is already non-empty, skip `showError(msg)`; if empty, still paint. Do **not** alter `showError`'s busy-`cpLayer` branch (**AC-11**).
3. Leave foreground clear/paint semantics unchanged (**OC-1 = A**).
4. Leave `index.html` / CSS / Persian strings / dismiss UI untouched (**OC-3 = A**).
5. Leave foreground→background-helper call sites untouched (**OC-5 = A**).
6. Add new jsdom selftest + xUnit runner that records real `setInterval` callbacks and a fake SignalR `gridRefresh` handler (**OC-6 = A**).
7. Kill reachable MI-1..MI-13 behaviourally; keep existing selftests unmodified.

## Technical context

| Item | Value |
| --- | --- |
| Language | JS (operator wwwroot `app.js`); C# xUnit + Node jsdom tests |
| App file | `src/GameClub.Server/wwwroot/operator/app.js` only |
| Testing | New `Scripts/operator-poll-preserve-errors-selftest.mjs` via `NodeScriptRunner`; existing Scripts selftests unmodified |
| Target | Linux `ubuntu` net10 CI (Node 22) |
| Gate profile | **FULL** — behavioural AC-1..AC-17 + reachable MI kill; TDD; exact-SHA CI |
| Constraints | Stage 2 = specs only; Stage 3 = allow-list only; zero Lane 2 / server `.cs`; zero UI copy/layout; zero regex proofs |
| Scale | Two surgical `app.js` behaviours (chip options + background failure gate) + one new selftest + one xUnit wrapper |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| **OC-1 = A** | Periodic / background / SignalR only; foreground keeps clearing | No change to foreground `api()` clear at `:301`; AC-9/AC-10 prove it |
| **OC-2 = A** | Background failure must not overwrite non-empty `#error`; empty still paints | Gate at `api()` failure paint; IM11A N6/r6c-* stay green unmodified |
| **OC-3 = A** | No dismiss; zero UI copy/layout | Never touch `index.html` / CSS / Persian strings |
| **OC-4 = A** | Chip `{ background: true, suppressError: true }` | Chip never clears or paints `#error`; AC-2/AC-3 |
| **OC-5 = A** | Foreground→background helpers out of scope | No edits to tile/`refreshGrid` post-action call sites beyond shared `api()` behaviour |
| **OC-6 = A** | New selftest + `OperatorPollPreserveErrorsJsTests.cs` | Model on `void-role-visibility-selftest.mjs`; invoke recorded timers + SignalR |
| **OC-7** | `specs/048-operator-poll-preserve-errors/**` | This folder |
| Clarify count | **0 open** | Implement AC text as locked |
| Lane 2 | Overlap 0 | Never touch server `.cs` or `specs/047-*` |
| **ADJ-1** | Chip HTTP 500 with **empty** `#error` stays `""` | Kills M2 / M19 |
| **ADJ-2** | pll 30 s + expiry HTTP 500 with **empty** `#error` stays `""` | Kills M14 |
| **ADJ-3** | AC-4 grid has tile with `sessionId`; assert prepaid GET | Kills M7 |
| Locked mutants | **M1..M17, M19** (18) | M18 equivalent / dropped |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 2 only (no implement) | PASS |
| File fence Stage 2 = `specs/048-*/**` only | PASS |
| Planned Stage 3 fence = brief allow-list; zero Lane 2 / server `.cs` | PASS |
| FULL gate: AC-1..AC-17 + reachable MI-* with behavioural killers | PASS |
| TDD RED→GREEN (AC-1/AC-2 red on base first) | PASS — tasks require RED first |
| Zero regex/source-text proofs; zero invented Persian; zero UI copy/layout | PASS |
| Stage 2 push OK / **NO PR** | PASS |
| No `APPROVED: implement` token | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/048-operator-poll-preserve-errors/
├── spec.md         # Feature spec + clarify (0 open Qs; OC-1..OC-7 verbatim)
├── plan.md         # This file
├── tasks.md        # Ordered TDD tasks + MI kill matrix
└── analyze.md      # Coverage / consistency verdict
```

### Source & tests (Stage 3 allow-list ONLY)

```text
src/GameClub.Server/wwwroot/operator/
└── app.js              # ONLY: chip api options + background failure preserve-non-empty gate
                        # DO NOT edit index.html / CSS / showError routing body semantics beyond callers

tests/GameClub.Server.Tests/
├── Scripts/operator-poll-preserve-errors-selftest.mjs   # NEW — jsdom; real app.js; recorded timers + SignalR
└── OperatorPollPreserveErrorsJsTests.cs                 # NEW — xUnit NodeScriptRunner wrapper
```

### Stage 3 file fence

| Allow | Forbidden |
| --- | --- |
| `src/GameClub.Server/wwwroot/operator/app.js` | `index.html`, `cp-layer.js`, CSS, any Persian copy |
| New selftest + xUnit under the two exact paths above | Existing selftest edits; any other `tests/**` edits |
| `specs/048-operator-poll-preserve-errors/**` | Any server `.cs`; `specs/047-*`; Lane 2 Issue #10 paths |
| | `.github/**`, `.cursor/**`, `scripts/**`, installer / Kiosk / Shell |
| | Source-regex proofs; new `Skip=`; sleeps/retries; weaken IM11A |

**Structure decision** (normative intent — Stage 3 code not written here):

```javascript
// refreshServerStatusChip — OC-4 = A
const st = await api("/api/operator/server-status", {
  background: true,
  suppressError: true,
});

// api() failure paint — OC-2 = A (conceptual)
if (!skipErrorPaint) {
  if (isBackground) {
    const el = document.getElementById("error");
    if (el && String(el.textContent || "") !== "") {
      // preserve non-empty #error; still throw
    } else {
      showError(msg); // empty → paint (IM11A)
    }
  } else {
    showError(msg);
  }
}
```

Do **not** change `showError`'s busy-`cpLayer` branch. Do **not** add a dismiss control. Do **not** make foreground calls background by default.

---

## Detailed design (verified against `2b41baa5`)

### 1. Chip never touches `#error` (AC-1..AC-3 / OC-4 / MI-1 / MI-2 / MI-13)

**Current** (`app.js:976`): `await api("/api/operator/server-status");` — foreground → clears on every tick; failure paints then chip `catch` empties the chip.

**Target**: pass `{ background: true, suppressError: true }`. Chip success updates badge/backup HTML as today; chip failure still empties chip text in `catch`; `#error` never cleared or painted by this path.

### 2. Background failure preserve-non-empty (AC-8 / OC-2 / MI-12)

**Current** (`app.js:322–324`): any non-`suppressError` failure calls `showError(msg)`, including `{ background: true }`.

**Target**: when `isBackground` and `#error` already has non-empty `textContent`, skip `showError(msg)` (error object still thrown). When `#error` is empty, call `showError(msg)` unchanged so N6/r6c-1c / N6/r6c-3 stay green.

Applies to P1/P3/P4 (and any other background `api()` without `suppressError`). Chip is covered by `suppressError` (stronger).

### 3. Unchanged surfaces

| Surface | Rule |
| --- | --- |
| Foreground `api()` clear at `:300–302` | Unchanged (**OC-1 = A**, AC-9/AC-10, MI-9/MI-10) |
| `showError` `:178–185` | Routing unchanged (**AC-11**) |
| Existing `{ background: true }` on grid/low-stock/c2c/wallet/prepaid | Keep; MI-3..MI-8 kill removals |
| pll `suppressError: true` `:5515` | Keep; MI-11 |
| `index.html` / CSS / Persian | Untouched (**OC-3 = A**, AC-14) |
| Foreground→helper call sites | Untouched (**OC-5 = A**) |
| Existing selftests | Unmodified (**AC-13**) |

### 4. Tests (AC-12 / OC-6)

#### 4a. jsdom selftest (primary)

Model on `void-role-visibility-selftest.mjs`:

- Load real `index.html` (scripts stripped as existing harnesses do) + `app.js` (+ `cp-layer.js` if required by login/UI).
- Record `win.setInterval` callbacks with `ms`.
- Fake `signalR.HubConnectionBuilder` to capture `hub.on("gridRefresh", …)`.
- Login via real `#loginBtn` with mocked fetch.
- Seed `#error` with a known sentinel (foreground failure or `showError`).
- Find callbacks: `ms === 60000` (chip), `ms === 10000` (or `__operatorPollIntervalMs`), `ms === 5000` (or `__prepaidRefreshIntervalMs`), `ms === 30000` (pll).
- Invoke callbacks explicitly; await settled promises; assert `#error.textContent` exact equality.
- Request log for AC-4 / AC-12 parity.
- Chip DOM assert for AC-2 update + AC-3 empty-on-failure.
- Empty-`#error` background `/grid` 500 paints (AC-8 empty / IM11A contract).
- Foreground success clear + foreground failure replace (AC-9/AC-10).
- Capture `console.error` + jsdom errors → must be zero (AC-12).

#### 4b. xUnit wrapper

Mirror `VoidRoleVisibilityJsTests.cs`:

```csharp
NodeScriptRunner.RunScriptAsync(
  NodeScriptRunner.Script("operator-poll-preserve-errors-selftest.mjs"),
  …);
NodeScriptRunner.AssertOk(…);
```

### 5. Mutant intents → concrete Stage 3 mutants

| ID | Concrete mutant (app.js) | Reachable? | Killer |
| --- | --- | --- | --- |
| **MI-1** | Revert chip to foreground `api()` (drop background/suppress) | Yes | AC-2 |
| **MI-2** | Chip clears/overwrites `#error` only on failure (e.g. paint in `catch`) | Yes | AC-3 |
| **MI-3** | Remove `{ background: true }` from `refreshGrid` `:1118` | Yes | AC-4 + AC-6 |
| **MI-4** | Remove `{ background: true }` from `refreshPrepaidGlobalAlerts` `:1102` | Yes | AC-4 / AC-5 |
| **MI-5** | Remove `{ background: true }` from `refreshLowStock` `:346` | Yes | AC-4 |
| **MI-6** | Remove `{ background: true }` from `refreshPendingC2c` `:1249` | Yes | AC-4 |
| **MI-7** | Remove `{ background: true }` from `refreshPendingWalletTopups` `:2015` | Yes | AC-4 |
| **MI-8** | Remove `{ background: true }` from `refreshPrepaidStatus` `:2073` | Yes | AC-5 |
| **MI-9** | Invert `isBackground` clear guard (`if (isBackground) showError("")`) | Yes | AC-2 / AC-4 / AC-9 |
| **MI-10** | Treat missing `background` as true (foreground becomes background) | Yes | AC-9 / AC-10 |
| **MI-11** | Drop `suppressError: true` from pll list load `:5515` | Yes (OC-2 = A in scope) | AC-7 failure case |
| **MI-12** | Remove "keep non-empty `#error`" gate for background failures | Yes (OC-2 = A) | AC-8 non-empty |
| **MI-13** | Chip refresh skips its request entirely (error survives, chip stale) | Yes | AC-2 chip-update assert |

Zero-survivor bar. Proofs are behavioural only — **no** `rg` / source-text checks of `app.js` as AC evidence.

### 6. Non-goals / follow-ups

- OC-5 = A: foreground actions that call background helpers — follow-up only.
- OC-3 = B dismiss control — needs `@Ui/Ux`; out of fence.
- Direct non-`api()` `fetch` user clicks — not periodic; out of Issue #25 under OC-1 = A.

### 7. Lane 2 fence

Issue #10 owns server C# / `OperatorControllers.cs` / server validation tests / `specs/047-create-user-validation/**`. This plan's Stage 3 allow-list shares **0** paths with that lane.

---

## Complexity tracking

| Item | Why needed | Simpler alternative rejected |
| --- | --- | --- |
| Chip `suppressError` (OC-4 = A) | Chip has its own failure UI; must never touch `#error` even when empty | `{ background: true }` only (OC-4 = B) still paints on failure subject to OC-2 |
| Non-empty gate (OC-2 = A) | Stops poll failure thrash without breaking IM11A empty paint | OC-2 = B (keep overwrite) leaves P1/P3/P4 failure leak; OC-2 = C breaks N6/r6c-3 |
| New selftest pair (OC-6 = A) | Unique names; no Lane 2 / existing-expectation churn | Extending an existing selftest (OC-6 = B) risks editing locked suites |

## Stage 2 stop

After `tasks.md` + `analyze.md`: single push of `specs/048-operator-poll-preserve-errors/**` only. **STOP before implement.** **NO PR.**
