# Tasks: S51-05 wallet-flows selftest follow-ups (Issue #101)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/s51-05-wallet-flows-selftest-followups`  
**Status**: Stage 1 — tasks written; **STOP before implement.** **NO PR** this stage.  
**Rule**: Test-only TDD — scratch **RED** mutants first (`t1566`), then GREEN test strengthens. Fence: ONLY  
`tests/GameClub.Server.Tests/Scripts/s51-05-wallet-flows-selftest.mjs`,  
`tests/GameClub.Server.Tests/S51_05_WalletFormsHistoryE2eTests.cs` (in-layer Back method `:218-238` only),  
`specs/038-s51-05-wallet-flows-selftest-followups/**`.  
**`0 src/**`**, **`0 installer/**`**, **`0 scripts/**`**, **`0 .github/**`** (on PR), **`0 package*.json`**, **0** Lane 1 PR #127 / `s51-07-*`, **0** `wallet-flows-selftest.mjs`.  
No Skip; no try/catch swallowing; no removed/loosened asserts; no sleeps; no `WaitForTimeout`; no retries; no raised timeouts; no regex/source-text checks of `app.js`; no harness exit-code rewriting; no committed mutants. Cover **AC-1..AC-7** and mutants **QA-M-03, QA-M-03b, QA-M-03c, QA-M-03d, M-16, M-16b**. Gate: **`t1566` TEST-ONLY fast gate / `speed-1`** + scratch RED→GREEN + exact-SHA 5/5 CI.

---

## Phase 0 — Gate (before any test edit)

- [ ] T000 Confirm explicit `APPROVED: implement specs/038-s51-05-wallet-flows-selftest-followups` (or parent GO) before writing test code
- [ ] T001 [P] Re-read allow-list / forbidden list in `plan.md`; working tree has no accidental `src/**` / installer / scripts / `.github` / `package*` / `s51-07-*` / `wallet-flows-selftest.mjs` edits from Stage 1
- [ ] T002 [P] Confirm **0 open clarify questions** still holds; criteria sha256 `02dac7282b13f03ef1a23239a73815e837e917f739561ea6c1598c8b907d8102` unchanged
- [ ] T003 [P] Confirm base SHA `c03b216cd51ecc4b6892b68ce124fc8ef701a4f5` ancestry; F3 submit still `:501-552` (`:544` zeros); jsdom M-16 kills `:508`/`:522`; Chromium in-layer Back `:218-238`; product pins `app.js:804-805` / `cp-layer.js:1621-1622`; **0** planned overlap with Lane 1 PR #127

---

## Phase 1 — RED-1 scratch demo (QA-M-03 / FU-1, local)

**Purpose**: Prove QA-M-03 survives current tests and is killed by AC-1. Scratch-only / not committed.

- [ ] T1.1 [P] [US1] On scratch tree only: apply QA-M-03 (`app.js:804-805` — swap `newAmountToman`/`newGiftToman` in POST body)
- [ ] T1.2 [US1] Run **base** selftest without AC-1 case → **PASS** (survivor); capture exit 0 + `"s51-05-wallet-flows-selftest: ok"`
- [ ] T1.3 [P] Do **not** commit the mutant; leave available for Phase 3 RED proof or re-apply as needed

**Checkpoint**: Survivor recorded on current-main tests. No GREEN yet. No committed src edit.

---

## Phase 2 — RED-2 scratch CI demo (M-16 / FU-2)

**Purpose**: Prove base Chromium length-only assert survives M-16; AC-5 counters fail under M-16. Scratch-only. Postgres forbidden on box.

- [ ] T2.1 [P] [US2] On `agent/scratch/*`: apply M-16 (`cp-layer.js:1621-1622` `onBack` → `global.history.back()`)
- [ ] T2.2 [P] [US2] If scratch workflow needed (default `scratch-ci` excludes Server.Tests): put apply/test steps in a **separate** `.ps1`/`.py`/`.sh`; never embed in `run: |`; validate YAML with `yaml.safe_load`
- [ ] T2.3 [US2] Run **base** (pre-AC-5) Chromium in-layer Back → **PASS** (survivor); capture run/job ids
- [ ] T2.4 [P] Confirm jsdom `:508`/`:522` still **FAIL** under M-16 (existing kill); do **not** commit mutant

