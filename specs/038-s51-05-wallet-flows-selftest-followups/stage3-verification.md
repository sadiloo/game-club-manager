# Stage 3 Verification — Issue #101 · `038-s51-05-wallet-flows-selftest-followups`

**Date:** 2026-12-21  
**Branch:** `cursor/s51-05-wallet-flows-selftest-followups`  
**Base:** `c03b216cd51ecc4b6892b68ce124fc8ef701a4f5`  
**Gate:** `t1566` TEST-ONLY / `speed-1`  
**Stage 2:** `PLAN GO WITH ADJUSTMENTS` (ADJ-1..ADJ-4) — criteria sha256 `02dac728…8102`, stage2-REPORT sha256 `1f04d8d4…02ae`  
**PR:** **NOT opened** (brief)

## Verdict

**PASS** — FU-1 + FU-2 landed inside fence; ADJ-1..ADJ-4 applied; all 6 locked mutants killed (0 survivors); RED-1 local + RED-2 scratch CI recorded; `git diff -- src/` empty; scratch heads empty.

---

## Fence

```text
git merge-base --is-ancestor c03b216cd51ecc4b6892b68ce124fc8ef701a4f5 HEAD  → exit 0
origin/main == c03b216c (unchanged)
git diff -- src/  → empty (0 bytes) after every mutant revert and at final HEAD
```

`git diff --name-only c03b216c..HEAD` (allowed only):

```text
specs/038-s51-05-wallet-flows-selftest-followups/analyze.md
specs/038-s51-05-wallet-flows-selftest-followups/plan.md
specs/038-s51-05-wallet-flows-selftest-followups/spec.md
specs/038-s51-05-wallet-flows-selftest-followups/tasks.md
specs/038-s51-05-wallet-flows-selftest-followups/stage3-verification.md
tests/GameClub.Server.Tests/S51_05_WalletFormsHistoryE2eTests.cs
tests/GameClub.Server.Tests/Scripts/s51-05-wallet-flows-selftest.mjs
```

`git diff --stat c03b216c..HEAD` (pre-verification-doc commit; final push includes this file):

```text
 .../analyze.md                                     | 133 +++++++++++
 .../plan.md                                        | 247 +++++++++++++++++++++
 .../spec.md                                        | 222 ++++++++++++++++++
 .../tasks.md                                       | 140 ++++++++++++
 .../S51_05_WalletFormsHistoryE2eTests.cs           |  17 ++
 .../Scripts/s51-05-wallet-flows-selftest.mjs       |  25 +++
 6 files changed, 784 insertions(+)
```

**AC-4:** zero-amount F3 block (`// pick → form → Back → pick → form → submit` through `noNative(win, "F3 submit");`) is **byte-identical** to base (3117 bytes), including `:544` symmetric-zero assert. FU-1 is additive after it.

**CRLF scan** on all changed files: **CRLF=0**, trailing **LF=1** — PASS.

---

## ADJ application

| ADJ | Applied |
| --- | --- |
| **ADJ-1** | Exact Stage 2 needles for QA-M-03 / 03b / 03c / 03d / M-16 / M-16b |
| **ADJ-2** | QA-M-03d = `newGiftToman: 0` (not drop) |
| **ADJ-3** | RED-1 `node` exit codes written via `echo $? > file` after unpiped `node …` (stdout/stderr redirected to files, not through a pipe that masks exit) |
| **ADJ-4** | `const orig = history.pushState;` then `orig.apply(history, arguments)`; install once via `window.__cpHistCountersInstalled`; no fixture/global setup edits |

---

## Versions

```text
node v22.24.0
jsdom 24.1.3
dotnet SDK 10.0.405
```

`cd tests/GameClub.Server.Tests/Scripts && npm ci` (locked jsdom) before selftests.

---

## RED-1 (local jsdom) — QA-M-03 family

Working dir: `tests/GameClub.Server.Tests/Scripts`. Evidence under `/tmp/s51-05-red1-evidence/`.

### QA-M-03 (POST body swap `app.js:804-805`) — survivor then kill

| Step | Exit | Output |
| --- | --- | --- |
| Base selftest (`c03b216c` file) + QA-M-03 | **0** (`qa-m-03-base.exit`) | `s51-05-wallet-flows-selftest: ok` |
| PR selftest + QA-M-03 | **1** (`qa-m-03-pr.exit`) | `s51-05-wallet-flows fail: FU-1 newAmountToman {"newAmountToman":2000,"newGiftToman":40000,"description":"اصلاح مبلغ",...}` |
| Revert `app.js` → PR selftest | **0** (`qa-m-03-green.exit`) | `s51-05-wallet-flows-selftest: ok` |

`git diff -- src/` empty after revert.

### QA-M-03b / QA-M-03c / QA-M-03d

| Mutant | Needle (ADJ-1/2) | Exit | Failing assertion text |
| --- | --- | --- | --- |
| **QA-M-03b** | `const { newAmountToman: newGiftToman, newGiftToman: newAmountToman, description } = values;` | **1** | `s51-05-wallet-flows fail: FU-1 newAmountToman {"newAmountToman":2000,"newGiftToman":40000,...}` |
| **QA-M-03c** | FieldSpec `name` attributes swapped (`labels/values` unchanged) | **1** | `s51-05-wallet-flows fail: FU-1 newAmountToman {"newAmountToman":2000,"newGiftToman":40000,...}` |
| **QA-M-03d** | `newGiftToman: 0,` in POST body | **1** | `s51-05-wallet-flows fail: FU-1 newGiftToman {"newAmountToman":40000,"newGiftToman":0,...}` |

