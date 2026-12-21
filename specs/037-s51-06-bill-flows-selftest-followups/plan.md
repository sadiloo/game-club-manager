# Implementation Plan: S51-06 bill-flows selftest follow-ups (Issue #103)

**Branch**: `cursor/s51-06-bill-flows-selftest-followups` | **Date**: 2026-12-21 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/037-s51-06-bill-flows-selftest-followups/spec.md` (AC-1..AC-7; RED-1/RED-2; mutants QA-M4 / QA-M4b / F1-M1..M4 / F1-D1/D2; **0 open clarify questions**). Locked criteria sha256 `fe09a5ac60dbe2d71d746f8a5a5b1f095a4fe93ff1ca030e9e92bc72a48c5b27`.

**Plan + tasks + analyze stage only.** Do **not** `/speckit.implement` until an explicit implement approval for `specs/037-s51-06-bill-flows-selftest-followups`. Stage 1 may push this specs branch; **NO PR**.

**Base**: `main` `5e771a9694acfef962ca6ad3551285b9de5ad14c`.

**Clarify**: **0 open clarify questions** (recorded in `spec.md` § Clarifications). No `clarify-questions.md`.

## Summary

**TEST-ONLY (`t1566` / `speed-1`)** follow-ups for Issue #103 after S51-06. Product F6 cancel early-return and F7/F8 post-submit `refreshPrepaidStatus` are already correct; the jsdom selftest leaves two weaknesses:

1. **F1**: F7 open2 `:479` and F8 open2 `:510` assert `requests.some(GET /prepaid)` synchronously after `until(!layerOpen)`. That races a delayed post-close refresh and can false-green on any prepaid GET (including interval polling when live). Product issues the refresh **after** `cpPrompt` resolves (`app.js:2125-2126` / `:2143-2144`).
2. **FU-1**: F6 cancel block `:406-423` never inspects `#invoiceDetail`, so QA-M4 (write `"باطل شد."` on cancel) survives while `"M-30 cancel 0 POST"` still passes.

Stage 3: replace the two sync refresh asserts with ordering-aware `until` waits (**AC-1/AC-2**); keep minutes/amount asserts (**AC-3**); no timing weakenings (**AC-4**); add FU-1 snapshot asserts on F6 cancel (**AC-5**); preserve all existing asserts (**AC-6**); prove GREEN on unmodified `app.js` + scratch RED-1/RED-2 + mutants (**AC-7** / FR-008). Fence: one selftest file + this specs dir only; **`0 src/**`**; **0** Lane 1 PR #127 / `s51-07-*`.

## Technical context

| Item | Value |
| --- | --- |
| Language | Node ESM + jsdom; no C# changes |
| Under test (read-only) | `src/GameClub.Server/wwwroot/operator/app.js` F6 `:2008-2009`, F7 `:2125-2126`, F8 `:2143-2144`, interval `:2089-2096`; `index.html:437` `#invoiceDetail` |
| Primary test | `tests/GameClub.Server.Tests/Scripts/s51-06-bill-flows-selftest.mjs` (531 lines on base) |
| Harness notes | `until` `:21-28` default 2500 ms / 10 ms poll; `boot` `:47` clears `requests`; `:54` stubs `setInterval` → no-op (polling inert unless mutant restores it) |
| Testing | `node tests/GameClub.Server.Tests/Scripts/s51-06-bill-flows-selftest.mjs` (exit 0); repeat 20×; full 12-script jsdom set |
| Gate profile | **`t1566` TEST-ONLY fast gate / `speed-1`** — `0 src/**` + scratch RED→GREEN + exact-SHA 5/5 CI + mutants |
| Constraints | No src edits; no Skip/sleep/settle bumps/timeout raises; no weaken/remove asserts; no Lane 1 files; no package*.json |
| Scale | Small additive edits in one selftest file |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| Business / PO / Persian UI | **0 open** | Implement AC text as locked; no product copy |
| Classification | TEST-ONLY (`t1566`) | Stage 3 plans **`0 src/**`**; escalate if new assert fails on product |
| FU-1 sentinel | Example `"قبلی"` OK | Seed non-empty text and/or snapshot textContent+innerHTML |
| Ordering | GET index > POST index for `/\/prepaid$/` | Prefer that over interval tweaks (**AC-4**) |
| Gate | t1566 + RED-1/RED-2 + 5/5 CI | No committed product mutants |
| Lane 1 / PR #127 | Overlap 0 | Never touch `app.js` / `s51-07-*` |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 1 only (no implement) | PASS |
| File fence one selftest + specs; 0 src/installer/scripts/.github/package* | PASS |
| TDD / fail-capable; scratch RED→GREEN planned | PASS |
| TEST-ONLY → test strengthen (not product) | PASS |
| No fake-green / no Skip / no weaken / no sleep bumps | PASS |
| Stage 1 push OK / **NO PR** | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/037-s51-06-bill-flows-selftest-followups/
├── spec.md       # Feature spec + clarify (0 open Qs)
├── plan.md       # This file
├── tasks.md      # Ordered TDD / gate tasks
└── analyze.md    # Coverage / consistency verdict
```

### Source & tests (Stage 3 allow-list ONLY)

```text
tests/GameClub.Server.Tests/Scripts/
└── s51-06-bill-flows-selftest.mjs    # EDIT — AC-1/AC-2 waits; AC-5 FU-1; keep AC-3/AC-6

