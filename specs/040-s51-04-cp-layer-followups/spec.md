# Feature Specification: S51-04 cp-layer follow-ups Items 1–7 (Issue #95)

**Feature Branch**: `cursor/s51-04-cp-layer-followups` (git); SpecKit dir `specs/040-s51-04-cp-layer-followups`

**Created**: 2026-12-21

**Status**: Stage 3 implement — Stage 2 **PLAN GO WITH ADJUSTMENTS (ADJ-1..ADJ-4)** on Stage 1 SHA `1ecf1c29248e71b09c551fb72ce5779f8ccfe93d`. Binding ADJ folded into implement. **No PR** this stage (single push to feature branch).

**Input**: Locked Pre-Spec Criteria (`/cursor/stores/bot/s51-04-cp-layer-followups/criteria.md`, sha256 `cf9edcf678e9a5de29f6b06abe5fe9cc0195c7d3227640cca1c5d52e947b94f6`) — non-blocking follow-ups **Items 1–7** from PR #93 / S51-04 (review-notes §5; QA FU-1..FU-4; survivors QA-NEW-2c, M-REJ-TIMEOUT-LAYER, M-HIST-QUEUE-HANDOFF). Issue **#95**. Gate: **FULL gate / `speed-1`**.

**Base commit (Stage 1 branch root)**: `fd5a4f9705f6a0edd296e94ef7f2d7ada6cb5ee2` (`main`).

**Classification (Stage 3)**: **FULL gate / `speed-1`** — surgical product fixes in `operator/app.js` (F4 refresh + dead helper delete) and `operator/cp-layer.js` (`setPageInert` + `runWithBusy` only) plus additive jsdom / Chromium E2E coverage. Exact-SHA `pull_request` CI **5/5** green + zero surviving app mutants on changed behaviour + QA mutant kills → `speed-1` auto-merge.

**Scope fence (Stage 3 — planned)**:
- **Allow**:
  - `src/GameClub.Server/wwwroot/operator/app.js` — **only** F4 `onSubmit` transfer `try`/`catch`/`finally` (~`:1640–1666`) and deletion of dead helpers `:4054–4082` (`ss14TransferConfirmEl`, `ss14EnsureTransferConfirm`, `ss14ConfirmTransferIfGame`). No other `app.js` lines.
  - `src/GameClub.Server/wwwroot/operator/cp-layer.js` — **only** `setPageInert` (`:286–305`) and `runWithBusy` (`:610–656`). No other `cp-layer.js` lines (incl. no edits to `enqueueOrRun`, `cpConfirm`, `awaitDrop`, `buildHeader`).
  - `tests/GameClub.Server.Tests/Scripts/s51-04-cp-layer-selftest.mjs` — **add** tests only.
  - `tests/GameClub.Server.Tests/Scripts/s51-04-flows-selftest.mjs` — **add** tests only (grid-GET counting for AC-1).
  - `tests/GameClub.Server.Tests/S51_04_CpLayerHistoryE2eTests.cs` — **additions only** (RTL title/close assert + new during-drop handoff fact).
  - `specs/040-s51-04-cp-layer-followups/**`
- **Forbidden**:
  - `index.html`, any CSS / copy / label / layout
  - All server/Billing/Kiosk/Shell C# under `src/**` (incl. `*RoundingSettings*`, `S51_09_*` — Lane 1 / Issue #94: **zero overlap**)
  - Other selftests / E2E files (incl. s51-06/07 harnesses); other xUnit wrappers
  - `.github/**`, `package*.json`, `specs/010-*`, `specs/039-*`
  - Any `Skip =`; weakening/deleting existing asserts; committed mutants

**Product / UX**: **Zero** user-visible UI copy, label, or layout changes. `index.html` untouched. Item 6 deletes Persian strings inside the **never-rendered** `#ss14TransferConfirm` dead panel (no callers) → no visible change. Item 2 is assertion-only against existing RTL CSS (`.cp-header{flex-direction:row-reverse}` under `<html dir="rtl">`). Item 7 only affects pages without `#app`; operator panel always has `#app`. ⇒ `@Ui/Ux` review **not needed**.

