# Feature Specification: S51-06 bill-flows selftest follow-ups (Issue #103)

**Feature Branch**: `cursor/s51-06-bill-flows-selftest-followups` (git); SpecKit dir `specs/037-s51-06-bill-flows-selftest-followups`

**Created**: 2026-12-21

**Status**: Stage 1 — specify + clarify + plan + tasks + analyze complete. **STOP before `implement`.** Specs committed + pushed; **NO PR**.

**Input**: Locked Pre-Spec Criteria (`/cursor/stores/bot/s51-06-bill-flows-selftest-followups/criteria.md`, sha256 `fe09a5ac60dbe2d71d746f8a5a5b1f095a4fe93ff1ca030e9e92bc72a48c5b27`) — Issue #103 non-blocking follow-ups from S51-06 / PR review r1 **F1** + QA **FU-1**; TEST-ONLY (`t1566` fast gate / `speed-1`).

**Base commit (Stage 1 branch root)**: `5e771a9694acfef962ca6ad3551285b9de5ad14c` (`main`).

**Classification (Stage 3)**: **TEST-ONLY (`t1566` fast gate, `0 src/**`)**. Product cancel/success paths and post-submit `refreshPrepaidStatus` are already correct on base; this lane only strengthens the jsdom selftest. If any new assertion fails on unmodified `app.js` at PR HEAD → **STOP-AND-ESCALATE** to بن / full gate; do **not** change expected strings or patch `src/**`.

**Scope fence (Stage 3 — planned)**:
- **Allow**:
  - `tests/GameClub.Server.Tests/Scripts/s51-06-bill-flows-selftest.mjs`
  - `specs/037-s51-06-bill-flows-selftest-followups/**`
- **Forbidden**:
  - **`0 src/**`** (incl. `app.js`, `index.html`, `cp-layer.js`)
  - **`0 installer/**`**, **`0 scripts/**`**, **`0 .github/**`**, **`0 package.json` / `package-lock.json`**
  - **Zero overlap with Lane 1 PR #127** (`app.js` product edits / `s51-07-*`)
  - Every other test file/project; no Skip/try-catch swallowing; no removed/loosened asserts; no settle/timeout bumps; no harness exit-code rewriting; no committed scratch mutants

**Product / UX**: No operator-facing change. No new Persian UI copy. No API contract change. Success text `"باطل شد."` remains product-owned and is only asserted (not redefined) by tests.

**Stage 3 Gate Profile (`t1566`)**:
- `node tests/GameClub.Server.Tests/Scripts/s51-06-bill-flows-selftest.mjs` exits 0 on unmodified `app.js`; repeated 20× with 0 failures (**AC-7**)
- All S51/SHF11 jsdom selftests (12-script set) green
- Exact-SHA **5/5 `pull_request` CI green** on PR HEAD
- Scratch-only RED-1 / RED-2 + locked mutants killed; never committed
- Fence clean: `git diff --name-only 5e771a96...HEAD` ⊆ allow-list

---

## Goal

Close Issue #103 non-blocking follow-ups: (1) make F7/F8 success-path prepaid refresh asserts ordering-aware so they wait for a GET `/prepaid` **after** the duration/amount POST (kill F1 race / interval false-green); (2) prove F6 cancel leaves `#invoiceDetail` unchanged vs a pre-open snapshot and never writes `"باطل شد."` (kill QA-M4) — without touching product code.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `5e771a9694acfef962ca6ad3551285b9de5ad14c` |
| Criteria hash | **PASS** — sha256 `fe09a5ac60dbe2d71d746f8a5a5b1f095a4fe93ff1ca030e9e92bc72a48c5b27` |
| Feature dir | **PASS** — `specs/037-s51-06-bill-flows-selftest-followups` |
| Git branch | **PASS** — `cursor/s51-06-bill-flows-selftest-followups` |
| Goal already met on base? | **NO** — F7 open2 `:479` and F8 open2 `:510` still use bare `requests.some(GET /prepaid)`; F6 cancel block `:406-423` has no `#invoiceDetail` snapshot / FU-1 assert |
| Lane 1 overlap | **PASS** — Stage 3 allow-list has **0** `src/**` / `s51-07-*` / PR #127 product files |
| Business clarify | **PASS** — **0** open (criteria fully locked; no PO / Persian-copy decision) |

### Observed `main` (`5e771a96`) ground truth (read-only)

