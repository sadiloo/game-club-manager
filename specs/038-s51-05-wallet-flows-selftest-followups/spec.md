# Feature Specification: S51-05 wallet-flows selftest follow-ups (Issue #101)

**Feature Branch**: `cursor/s51-05-wallet-flows-selftest-followups` (git); SpecKit dir `specs/038-s51-05-wallet-flows-selftest-followups`

**Created**: 2026-12-21

**Status**: Stage 1 — specify + clarify + plan + tasks + analyze complete. **STOP before `implement`.** Specs committed + pushed; **NO PR**.

**Input**: Locked Pre-Spec Criteria (`/cursor/stores/bot/s51-05-wallet-flows-selftest-followups/criteria.md`, sha256 `02dac7282b13f03ef1a23239a73815e837e917f739561ea6c1598c8b907d8102`) — Issue #101 non-blocking follow-ups from QA r1/r2 (**FU-1**, **FU-2** / **QA-M-03**, **M-16**); TEST-ONLY (`t1566` fast gate / `speed-1`).

**Base commit (Stage 1 branch root)**: `c03b216cd51ecc4b6892b68ce124fc8ef701a4f5` (`main`).

**Path correction (criteria §0)**: The real selftest is **`tests/GameClub.Server.Tests/Scripts/s51-05-wallet-flows-selftest.mjs`** (stdout `"s51-05-wallet-flows-selftest: ok"`). Creating `wallet-flows-selftest.mjs` is **forbidden**.

**Classification (Stage 3)**: **TEST-ONLY (`t1566` fast gate, `0 src/**`)**. Product F3 correct POST field mapping and in-layer Back → `goBack()` are already correct on base; this lane only strengthens jsdom + one Chromium assert so QA-M-03 / M-16 cannot survive. If any new assertion fails on unmodified product at PR HEAD → **STOP-AND-ESCALATE** to بن / full gate; do **not** change expected strings or patch `src/**`.

**Scope fence (Stage 3 — planned)**:
- **Allow**:
  - `tests/GameClub.Server.Tests/Scripts/s51-05-wallet-flows-selftest.mjs` (**FU-1** only)
  - `tests/GameClub.Server.Tests/S51_05_WalletFormsHistoryE2eTests.cs` (**FU-2** — **only** `e2e_s51_05_f3_step2_inlayer_back_returns_to_pick_without_history_change` `:218-238`)
  - `specs/038-s51-05-wallet-flows-selftest-followups/**`
- **Forbidden**:
  - **`0 src/**`** (incl. `app.js`, `cp-layer.js`, `index.html`)
  - **`0 installer/**`**, **`0 scripts/**`**, **`0 .github/**`**, **`0 package.json` / `package-lock.json`**
  - Creating `wallet-flows-selftest.mjs` or editing any other selftest
  - **Zero overlap with Lane 1 PR #127** (`app.js` product edits / `s51-07-*`)
  - Every other test file/project; no Skip/try-catch swallowing; no removed/loosened asserts; no sleeps/`WaitForTimeout`/retries; no harness exit-code rewriting; no committed scratch mutants

**Product / UX**: No operator-facing change. No new Persian UI copy. No API contract change. Success toast `"اصلاح ثبت شد."` remains product-owned and is only asserted (not redefined) by tests.

**Stage 3 Gate Profile (`t1566`)**:
- `node tests/GameClub.Server.Tests/Scripts/s51-05-wallet-flows-selftest.mjs` exits 0 on unmodified `app.js` / `cp-layer.js`; prints `"s51-05-wallet-flows-selftest: ok"` with empty failures
- All S51/SHF11 jsdom selftests green (`npm ci` in Scripts then run the set)
- `S51_05_WalletFlowsJsTests` + `S51_05_WalletFormsHistoryE2eTests` via CI (Chromium/DB not run on box; never touch `:55432` / `gameclub_test*`)
- Exact-SHA **5/5 `pull_request` CI green** on PR HEAD
- Scratch-only RED-1 / RED-2 + locked mutants killed; never committed
- Fence clean: `git diff --name-only c03b216c...HEAD` ⊆ allow-list

---

## Goal