Each mutant reverted; `git diff -- src/` empty after each. Final green exit **0**.

### M-16 also killed by existing jsdom (criteria §5)

| Mutant | Exit | Failing assertion text |
| --- | --- | --- |
| **M-16** (`onBack` → `global.history.back()`) | **1** | `s51-05-wallet-flows fail: Back restores pick, no push` (`:522` / `__pushes`) |

---

## RED-2 (scratch CI Chromium) — M-16 / M-16b

Scratch workflow: `.github/workflows/scratch-s51-05-red2.yml` (scratch-only; **not** on PR).  
Script (no logic in `run: |`): `scripts/scratch/s51-05-red2-run-chromium.sh`.  
`python3 -c 'import yaml; yaml.safe_load(open(...))'` → **`yaml.safe_load: OK`** before each push.

Filter: `FullyQualifiedName~e2e_s51_05_f3_step2_inlayer_back_returns_to_pick_without_history_change`

### M-16

| Field | Value |
| --- | --- |
| Branch | `agent/scratch/s51-05-m16` (sha `b9d9a60f…`) |
| Workflow | `scratch-s51-05-red2` |
| **Run ID** | **50919002960** |
| **Job ID** | **157182689526** (`ubuntu chromium FU-2 red`) |
| URL | https://github.com/sadiloo/game-club-manager/actions/runs/50919002960 |
| Conclusion | **failure** (expected RED) |
| Assertion | `Assert.Equal() Failure: Values differ` **Expected: 0** **Actual: 1** at `S51_05_WalletFormsHistoryE2eTests.cs:246` (`window.__cpPop`) |
| Cleanup | `SCRATCH_BRANCH_DELETED agent/scratch/s51-05-m16` (scratch-ci run `50919002657`) |

### M-16b

| Field | Value |
| --- | --- |
| Branch | `agent/scratch/s51-05-m16b` (sha `87d4d0c1…`) |
| Workflow | `scratch-s51-05-red2` |
| **Run ID** | **50919402316** |
| **Job ID** | **157184030470** (`ubuntu chromium FU-2 red`) |
| URL | https://github.com/sadiloo/game-club-manager/actions/runs/50919402316 |
| Conclusion | **failure** (expected RED) |
| Assertion | `Assert.Equal() Failure: Values differ` **Expected: 0** **Actual: 1** at `S51_05_WalletFormsHistoryE2eTests.cs:247` (`window.__cpPush`) |
| Cleanup | `SCRATCH_BRANCH_DELETED agent/scratch/s51-05-m16b` (scratch-ci run `50919402334`) |

```text
git ls-remote --heads origin 'agent/scratch/*'  → empty
```

Mutants never committed to `cursor/s51-05-wallet-flows-selftest-followups`.

---

## Local / CI-adjacent verification

```text
dotnet build tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj -c Release -warnaserror
→ Build succeeded. 0 Warning(s). 0 Error(s).
```

```text
scripts/agent/test.sh … --filter "FullyQualifiedName~S51_05_WalletFlowsJsTests"
→ Passed! Failed: 0, Passed: 1
```

```text
20× node s51-05-wallet-flows-selftest.mjs → 20/20 ok
```

Sibling S51/SHF11 jsdom selftests (16 scripts): **all OK**, `sibling_fails=0`.

Chromium `S51_05_WalletFormsHistoryE2eTests` not run on box (Postgres forbidden); RED-2 scratch + upcoming exact-SHA PR CI cover it. **No PR opened this stage.**

---

## Mutant kill matrix (0 survivors)

| ID | Killed by | Evidence |
| --- | --- | --- |
| QA-M-03 | AC-1 jsdom | RED-1 base exit 0 / PR exit 1 + message |
| QA-M-03b | AC-1 jsdom | exit 1 + `FU-1 newAmountToman` |
| QA-M-03c | AC-1 jsdom | exit 1 + `FU-1 newAmountToman` |
| QA-M-03d | AC-1 jsdom | exit 1 + `FU-1 newGiftToman` |
| M-16 | jsdom `:522` + Chromium AC-5 `__cpPop` | jsdom exit 1; run **50919002960** / job **157182689526** |
| M-16b | Chromium AC-5 `__cpPush` | run **50919402316** / job **157184030470** |

---

## Implementation notes

**FU-1** (`s51-05-wallet-flows-selftest.mjs`): new `boot(topUpsHandler())` block after zero-case; pick نقد/GUID1 row `[2]`; type `"۴۰٬۰۰۰"` / `"۲٬۰۰۰"` / `"  اصلاح مبلغ  "`; assert per-field `40000`/`2000`, keys, `intNum`, trimmed description, toast `"اصلاح ثبت شد."`.

**FU-2** (`S51_05_WalletFormsHistoryE2eTests.cs` in-layer Back only): counters installed after Step 2 Back visible and before `ClickAsync("[data-cp='back']")`; assert `__cpPop===0` and `__cpPush===0` after existing pick-row wait; prior `history.length` / visibility / `dead=` / cancel asserts unchanged. No sleep / `WaitForTimeout` / new method.

---

## STOP

Stage 3 implement + verify complete on this branch. **Do not open PR from this agent.** Parent owns PR / speed-1 merge after exact-SHA 5/5 CI.
)