**Checkpoint**: RED-2 survivor shape recorded. AC-5 not yet required to fail until Phase 4.

---

## Phase 3 — GREEN FU-1 (AC-1..AC-4) + kill QA-M-03 family

**Allow-list**: `s51-05-wallet-flows-selftest.mjs` only for this phase.

- [ ] T3.1 [US1] Add additive F3 block after zero-amount case `:501-552`: fresh `boot(topUpsHandler())`, real UI path (`walletCorrectBtn` → pick → labelled `type` → primary) (**AC-3**)
- [ ] T3.2 [US1] Type amount `"۴۰٬۰۰۰"` and gift `"۲٬۰۰۰"`; assert `newAmountToman === 40000` and `newGiftToman === 2000` with **strict per-field equality** (**AC-1**)
- [ ] T3.3 [US1] Assert exactly one POST to picked `/correct` URL; keys === `commandId,description,newAmountToman,newGiftToman`; both `intNum`; description trimmed; toast `"اصلاح ثبت شد."` tone `success` (**AC-2**)
- [ ] T3.4 [P] [US1] Keep `:501-552` (incl. `:544`) byte-identical; net assertion count only increases (**AC-4** / **AC-6**)
- [ ] T3.5 [US1] With QA-M-03 still applied → AC-1 **FAIL**; capture RED message + exit code (**RED-1**)
- [ ] T3.6 [US1] Revert QA-M-03 → selftest GREEN; keep AC-1/AC-2 asserts (**GREEN**)
- [ ] T3.7 [P] [US1] Scratch-apply QA-M-03b (destructure/draftKey swap `:788`) → AC-1 RED; revert → GREEN
- [ ] T3.8 [P] [US1] Scratch-apply QA-M-03c (FieldSpec name swap `:778-779`) → AC-1 RED; revert → GREEN
- [ ] T3.9 [P] [US1] Scratch-apply QA-M-03d (`newGiftToman: 0` or drop gift) → AC-1/AC-2 RED; revert → GREEN
- [ ] T3.10 [P] If AC-1/AC-2 fail on unmodified product → **STOP-AND-ESCALATE** to بن; do not change expected strings

**Checkpoint**: FU-1 green on product; QA-M-03 family killed; zero-case intact; `0 src/**`.

---

## Phase 4 — GREEN FU-2 (AC-5 / AC-6) + kill M-16 / M-16b

**Allow-list**: only `e2e_s51_05_f3_step2_inlayer_back_returns_to_pick_without_history_change` `:218-238`.

- [ ] T4.1 [US2] After OpenPick/Step2 and **before** `ClickAsync("[data-cp='back']")`, install `window.__cpPop` (popstate listener) + `window.__cpPush` (pushState wrapper) via `EvaluateAsync` (**AC-5**)
- [ ] T4.2 [US2] After existing `WaitForSelectorAsync(".cp-panel:not(.hidden) .cp-pick-row")`, assert both counts === 0 (**AC-5**)
- [ ] T4.3 [P] [US2] Keep existing `history.length` / aria-label / visibility / operator location / `dead=` / cancel dead-entry asserts unchanged (**AC-5** / **AC-6**)
- [ ] T4.4 [P] [US2] No sleep, `WaitForTimeout`, retry, raised timeout, or new test method; if sleep required → drop FU-2 + record follow-up (**do not weaken**)
- [ ] T4.5 [US2] Re-apply M-16 on scratch → Chromium AC-5 **FAIL**; capture RED-2 evidence (run/job ids); revert → GREEN
- [ ] T4.6 [US2] Scratch-apply M-16b (`goBack()` + extra `pushLayerHistory`) → AC-5 pushState RED; revert → GREEN
- [ ] T4.7 [P] Confirm jsdom `:508`/`:522` still kill M-16 after FU-1 edits (no accidental `__pushes` weakening)
- [ ] T4.8 [P] If AC-5 fails on unmodified product → **STOP-AND-ESCALATE**; never commit mutants