Close Issue #101 non-blocking follow-ups: (1) add an additive F3 jsdom case that submits distinct non-zero amount/gift via Persian-grouped strings and asserts per-field POST body equality so QA-M-03 cannot survive behind the symmetric-zero case; (2) strengthen the existing Chromium in-layer Back test with popstate/pushState counters (deterministic, zero sleeps) so M-16 cannot survive `history.length`-only asserts — without touching product code.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `c03b216cd51ecc4b6892b68ce124fc8ef701a4f5` |
| Criteria hash | **PASS** — sha256 `02dac7282b13f03ef1a23239a73815e837e917f739561ea6c1598c8b907d8102` |
| Feature dir | **PASS** — `specs/038-s51-05-wallet-flows-selftest-followups` (latest under `specs/` was `037-*`; `038` is next) |
| Git branch | **PASS** — `cursor/s51-05-wallet-flows-selftest-followups` |
| Goal already met on base? | **NO** — F3 submit `:501-552` only proves symmetric zeros (`:544`); Chromium in-layer Back `:218-238` only asserts `history.length` (M-16 re-push leaves length unchanged) |
| Lane 1 overlap | **PASS** — Stage 3 allow-list has **0** `src/**` / `s51-07-*` / PR #127 product files |
| Business clarify | **PASS** — **0** open (criteria fully locked; no PO / Persian-copy decision) |
| FU-2 sleep risk | **PASS** — counters install before Back click; read after existing `WaitForSelectorAsync(".cp-panel:not(.hidden) .cp-pick-row")` is causally ordered → **INCLUDE FU-2** (criteria §2) |

### Observed `main` (`c03b216c`) ground truth (read-only)

| Claim | Confirmed |
| --- | --- |
| Classification | **TEST-ONLY (`t1566`)** — product POST maps amount/gift correctly; in-layer Back calls `goBack()` |
| Selftest size | `s51-05-wallet-flows-selftest.mjs` **871** lines |
| `__pushes` wrapper | `:95-98` |
| F3 section | starts `:423`; TOPUPS GUID1/2/3 `:425-432` |
| F3 submit block | `:501-552` — amount `"0"`, gift left at null-gift prefill `"0"` (`:524-528`), desc `"  اشتباه تایپی  "` |
| F3 POST asserts | `:540-541` one POST `/api/operator/members/wallet/top-ups/${GUID2}/correct`; `:543` keys; `:544` **symmetric zeros** (`newAmountToman === 0 && newGiftToman === 0`) ⇒ **QA-M-03 survives**; `:545` `intNum`; toast `"اصلاح ثبت شد."` `:547` |
| M-16 jsdom kills | `:508` (`__pushes === 1` on step 2) and `:522` (Back restores pick, `__pushes === 1`) |
| Product `walletCorrectTopUp` | `app.js:741`; FieldSpec `:778` `newAmountToman` / `:779` `newGiftToman` (null gift → `?? 0`); onSubmit destructure `:788`; draftKey `:789-794`; **POST body `:803-808`** (`newAmountToman` `:804`, `newGiftToman` `:805`) = **QA-M-03 target** |
| Product history | `cp-layer.js` `pushLayerHistory` `:422-426`; programmatic `history.back()` `:450`; `onPopState` `:459` (`onBackStep` branch `:475-478` → `onBackStep()` then re-push); step `goBack` `:1607`; `layer.onBackStep = goBack` `:1614`; in-layer `onBack` `:1621-1622` = **M-16 target** |
| Chromium | `S51_05_WalletFormsHistoryE2eTests.cs` `[Collection("server")]` Playwright; DB via `S3TestHelpers.ResetAsync` `:87`; in-layer Back test `:218-238` asserts only `history.length` (`:227`, `:232`) ⇒ **M-16 survives Chromium** (QA r1) |
| Helpers | `type` `:110-113`; `fieldInput` `:115-119`; `intNum` `:126`; `posts` `:120`; Persian money already proven elsewhere in same file (`:226-231`, `:826-831`) |

---

## Clarifications

### `/speckit.clarify` — 2026-12-21

**0 open clarify questions.**

Rationale: Locked `criteria.md` fully specifies AC-1..AC-7, FU-2 include decision + deterministic counter shape, RED-1/RED-2 venues, mutant intents (QA-M-03 / QA-M-03b / QA-M-03c / QA-M-03d / M-16 / M-16b), TEST-ONLY/`t1566` classification, Stage 3 file fence (incl. path correction), non-weakening rules, and verification. Recommended Persian-grouped inputs `"۴۰٬۰۰۰"` / `"۲٬۰۰۰"` and success toast `"اصلاح ثبت شد."` are locked product-assert needles, not new copy. No operator-facing Persian copy, UX, pricing, or policy choice is introduced. FU-2 can be installed without sleep/`WaitForTimeout`/retry (Stage 1 confirmed). No non-obvious technical ambiguity remains that would change Stage 3 behaviour.