**Stage 3 Gate Profile (`speed-1` / FULL)**:
- Exact-SHA **5/5 `pull_request` CI green**
- App mutants **A-F4-***, **A-ABORT-MAP**, **A-INERT-***, **A-DROP-GUARD**, **A-CONFIRM-NOCB-FALSE** killed (0 survivors on app/product code)
- QA / test-kill intents **T-RTL**, **T-COUNT**, **T-DROP**, **T-NOCB**, **T-ABORT**, **T-BODY** killed
- RED proof: AC-1 count=2 and AC-7 body inert on base `fd5a4f97`; assertion-only ACs fail under their mutants
- All existing selftest asserts preserved; banners still print `s51-04-cp-layer-selftest: ok` / `s51-04-flows-selftest: ok` (or current success lines); all 12+ Node selftests + all `S51_04*` / `OperatorPanelE2eTests` stay green; Server test count > baseline; 0 skipped additions

---

## Goal

Close S51-04 non-blocking follow-ups **Items 1–7** for the operator cp-layer / F4 transfer path:

1. **Item 1 (F4 double `refreshGrid`)**: Keep the catch `refreshGrid` (needed for `F4_TARGET_ERROR_CODES` radio rebuild) and move the `finally` refresh to the **success path only** → exactly **one** grid GET on success and **one** on error (**OC-1**).
2. **Item 2 (RTL header)**: In 390 px RTL E2E, assert title is entirely to the right of × (no CSS change).
3. **Item 3 (`cpConfirm` w/o `onConfirm`)**: Primary → resolves `true` (close `"success"`); cancel / Esc / scrim / × → `false`; once each; focus restored; inert cleared.
4. **Item 4 (close-window / queue handoff)**: Spec and E2E describe the window as the Back/`popstate` **`awaitDrop` / `pendingDrop` window (≤ 500 ms)**, not 180 ms (**OC-4**); prove a confirm opened during that window becomes visible and owns exactly one history entry.
5. **Item 5 (`AbortError` mapping)**: Keep mapping at `runWithBusy` `:652` with a new unit test; remove dead `layer.abortController` block `:621–623` (**OC-2**).
6. **Item 6 (dead helper)**: Delete `ss14TransferConfirmEl` / `ss14EnsureTransferConfirm` / `ss14ConfirmTransferIfGame` (`app.js:4054–4082`); `git grep` over src/tests = 0.
7. **Item 7 (`setPageInert` body fallback)**: Remove `body` fallback and unused `var app`; with `#app` absent, `<body>` and `#cpLayerRoot` **never** get `inert` / `aria-hidden` (**OC-3**).

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `fd5a4f9705f6a0edd296e94ef7f2d7ada6cb5ee2` |
| Criteria hash | **PASS** — sha256 `cf9edcf678e9a5de29f6b06abe5fe9cc0195c7d3227640cca1c5d52e947b94f6` |
| Feature dir | **PASS** — `specs/040-s51-04-cp-layer-followups` |
| Git branch | **PASS** — `cursor/s51-04-cp-layer-followups` |
| Paths verified | **PASS** — product under `wwwroot/operator/` (`app.js`, `cp-layer.js`); not bare `wwwroot/` |
| Goal already met on base? | **NO** — F4 `finally` still refreshes on error (`app.js:1665`) → 2 GETs; body fallback still present (`cp-layer.js:292–294`); dead `abortController` `:621–623` and dead ss14 helpers `:4054–4082` still present; AC-2/3/4/5 mapping/asserts incomplete |
| Lane 1 / S51_09 / RoundingSettings overlap | **PASS** — Stage 3 allow-list has **0** `*RoundingSettings*` / `S51_09_*` |
| Business / UI clarify | **PASS** — **0** open (OC-1..OC-4 locked; zero new copy) |