# READ-ONLY evidence / must NOT edit under TEST-ONLY:
src/GameClub.Server/wwwroot/operator/app.js       # F6 :2008-2009; F7 :2126; F8 :2144; interval :2093-2096
src/GameClub.Server/wwwroot/operator/index.html   # #invoiceDetail :437
src/GameClub.Server/wwwroot/operator/cp-layer.js  # cpPrompt / cpForm behaviour
```

**Forbidden**: `src/**`, `installer/**`, `scripts/**`, `.github/**`, `package*.json`, any `s51-07-*`, other test files, committed scratch mutants.

**Structure decision**: Additive / surgical edits inside the single allow-listed selftest. Do not refactor unrelated blocks (F1–F5, wallet, C2C, anti-U9, F7/F8 cancel-only blocks).

---

## Detailed design

### 1. AC-1 / AC-2 / AC-3 / AC-4 — Ordering-aware prepaid refresh

**Today** (F7 open2 `:470-480`):

```js
await until(() => !layerOpen(win), "F7 closed");
const post = requests.find((r) => r.method === "POST" && /\/prepaid\/duration$/.test(r.url));
assert(!!post && jsonBody(post).minutes === 45 && intNum(jsonBody(post).minutes), "M-35 minutes number");
assert(requests.some((r) => r.method === "GET" && /\/prepaid$/.test(r.url)), "M-35 refreshPrepaidStatus");
```

F8 open2 `:501-511` is the amount twin (`55000`, `"M-38 amount number"`, `"M-38 refresh"`).

**Product** (`app.js`):

```js
// F7 :2125-2126
if (minutes == null) return;
await refreshPrepaidStatus();
// F8 :2143-2144 — same after amount cpPrompt
```

Layer closes when `cpPrompt` resolves; refresh runs **after** that. Sync assert after `until(!layerOpen)` can observe requests before the GET is pushed (F1 race). Bare `some(GET /prepaid)` also accepts a pre-POST or interval GET.

**Target** (illustrative — keep labels; use existing `until` default 2500):

```js
await until(() => !layerOpen(win), "F7 closed");
const post = requests.find((r) => r.method === "POST" && /\/prepaid\/duration$/.test(r.url));
assert(!!post && jsonBody(post).minutes === 45 && intNum(jsonBody(post).minutes), "M-35 minutes number");
const postIdx = requests.indexOf(post);
await until(
  () => requests.some((r, i) => i > postIdx && r.method === "GET" && /\/prepaid$/.test(r.url)),
  "F7 refreshPrepaidStatus"
);
assert(requests.some((r, i) => i > postIdx && r.method === "GET" && /\/prepaid$/.test(r.url)), "M-35 refreshPrepaidStatus");
```

Same for F8 with amount POST + `"F8 refreshPrepaidStatus"` until-msg + `"M-38 refresh"`.

**AC-3**: Do not alter the minutes/amount assert expressions’ meaning (regex, 45 / 55000, `intNum`).

**AC-4**: Do not bump `settle`, raise `until` timeout, sleep, retry the body, or change `__prepaidRefreshIntervalMs` / restore interval unless a proof shows interval can satisfy the ordering condition without the post-submit refresh (preferred: keep interval inert / rely on ordering — current `boot` already stubs `setInterval`).

### 2. AC-5 / AC-6 — F6 cancel FU-1 snapshot

**Today** (F6 cancel `:406-423`): opens void sheet, empty-reason inline, `closeByCancel`, `await voidP`, `settle(30)`, asserts `"M-30 cancel 0 POST"` only.

**Product** (`app.js:2008-2009`): success text only after non-null `values`.

**Target**:

1. Before open (after setting invoice number `"123"`), seed `#invoiceDetail` with a non-empty sentinel (e.g. `"قبلی"`) **and/or** snapshot `textContent` + `innerHTML`.
2. Keep existing M-28/M-29/M-30 flow verbatim.
3. After `closeByCancel` + `await voidP` + existing settle, assert exact equality with the snapshot under a new label e.g. `"FU-1 cancel preserves invoiceDetail"`, and explicitly `textContent !== "باطل شد."`.
4. Leave F6 success block `:424-436` (`"M-31 success text"`) untouched (**AC-6**).

### 3. Concrete TDD RED→GREEN (scratch only; never commit product mutants)

#### RED-1 (FU-1 / QA-M4)

| Step | Action | Expect |
| --- | --- | --- |
| Baseline | Base `5e771a96` selftest on unfixed tests | **PASS** (no invoiceDetail cancel check) |
| Mutate | Scratch QA-M4: move `invoiceDetail.textContent = "باطل شد.";` before `if (values == null) return;` (`app.js:2008-2009`) | Base test still **PASS** (survivor) |
| RED | Add AC-5 FU-1 asserts; re-run | **FAIL** with new FU-1 label |
| GREEN | Revert mutant; keep FU-1 asserts | **PASS** |
| Cleanup | Mutant never committed; delete scratch branch before PR | — |

Commands (Stage 3 records full output):

```bash
node tests/GameClub.Server.Tests/Scripts/s51-06-bill-flows-selftest.mjs
# with QA-M4 applied + FU-1 present → expect fail containing FU-1 label
```

#### RED-2 (F1 delayed fetch — F7 and F8)

| Step | Action | Expect |
| --- | --- | --- |
| Baseline | Base sync assert at `:479` / `:510` | Passes when refresh is immediate |
| Mutate | Scratch: wrap post-`cpPrompt` `refreshPrepaidStatus` in `setTimeout(..., 50)` for F7 and F8; ensure interval cannot satisfy (keep stub / raise interval) | Base test **FAILS** at `"M-35 refreshPrepaidStatus"` and/or `"M-38 refresh"` |
| GREEN | With AC-1/AC-2 `until` waits present | PR test **PASSES** (not a flake) for both F7 and F8 |
| Cleanup | Revert delay mutant; never commit | — |

### 4. Concrete mutant list (locked — prove at Stage 3)

| ID | File:line (`5e771a96`) | Original | Mutated | Killer asserts |
| --- | --- | --- | --- | --- |
| **QA-M4** | `app.js:2008-2009` | null-return then write success text | write success text before null-return | AC-5 FU-1 |
| **QA-M4b** | cancel path write | leave detail alone | clear / other text on cancel | AC-5 snapshot equality |
| **F1-M1** | `app.js:2126` | `await refreshPrepaidStatus();` | delete call | AC-1 (ordering; interval inert / cannot satisfy in 2500 ms) |
| **F1-M2** | `app.js:2144` | `await refreshPrepaidStatus();` | delete call | AC-2 |
| **F1-M3** | F7 handler | refresh after successful cpPrompt | refresh before cpPrompt / before POST | AC-1 (GET index ≤ POST index) |
| **F1-M4** | F8 handler | same | same for amount | AC-2 |
| **F1-D1** | F7 post-close | immediate refresh | `setTimeout(..., 50)` delay | RED-2: base FAIL / PR PASS |
| **F1-D2** | F8 post-close | immediate refresh | `setTimeout(..., 50)` delay | RED-2: base FAIL / PR PASS |

Zero survivors required. Equivalents must be proven with commands + output, not asserted by prose alone.

### 5. AC-7 / verification commands

```bash
# Primary selftest (unmodified app.js):
node tests/GameClub.Server.Tests/Scripts/s51-06-bill-flows-selftest.mjs
# expect: s51-06-bill-flows-selftest: ok ; exit 0

# Stability:
for i in $(seq 1 20); do
  node tests/GameClub.Server.Tests/Scripts/s51-06-bill-flows-selftest.mjs || exit 1
done

# Full S51/SHF11 jsdom 12-script set (same invocation path CI uses for these scripts)
```

Fence check:

```bash
git diff --name-only 5e771a9694acfef962ca6ad3551285b9de5ad14c...HEAD
# ⊆ tests/GameClub.Server.Tests/Scripts/s51-06-bill-flows-selftest.mjs
#   specs/037-s51-06-bill-flows-selftest-followups/**
```

Exact-SHA **5/5** `pull_request` CI green on PR HEAD.

### 6. Risks / escalate

| Risk | Mitigation |
| --- | --- |
| New assert fails on unmodified `app.js` | **STOP-AND-ESCALATE** to بن; switch to full gate; do not change expected strings |
| Temptation to “fix” QA-M4 / move refresh in src | Forbidden — TEST-ONLY |
| Lane 1 PR #127 / `s51-07-*` collision | Allow-list excludes `src/**` and all `s51-07-*` |
| False-green via interval | Ordering condition; keep interval stub / do not enable polling to satisfy AC-1/AC-2 |
| Sleep / settle / timeout bumps to hide race | Forbidden (**AC-4**) |
| Committed scratch mutants | Delete `agent/scratch/*` before PR |

---

## Complexity tracking

| Item | Why needed |
| --- | --- |
| Ordering-aware `until` (not bare `some`) | Kills pre-POST GET and interval false-green; waits for delayed post-close refresh |
| FU-1 snapshot before open | Kills QA-M4 / QA-M4b without product edits |
| Separate RED-1 and RED-2 | Criteria-required demos for FU-1 and F1 |
| Both F7 and F8 in RED-2 | Criteria: show both paths |