**Checkpoint**: FU-2 green; M-16/M-16b killed; jsdom M-16 kills intact; `0 src/**`.

---

## Phase 5 — Local + CI gate (AC-7) + fence

- [ ] T5.1 [US3] `node tests/GameClub.Server.Tests/Scripts/s51-05-wallet-flows-selftest.mjs` exits 0 on unmodified product; stdout `"s51-05-wallet-flows-selftest: ok"` (**AC-7**)
- [ ] T5.2 [US3] `npm ci` + all S51/SHF11 jsdom selftests green
- [ ] T5.3 [US3] Exact-SHA **5/5** `pull_request` CI green on PR HEAD — includes `S51_05_WalletFlowsJsTests` + `S51_05_WalletFormsHistoryE2eTests` (**AC-7**)
- [ ] V1 QA-M-03 killed (T3.5/T3.6 evidence)
- [ ] V2 QA-M-03b killed (T3.7 evidence)
- [ ] V3 QA-M-03c killed (T3.8 evidence)
- [ ] V4 QA-M-03d killed (T3.9 evidence)
- [ ] V5 M-16 killed by jsdom `:508`/`:522` + Chromium AC-5 (T2.* / T4.5 / T4.7)
- [ ] V6 M-16b killed (T4.6 evidence)
- [ ] V7 RED-1 local exit codes + fail message recorded
- [ ] V8 RED-2 scratch run/job ids recorded; scratch branch deleted
- [ ] C1 Diff fence: only the two allow-listed tests + `specs/038-*/**`; **0** `src/**` / installer / scripts / `.github` / `package*` / `s51-07-*` / `wallet-flows-selftest.mjs`
- [ ] C2 Grep: no Skip; no sleep; no `WaitForTimeout`; no retries; no weakened/removed asserts; no `app.js` source-text checks; no committed mutants
- [ ] C3 Trailing LF / `CRLF=0` on touched text files
- [ ] C4 Scratch mutant branches deleted before PR (`git ls-remote --heads origin 'agent/scratch/*'` empty for this work)

**Checkpoint**: Mutants killed; fence clean; selftest local green; 5/5 CI.

---

## Phase 6 — Polish

- [ ] T6.1 [P] Reconfirm classification remains **TEST-ONLY (`t1566` / `speed-1`)** — or document escalate if product disagreed
- [ ] T6.2 [P] Record RED-1 / RED-2 + mutant + CI evidence as parent requires (bot store)
- [ ] T6.3 No implement PR from Stage 1; Stage 3 coding agent waits for implement approval; parent owns PR policy

---

## Dependencies & execution order

- Phase 0 blocks all test work.
- Phase 1 RED-1 survivor before Phase 3 FU-1 GREEN.
- Phase 2 RED-2 base-survivor evidence can run before or after Phase 3; must be re-proven FAIL under AC-5 in T4.5.
- Phase 3 FU-1 independent of FU-2.
- Phase 4 after (or parallel to) Phase 3 once allow-list discipline is held; M-16 Chromium kill needs AC-5 present.
- Phase 5 after GREEN; C1–C4 before claiming done; T5.3 needs PR CI.
- Phase 6 after evidence packed.

## Parallel opportunities

- T001–T003 parallel in Phase 0.
- T1.1 / T2.1 can proceed on separate scratch trees.
- T3.7–T3.9 mutant kills can be sequential on one scratch tree after T3.6 GREEN.
- T4.5 / T4.6 sequential on scratch after T4.2.
- V* / C* checks parallel after Phase 5 commands.

## Implementation strategy

1. Wait for `APPROVED: implement specs/038-s51-05-wallet-flows-selftest-followups`.
2. Prove RED-1 survivor locally; prove RED-2 survivor on scratch CI.
3. Land FU-1 AC-1..AC-4; kill QA-M-03 family; restore product.
4. Land FU-2 AC-5; kill M-16/M-16b on scratch; restore product.
5. Verify fence + jsdom set + exact-SHA 5/5 CI; delete scratch branches; hand evidence to parent.
)