### Observed `main` (`fd5a4f97`) ground truth (read-only)

| Claim | Confirmed |
| --- | --- |
| F4 `onSubmit` try/catch/finally | `app.js:1640–1666` — catch `await refreshGrid()` **`:1653`** (load-bearing for rebuild `:1654–1662`); `finally` `await refreshGrid()` **`:1665`** |
| `F4_TARGET_ERROR_CODES` | `app.js:196–203` (`same_station`, `transfer_type`, `inactive`, `target_unavailable`, `no_group`, `station_busy`) |
| Dead helpers | `app.js:4054–4082` — `ss14TransferConfirmEl`, `ss14EnsureTransferConfirm`, `ss14ConfirmTransferIfGame`; **0 callers** in src/tests (only historical refs in `specs/010-s51-04-cp-layer/*`) |
| `setPageInert` | `cp-layer.js:286–305` — unused `var app` **`:288`**; with `#app` pushes `#login`+`#app`; else `targets.push(doc.body)` **`:292–294`**; skips `t === root` |
| `#cpLayerRoot` | Created under `doc.body` at `ensureDom` `:231–235` → body-as-inert hides dialog from AT (latent defect) |
| `awaitDrop` / `pendingDrop` | `cp-layer.js:428–457` — **500 ms** fallback timer `:432–437`; `onPopState` clears pendingDrop `:464–466` |
| `closeActive` | `:524+` — `active=null` then `awaitDrop(histId).then(finish)` (unless `fromPop`) |
| `enqueueOrRun` | `:562–568` — queues when `active \|\| pendingDrop` |
| `runWithBusy` | `:610–656` — dead `layer.abortController` **`:621–623`**; `AbortError` → `TIMEOUT_MSG` **`:652`**; `TIMEOUT_MSG` = `زمان درخواست تمام شد؛ دوباره تلاش کنید.` (`:6`) |
| `cpConfirm` no-`onConfirm` | `:712+` — primary else branch `closeActive("success")` `:759–760`; `onClosed` resolves `reason === "success"` `:744–746` |
| `buildHeader` DOM order | close appended before title `:659–681` |
| Existing E2E queue handoff | `e2e_s51_04_history_queue_handoff` `:195–216` queues while `active` is set — does **not** cover during-`pendingDrop` window |
| Existing RTL E2E | `e2e_s51_04_overflow_and_rtl_and_toast_phone` `:260–307` — titleBox width vs panel; **no** title-vs-close X assert yet |
| Flows selftest F4 error | `s51-04-flows-selftest.mjs` target-error rebuild `:221–265`; session-error asserts `grids > gridsBefore` only (`:302–305`) — **not** exact count === 1 |
| Cp-layer selftest harness | Default fixture **has** `#app` (`:32–36`); focus-restore loop passes `onConfirm: undefined` for non-success closes (`:567`) with **no** resolve-value assert for no-callback primary |

---

## Clarifications

### `/speckit.clarify` — 2026-12-21

**0 open clarify questions.**

Rationale (locked criteria + pre-locked technical choices; status: locked after clarify):

- **OC-1 (Item 1):** Keep catch refresh (`app.js:1653`); move `finally` refresh (`:1665`) to the success path only → exactly 1 `refreshGrid()` on success and 1 on error. (Rejected alternative: dropping catch refresh breaks radio rebuild on stale data.)
- **OC-2 (Item 5):** Keep `AbortError` mapping (`cp-layer.js:652`) with a new unit test; remove dead `layer.abortController` (`:621–623`).
- **OC-3 (Item 7):** Remove `body` fallback (`:292–294`) and unused `var app` (`:288`); test that `<body>` and dialog root never get `inert`/`aria-hidden`.
- **OC-4 (Item 4):** Describe the close window as the Back/`popstate` `awaitDrop` window (up to **500 ms**), not 180 ms.
- Items 1–7, **AC-1..AC-10**, file fence, UI = zero copy/layout, and mutant intents are fully locked.
- No business, Persian UI copy, or non-obvious technical ambiguity remains beyond OC-1..OC-4.
- No `[NEEDS CLARIFICATION]` markers remain.
- No `clarify-questions.md` produced.