No `clarify-questions.md` produced. No `[NEEDS CLARIFICATION]` markers remain. Proceed to `/speckit.plan`.

---

## Gaps addressed

| ID | Defect | Spec response |
| --- | --- | --- |
| **G-FU1 / QA-M-03** | Symmetric-zero F3 body assert lets amount↔gift swap survive | **AC-1** distinct non-zero per-field asserts |
| **G-FU1-SHAPE** | Risk of sum / set / regex body checks | **AC-1/AC-2** strict equality + keys + `intNum` + toast |
| **G-HARNESS** | Temptation to call onSubmit/api directly | **AC-3** real UI path only |
| **G-PRESERVE-ZERO** | Risk of editing/removing zero-amount case `:501-552` | **AC-4** byte-identical; new case additive |
| **G-FU2 / M-16** | Chromium `history.length`-only leaves M-16 alive | **AC-5** popstate/pushState counts === 0 |
| **G-WEAK** | Skip / sleep / loosen / retries | **AC-6** |
| **G-GREEN** | Must still pass on unmodified product | **AC-7** |
| **G-DEMO** | Need deterministic RED before GREEN | RED-1 / RED-2 |
| **G-MUT** | Locked mutants must be killable | Locked mutant list |
| **G-FENCE** | Path / Lane 1 / src creep | **AC-7** + fence |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — F3 distinct non-zero correct body (FU-1) (Priority: P1)

As CI / QA, the jsdom selftest MUST add an additive F3 case that drives the real wallet-correct UI, types distinct non-zero amount and gift as Persian-grouped strings, and asserts the parsed POST body has `newAmountToman === 40000` and `newGiftToman === 2000` with **strict per-field equality** — killing QA-M-03 / QA-M-03b / QA-M-03c / QA-M-03d while leaving the existing zero-amount block byte-identical.

**Why this priority**: QA **FU-1** / **QA-M-03**; independent of FU-2.

**Independent Test**: Edit only `s51-05-wallet-flows-selftest.mjs`; add a new `boot(topUpsHandler())` block after the zero-amount case (`:501-552`); do not alter `:544`.

**Acceptance Scenarios**:

1. **Given** a fresh F3 pick→form flow on an unmodified selftest harness, **When** amount is typed `"۴۰٬۰۰۰"` and gift `"۲٬۰۰۰"` (recommended M-34 needle) via `type` + `fieldInput` labels `"مبلغ پرداختی درست (تومان)"` / `"هدیه درست (تومان)"`, description is a non-empty trimmed string, and primary is clicked, **Then** the parsed POST body has `newAmountToman === 40000` and `newGiftToman === 2000` with strict equality per field (not sum, not set membership, not regex on body text) (**AC-1**).
2. **Given** that same case, **When** asserts run, **Then** exactly one POST to `/api/operator/members/wallet/top-ups/<pickedGuid>/correct`, keys === `commandId,description,newAmountToman,newGiftToman`, both values pass `intNum`, description is trimmed, and success toast text `"اصلاح ثبت شد."` with tone `success` (**AC-2**).
3. **Given** the new case, **When** implemented, **Then** it clicks `#walletCorrectBtn` → pick row → types into labelled fields via existing helpers → clicks `[data-cp='primary']` against shipped `app.js`; no direct `onSubmit`/api call; no harness stub of `cpForm` (**AC-3**).
4. **Given** the existing zero-amount case `:501-552` (incl. `:544` symmetric-zero assertion), **When** the new case lands, **Then** that block stays byte-identical; the new case is additive (new block or clean state reset) (**AC-4**).

---

### User Story 2 — Chromium in-layer Back counters (FU-2) (Priority: P1)

As a reviewer, the existing Chromium in-layer Back test MUST install `popstate` / `pushState` counters on `window` **after** OpenPick/Step2 and **before** `ClickAsync("[data-cp='back']")`, then after the existing pick-row wait assert both counts === 0 — killing M-16 / M-16b without sleeps, without a new test method, and without loosening `history.length` / location / dead= / back-visibility asserts.

**Why this priority**: QA **FU-2** / **M-16**; Chromium survivor under length-only asserts.

**Independent Test**: Edit only `e2e_s51_05_f3_step2_inlayer_back_returns_to_pick_without_history_change` (`:218-238`).

**Acceptance Scenarios**:

