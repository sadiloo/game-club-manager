# Tasks: S51-06 bill-flows selftest follow-ups (Issue #103)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/s51-06-bill-flows-selftest-followups`  
**Status**: Stage 1 — tasks written; **STOP before implement.** **NO PR** this stage.  
**Rule**: Test-only TDD — scratch **RED** mutants first (`t1566`), then GREEN test strengthens. Fence: ONLY  
`tests/GameClub.Server.Tests/Scripts/s51-06-bill-flows-selftest.mjs`,  
`specs/037-s51-06-bill-flows-selftest-followups/**`.  
**`0 src/**`**, **`0 installer/**`**, **`0 scripts/**`**, **`0 .github/**`**, **`0 package*.json`**, **0** Lane 1 PR #127 / `s51-07-*`.  
No Skip; no try/catch swallowing; no removed/loosened asserts; no sleeps; no `settle(N)` bumps; no `until` timeout raise (default 2500); no body retries; no harness exit-code rewriting; no broadened regexes; no committed mutants. Cover **AC-1..AC-7** and mutants **QA-M4, QA-M4b, F1-M1, F1-M2, F1-M3, F1-M4, F1-D1, F1-D2**. Gate: **`t1566` TEST-ONLY fast gate / `speed-1`** + scratch RED→GREEN + exact-SHA 5/5 CI.

---

## Phase 0 — Gate (before any test edit)

- [ ] T000 Confirm explicit `APPROVED: implement specs/037-s51-06-bill-flows-selftest-followups` (or parent GO) before writing test code
- [ ] T001 [P] Re-read allow-list / forbidden list in `plan.md`; working tree has no accidental `src/**` / installer / scripts / `.github` / `package*` / `s51-07-*` edits from Stage 1
- [ ] T002 [P] Confirm **0 open clarify questions** still holds; criteria sha256 `fe09a5ac60dbe2d71d746f8a5a5b1f095a4fe93ff1ca030e9e92bc72a48c5b27` unchanged
- [ ] T003 [P] Confirm base SHA `5e771a9694acfef962ca6ad3551285b9de5ad14c` ancestry; F6 cancel still `:406-423`; F7 open2 refresh `:479`; F8 open2 refresh `:510`; product pins `app.js:2008-2009` / `:2126` / `:2144`; **0** planned overlap with Lane 1 PR #127

---

## Phase 1 — RED-1 scratch demo (QA-M4 / FU-1)

**Purpose**: Prove QA-M4 survives current tests and is killed by AC-5. Scratch-only / not committed.

- [ ] T1.1 [P] [US2] On scratch tree only: apply QA-M4 (`app.js:2008-2009` — write `"باطل شد."` before `if (values == null) return;`)
- [ ] T1.2 [US2] Run base selftest without FU-1 → **PASS** (survivor); capture output
- [ ] T1.3 [P] Do **not** commit the mutant; leave available for Phase 3 RED proof or re-apply as needed

**Checkpoint**: Survivor recorded on current-main tests. No GREEN yet. No committed src edit.

---

## Phase 2 — RED-2 scratch demo (F1 delayed fetch)

**Purpose**: Prove base sync refresh asserts fail under delayed post-close GET; PR waits pass. Scratch-only.

- [ ] T2.1 [P] [US1] Scratch: delay F7 post-`cpPrompt` `refreshPrepaidStatus` ~50 ms (`setTimeout`); keep interval unable to satisfy (stub / raise)
- [ ] T2.2 [P] [US1] Same delay for F8 amount path (**F1-D1** + **F1-D2**)
- [ ] T2.3 [US1] Run **base** (pre-AC-1/AC-2) selftest → **FAIL** at `"M-35 refreshPrepaidStatus"` and/or `"M-38 refresh"`; capture both F7 and F8 evidence
- [ ] T2.4 [P] Do **not** commit delay mutants

**Checkpoint**: RED-2 shape recorded. Ordering waits not yet required to pass under delay until Phase 4 GREEN.

---

## Phase 3 — GREEN FU-1 (AC-5 / AC-6) + kill QA-M4 / QA-M4b

**Allow-list**: `s51-06-bill-flows-selftest.mjs` F6 cancel block only for this phase.

- [ ] T3.1 [US2] Before F6 cancel open, seed `#invoiceDetail` with non-empty sentinel (e.g. `"قبلی"`) and/or snapshot `textContent` + `innerHTML` (**AC-5**)
- [ ] T3.2 [US2] After `closeByCancel` + `await voidP` + existing settle, assert snapshot equality with new label e.g. `"FU-1 cancel preserves invoiceDetail"` and explicitly not `"باطل شد."` (**AC-5**)
- [ ] T3.3 [P] [US2] Keep M-27..M-31 and all other existing asserts unchanged; net assertion count only increases (**AC-6**)
- [ ] T3.4 [US2] With QA-M4 still applied → FU-1 **FAIL**; capture RED (**RED-1**)
- [ ] T3.5 [US2] Revert QA-M4 → selftest GREEN; keep FU-1 asserts (**GREEN**)
- [ ] T3.6 [P] [US2] Scratch-apply QA-M4b (clear / other text on cancel) → FU-1 RED; revert → GREEN
- [ ] T3.7 [P] If FU-1 fails on unmodified product → **STOP-AND-ESCALATE** to بن; do not change expected strings