Proceed through `plan` → `tasks` → `analyze`. **STOP before implement.**

### Stage 2 binding adjustments (ADJ-1..ADJ-4) — 2026-12-22

| ADJ | Binding implement rule |
| --- | --- |
| **ADJ-1** | AC-4: same-turn probe after `cpAlert` — panel not visible / title ≠ `during-drop`; assert alert owns `history.state.cpLayer` while open and none after Back; zero sleeps. |
| **ADJ-2** | OC-1: success `refreshGrid()` **after** the `try/catch` block (not inside `try`). |
| **ADJ-3** | AC-5: timeout ≥5000 ms; AbortError with distinct Persian raw ≠ TIMEOUT_MSG; exact TIMEOUT_MSG shown; control plain `Error` shows raw (kills always-map). |
| **ADJ-4** | AC-7: three fixtures — `#login`+`#app`, `#app` only, no `#app` (open + after close). |

---

## Gaps addressed

| ID | Defect | Spec response |
| --- | --- | --- |
| **Item 1** | Error path issues 2 grid GETs (`catch` + `finally`) | **AC-1** + product: success-only second refresh (**OC-1**) |
| **Item 2** | RTL title/close order unproven at 390 px | **AC-2** E2E assert only |
| **Item 3** | no-`onConfirm` resolve value unproven (QA-NEW-2c survivor) | **AC-3** selftest |
| **Item 4** | during-`pendingDrop` queue handoff unproven (M-HIST-QUEUE-HANDOFF); "180 ms" drift | **AC-4** E2E + wording ≤500 ms (**OC-4**) |
| **Item 5** | AbortError mapping untested; dead `abortController` | **AC-5** keep map + unit test; delete `:621–623` (**OC-2**) |
| **Item 6** | Dead ss14 transfer confirm helpers | **AC-6** delete `:4054–4082` |
| **Item 7** | Body inert fallback hides `#cpLayerRoot` | **AC-7** remove fallback (**OC-3**) |
| **Preservation** | Temptation to Skip / weaken | **AC-8** |
| **TDD / DDD** | RED-first + no new globals | **AC-9** |
| **Lane 1** | Overlap with RoundingSettings / S51_09 | **AC-10** fence |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Item 1 F4 single grid refresh (Priority: P1)

As an operator submitting F4 station transfer, the panel MUST issue **exactly one** `GET` grid refresh on API error (any code) and **exactly one** on success. For an `F4_TARGET_ERROR_CODES` error, rebuilt radios MUST reflect the **post-error refreshed** grid (a target that became busy is absent). The error is still rethrown (sheet stays open with server error).

**Why this priority**: Load-bearing product defect (double GET on error); FULL gate mutants A-F4-*.

**Independent test**: `s51-04-flows-selftest.mjs` counting grid fetches (**AC-1**).

**Acceptance Scenarios**:

1. **Given** F4 open with a selected free target, **When** transfer POST fails with `station_busy` (or other `F4_TARGET_ERROR_CODES`) and refreshed grid drops that target, **Then** exactly **1** grid GET after submit, radios omit the busy target, sheet stays open with server error (**AC-1**).
2. **Given** F4 open, **When** transfer POST fails with a non-target code (e.g. `not_transferable`), **Then** exactly **1** grid GET after submit; sheet open with error (**AC-1**).
3. **Given** F4 open, **When** transfer POST succeeds, **Then** exactly **1** grid GET after submit; session actions hidden (**AC-1**).

---

### User Story 2 — Item 5 AbortError mapping + dead abortController (Priority: P1)