1. **Given** Step 2 is open with Back visible, **When** counters are installed via `page.EvaluateAsync` (e.g. `window.__cpPop` listener on `popstate` + wrapper on `history.pushState` counting `window.__cpPush`) before the Back click, **Then** after `WaitForSelectorAsync(".cp-panel:not(.hidden) .cp-pick-row")` both counts === 0 (**AC-5**).
2. **Given** existing asserts on `history.length`, Back aria/visibility, operator location / `dead=`, and cancel dead-entry cleanup, **When** AC-5 lands, **Then** those asserts remain unchanged in meaning (**AC-5** / **AC-6**).
3. **Given** AC-5 implementation, **When** written, **Then** there is no new sleep, `WaitForTimeout`, retry, raised timeout, or new test method; if Stage 3 discovers a sleep is required → **drop FU-2** and record follow-up (do not weaken) — Stage 1 confirms this is not needed.

---

### User Story 3 — Gate proof without product edits (Priority: P1)

As the coordinator, Stage 3 must remain TEST-ONLY: selftest exits 0 on unmodified product; Chromium/CI green; fence clean; scratch RED-1/RED-2 + mutants killed; escalate if product disagrees.

**Why this priority**: `t1566` / `speed-1` gate + STOP-AND-ESCALATE.

**Independent Test**: `node …/s51-05-wallet-flows-selftest.mjs`; CI logs; `git diff --name-only c03b216c...HEAD` ⊆ allow-list.

**Acceptance Scenarios**:

1. **Given** Stage 3 HEAD with unmodified `app.js` / `cp-layer.js`, **When** the selftest runs, **Then** exit 0 and stdout `"s51-05-wallet-flows-selftest: ok"` (**AC-7** / **AC-6**).
2. **Given** the same HEAD, **When** S51/SHF11 jsdom set + exact-SHA 5/5 CI run, **Then** 0 failures (**Verification**).
3. **Given** a new assert failing on unmodified product, **When** implement discovers it, **Then** STOP and escalate — do not change expected strings or edit `src/**` (**Non-weakening**).

---

## Requirements *(mandatory)*

### Functional requirements

- **FR-001 (AC-1)**: Additive F3 case types Persian-grouped `"۴۰٬۰۰۰"` / `"۲٬۰۰۰"` and asserts `newAmountToman === 40000` and `newGiftToman === 2000` with strict per-field equality.
- **FR-002 (AC-2)**: Same case: exactly one POST to the picked group's `/correct` URL; keys === `commandId,description,newAmountToman,newGiftToman`; both `intNum`; description trimmed; toast `"اصلاح ثبت شد."` tone `success`.
- **FR-003 (AC-3)**: Real UI path only (`walletCorrectBtn` → pick → labelled `type` → primary); no direct onSubmit/api; no `cpForm` stub.
- **FR-004 (AC-4)**: Existing zero-amount block `:501-552` (incl. `:544`) stays byte-identical; new case additive.
- **FR-005 (AC-5 / FU-2)**: In-layer Back Chromium test asserts `__cpPop === 0` and `__cpPush === 0` (or equivalent names) across Back, read after existing pick-row wait; keep existing history/location/dead=/visibility asserts.
- **FR-006 (AC-6)**: No existing assertion removed, loosened, or reworded in meaning; no Skip / `.skip` / `[Fact(Skip=...)]` / try-catch swallowing / retries / new sleeps / `WaitForTimeout` / raised timeouts / regex or source-text checks of `app.js`; selftest still prints `"s51-05-wallet-flows-selftest: ok"`.
- **FR-007 (AC-7)**: Fence holds on exact SHA; selftest + Chromium tests pass on unmodified product at PR HEAD.
- **FR-008**: Scratch RED-1 (local QA-M-03) and RED-2 (scratch CI M-16) recorded with commands + output; mutants QA-M-03 / QA-M-03b / QA-M-03c / QA-M-03d / M-16 / M-16b killed; never commit mutants or scratch product edits.
- **FR-009**: Fence: only the two allow-listed test paths + this specs dir; **`0 src/**`**; **0** Lane 1 PR #127 / `s51-07-*` / `wallet-flows-selftest.mjs`.

### Non-goals / forbidden