| Claim | Confirmed |
| --- | --- |
| Classification | **TEST-ONLY (`t1566`)** — product cancel → early return; success → `"باطل شد."`; F7/F8 post-null refresh already present |
| Selftest size | `s51-06-bill-flows-selftest.mjs` **531** lines |
| `until` | `:21-28` — 10 ms poll; default `ms = 2500`; assert on timeout |
| `boot()` | `:47` resets `requests = []`; `:54-55` stubs `setInterval` → `() => 0` / `clearInterval` no-op (interval polling does **not** fire under current harness) |
| F6 cancel block | `:406-423` — open `:410`, `closeByCancel` `:419`, `"M-30 cancel 0 POST"` `:422`; **no** `#invoiceDetail` assertion |
| F6 success block | `:424-436` — `"M-31 success text"` `:434` asserts `#invoiceDetail` === `"باطل شد."` |
| F7 open2 | `:470-480` — `until(!layerOpen)` `:476`; sync `"M-35 refreshPrepaidStatus"` GET `/prepaid` `:479`; `"M-35 minutes number"` `:478` (45 / `intNum`) |
| F8 open2 | `:501-511` — `until(!layerOpen)` `:507`; sync `"M-38 refresh"` `:510`; `"M-38 amount number"` `:509` (55000 / `intNum`) |
| Other F7/F8 cancel paths | F7 open `:446-469` / F8 open `:488-500` assert POST absence only — **not** the race sites |
| Product F6 | `app.js:2008-2009` — `if (values == null) return;` then `invoiceDetail.textContent = "باطل شد.";` |
| Product F7 | `app.js:2125-2126` — `if (minutes == null) return; await refreshPrepaidStatus();` (GET after `cpPrompt` resolves / layer close) |
| Product F8 | `app.js:2143-2144` — same pattern for amount |
| Interval | `app.js:2089-2096` — `__prepaidRefreshIntervalMs` or default **5000** ms; bare “any GET /prepaid” can be satisfied by polling if interval is live |
| DOM | `index.html:437` — `<pre id="invoiceDetail"></pre>` empty initially |
| QA-M4 | Move `"باطل شد."` write **before** the null return → cancel writes success text |

---

## Clarifications

### `/speckit.clarify` — 2026-12-21

**0 open clarify questions.**

Rationale: Locked `criteria.md` fully specifies AC-1..AC-7, RED-1/RED-2 shapes, mutant intents (QA-M4, QA-M4b, F1-M1..M4, F1-D1/D2), TEST-ONLY/`t1566` classification, Stage 3 file fence, non-weakening rules, and verification. Sentinel seed text for FU-1 is exemplified (`"قبلی"`); snapshot equality + explicit not-`"باطل شد."` is unambiguous. Ordering condition is concrete (GET `/\/prepaid$/` at index **greater than** the matching POST’s index). No operator-facing Persian copy, UX, pricing, or policy choice is introduced. No non-obvious technical ambiguity remains that would change Stage 3 behaviour.

No `clarify-questions.md` produced. No `[NEEDS CLARIFICATION]` markers remain. Proceed to `/speckit.plan`.

---

## Gaps addressed

| ID | Defect | Spec response |
| --- | --- | --- |
| **G-F1-F7** | F7 open2 sync GET `/prepaid` after `until(!layerOpen)` races / can false-green on any prepaid GET | **AC-1** ordering-aware `until` |
| **G-F1-F8** | Same race on F8 open2 | **AC-2** |
| **G-M35-M38** | Risk of editing minutes/amount asserts while fixing refresh | **AC-3** retain byte-identical meaning |
| **G-WEAK-TIME** | Temptation to sleep / bump settle / raise `until` timeout / tweak interval | **AC-4** |
| **G-FU1** | F6 cancel never proves `#invoiceDetail` unchanged vs success text | **AC-5** |
| **G-PRESERVE** | Risk of dropping M-27..M-31 or other asserts | **AC-6** |
| **G-GREEN** | Must still pass on unmodified `app.js` | **AC-7** |
| **G-DEMO** | Need deterministic RED before GREEN | RED-1 / RED-2 |
| **G-MUT** | QA-M4 / F1 mutants must be killable | Locked mutant list |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — F7/F8 refresh asserts are ordering-aware (Priority: P1)

As CI / QA, after F7 (duration) and F8 (amount) success closes the layer, the selftest MUST wait until a GET matching `/\/prepaid$/` appears in `requests` at an index **strictly greater than** the POST `/prepaid/duration` or `/prepaid/amount` entry, then keep the existing `"M-35 refreshPrepaidStatus"` / `"M-38 refresh"` labels — so a delayed post-close refresh fails the base sync assert but passes under the new wait, and deleting or reordering `refreshPrepaidStatus` is killed even if interval polling exists.

**Why this priority**: Review r1 **F1**; independent of FU-1.

**Independent Test**: Edit only F7 open2 (`:470-480`) and F8 open2 (`:501-511`) inside `s51-06-bill-flows-selftest.mjs`; use existing `until` (default 2500 ms).