As a confirm whose `onConfirm` rejects immediately with `{ name: "AbortError" }` (timeout ≫), the layer MUST show server error exactly `TIMEOUT_MSG`, stay open, clear busy, and later cancel MUST resolve `false`. Dead `layer.abortController` block is removed; existing timeout tests stay green.

**Why this priority**: Contract reachability of `:652`; OC-2; mutant A-ABORT-MAP.

**Independent test**: `s51-04-cp-layer-selftest.mjs` (**AC-5**).

---

### User Story 3 — Item 7 setPageInert without body fallback (Priority: P1)

With `#app` present: `#login`/`#app` get inert+aria-hidden while open and clear on close (existing). With `#app` absent: `<body>` and `#cpLayerRoot` **never** get `inert`/`aria-hidden` while open; no throw. Unused `var app` removed.

**Why this priority**: Latent a11y defect; OC-3; mutants A-INERT-*.

**Independent test**: `s51-04-cp-layer-selftest.mjs` (**AC-7**); RED on base (body gets inert).

---

### User Story 4 — Item 3 cpConfirm without onConfirm (Priority: P1)

`cpConfirm` with no `onConfirm`: primary click → resolves `true`, layer closed, no throw/unhandled rejection; cancel, Esc, scrim, × each → resolves `false`; each resolves exactly once; focus restored; inert cleared.

**Why this priority**: Kill survivor QA-NEW-2c (**A-CONFIRM-NOCB-FALSE**).

**Independent test**: `s51-04-cp-layer-selftest.mjs` (**AC-3**); assertion-only on existing product (no `cpConfirm` edit).

---

### User Story 5 — Item 4 during-drop queue handoff (Priority: P1)

Real-Chromium E2E: with a confirm open over `{marker:'pre'}`, in **one** evaluate turn click cancel and immediately call `cpAlert({title:'during-drop'})`. Assert: first promise `false`; 'during-drop' becomes visible (`waitForFunction`, no sleeps); it owns exactly one history entry — `GoBack` closes it and lands on `marker==='pre'`; no `cpLayer` token left; no dead entry. Window wording = `awaitDrop`/`pendingDrop` ≤ **500 ms** (**OC-4**).

**Why this priority**: Kill survivor M-HIST-QUEUE-HANDOFF (**A-DROP-GUARD**); existing handoff only covers queue-while-active.

**Independent test**: new fact in `S51_04_CpLayerHistoryE2eTests.cs` (**AC-4**); no product edit to `enqueueOrRun` (guard already present; fence forbids editing it).

---

### User Story 6 — Item 2 RTL title vs close (Priority: P2)

In the 390 px RTL E2E, `title.X >= close.X + close.Width - 1` (title entirely right of ×) and title right edge > close right edge; existing assertions unchanged.

**Why this priority**: Assertion-only; no CSS.

**Independent test**: extend `e2e_s51_04_overflow_and_rtl_and_toast_phone` (**AC-2**).

---

### User Story 7 — Item 6 dead helper removal (Priority: P2)

`ss14ConfirmTransferIfGame`, `ss14EnsureTransferConfirm`, `ss14TransferConfirmEl` absent from `src/**`; `git grep` over src/tests = 0; F4 flow tests unchanged and green.

**Why this priority**: Dead code cleanup; equivalent-by-deletion.

**Independent test**: grep + existing F4 flows green (**AC-6**).

---

### User Story 8 — Preservation + fence + gate (Priority: P2)

No existing assertion removed/relaxed; test count strictly increases; 0 `Skip =`; all 12+ Node selftests and all `S51_04*` / `OperatorPanelE2eTests` stay green; diff only in allow-list; 0 Lane 1 overlap; mutants killed; exact-SHA CI 5/5 (**AC-8..AC-10**).

---

### Edge Cases