- Any `src/**` edit (including “tiny” QA-M-03 / M-16 “fixes”)
- Creating `tests/GameClub.Server.Tests/Scripts/wallet-flows-selftest.mjs`
- Changing expected Persian strings when product disagrees (escalate instead)
- Skip / try-catch swallowing / removed or relaxed asserts / broadened regexes / source-text checks of `app.js`
- Sleeps / `WaitForTimeout` / retries / raised timeouts
- Editing other test methods/files; `installer/**`, `scripts/**`, `.github/**`, `package*.json` on the PR
- Opening a PR in Stage 1
- Committed scratch mutant branches (must be deleted before PR)
- Overlap with Lane 1 PR #127 / `s51-07-*`

### Locked mutants (concretize + reachability at Stage 2 / prove at Stage 3 — scratch only)

| ID | File:line (`c03b216c`) | Mutant | Killed by |
| --- | --- | --- | --- |
| **QA-M-03** | `app.js:804-805` | Swap `newAmountToman` / `newGiftToman` values in POST body | **AC-1** (jsdom) |
| **QA-M-03b** | `app.js:788` | Swap only in draftKey/destructure: `const { newGiftToman: newAmountToman, newAmountToman: newGiftToman }` | **AC-1** |
| **QA-M-03c** | `app.js:778-779` | FieldSpec `name` attributes swapped | **AC-1** (and prefill asserts where applicable) |
| **QA-M-03d** | POST body gift | Send `newGiftToman: 0` constant (or drop gift) | **AC-1** / **AC-2** |
| **M-16** | `cp-layer.js:1621-1622` | In-layer `onBack` → `global.history.back()` instead of `goBack()` | jsdom `:508`/`:522` **and** Chromium **AC-5** |
| **M-16b** | in-layer Back path | `goBack()` plus extra `pushLayerHistory` | **AC-5** pushState count (and jsdom `__pushes`) |

Zero survivors required for these test-kill mutants; equivalents must be proven, not asserted. All mutants applied to `src/**` only in a throwaway tree/scratch branch; **never** committed to the PR.

### Concrete TDD RED demos (required; Stage 3 records commands + output)

- **RED-1 (FU-1 / QA-M-03, local)**: Scratch-apply QA-M-03 on `app.js:804-805`. Base selftest **PASSES** (survivor — proves gap). With new AC-1 case present → **FAIL** on the AC-1 assertion message. Restore → green. Record exit codes + failing message.
- **RED-2 (FU-2 / M-16, scratch CI)**: Apply M-16 (`cp-layer.js:1621-1622` `onBack` → `global.history.back()`) on `agent/scratch/*`. Base Chromium in-layer Back test **PASSES** (survivor). With AC-5 counters → **FAIL** on popstate/pushState count. Record run/job ids; delete scratch branch. jsdom `:508`/`:522` must still kill M-16 too.  
  **Scratch workflow rule**: if RED-2 needs a temporary scratch workflow (default `scratch-ci.yml` excludes `GameClub.Server.Tests`), keep mutant/test scripts in a separate `.ps1`/`.py`/`.sh` file, **never** embed logic in `run: |`, and validate workflow YAML with `yaml.safe_load`. Scratch-only `.github` edits are not part of the PR fence.

---

## Success criteria

- SC-001: AC-1..AC-7 met on Stage 3 HEAD
- SC-002: `git diff --name-only c03b216c...HEAD` ⊆ fence (two allow-listed test paths + `specs/038-*/**` only)
- SC-003: RED-1 + RED-2 evidence recorded; QA-M-03 / QA-M-03b / QA-M-03c / QA-M-03d / M-16 / M-16b killed
- SC-004: Selftest ok; S51/SHF11 jsdom set green; exact-SHA 5/5 `pull_request` CI green
- SC-005: Classification remains TEST-ONLY (`t1566`); no product defect introduced or papered over; FU-2 stayed deterministic (no sleep)

---

## Assumptions

- Product behaviour on `c03b216c` already maps amount/gift correctly in the F3 POST body and uses `goBack()` for in-layer Back.
- Persian-grouped money strings `"۴۰٬۰۰۰"` / `"۲٬۰۰۰"` parse to 40000 / 2000 via existing money FieldSpec (same harness already parses Persian digits elsewhere in this selftest).
- Recommended description for the new case may be any non-empty trimable string (e.g. `"اصلاح مبلغ"`); it is test data, not new product copy.
- Recommended pick for the new case: a fresh `boot(topUpsHandler())` selecting a deterministic row (e.g. نقد / GUID1 / pick-row index 2) so the `/correct` URL is exact and independent of the GUID2 zero case.
- Stage 3 does not open until explicit `APPROVED: implement specs/038-s51-05-wallet-flows-selftest-followups`; Stage 1 **NO PR**.
)