**Acceptance Scenarios**:

1. **Given** F7 open2 after primary submit and layer close, **When** the test continues, **Then** it `await until(() => <GET /prepaid issued after the duration POST>, "F7 refreshPrepaidStatus")` with ordering (GET index > POST index), then keeps `"M-35 refreshPrepaidStatus"` (**AC-1**).
2. **Given** F8 open2 similarly for amount POST, **When** the test continues, **Then** the same pattern with label `"F8 refreshPrepaidStatus"` (or equivalent until-msg) and kept `"M-38 refresh"` (**AC-2**).
3. **Given** `"M-35 minutes number"` / `"M-38 amount number"`, **When** AC-1/AC-2 land, **Then** regexes, expected values **45** / **55000**, and `intNum` checks stay byte-identical in meaning (**AC-3**).
4. **Given** AC-1/AC-2 waits, **When** implemented, **Then** no new sleeps, no `settle(N)` bumps, no `until` timeout raise, no body retries, no `__prepaidRefreshIntervalMs` / polling-config change unless a test proves interval cannot satisfy the ordering condition (preferred: large interval / rely on ordering) (**AC-4**).

---

### User Story 2 — F6 cancel preserves `#invoiceDetail` (Priority: P1)

As a reviewer, the F6 cancel block MUST seed or snapshot `#invoiceDetail` before opening the void sheet and, after `closeByCancel` + `await voidP` + existing settle, assert exact equality with the snapshot (new label e.g. `"FU-1 cancel preserves invoiceDetail"`) and explicitly that textContent is **not** `"باطل شد."` — killing QA-M4 / QA-M4b without changing product copy.

**Why this priority**: QA **FU-1**; kills cancel→success-text mutant.

**Independent Test**: Edit only the F6 cancel block (`:406-423`); keep M-27..M-31 and all other asserts (**AC-6**).

**Acceptance Scenarios**:

1. **Given** F6 cancel block before open, **When** the sheet is about to open, **Then** `#invoiceDetail` is seeded with a non-empty sentinel (e.g. `"قبلی"`) and/or `textContent` + `innerHTML` are snapshotted (**AC-5**).
2. **Given** cancel completed (`closeByCancel` + `await voidP` + existing settle), **When** asserts run, **Then** `#invoiceDetail` matches the snapshot exactly under label e.g. `"FU-1 cancel preserves invoiceDetail"`, and is not `"باطل شد."` (**AC-5**).
3. **Given** M-27..M-31 and every other existing assertion, **When** FU-1 is added, **Then** all remain unchanged (labels, regexes, expected strings); net assertion count only increases (**AC-6**).

---

### User Story 3 — Gate proof without product edits (Priority: P1)

As the coordinator, Stage 3 must remain TEST-ONLY: selftest exits 0 on unmodified `app.js`; 20× local repeats green; full 12-script jsdom set green; exact-SHA 5/5 CI; fence clean; scratch RED-1/RED-2 + mutants killed; escalate if product disagrees.

**Why this priority**: `t1566` / `speed-1` gate + STOP-AND-ESCALATE.

**Independent Test**: `node …/s51-06-bill-flows-selftest.mjs`; CI logs; `git diff --name-only 5e771a96...HEAD` ⊆ allow-list.

**Acceptance Scenarios**:

1. **Given** Stage 3 HEAD with unmodified `app.js`, **When** the selftest runs, **Then** exit 0 (**AC-7**).
2. **Given** the same HEAD, **When** repeated 20× and the 12-script set runs, **Then** 0 failures (**Verification**).
3. **Given** a new assert failing on unmodified product, **When** implement discovers it, **Then** STOP and escalate — do not change expected strings or edit `src/**` (**Non-weakening**).

---

## Requirements *(mandatory)*

### Functional requirements

- **FR-001 (AC-1)**: In F7 open2, after layer close, `await until` for a GET `/\/prepaid$/` whose `requests` index is **greater than** the POST `/prepaid/duration` index; keep `"M-35 refreshPrepaidStatus"`.
- **FR-002 (AC-2)**: Same for F8 open2 vs POST `/prepaid/amount`; keep `"M-38 refresh"`.
- **FR-003 (AC-3)**: Retain `"M-35 minutes number"` / `"M-38 amount number"` meaning (same regex, values 45 / 55000, `intNum`).
- **FR-004 (AC-4)**: No sleeps; no settle bumps; no until-timeout raise (default 2500); no body retries; no interval-config change unless proven necessary; prefer ordering.
- **FR-005 (AC-5 / FU-1)**: F6 cancel: seed sentinel and/or snapshot `textContent`+`innerHTML` before open; after cancel path, assert snapshot equality + not `"باطل شد."` with new FU-1 label.
- **FR-006 (AC-6)**: Preserve M-27..M-31 and every other existing assertion unchanged; net assertion count only increases.
- **FR-007 (AC-7)**: Selftest passes on unmodified `app.js` at PR HEAD; exits 0.
- **FR-008**: Scratch RED-1 (QA-M4) and RED-2 (F1 delayed fetch, F7+F8) recorded with commands + output; mutants QA-M4, QA-M4b, F1-M1..M4, F1-D1/D2 killed; never commit mutants or scratch product edits.
- **FR-009**: Fence: only the one allow-listed selftest + this specs dir; **`0 src/**`**; **0** Lane 1 PR #127 / `s51-07-*` overlap.