- Catch refresh is **load-bearing** for `F4_TARGET_ERROR_CODES` rebuild from `lastGridTiles` — must not be dropped (**A-F4-NO-CATCH-REFRESH**).
- Success path must still refresh once (**A-F4-NO-SUCCESS-REFRESH**); error must still `throw e` (**A-F4-SWALLOW**).
- `AbortError` mapping must keep Persian `TIMEOUT_MSG` (not raw English/DOM message) (**A-ABORT-MAP**).
- Without `#app`, never inert body/root (**A-INERT-BODY**); with `#app`, keep targeting `#app`/`#login` and clear on close (**A-INERT-APP**).
- During-drop handoff must be state-asserted only (no sleeps); `\|\| pendingDrop` in `enqueueOrRun` must remain (**A-DROP-GUARD**).
- no-`onConfirm` primary must close with `"success"` → `true`, not `"cancel"` (**A-CONFIRM-NOCB-FALSE**).

---

## Requirements *(mandatory)*

### Functional requirements

- **FR-001**: F4 transfer `onSubmit` MUST call `refreshGrid` in `catch` (before rebuild / rethrow) and MUST call `refreshGrid` on the **success path only** (not in `finally` that also runs after catch) → exactly one grid GET on success and on error (**Item 1**, **OC-1**, **AC-1**).
- **FR-002**: On `F4_TARGET_ERROR_CODES` errors, rebuilt radios MUST reflect post-error refreshed grid; error MUST still be rethrown; sheet stays open (**AC-1**).
- **FR-003**: 390 px RTL E2E MUST assert title entirely right of close × and title right edge > close right edge; existing asserts unchanged (**Item 2**, **AC-2**).
- **FR-004**: `cpConfirm` without `onConfirm`: primary → `true`; cancel/Esc/scrim/× → `false`; once each; focus restored; inert cleared (**Item 3**, **AC-3**).
- **FR-005**: During-`pendingDrop` / `awaitDrop` window (≤ **500 ms**, **OC-4**): cancel + immediate `cpAlert({title:'during-drop'})` in one evaluate → AC-4 state asserts (**Item 4**, **AC-4**).
- **FR-006**: Keep `AbortError` → `TIMEOUT_MSG` mapping in `runWithBusy`; unit-test AC-5; remove dead `layer.abortController` block (**Item 5**, **OC-2**, **AC-5**).
- **FR-007**: Delete `ss14TransferConfirmEl` / `ss14EnsureTransferConfirm` / `ss14ConfirmTransferIfGame` from `app.js`; grep = 0 over src/tests (**Item 6**, **AC-6**).
- **FR-008**: `setPageInert`: remove body fallback + unused `var app`; never inert/aria-hide `<body>` or `#cpLayerRoot`; keep `#app`/`#login` behaviour when `#app` present (**Item 7**, **OC-3**, **AC-7**).
- **FR-009**: Non-weakening: no deleted/relaxed asserts; test count increases; 0 `Skip =`; existing S51_04 / OperatorPanel / 12+ Node selftests green (**AC-8**).
- **FR-010**: TDD RED-first for product changes (AC-1, AC-5 dead-block safety via existing timeout greens + AC-5 mapping, AC-7); assertion-only items fail under mutants; logic stays in existing functions; no new globals (**AC-9**).
- **FR-011**: Diff vs main only in § Scope fence allow-list; zero overlap with Lane 1 (`*RoundingSettings*`, `S51_09_*`) (**AC-10**).
- **FR-012**: Mutants A-F4-*, A-ABORT-MAP, A-INERT-*, A-DROP-GUARD, A-CONFIRM-NOCB-FALSE and T-* kills; 0 app survivors.
- **FR-013**: Exact-SHA `pull_request` CI 5/5 green.

### Non-weakening / forbidden

