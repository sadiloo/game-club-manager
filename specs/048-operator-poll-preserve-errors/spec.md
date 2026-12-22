# Feature Specification: Operator poll / background paths preserve `#error` (Issue #25)

**Feature Branch**: `cursor/operator-poll-preserve-errors` (git); SpecKit dir `specs/048-operator-poll-preserve-errors`

**Created**: 2026-12-22

**Status**: Stage 3 — implement under Stage 2 **PLAN GO WITH ADJUSTMENTS (`ADJ-1..ADJ-3`)**. Single push; **NO PR** (`develop` opens PR).

**Input**: Locked Stage 1 Criteria (`/cursor/stores/bot/briefs/operator-poll-preserve-errors/criteria.md`, sha256 `2634623a834fad5bddb838aa258079b4186cd376f8545577c9d3fdd0c8ea22b5`) — Issue **#25** Lane 1; **FULL gate** (touches `src/GameClub.Server/wwwroot/operator/app.js`). Criteria **AC-1..AC-17** and pre-plan mutant intents **MI-1..MI-13** are binding. Closes PR #5 re-review I1: operator-visible errors cleared / overwritten by later auto-refresh / unrelated background API calls.

**Base commit (Stage 2 branch root)**: `2b41baa5a90ec79f8cbc28d370d638f980d4a275` (`main`, Merge PR #137).

**Classification (Stage 3)**: **FULL gate**. Behavioural `AC-*` + reachable `MI-*` killed with zero survivors. TDD (AC-1 / AC-2 red on base first). Exact-SHA `ci.yml` green. Zero source-regex / source-text proofs. Zero invented Persian copy. Zero UI copy/layout changes (`index.html`, CSS untouched).

**Parallel Lane 2**: Issue #10 (`047-create-user-validation`: server C# / `OperatorControllers.cs` / server tests / `specs/047-create-user-validation/**`). **Zero** file overlap. This lane must not touch any server `.cs` and must use only the two new, uniquely named test files below.

**Scope fence**:

### Stage 2 (this push) — ONLY

- `specs/048-operator-poll-preserve-errors/**`

### Stage 3 allow-list (planned; document here / plan / tasks)

- `src/GameClub.Server/wwwroot/operator/app.js` — chip options + background-failure preserve-non-empty `#error` behaviour
- New `tests/GameClub.Server.Tests/Scripts/operator-poll-preserve-errors-selftest.mjs`
- New `tests/GameClub.Server.Tests/OperatorPollPreserveErrorsJsTests.cs`
- `specs/048-operator-poll-preserve-errors/**`

### Strictly forbidden

- Any server `.cs` (including `OperatorControllers.cs`), `index.html`, `cp-layer.js`, CSS, migrations
- Edits to existing selftests / existing test expectations (including `income-month-table-selftest.mjs` N6/r6c-*)
- `specs/047-create-user-validation/**` and any Lane 2 Issue #10 path
- `.github/**`, `.cursor/**`, `scripts/**`, installer / Kiosk / Shell
- Invented Persian UI copy; dismiss control; UI layout changes; source-regex proofs; new `Skip=`; sleeps/retries; weakened asserts

---

## Goal

Stop periodic / background / SignalR-driven operator panel requests from clearing or overwriting an already-visible `#error` message, while:

1. Keeping foreground user actions clearing / painting `#error` as today (OC-1 = A).
2. Still painting `#error` when a background request fails **and** `#error` is empty (locked IM11A N6/r6c-1c / N6/r6c-3) (OC-2 = A).
3. Making the 60 s `refreshServerStatusChip` never touch `#error` via `{ background: true, suppressError: true }` (OC-4 = A).
4. Adding **no** dismiss control and **zero** UI copy/layout changes (OC-3 = A).
5. Leaving foreground→background-helper call sites out of scope (OC-5 = A).

Prove **AC-1..AC-17** and kill reachable **MI-1..MI-13** with a new behavioural jsdom selftest that invokes real recorded `setInterval` and SignalR callbacks (OC-6 = A).

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `2b41baa5a90ec79f8cbc28d370d638f980d4a275` |
| Criteria hash | **PASS** — sha256 `2634623a834fad5bddb838aa258079b4186cd376f8545577c9d3fdd0c8ea22b5` |
| Feature dir | **PASS** — `specs/048-operator-poll-preserve-errors` (OC-7) |
| Git branch | **PASS** — `cursor/operator-poll-preserve-errors` |
| Goal already met on base? | **NO** — chip (`P2`) clears `#error` on every success; P1/P3/P4 overwrite `#error` on background HTTP failure |
| Lane 2 Issue #10 overlap | **PASS** — Stage 3 allow-list has **0** Lane 2 / server `.cs` paths |
| Business / UI clarify | **PASS** — **0** open beyond locked `OC-1..OC-7` |
| Spec Kit installed | **PASS** — `.specify/` present; bash scripts |
| Feature pointer (local, gitignored) | **PASS** — `.specify/feature.json` → `specs/048-operator-poll-preserve-errors` |

### Observed `main` (`2b41baa5`) ground truth (read-only)

| Claim | Confirmed on `2b41baa5` |
| --- | --- |
| `#error` markup | `index.html:241` — `<p id="error" role="alert"></p>` |
| `showError` | `app.js:178–185` — busy `cpLayer` → dialog; else `#error.textContent = msg \|\| ""` |
| `api()` clear | `app.js:296–339` — `:300–302` clears via `showError("")` when `!isBackground`; `:322–324` paints failure unless `suppressError` |
| Issue citation stale | Clearing line is `app.js:301`, not `app.js:13` |
| **P2 chip leak** | `refreshServerStatusChip` `:972–988` → `api("/api/operator/server-status")` **without** `{ background: true }` at `:976`; `setInterval(..., 60000)` at `:1022` |
| **P1 10 s poll** | Login `:1027–1032` — `refreshGrid` / `refreshLowStock` / `refreshPendingC2c` / `refreshPendingWalletTopups`; interval from `window.__operatorPollIntervalMs` (default 10000) |
| `refreshGrid` | `:1117–1120` — `/grid` `{ background: true }`; then `refreshPrepaidGlobalAlerts` |
| Prepaid global | `:1102` — per-tile `/prepaid` `{ background: true }` |
| Low stock | `:346` — `/catalog/low-stock` `{ background: true }` |
| Pending C2C | `:1249` — `/payments/pending-card-to-card` `{ background: true }` |
| Pending wallet | `:2015` — `/members/wallet/pending` `{ background: true }` |
| **P3 5 s prepaid** | Script-load `setInterval` `:2093–2096` (`window.__prepaidRefreshIntervalMs`, default 5000) → `refreshPrepaidStatus` `:2073` `{ background: true }` + `refreshPrepaidGlobalAlerts` |
| **P4 SignalR** | `:1038` — `hub.on("gridRefresh", () => refreshGrid()…)` |
| **P5/P6 IP-lock** | `PLL_POLL_MS = 30000` `:4817`; `pllPollTimer` `:5110–5115`; expiry `setTimeout` `:5158–5161`; `pllApi` → `api` with `background` + `suppressError: true` `:5513–5516` |
| Locked IM11A | `income-month-table-selftest.mjs` N6/r6c-1c ~`:567–570`, N6/r6c-3 ~`:616–618` — empty `#error` + grid background HTTP 500 **must paint** `#error` |
| Selftest template | `void-role-visibility-selftest.mjs` records `setInterval` (`:122–125`), finds 10000 ms poll (`findPollCallback` `:229–236`), fakes `signalR` |
| xUnit pattern | `VoidRoleVisibilityJsTests.cs` → `NodeScriptRunner` |

---

## Clarifications

### Locked open choices (`OC-1..OC-7`) — verbatim

Locked by بن for Stage 2 (Issue #25 / Lane 1). Recorded verbatim from the Stage 2 kickoff:

- **OC-1 = A:** Periodic, background, and SignalR paths only; foreground user actions keep clearing `#error`.
- **OC-2 = A:** A failed background request must NOT overwrite an already non-empty `#error`, while still painting `#error` when `#error` is empty (keeps `income-month-table-selftest.mjs` `N6/r6c-1c` and `N6/r6c-3` green).
- **OC-3 = A:** No dismiss control; zero UI copy/layout changes.
- **OC-4 = A:** `refreshServerStatusChip()` uses `{ background: true, suppressError: true }` so chip polling and chip failures never touch `#error`.
- **OC-5 = A:** User actions calling background helpers are out of scope (follow-up).
- **OC-6 = A:** New `tests/GameClub.Server.Tests/Scripts/operator-poll-preserve-errors-selftest.mjs` + `OperatorPollPreserveErrorsJsTests.cs` xUnit runner, triggering real recorded `setInterval` & SignalR callbacks in jsdom.
- **OC-7:** `specs/048-operator-poll-preserve-errors/**`.

### `/speckit.clarify` — 2026-12-22

**0 open clarify questions.**

Rationale: `OC-1..OC-7` are pre-locked and recorded verbatim above. Criteria **AC-1..AC-17**, mutant intents **MI-1..MI-13**, file fence, behavioural-proof bar, locked IM11A empty-`#error` paint, and zero UI copy/layout changes are fully specified. No new business / product / Persian UI / pricing ambiguity surfaced during specify. No `[NEEDS CLARIFICATION]` markers remain. No `clarify-questions.md` produced.

Proceed through `plan` → `tasks` → `analyze`. **STOP before implement.** Do **not** write `APPROVED: implement 048-operator-poll-preserve-errors`.

### Stage 2 binding adjustments (`ADJ-1..ADJ-3`) — 2026-12-22

From `/cursor/stores/bot/briefs/operator-poll-preserve-errors/stage2/REPORT.md` (sha256 `0a77f31722ac227e8b4a5e20e685e1004c5b83395447a2ccc83e2ed2b449e4ac`). Locked by بن with `APPROVED: implement 048-operator-poll-preserve-errors`.

- **ADJ-1 (AC-3 / OC-4):** Add a `refreshServerStatusChip` HTTP 500 case where `#error` starts **empty** and assert it stays empty (kills **M2**, **M19**).
- **ADJ-2 (AC-7 / MI-11):** Add IP-lock (`pll`) poll HTTP 500 cases where `#error` starts **empty**, for both the 30 s poll and the expiry refresh (1 s tick → 2000 ms timeout) (kills **M14**).
- **ADJ-3 (AC-4 / MI-4):** In the 10 s poll test, return at least one grid tile with a `sessionId` and assert `/api/operator/sessions/{id}/prepaid` was requested (kills **M7**).

Locked concrete mutants **M1..M17, M19** (18/18). **M18** equivalent / not locked.

---

## Gaps addressed

| ID | Defect (criteria / Issue #25) | Spec response |
| --- | --- | --- |
| **I1 / P2** | 60 s chip clears `#error` on every success (and paints on failure) | **AC-1..AC-3**, **OC-4 = A**, **MI-1**, **MI-2**, **MI-13** |
| **P1/P3/P4 fail overwrite** | Background HTTP failure overwrites an active `#error` | **AC-8**, **OC-2 = A**, **MI-12** |
| **Empty `#error` paint** | Must keep IM11A N6/r6c-1c / N6/r6c-3 green | **AC-8** empty case; **OC-2 = A** |
| **Foreground semantics** | Operators still need clear-on-action + replace-on-new-error | **AC-9**, **AC-10**, **OC-1 = A**, **MI-9**, **MI-10** |
| **Dismiss wording** | Issue says "until dismisses"; no control exists | **AC-14**, **OC-3 = A** — no dismiss UI |
| **P5/P6 regression** | IP-lock polls already suppress; must stay safe | **AC-7**, **MI-11** |
| **Busy cpLayer** | `showError` routing must stay | **AC-11** |
| **Lane fence** | Must not collide with Issue #10 server work | **AC-15**, Stage 3 allow-list |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Chip and polls never clear / overwrite an active error (Priority: P1)

As an operator with a visible `#error` message, when the 60 s server-status chip, the 10 s grid poll, the 5 s prepaid poll, or a SignalR `gridRefresh` runs (success or, for chip, failure), `#error.textContent` MUST stay exactly unchanged. The chip MUST still update its own UI. Polls MUST still issue the same requests. No dismiss control is added.

**Why this priority**: Closes Issue #25 I1 — the steady leak on success is the chip; polls must not erase an active message.

**Independent Test**: New jsdom selftest (OC-6) logs in via `#loginBtn`, seeds a known `#error` (foreground failure or `showError`), invokes recorded 60000 / 10000 / 5000 ms callbacks and the captured SignalR `gridRefresh` handler, asserts `#error` unchanged + request / chip side effects.

**Acceptance Scenarios**:

1. **Given** active `#error` and all requests succeeding on base, **When** the recorded 60000 ms chip callback runs, **Then** `#error` is cleared — RED evidence on base (**AC-1**).
2. **Given** active `#error` after the fix and chip GET succeeding, **When** the 60 s callback runs, **Then** `#error` is unchanged and `#serverStatusChip` still updates (**AC-2**, **MI-1**, **MI-13**).
3. **Given** active `#error` and chip GET failing, **When** the 60 s callback runs, **Then** `#error` is unchanged and the chip shows its empty failure state (**AC-3**, **MI-2**, **OC-4 = A**).
4. **Given** active `#error` and all P1 poll requests succeeding, **When** the 10 s poll callback runs, **Then** `#error` is unchanged and the same request set is issued (**AC-4**, **MI-3..MI-7**).
5. **Given** selected session, active `#error`, successful prepaid responses, **When** the 5 s prepaid callback runs, **Then** `#error` is unchanged (**AC-5**, **MI-4**, **MI-8**).
6. **Given** fake `signalR` capturing `gridRefresh`, active `#error`, successful responses, **When** the handler fires, **Then** `#error` is unchanged (**AC-6**, **MI-3**).

---

### User Story 2 — Background failures preserve non-empty `#error`; empty still paints (Priority: P1)

As an operator with a non-empty `#error`, a failing background request from the 10 s poll, 5 s prepaid poll, or SignalR `gridRefresh` MUST leave `#error` unchanged. As an operator with an **empty** `#error`, the same background grid HTTP 500 MUST still paint `#error` (IM11A N6/r6c-1c / N6/r6c-3 stay green). IP-lock background polls (P5/P6) MUST continue to leave `#error` untouched on success and failure.

**Why this priority**: OC-2 = A is the locked meaning of "new meaningful message" vs poll noise; empty-paint is a locked regression contract.

**Independent Test**: Same selftest — seed non-empty vs empty `#error`, force HTTP 500 on `/grid` (and peers as needed), invoke recorded callbacks; also Manager pll 30000 ms + expiry paths.

**Acceptance Scenarios**:

1. **Given** non-empty `#error` and background `/grid` (or poll peer) HTTP 4xx/5xx, **When** P1/P3/P4 callbacks run, **Then** `#error` stays exactly the prior message (**AC-8** non-empty, **MI-12**).
2. **Given** empty `#error` and background `/grid` HTTP 500, **When** `api("/api/operator/grid", { background: true })` / poll path runs, **Then** `#error` is painted (N6/r6c-3 contract) (**AC-8** empty).
3. **Given** Manager session and active `#error`, **When** 30000 ms pll poll and expiry refresh run with success or failure, **Then** `#error` is unchanged (**AC-7**, **MI-11**).

---

### User Story 3 — Foreground semantics, cpLayer, fence, CI (Priority: P1)

As an operator, explicit foreground `api()` calls (no `background`) MUST still clear the previous `#error` on start and MUST paint a new message on failure. Busy `cpLayer` `showError` routing MUST stay unchanged. No UI copy/layout/dismiss changes. New tests drive real recorded timers/SignalR — no sleeps, no source-regex proofs. Diff stays inside the Stage 3 allow-list. Existing selftests stay green unmodified. Exact-SHA CI green.

**Why this priority**: Locks OC-1 / OC-3 / AC-9..AC-17 so the fix does not change intentional user-action error UX or leak into Lane 2.

**Independent Test**: Foreground action in the new selftest; cpLayer busy scenario; run existing `*-selftest.mjs` suite unmodified; fence + CI checks in tasks.

**Acceptance Scenarios**:

1. **Given** preserved `#error`, **When** a foreground action succeeds, **Then** `#error` is cleared (**AC-9**, **MI-9**, **MI-10**).
2. **Given** preserved `#error`, **When** a foreground action fails, **Then** `#error` is replaced with the new message (**AC-10**).
3. **Given** busy `cpLayer`, **When** `showError` is used, **Then** routing to the dialog is unchanged; background preserve logic does not rewrite `showError` (**AC-11**).
4. **Given** AC scenarios, **When** counting requests / console, **Then** no extra refresh loops and zero `console.error` / jsdom errors (**AC-12**, **AC-17**).
5. **Given** Stage 3 head, **When** running existing Scripts selftests, **Then** all stay green unmodified (**AC-13**).
6. **Given** Stage 3 diff, **When** inspecting files / markup / CSS / Persian strings, **Then** only allow-list paths change; zero UI copy/layout/dismiss (**AC-14**, **AC-15**, **OC-3 = A**); exact-SHA CI (**AC-16**).

---

### Edge Cases

- Proof bar = real shipped `app.js` in jsdom; invoke **recorded** `setInterval` callbacks (60000 / 10000 / 5000 / 30000) and captured SignalR handler — never wall-clock waits (**AC-17**).
- Non-empty means `#error.textContent` is already a non-empty string before the background failure paint decision (**OC-2 = A**).
- Empty `#error` + background HTTP 500 must still paint — do **not** choose OC-2 = C (**AC-8**, IM11A).
- Chip failure must not paint even when `#error` is empty (**OC-4 = A** / `suppressError`) — distinct from OC-2 poll failure paint-when-empty.
- `showError` busy-dialog branch stays byte-behaviour-identical; preserve logic lives at the `api()` call/decision site, not by inventing dialog routing (**AC-11**).
- Foreground paths that incidentally call background helpers (tile → `refreshPrepaidStatus`, post-action `refreshGrid`, etc.) stay out of scope (**OC-5 = A**).
- Direct `fetch` outside `api()` (history CSV `:3848`, kiosk free-idle PUT `:4458`) are user clicks — out of Issue #25 periodic scope under OC-1 = A.
- Zero invented Persian; no dismiss button/control (**OC-3 = A**, **AC-14**).

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001 (AC-1)**: On base `2b41baa5`, with active `#error` and successful chip GET, invoking the recorded 60000 ms callback MUST clear `#error` (RED evidence before product edit).
- **FR-002 (AC-2)**: After the fix, with active `#error` and successful chip GET, the 60 s callback MUST leave `#error.textContent` exactly unchanged and MUST still update `#serverStatusChip`.
- **FR-003 (AC-3)**: With active `#error` and chip GET failure, the 60 s callback MUST leave `#error` unchanged; chip failure UI (empty chip) unchanged (**OC-4 = A**).
- **FR-004 (AC-4)**: With active `#error` and successful P1 poll requests, the 10 s callback MUST leave `#error` unchanged and MUST issue the same request set.
- **FR-005 (AC-5)**: With selected session, active `#error`, successful prepaid responses, the 5 s callback MUST leave `#error` unchanged.
- **FR-006 (AC-6)**: With fake SignalR `gridRefresh`, active `#error`, successful responses, the handler MUST leave `#error` unchanged.
- **FR-007 (AC-7)**: As Manager, pll 30000 ms poll and expiry refresh (success and failure) MUST leave active `#error` unchanged.
- **FR-008 (AC-8)**: Background failure from P1/P3/P4 MUST NOT overwrite non-empty `#error`; with empty `#error`, grid background HTTP 500 MUST still paint `#error` (IM11A N6/r6c-1c / N6/r6c-3) (**OC-2 = A**).
- **FR-009 (AC-9)**: Foreground `api()` (no `background`) MUST still clear previous `#error` when the call starts / succeeds per today's semantics (**OC-1 = A**).
- **FR-010 (AC-10)**: A foreground failure after a preserved error MUST replace `#error` with the new message.
- **FR-011 (AC-11)**: Busy `cpLayer` `showError` routing (`:179–182`) MUST remain unchanged; background preserve must not rewrite that routing.
- **FR-012 (AC-12)**: During AC scenarios, request count per poll tick equals baseline (no extra loops); zero `console.error` / jsdom errors.
- **FR-013 (AC-13)**: All existing `tests/GameClub.Server.Tests/Scripts/*-selftest.mjs` stay green unmodified (no edited expectations).
- **FR-014 (AC-14)**: `index.html`, `*.css`, and all Persian strings unchanged; no dismiss control (**OC-3 = A**).
- **FR-015 (AC-15)**: Stage 3 diff ONLY allow-list paths; zero server `.cs`; zero Lane 2 Issue #10 overlap.
- **FR-016 (AC-16)**: Every `ci.yml` job green on the exact PR HEAD SHA (Stage 3 merge gate).
- **FR-017 (AC-17)**: No sleeps, raised timeouts, retries, `[Skip]`/`[Flaky]`, or removed/loosened asserts; timers driven by recorded callbacks only.
- **FR-018 (OC-4)**: `refreshServerStatusChip()` MUST call `api` with `{ background: true, suppressError: true }` (or equivalent that never clears/paints `#error`).
- **FR-019 (OC-2)**: Background failure paint MUST be gated on empty `#error` (non-empty preserved; empty still paints).
- **FR-020 (OC-6)**: Proof via new `operator-poll-preserve-errors-selftest.mjs` + `OperatorPollPreserveErrorsJsTests.cs` only; real recorded intervals + SignalR.
- **FR-021 (MI)**: Reachable **MI-1..MI-13** killed behaviourally with zero survivors; no source-regex killers.

### Key Entities

- **`#error`**: operator alert `<p id="error" role="alert">`; preservation target.
- **`api(path, options)`**: central fetch helper; `background` / `suppressError` flags; Stage 3 failure-paint gate for OC-2 = A.
- **`showError(msg)`**: paints `#error` or busy `cpLayer` dialog; routing unchanged (AC-11).
- **`refreshServerStatusChip()`**: 60 s chip path (P2); must use background + suppressError (OC-4 = A).
- **10 s poll / 5 s prepaid poll / SignalR `gridRefresh`**: P1 / P3 / P4 preserve paths.
- **`pllLoadList` / `pllApi`**: P5/P6 already suppressed; regression surface (AC-7 / MI-11).
- **jsdom selftest + xUnit runner**: primary behavioural proof (OC-6 = A).

---

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: AC-1..AC-17 proven by behavioural jsdom selftest (+ existing selftests unmodified for AC-13); zero regex/source-text proofs.
- **SC-002**: Reachable MI-1..MI-13 each applied → named RED behavioural test → restored. Zero survivors.
- **SC-003**: TDD — AC-1 (chip clears on base) and AC-2 target asserted RED on base before GREEN product edit.
- **SC-004**: `scripts/agent/build.sh` + targeted tests green; full `scripts/agent/test.sh all` (net10.0) once at end of Stage 3; exact-SHA CI green (**AC-16**).
- **SC-005**: Diff fence = Stage 3 allow-list + specs only; CRLF=0; no new `Skip=`; zero UI copy/layout; IM11A N6/r6c-* green unmodified.

---

## Assumptions

- Seeded / mocked login via real `#loginBtn` is sufficient; no panel logout exists on base.
- `void-role-visibility-selftest.mjs` setInterval-recorder + SignalR fake is the harness model.
- IM11A N6/r6c-1c / N6/r6c-3 remain the locked empty-`#error` background-paint contract.
- Spec number `048` is correct; Lane 2 owns `047`.
- Issue text "dismisses them" is satisfied without a dismiss control under OC-3 = A (cleared by next foreground action or replaced by a new foreground message).

---

## Out of scope

- Dismiss control / any `index.html` / CSS / Persian copy changes (OC-3 = A)
- Changing foreground clear-on-action semantics (OC-1 = A)
- Foreground paths that call background helpers (OC-5 = A) — follow-up only
- Treating background failures as always-overwrite (OC-2 = B) or never-paint (OC-2 = C)
- Extending an existing selftest instead of the new pair (OC-6 = B)
- Any server `.cs` / Lane 2 Issue #10 / `specs/047-*`
- `/speckit.implement` in Stage 2
- Opening a PR in Stage 2
- Writing `APPROVED: implement 048-operator-poll-preserve-errors`