### Non-goals / forbidden

- Any `src/**` edit (including “tiny” QA-M4 “fix” or moving refresh)
- Changing expected Persian strings when product disagrees (escalate instead)
- Skip / try-catch swallowing / removed or relaxed asserts / broadened regexes
- Harness exit-code rewriting
- Sleeps / settle bumps / until timeout raises / body retries
- Editing other test files; `installer/**`, `scripts/**`, `.github/**`, `package*.json`
- Opening a PR in Stage 1
- Committed scratch mutant branches (must be deleted before PR)

### Locked mutants (concretize + reachability at Stage 2 / prove at Stage 3 — scratch only)

| ID | File:line (`5e771a96`) | Mutant | Killed by |
| --- | --- | --- | --- |
| **QA-M4** | `app.js:2008-2009` | Move `invoiceDetail.textContent = "باطل شد.";` **before** `if (values == null) return;` | **AC-5** (FU-1 snapshot / not success text) |
| **QA-M4b** | F6 cancel path | Write any other text to `#invoiceDetail` on cancel (e.g. clear it) | **AC-5** snapshot equality |
| **F1-M1** | `app.js:2126` | Delete `await refreshPrepaidStatus();` after F7 | **AC-1** (interval cannot satisfy ordering within 2500 ms) |
| **F1-M2** | `app.js:2144` | Delete `await refreshPrepaidStatus();` after F8 | **AC-2** |
| **F1-M3** | F7 handler | Move `refreshPrepaidStatus` before `cpPrompt` / before null-check-only path (GET precedes POST) | **AC-1** ordering |
| **F1-M4** | F8 handler | Same pre-POST refresh move | **AC-2** ordering |
| **F1-D1** | F7 after `cpPrompt` | Delay post-close refresh ~50 ms (`setTimeout`) + disable/raise interval | Base sync **FAIL**; PR **AC-1 PASS** (RED-2) |
| **F1-D2** | F8 after `cpPrompt` | Same delay for amount path | Base sync **FAIL**; PR **AC-2 PASS** (RED-2) |

Zero survivors required for these test-kill mutants; equivalents must be proven, not asserted.

### Concrete TDD RED demos (required; Stage 3 records commands + output)

- **RED-1 (FU-1)**: Scratch-apply QA-M4 on `app.js`. Base `5e771a96` selftest **PASSES** (survivor). PR test **FAILS** with the new FU-1 label. Revert.
- **RED-2 (F1 delayed fetch)**: Scratch-delay GET `/prepaid` issue after layer close (~50 ms) for F7 and F8; disable/raise interval polling. Base test **FAILS** at `"M-35 refreshPrepaidStatus"` / `"M-38 refresh"`. PR test **PASSES**. Show both F7 and F8. Revert.

---

## Success criteria

- SC-001: AC-1..AC-7 met on Stage 3 HEAD
- SC-002: `git diff --name-only 5e771a96...HEAD` ⊆ fence (selftest + `specs/037-*/**` only)
- SC-003: RED-1 + RED-2 evidence recorded; QA-M4 / QA-M4b / F1-M1..M4 / F1-D1/D2 killed
- SC-004: Selftest 20× green; 12-script set green; exact-SHA 5/5 `pull_request` CI green
- SC-005: Classification remains TEST-ONLY (`t1566`); no product defect introduced or papered over

---

## Assumptions

- Product behaviour on `5e771a96` already matches AC-5/AC-7 expected values (cancel leaves detail alone; success writes `"باطل شد."`; F7/F8 call `refreshPrepaidStatus` after successful `cpPrompt`).
- Current harness stubs `setInterval` to a no-op (`boot` `:54`); AC-1/AC-2 still must be ordering-aware so they stay correct if interval becomes live or is enabled in a mutant demo.
- Sentinel `"قبلی"` (or any non-empty seed) is sufficient for FU-1; no product copy change.
- Stage 3 does not open until explicit implement approval; Stage 1 **NO PR**.