- Do not delete, skip, or loosen existing asserts.
- Do not change UI copy, CSS, classes, aria, or layout; do not touch `index.html`.
- Do not edit `cp-layer.js` outside `setPageInert` + `runWithBusy`.
- Do not edit `app.js` outside F4 try/catch/finally + dead-helper deletion.
- No regex/source-text “tests” as substitutes for behavioural asserts where ACs require behaviour.
- No `Skip =`; no committed mutant leftovers.
- Do not open a PR in Stage 1.

### Locked product mutants (concrete; Stage 2 may pin hunks)

| ID | Intent | Must kill |
| --- | --- | --- |
| **A-F4-DOUBLE** | Restore `finally` refreshGrid on error path | AC-1 (count 2) |
| **A-F4-NO-CATCH-REFRESH** | Drop the catch refresh | AC-1 (count 0 / stale radios) |
| **A-F4-NO-SUCCESS-REFRESH** | Drop success refresh | AC-1 (count 0) |
| **A-F4-SWALLOW** | Remove `throw e` | existing + AC-1 (sheet closes) |
| **A-ABORT-MAP** | Delete `:652` mapping / map to other msg | AC-5 |
| **A-INERT-BODY** | Re-add body fallback | AC-7 |
| **A-INERT-APP** | Drop `#app` target / skip clear on close | existing M-FOCUS-TRAP + AC-7 |
| **A-DROP-GUARD** | Remove `\|\| pendingDrop` in `enqueueOrRun` | AC-4 (must now be KILLED; was survivor M-HIST-QUEUE-HANDOFF) |
| **A-CONFIRM-NOCB-FALSE** | no-onConfirm branch closes with `"cancel"` | AC-3 (was survivor QA-NEW-2c) |

Removals (Item 6; `abortController` `:621–623`; `var app`) are equivalent-by-deletion; prove with `git grep` = 0 plus full green.

### Locked QA / test-kill mutants

| ID | Intent | Must kill |
| --- | --- | --- |
| **T-RTL** | Swap title/close order or flip row-reverse in scratch | AC-2 red |
| **T-COUNT** | Flows test must fail at 2 and at 0 fetches | AC-1 |
| **T-DROP** | AC-4 fails with A-DROP-GUARD; no sleeps | AC-4 |
| **T-NOCB** | AC-3 fails each close path under A-CONFIRM-NOCB-FALSE / resolve-true-on-cancel | AC-3 |
| **T-ABORT** | Break TIMEOUT_MSG / stay-open / busy-clear asserts | AC-5 |
| **T-BODY** | Allow body/root inert without failing | AC-7 |

---

## Success criteria *(mandatory)*

- **SC-001**: AC-1 green — exactly one grid GET on F4 success and on error; target-error radios use refreshed grid; RED→GREEN proved on base (count 2 → 1).
- **SC-002**: AC-5 green — AbortError → TIMEOUT_MSG; abortController dead code gone; timeout tests green.
- **SC-003**: AC-7 green — no body/root inert without `#app`; `#app` path preserved; RED→GREEN on base.
- **SC-004**: AC-2, AC-3, AC-4 green (assertion / E2E); fail under their mutants.
- **SC-005**: AC-6 — dead helpers gone; grep 0; F4 flows green.
- **SC-006**: AC-8..AC-10 — non-weakening, TDD, fence; mutants killed; CI 5/5.
- **SC-007**: Stage 1 ships specs only; **no implement**, **no PR** this stage.

---

## Out of scope (this lane)

- Any `index.html` / CSS / Persian UI copy / layout change.
- Lane 1 Issue #94 (`RoundingSettingsService.cs`, `S51_09_*`).
- Edits to `enqueueOrRun` / `cpConfirm` / `awaitDrop` / `buildHeader` product code (behaviour already correct; covered by tests).
- Rewriting F4 UX or other operator flows.
- Opening a PR in Stage 1.
- Scratch CI workflow edits (if Stage 3 needs scratch: separate script file, no code embedded in `run: |`, `yaml.safe_load` check — only if a new workflow is ever required; **this lane forbids `.github/**`**).
