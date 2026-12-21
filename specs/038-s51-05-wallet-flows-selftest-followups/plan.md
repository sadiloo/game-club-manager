# Implementation Plan: S51-05 wallet-flows selftest follow-ups (Issue #101)

**Branch**: `cursor/s51-05-wallet-flows-selftest-followups` | **Date**: 2026-12-21 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/038-s51-05-wallet-flows-selftest-followups/spec.md` (AC-1..AC-7; RED-1/RED-2; mutants QA-M-03 / QA-M-03b / QA-M-03c / QA-M-03d / M-16 / M-16b; **0 open clarify questions**). Locked criteria sha256 `02dac7282b13f03ef1a23239a73815e837e917f739561ea6c1598c8b907d8102`.

**Plan + tasks + analyze stage only.** Do **not** `/speckit.implement` until an explicit implement approval for `specs/038-s51-05-wallet-flows-selftest-followups`. Stage 1 may push this specs branch; **NO PR**.

**Base**: `main` `c03b216cd51ecc4b6892b68ce124fc8ef701a4f5`.

**Clarify**: **0 open clarify questions** (recorded in `spec.md` § Clarifications). No `clarify-questions.md`.

## Summary

**TEST-ONLY (`t1566` / `speed-1`)** follow-ups for Issue #101 after S51-05. Product F3 correct POST field mapping and in-layer Back → `goBack()` are already correct; the tests leave two weaknesses:

1. **FU-1 / QA-M-03**: F3 submit block `:501-552` asserts `newAmountToman === 0 && newGiftToman === 0` (`:544`). Swapping amount↔gift in the POST body (`app.js:804-805`) still passes — QA-M-03 survives.
2. **FU-2 / M-16**: Chromium in-layer Back test `:218-238` asserts only `history.length`. Under M-16 (`onBack` → `history.back()`), `onPopState` `:475-478` calls `onBackStep()` then re-pushes, so length is unchanged — M-16 survives Chromium. jsdom already kills M-16 at `:508`/`:522` via `__pushes`.

Stage 3: add additive distinct non-zero F3 jsdom case (**AC-1..AC-4**); strengthen in-layer Back Chromium counters (**AC-5**) without sleeps; preserve all asserts (**AC-6**); prove GREEN on unmodified product + scratch RED-1/RED-2 + mutants (**AC-7** / FR-008). Fence: two allow-listed test paths + this specs dir only; **`0 src/**`**; **0** Lane 1 PR #127 / `s51-07-*` / `wallet-flows-selftest.mjs`.

## Technical context

| Item | Value |
| --- | --- |
| Language | Node ESM + jsdom; C# xunit Playwright (Chromium) |
| Under test (read-only) | `app.js` `walletCorrectTopUp` `:741` / POST `:803-808`; `cp-layer.js` `onPopState` `:459` / `goBack` `:1607` / `onBack` `:1621-1622` |
| Primary tests | `tests/GameClub.Server.Tests/Scripts/s51-05-wallet-flows-selftest.mjs` (871 lines); `S51_05_WalletFormsHistoryE2eTests.cs` in-layer Back `:218-238` |
| Harness notes | `type`/`fieldInput`/`intNum`/`posts`/`__pushes` already present; Chromium uses existing `WaitForSelectorAsync` pick-row wait |
| Testing | `cd tests/GameClub.Server.Tests/Scripts && npm ci` then `node s51-05-wallet-flows-selftest.mjs`; Chromium via CI only (no local Postgres) |
| Gate profile | **`t1566` TEST-ONLY fast gate / `speed-1`** — `0 src/**` + scratch RED→GREEN + exact-SHA 5/5 CI + mutants |
| Constraints | No src edits; no Skip/sleep/WaitForTimeout/retries; no weaken/remove asserts; no Lane 1 files; no package*.json on PR |
| Scale | Small additive edits in two allow-listed test files |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Business / PO / Persian UI | **0 open** | Implement AC text as locked; no product copy |
| Classification | TEST-ONLY (`t1566`) | Stage 3 plans **`0 src/**`**; escalate if new assert fails on product |
| Path | Real file is `s51-05-wallet-flows-selftest.mjs` | Never create `wallet-flows-selftest.mjs` |
| FU-2 | **INCLUDE** (deterministic) | Counters before Back; read after existing pick-row wait; drop only if sleep required (Stage 1: not required) |
| Inputs | `"۴۰٬۰۰۰"` / `"۲٬۰۰۰"` → 40000 / 2000 | Strict per-field equality |
| Gate | t1566 + RED-1/RED-2 + 5/5 CI | No committed product mutants |
| Lane 1 / PR #127 | Overlap 0 | Never touch `app.js` / `s51-07-*` on PR |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 1 only (no implement) | PASS |
| File fence two tests + specs; 0 src/installer/scripts/.github/package* | PASS |
| TDD / fail-capable; scratch RED→GREEN planned | PASS |
| TEST-ONLY → test strengthen (not product) | PASS |
| No fake-green / no Skip / no weaken / no sleep | PASS |
| FU-2 deterministic (0 sleep/wait/retry) | PASS — INCLUDE |
| Stage 1 push OK / **NO PR** | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/038-s51-05-wallet-flows-selftest-followups/
├── spec.md       # Feature spec + clarify (0 open Qs)
├── plan.md       # This file
├── tasks.md      # Ordered TDD / gate tasks
└── analyze.md    # Coverage / consistency verdict
```

### Source & tests (Stage 3 allow-list ONLY)

```text
tests/GameClub.Server.Tests/Scripts/
└── s51-05-wallet-flows-selftest.mjs          # EDIT — FU-1 additive F3 case; keep :501-552 byte-identical

tests/GameClub.Server.Tests/
└── S51_05_WalletFormsHistoryE2eTests.cs      # EDIT — only e2e_s51_05_f3_step2_inlayer_back… :218-238

# READ-ONLY evidence / must NOT edit under TEST-ONLY:
src/GameClub.Server/wwwroot/operator/app.js       # walletCorrectTopUp :741; POST :804-805
src/GameClub.Server/wwwroot/operator/cp-layer.js  # onPopState :475-478; onBack :1621-1622
```

**Forbidden**: `src/**`, `installer/**`, `scripts/**`, `.github/**` (on PR), `package*.json`, any `s51-07-*`, `wallet-flows-selftest.mjs`, other test files/methods, committed scratch mutants.

**Structure decision**: Additive / surgical edits inside the two allow-listed paths. Do not refactor unrelated F2/F9/F15 blocks or other Chromium facts.

---

## Detailed design

### 1. AC-1 / AC-2 / AC-3 / AC-4 — Additive F3 distinct non-zero submit (FU-1)

**Today** (F3 submit `:501-552`): picks null-gift row (GUID2), types amount `"0"`, leaves gift at `"0"`, desc `"  اشتباه تایپی  "`, asserts:

```js
assert(b.newAmountToman === 0 && b.newGiftToman === 0 && b.description === "اشتباه تایپی", "F3 body " + p[0].body);
```

Symmetric zeros let QA-M-03 (swap `:804-805`) survive.

**Product** (`app.js:803-808`):

```js
body: JSON.stringify({
  newAmountToman,
  newGiftToman,
  description,
  commandId: walletCorrectCommandId,
}),
```

**Target** (illustrative — new block after `:552`, fresh `boot(topUpsHandler())`):

1. `clickBtn(win, "walletCorrectBtn")` → wait layer → click a deterministic pick row (recommended: نقد / GUID1 / `.cp-pick-row` index 2 after newest-first sort).
2. `type` amount `"۴۰٬۰۰۰"` into `"مبلغ پرداختی درست (تومان)"`; gift `"۲٬۰۰۰"` into `"هدیه درست (تومان)"`; description e.g. `"اصلاح مبلغ"` (trimable).
3. Click `[data-cp='primary']`; `await until(() => !layerOpen(win), ...)`.
4. Assert exactly one POST to `/api/operator/members/wallet/top-ups/${GUID1}/correct` (or the picked GUID).
5. Keys === `commandId,description,newAmountToman,newGiftToman`.
6. **`b.newAmountToman === 40000` and `b.newGiftToman === 2000`** (strict per-field; not sum/set/regex).
7. `intNum` both; description trimmed; toast `"اصلاح ثبت شد."` tone `success`.

**AC-3**: Drive real UI only — existing `clickBtn` / pick click / `fieldInput`+`type` / primary. No `onSubmit` call, no api stub beyond existing `boot` handler, no `cpForm` harness stub.

**AC-4**: Leave `:501-552` (incl. `:544`) byte-identical.

### 2. AC-5 / AC-6 — Chromium in-layer Back counters (FU-2)

**Today** (`:218-238`): after Step 2 open, click Back, wait pick-row, assert `history.length` unchanged. Under M-16, `onPopState` re-pushes → length still matches → survivor.

**Product** (healthy): `onBack` `:1621-1622` calls `goBack()` — **0** popstate, **0** pushState for in-layer Back.  
**Mutant M-16**: `onBack` → `history.back()` → popstate → `onBackStep()` + `pushLayerHistory` → pick reappears with length unchanged.

**Target** (edit only this method):

1. After OpenPick + pick-row click + WaitForSelector Back (existing), and **before** `ClickAsync("[data-cp='back']")`, `EvaluateAsync` to install:
   - `window.__cpPop = 0` + `addEventListener('popstate', () => { window.__cpPop++ })`
   - wrap `history.pushState` to increment `window.__cpPush` (preserve original)
2. Keep existing Back click + `WaitForSelectorAsync(".cp-panel:not(.hidden) .cp-pick-row")`.
3. After that wait: assert `__cpPop === 0` and `__cpPush === 0`.
4. Keep all existing `history.length` / aria-label / visibility / `AssertOnOperatorAsync` / `dead=` / cancel dead-entry asserts unchanged (**AC-6**).

**No sleep / WaitForTimeout / retry** — counter install → click → existing wait → read is causally ordered. If Stage 3 somehow requires a sleep → drop FU-2 and record follow-up (do not weaken).

### 3. Concrete TDD RED→GREEN (scratch only; never commit product mutants)

#### RED-1 (FU-1 / QA-M-03 — local)

| Step | Action | Expect |
| --- | --- | --- |
| Baseline | Base `c03b216c` selftest on unfixed tests | **PASS** (`s51-05-wallet-flows-selftest: ok`) |
| Mutate | Scratch QA-M-03: swap `newAmountToman`/`newGiftToman` in POST body `app.js:804-805` | Base test still **PASS** (survivor) |
| RED | Add AC-1 case; re-run | **FAIL** on AC-1 per-field message |
| GREEN | Revert mutant; keep AC-1 case | **PASS** |
| Cleanup | Mutant never committed | — |

Commands (Stage 3 records full output):

```bash
cd tests/GameClub.Server.Tests/Scripts && npm ci
node s51-05-wallet-flows-selftest.mjs
# with QA-M-03 applied + AC-1 present → expect non-zero exit + AC-1 fail message
```

#### RED-2 (FU-2 / M-16 — scratch CI)

| Step | Action | Expect |
| --- | --- | --- |
| Baseline | Base Chromium in-layer Back (`:218-238`) | **PASS** under M-16 (length-only survivor) |
| Mutate | Scratch: `cp-layer.js:1621-1622` `onBack` → `global.history.back()` instead of `goBack()` | Base Chromium **PASS**; jsdom `:508`/`:522` still **FAIL** (already kill) |
| RED | With AC-5 counters present | Chromium **FAIL** on `__cpPop`/`__cpPush` ≠ 0 |
| GREEN | Revert M-16; keep AC-5 | Chromium **PASS** (counts 0) |
| Cleanup | Delete `agent/scratch/*`; never commit mutant | — |

**Scratch CI workflow rule (required when RED-2 needs a scratch workflow)**:

- Default `.github/workflows/scratch-ci.yml` excludes `GameClub.Server.Tests` — Stage 3 may push a temporary `agent/scratch/<name>` branch with a scratch-only workflow that runs the Chromium filter.
- Keep mutant apply / test invoke scripts in a **separate** `.ps1` / `.py` / `.sh` file; **never** embed multi-step logic in workflow `run: |` blocks.
- Validate any scratch workflow YAML with `python3 -c 'import yaml,sys; yaml.safe_load(open(sys.argv[1]))' <file.yml>` before push.
- Scratch `.github` / script files are throwaway evidence only — **not** part of the PR fence (`0 .github/**`, `0 scripts/**` on PR).
- After evidence: delete scratch branch; paste run URL, run id, conclusion, and `SCRATCH_BRANCH_DELETED` / `git ls-remote --heads origin 'agent/scratch/*'` empty for this work (per scratch-ci rule) when requesting GO later.

### 4. Concrete mutant list (locked — prove at Stage 3)

| ID | File:line (`c03b216c`) | Original | Mutated | Killer asserts |
| --- | --- | --- | --- | --- |
| **QA-M-03** | `app.js:804-805` | `newAmountToman, newGiftToman` | swap values in POST body | AC-1 |
| **QA-M-03b** | `app.js:788` | normal destructure | rename-swap in destructure/draftKey | AC-1 |
| **QA-M-03c** | `app.js:778-779` | correct FieldSpec names | swap `name` attributes | AC-1 (+ prefill where hit) |
| **QA-M-03d** | POST gift | send real gift | `newGiftToman: 0` or drop gift | AC-1 / AC-2 |
| **M-16** | `cp-layer.js:1621-1622` | `goBack()` | `global.history.back()` | jsdom `:508`/`:522` + Chromium AC-5 |
| **M-16b** | in-layer Back | `goBack()` only | `goBack()` + extra `pushLayerHistory` | AC-5 pushState (+ jsdom `__pushes`) |

Zero survivors required. Equivalents must be proven with commands + output, not asserted by prose alone.

### 5. AC-7 / verification commands

```bash
# Primary selftest (unmodified app.js / cp-layer.js):
cd tests/GameClub.Server.Tests/Scripts
npm ci
node s51-05-wallet-flows-selftest.mjs
# expect: s51-05-wallet-flows-selftest: ok ; exit 0

# Full S51/SHF11 jsdom selftest set (same Scripts dir / locked jsdom)
# Chromium: S51_05_WalletFlowsJsTests + S51_05_WalletFormsHistoryE2eTests via pull_request CI only
# Never touch :55432, gameclub_test, gameclub_test_ci, gameclub_mig_test_*
```

Fence check:

```bash
git diff --name-only c03b216cd51ecc4b6892b68ce124fc8ef701a4f5...HEAD
# ⊆ tests/GameClub.Server.Tests/Scripts/s51-05-wallet-flows-selftest.mjs
#   tests/GameClub.Server.Tests/S51_05_WalletFormsHistoryE2eTests.cs
#   specs/038-s51-05-wallet-flows-selftest-followups/**
```

Exact-SHA **5/5** `pull_request` CI green on PR HEAD.

### 6. Risks / escalate

| Risk | Mitigation |
| --- | --- |
| New assert fails on unmodified product | **STOP-AND-ESCALATE** to بن; switch to full gate; do not change expected strings |
| Temptation to “fix” QA-M-03 / M-16 in src | Forbidden — TEST-ONLY |
| Lane 1 PR #127 / `s51-07-*` collision | Allow-list excludes `src/**` and all `s51-07-*` |
| Creating `wallet-flows-selftest.mjs` | Forbidden — criteria §0 |
| FU-2 needs sleep | Drop FU-2 + record follow-up; do not weaken (Stage 1: not expected) |
| Sleep / WaitForTimeout / retries to hide race | Forbidden (**AC-6**) |
| Scratch workflow embeds mutant in `run: \|` | Forbidden — separate script + `yaml.safe_load` |
| Committed scratch mutants | Delete `agent/scratch/*` before PR |

---

## Complexity tracking

| Item | Why needed |
| --- | --- |
| Additive distinct non-zero F3 case | Kills QA-M-03 family without touching zero-allowed proof |
| Chromium popstate/pushState counters | Kills M-16 survivor under length-only asserts |
| Separate RED-1 (local) and RED-2 (scratch CI) | Criteria-required demos; Postgres forbidden on box for Chromium |
| Scratch workflow script-file rule | Keeps scratch YAML auditable; never inline mutant logic |
)
