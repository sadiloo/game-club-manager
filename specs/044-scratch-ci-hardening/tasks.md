# Tasks: scratch-ci hardening (Issue #77)

**Input**: [spec.md](./spec.md) + [plan.md](./plan.md)  
**Branch**: `cursor/scratch-ci-hardening`  
**Status**: Stage 3 — implement under **ADJ-1..ADJ-7** + **FU-1**. **NO PR** this turn.  
**Rule**: **`t1566` lean gate**. Stage 2 tree = `specs/044-scratch-ci-hardening/**` only. Stage 3 fence = plan allow-list only.  
**`0 src/**`**, **0** `tests/**`, **0** PR #134 paths (`src/GameClub.Shell/**`, `tests/GameClub.Shell.Windows.IntegrationTests/**`, `scripts/windows/shell-*`, `.github/workflows/shell-blank-race-checks.yml`, `specs/043-sb-71-followups/**`), **0** `installer/**`, **0** `scripts/ci/**`, **0** `.github/CODEOWNERS`.  
No Skip; no retry; no `|| true`; no `continue-on-error`; no weakened asserts; no app-code mutants; no 20× loops; no committed scratch RED trees on the feature branch.  
Cover **AC-1..AC-14**, **I-1a..I-5b**, **C-1**, **OC-1..OC-8**, RED **R-1..R-9**. Gate: exact-SHA CI green + verified RED demos.

**Do not start Phase 1+ until** explicit `APPROVED: implement 044-scratch-ci-hardening` from `develop` after review. This Stage 2 agent must **not** write that token.

---

## Phase 0 — Gate (before any workflow/script/rule edit)

- [ ] T000 Confirm explicit `APPROVED: implement 044-scratch-ci-hardening` (parent GO) before writing Stage 3 code
- [ ] T001 [P] Re-read Stage 3 allow-list / forbidden list in `plan.md` / criteria §3; working tree has no accidental out-of-fence edits
- [ ] T002 [P] Confirm **0 open clarify questions** + **OC-1..OC-8** still hold; criteria sha256 `b8195303d56c8fe4049f06871d3a957866227a74d0b6bad069403e730b2d1465` unchanged
- [ ] T003 [P] Confirm base SHA `e7b06c0d770873abeda2022628e7c4a651da1433` ancestry; ground-truth pins still match (`validate-scratch-ci.py` deny-list; `scratch-ci.yml:41-44` / `:77-94`; `ci.yml:52-58`; rules `:12`)

**Checkpoint**: Implement unlocked; fence + OC locks confirmed. No code yet.

---

## Phase 1 — RED-first gap demos on base (optional evidence; scratch / local only)

**Purpose**: On base `e7b06c0d`, show gaps before GREEN. Not committed on feature branch.

- [ ] T1.1 [P] **R-1 base**: `python3 scripts/agent/validate-scratch-ci.py` on clean main → exit **1** (`ci.yml has no diff vs origin/main`)
- [ ] T1.2 [P] **R-2/R-3/R-4 base**: with ci-scope disabled as in Stage 1, confirm mutations accepted (exit **0**) for `pull_request_target`, `continue-on-error`, `id-token: write`, `secrets.DEPLOY_TOKEN`, `|| true`, cleanup `if`/`needs`, `if false; then`
- [ ] T1.3 [P] **R-9 base**: extract guarded preflight; main suite `-PreflightOnly` → wrapper fails `SCRATCH_PREFLIGHT failed exit=`
- [ ] T1.4 [P] Follow scratch-workflow rule if any push used; delete `agent/scratch/*` after capture

**Checkpoint**: Gap evidence recorded (or rely on Stage 1 criteria). No GREEN yet.

---

## Phase 2 — Strict allow-list validator (US1)

**Allow-list**: `scripts/agent/validate-scratch-ci.py` only.

- [ ] T2.1 [US1] Replace deny-list triggers with allow-list: `on:` keys exactly `{push, workflow_dispatch}`; `on.push.branches == ['agent/scratch/**']` (**AC-1**, **OC-4**, **I-1a**)
- [ ] T2.2 [US1] Allow only jobs `{fast, cleanup}` (**OC-4**)
- [ ] T2.3 [US1] Permissions allow-list: top `{contents: read}`; cleanup `{contents: write}`; other jobs absent or `{contents: read}`; reject extra keys / `read-all` / `write-all` (**AC-3**, **I-1b**)
- [ ] T2.4 [US1] Reject any `continue-on-error`; reject `|| true`, `|| exit 0`, `set +e` in any `run`; name job/step in FAIL (**AC-2**)
- [ ] T2.5 [US1] Reject any `secrets.` reference other than implicit `github.token` (**AC-4**)
- [ ] T2.6 [US1] Enforce `cleanup.needs == fast`, `cleanup.if == always() && !cancelled()`, `fast` has no `if` (**AC-5**, **OC-4**)
- [ ] T2.7 [US1] Enforce real tip==SHA comparison + ref guard on non-comment lines before `gh api -X DELETE` (**AC-5**, **I-1c**)
- [ ] T2.8 [US1] Replace ci.yml diff-vs-main with absolute assertion: `branches-ignore == ['agent/scratch/**']`, `pull_request` present, no `pull_request_target`; pass without `origin/main` (**AC-6**, **I-1d**, **OC-4**)
- [ ] T2.9 [US1] Clean failures: catch parse/missing; exit **1**; one `SCRATCH_CI_VALIDATE FAIL:` on stderr; **no** traceback (**AC-7**)
- [ ] T2.10 [P] [US1] Add optional `--root <dir>` defaulting to repo root so unittest fixtures never mutate the working tree (plan §2)