**Checkpoint**: FU-1 green on product; QA-M4/QA-M4b killed; M-27..M-31 intact; `0 src/**`.

---

## Phase 4 — GREEN F7/F8 ordering waits (AC-1..AC-4) + kill F1 mutants

**Allow-list**: `s51-06-bill-flows-selftest.mjs` F7 open2 + F8 open2 only for this phase.

- [ ] T4.1 [US1] F7 open2: after layer close + existing minutes assert, `await until(() => GET /\/prepaid$/ at index > duration POST index, "F7 refreshPrepaidStatus")`; keep `"M-35 refreshPrepaidStatus"` (**AC-1**)
- [ ] T4.2 [US1] F8 open2: same for amount POST; keep `"M-38 refresh"` (**AC-2**)
- [ ] T4.3 [P] [US1] Retain `"M-35 minutes number"` / `"M-38 amount number"` meaning (regex, 45 / 55000, `intNum`) byte-identical (**AC-3**)
- [ ] T4.4 [P] [US1] No sleeps; no settle bumps; no until-timeout raise; no body retries; no `__prepaidRefreshIntervalMs` / polling-config change unless proven necessary — prefer ordering (**AC-4**)
- [ ] T4.5 [US1] Re-apply F1-D1/D2 delay → PR test **PASS** (both F7 and F8); capture RED-2 GREEN evidence; revert delay
- [ ] T4.6 [US1] Scratch-delete F7 `await refreshPrepaidStatus();` (**F1-M1**) → AC-1 RED within 2500 ms; revert → GREEN
- [ ] T4.7 [US1] Scratch-delete F8 refresh (**F1-M2**) → AC-2 RED; revert → GREEN
- [ ] T4.8 [US1] Scratch-move refresh before cpPrompt / before POST for F7 (**F1-M3**) → AC-1 ordering RED; revert → GREEN
- [ ] T4.9 [US1] Same pre-POST move for F8 (**F1-M4**) → AC-2 RED; revert → GREEN
- [ ] T4.10 [P] If AC-1/AC-2 fail on unmodified product → **STOP-AND-ESCALATE**; never commit mutants

**Checkpoint**: Ordering waits green; F1-M1..M4 and F1-D1/D2 killed; AC-3/AC-4 held; `0 src/**`.

---

## Phase 5 — Local + CI gate (AC-7) + fence

- [ ] T5.1 [US3] `node tests/GameClub.Server.Tests/Scripts/s51-06-bill-flows-selftest.mjs` exits 0 on unmodified `app.js` (**AC-7**)
- [ ] T5.2 [US3] Repeat selftest **20×** with 0 failures
- [ ] T5.3 [US3] All S51/SHF11 jsdom selftests (12-script set) green
- [ ] T5.4 [US3] Exact-SHA **5/5** `pull_request` CI green on PR HEAD (**AC-7**)
- [ ] V1 QA-M4 killed (T3.4/T3.5 evidence)
- [ ] V2 QA-M4b killed (T3.6 evidence)
- [ ] V3 F1-M1 killed (T4.6 evidence)
- [ ] V4 F1-M2 killed (T4.7 evidence)
- [ ] V5 F1-M3 killed (T4.8 evidence)
- [ ] V6 F1-M4 killed (T4.9 evidence)
- [ ] V7 F1-D1/D2 RED-2 evidence (T2.* / T4.5)
- [ ] C1 Diff fence: only the selftest + `specs/037-*/**`; **0** `src/**` / installer / scripts / `.github` / `package*` / `s51-07-*`
- [ ] C2 Grep: no Skip; no sleep; no settle bump; no until-timeout raise; no weakened/removed asserts; no committed mutants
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
- Phase 2 RED-2 base-fail evidence can run before or after Phase 3; must be re-proven GREEN under AC-1/AC-2 in T4.5.
- Phase 3 FU-1 independent of F7/F8 waits.
- Phase 4 after (or parallel to) Phase 3 once allow-list discipline is held; F1 mutant kills need AC-1/AC-2 present.
- Phase 5 after GREEN; C1–C4 before claiming done; T5.4 needs PR CI.
- **QA-M4, QA-M4b, F1-M1..M4, F1-D1/D2** are mandatory kills.

## Implementation strategy

1. Gate → scratch QA-M4 survivor on current selftest (`t1566` evidence).
2. Scratch delay F7/F8 refresh → prove base FAIL (RED-2).
3. GREEN: FU-1 snapshot asserts; prove RED under QA-M4 then GREEN; kill QA-M4b.
4. GREEN: ordering-aware `until` for F7/F8; prove PASS under delay; kill F1-M1..M4.
5. 20× selftest + 12-script set + exact-SHA 5/5 CI + fence grep; delete scratch branches.
6. Never commit mutants; never touch src/Lane 1; escalate if product disagrees.

## Notes

- Prefer smallest surgical edit: insert waits + FU-1 asserts; do not restyle unrelated blocks.
- `boot()` already stubs `setInterval` (`:54`); do not “fix” races by enabling polling.
- Until-msg strings `"F7 refreshPrepaidStatus"` / equivalent F8 msg are distinct from kept assertion labels `"M-35 refreshPrepaidStatus"` / `"M-38 refresh"`.