**Checkpoint**: Head validator exits 0 on clean tree; rejects R-2..R-5 fixtures.

---

## Phase 3 — Unittest file (US2)

**Allow-list**: `scripts/agent/test_validate_scratch_ci.py` (new).

- [ ] T3.1 [US2] Create unittest module invoking **real** validator as **subprocess** against temp `--root` fixtures (**AC-8**, **OC-5**, **I-1e**)
- [ ] T3.2 [US2] Control case → exit **0**, stdout has `SCRATCH_CI_VALIDATE OK` (**R-6**)
- [ ] T3.3 [P] [US2] Negatives for AC-1 / R-2: `pull_request_target`, `workflow_run`, `release` → exit **1** + FAIL substring each
- [ ] T3.4 [P] [US2] Negatives for AC-2/3/4 / R-3: `continue-on-error`, `id-token: write`, `secrets.DEPLOY_TOKEN`, `|| true` → exit **1** each
- [ ] T3.5 [P] [US2] Negatives for AC-5 / R-4: cleanup `if: always()`, `needs` removed, tip `if false; then`, tip commented → exit **1** each
- [ ] T3.6 [P] [US2] AC-6: no-`origin/main` / absolute ci.yml OK → exit **0**; broken branches-ignore → exit **1** (**R-1**)
- [ ] T3.7 [P] [US2] AC-7 / R-5: malformed YAML → exit **1**, FAIL line, no `Traceback`
- [ ] T3.8 [US2] `python3 -m unittest discover -s scripts/agent -p 'test_validate_scratch_ci.py' -v` → exit **0**

**Checkpoint**: Unittest green locally.

---

## Phase 4 — CI wiring (US2)

**Allow-list**: `.github/workflows/ci.yml` — **one** new step in `ubuntu net10` after `"pin python3 PyYAML for harness workflow parse"` (:52–58) only (**OC-3**).

- [ ] T4.1 [US2] Add step running:
  - `python3 scripts/agent/validate-scratch-ci.py`
  - `python3 -m unittest discover -s scripts/agent -p 'test_validate_scratch_ci.py' -v`
  (**AC-9**, **I-1f**)
- [ ] T4.2 [P] [US2] No `continue-on-error`; no `|| true`; failure fails the job
- [ ] T4.3 [P] [US2] Do not change triggers, other jobs, or unrelated steps
- [ ] T4.4 [US2] **R-7**: run exact step commands on mutated fixture → exit ≠ 0; on clean tree → exit 0

**Checkpoint**: CI step present and proven locally.

---

## Phase 5 — Workflow env + preflight wrapper (US3)

**Allow-list**: `.github/workflows/scratch-ci.yml` only.

- [ ] T5.1 [US3] Job summary: pass `SCRATCH_REF: ${{ github.ref }}`, `SCRATCH_SHA: ${{ github.sha }}`, `SCRATCH_JOB_STATUS: ${{ job.status }}` via `env:`; bash reads env; **no** `${{ }}` inlined in that `run:` (**AC-10**, **OC-6**, **I-4**)
- [ ] T5.2 [P] [US3] Summary output line content unchanged (`- ref: \`…\`` etc.) (**R-8**)
- [ ] T5.3 [US3] Harden guarded preflight per locked rule: `$LASTEXITCODE = 0` before `&`; require `$LASTEXITCODE -eq 0` **and** `NEEDLE PREFLIGHT PASS` in output; keep `SCRATCH_PREFLIGHT_NA` for missing suite (**AC-12**, **OC-1**, **C-1**)
- [ ] T5.4 [P] [US3] Do **not** edit `scripts/windows/shell-close-abort-mutant-suite.ps1` (Lane 2)
- [ ] T5.5 [US3] **R-9**: pwsh extract real step — (a) main `return` → pass on head; (b) PR #134 `exit 0` → pass; (c) needle fail → fail; (d) missing suite → `SCRATCH_PREFLIGHT_NA`

**Checkpoint**: Env + wrapper proven.

---

## Phase 6 — Rules + follow-ups (US3/US4)

**Allow-list**: `.cursor/rules/scratch-ci.mdc`; `specs/044-scratch-ci-hardening/follow-ups.md`.

- [ ] T6.1 [US3] Replace `~10 min` with `~5 min` (**AC-11**, **OC-8**, **I-5a**)
- [ ] T6.2 [US3] Add: scratch green never replaces real CI on PR SHA; list skips: ubuntu, kiosk integration, installer, shell integration, ps-parse-check, drift gate (**AC-11**, **I-3**)
- [ ] T6.3 [P] [US3] Keep existing scratch-branch / never-merge / never-PR / `cursor/*` needs GO rules
- [ ] T6.4 [P] [US4] Confirm `follow-ups.md` records S-2a/S-2b admin-only (no CODEOWNERS) + I-5b N/A (**AC-14**, **OC-2**, **OC-7**)

**Checkpoint**: Rules + follow-ups complete.

---

## Phase 7 — RED demos R-1..R-9 on head + exact-SHA CI

**Scratch-workflow rule (mandatory for every scratch push)**:
1. Separate script file where practical — avoid embedding demo-only logic in unrelated `run: |`
2. Local YAML / validator check before push
3. Branch `agent/scratch/<name>` only; never merge; never PR
4. After verify: delete **all** `agent/scratch/*`; capture `SCRATCH_BRANCH_DELETED` + empty `git ls-remote --heads origin 'agent/scratch/*'`
5. No demo trees committed on `cursor/scratch-ci-hardening`

| Task | Demo | Exit / observable |
| --- | --- | --- |
| T7.1 | **R-1** | Head validator exit **0** (with and without `origin/main`); base was exit **1** |
| T7.2 | **R-2** | Each forbidden trigger → exit **1** |
| T7.3 | **R-3** | continue-on-error / id-token / secrets / `\|\| true` → exit **1** each |
| T7.4 | **R-4** | cleanup if/needs / tip false / tip commented → exit **1** each |
| T7.5 | **R-5** | Malformed YAML → exit **1**, one FAIL, no Traceback |
| T7.6 | **R-6** | Clean control → exit **0** |
| T7.7 | **R-7** | Exact CI commands: mutated ≠ 0; clean = 0 |
| T7.8 | **R-8** | Env-based summary; line content match |
| T7.9 | **R-9** | Wrapper a/b/c/d as plan table |
| T7.10 [P] | Cleanup | Delete scratch branches; no demo files on feature branch |

**Checkpoint**: All R-1..R-9 verified with pasted evidence.

---

## Phase 8 — Exact-SHA CI + fence

- [ ] T8.1 Exact-SHA `pull_request` CI green including new ubuntu net10 validator step
- [ ] T8.2 Fence: `git diff --name-only e7b06c0d770873abeda2022628e7c4a651da1433...HEAD` ⊆ Stage 3 allow-list (**AC-13**)
- [ ] T8.3 `git diff e7b06c0d...HEAD -- src` empty; **0** PR #134 paths; **0** CODEOWNERS
- [ ] T8.4 Confirm OC-1..OC-8 all satisfied; AC-1..AC-14 mapped

**Checkpoint**: Ready for بن GO / merge decision. Still **NO PR** from Stage 2; Stage 3 PR policy is outside this agent's Stage 2 brief (brief: Stage 2 no PR).

---

## Phase 9 — Closure checklist

- [ ] C1 Allow-list-only diff; `0 src/**`; zero PR #134 files; no CODEOWNERS
- [ ] C2 No Skip / retry / `|| true` / continue-on-error / weakened asserts
- [ ] C3 No app mutants; no 20× loops; no committed scratch demos
- [ ] C4 `ci.yml` touched only by one ubuntu net10 step after PyYAML pin
- [ ] C5 OC-1..OC-8 satisfied; AC-1..AC-14 mapped; R-1..R-9 evidenced
- [ ] C6 Zero user-visible UI copy/design changes
- [ ] C7 No `APPROVED: implement` written by Stage 2 agent

---

## Dependencies / ordering

- Phase 0 before any Stage 3 code.
- Phase 2 validator before Phase 3 tests (tests assert new behaviour).
- Phase 3 before Phase 4 (CI runs tests that must exist).
- Phase 5 can parallelize with Phase 2–4 (different files) once fence discipline holds.
- Phase 6 can parallelize with Phase 5.
- Phase 7 after GREEN implementation SHA exists.
- Phase 8 after Phase 7 (or overlap once R-6 control passes).

## Parallel opportunities

- [P] tasks (T001–T003, T1.*, T2.10, T3.3–T3.7, T4.2–T4.3, T5.2/T5.4, T6.3–T6.4, T7.10) may run parallel when noted.
- Do **not** parallelize conflicting edits to `validate-scratch-ci.py` or the same workflow hunk.

## Verification map

| ID | Verifies |
| --- | --- |
| R-1 | AC-6 / I-1d post-merge |
| R-2 | AC-1 / I-1a triggers |
| R-3 | AC-2 / AC-3 / AC-4 |
| R-4 | AC-5 / I-1c cleanup |
| R-5 | AC-7 clean FAIL |
| R-6 | Control OK |
| R-7 | AC-9 / OC-3 CI wiring |
| R-8 | AC-10 / OC-6 env |
| R-9 | AC-12 / OC-1 / C-1 wrapper |
| V-fence | AC-13 |
| V-followups | AC-14 / OC-2 / OC-7 |
| V-rules | AC-11 / OC-8 / I-3 / I-5a |
| V-tests | AC-8 / OC-5 / I-1e |
