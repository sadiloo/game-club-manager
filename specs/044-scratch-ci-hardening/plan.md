# Implementation Plan: scratch-ci hardening (Issue #77)

**Branch**: `cursor/scratch-ci-hardening` | **Date**: 2026-12-22 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/044-scratch-ci-hardening/spec.md` (**AC-1..AC-14**; inventory **I-1a..I-5b**, **C-1**; RED **R-1..R-9**; **0 open clarify questions**; locked **OC-1..OC-8**). Locked criteria sha256 `b8195303d56c8fe4049f06871d3a957866227a74d0b6bad069403e730b2d1465`.

**Stage 2**: Spec Kit only (specify → clarify → plan → tasks → analyze). **STOP before implement. NO PR.** Single push of `specs/044-scratch-ci-hardening/**` only.

**Base**: `main` `e7b06c0d770873abeda2022628e7c4a651da1433`.

**Clarify**: **0 open clarify questions**. **OC-1..OC-8** locked verbatim (بن, `2026-12-22 09:02 Tehran`, `ask-cgmizw`). No `clarify-questions.md`.

## Summary

**`t1566` lean gate (CI/docs/scripts-only, `0 src/**`)** for Issue #77. On base `e7b06c0d` the scratch-ci **workflow** is already clean, but the **validator** is a weak deny-list that accepts dangerous YAML, fails on post-merge no-diff, has no tests, and is not wired into CI. Job summary inlines `${{ }}` in `run:`; rules say ~10 min and omit "scratch ≠ real CI"; preflight wrapper fails when `-PreflightOnly` leaves `$LASTEXITCODE` null (C-1).

Stage 3 (after explicit implement approval) will:

1. Rewrite `scripts/agent/validate-scratch-ci.py` as a **strict allow-list** (**OC-4**, **AC-1..AC-7**).
2. Add `scripts/agent/test_validate_scratch_ci.py` via **stdlib unittest** (**OC-5**, **AC-8**).
3. Add one step in `ci.yml` `ubuntu net10` after PyYAML pin (**OC-3**, **AC-9**).
4. Move `github.ref` / `github.sha` / `job.status` to `env:` in job summary (**OC-6**, **AC-10**).
5. Harden guarded preflight wrapper (**OC-1**, **AC-12**).
6. Update `.cursor/rules/scratch-ci.mdc` (~5 min + skip list) (**OC-8**, **AC-11**).
7. Keep S-2a/S-2b + I-5b in `follow-ups.md` only (**OC-2**, **OC-7**, **AC-14**).

Prove with RED-first demos **R-1..R-9** (real exits/messages). No app mutants; no 20× loops.

## Technical context

| Item | Value |
| --- | --- |
| Language | Python 3 (stdlib + PyYAML already pinned in `ci.yml`) |
| Validator | `scripts/agent/validate-scratch-ci.py` |
| Tests | `scripts/agent/test_validate_scratch_ci.py` — `python3 -m unittest` (**OC-5**) |
| Workflows | `.github/workflows/scratch-ci.yml`, `.github/workflows/ci.yml` (one ubuntu net10 step) |
| Rules | `.cursor/rules/scratch-ci.mdc` |
| Gate profile | **`t1566` lean** — exact-SHA CI green + verified R-1..R-9; **no** app mutants; **no** 20× |
| Constraints | Stage 2 = specs only; Stage 3 = allow-list only; **0** `src/**`; **0** PR #134 paths; **0** CODEOWNERS |
| Scale | Focused YAML + one Python script + one unittest + one rules file |

## Clarifications applied

| ID | Ruling | Plan consequence |
| --- | --- | --- |
| **OC-1** | Harden `scratch-ci.yml:41-44` wrapper (defense in depth; zero overlap with PR #134) | Replace null-exit fragility with reset + exit + success-needle rule (**AC-12**) |
| **OC-2** | Admin follow-ups only; **no** CODEOWNERS | `follow-ups.md` only for S-2a/S-2b |
| **OC-3** | Validator + tests in `ci.yml` `ubuntu net10` | One new step after PyYAML pin (:52–58) |
| **OC-4** | Strict allow-list (triggers/jobs/perms; reject continue-on-error / secrets / `\|\| true`; cleanup if/needs; real tip==SHA; post-merge clean) | Rewrite validator assertions; drop "ci.yml must differ from main" |
| **OC-5** | `python3 -m unittest`; no new pip | Test file under `scripts/agent/`; CI uses stdlib |
| **OC-6** | Pass `github.ref`, `github.sha`, `job.status` via `env:` | Job summary step only; summary line content unchanged |
| **OC-7** | PR #74 stale description = N/A | Record in spec + follow-ups; no repo edit |
| **OC-8** | `~5 min` + scratch≠real-CI + skip list | Edit `.cursor/rules/scratch-ci.mdc` |
| Clarify count | **0 open** | Implement AC text as locked |
| Lane 2 | Overlap 0 | Never touch PR #134 paths / `scripts/windows/**` |

## Constitution check

| Gate | Status |
| --- | --- |
| Spec Kit Stage 2 only (no implement) | PASS |
| File fence Stage 2 = `specs/044-*/**` only | PASS |
| Planned Stage 3 fence = brief allow-list; `0 src/**`; zero PR #134 | PASS |
| TDD / fail-capable; RED R-1..R-9 planned with concrete exits | PASS |
| No fake-green / no Skip / no `\|\| true` / no continue-on-error | PASS |
| Stage 2 push OK / **NO PR** | PASS |
| No `APPROVED: implement` token | PASS |

---

## Project structure

### Documentation (this feature)

```text
specs/044-scratch-ci-hardening/
├── spec.md        # Feature spec + clarify (0 open Qs; OC-1..OC-8 verbatim)
├── plan.md        # This file
├── tasks.md       # Ordered Stage 3 tasks + RED demos
├── analyze.md     # Coverage / consistency verdict
└── follow-ups.md  # S-2a/S-2b admin + I-5b N/A (AC-14)
```

### Stage 3 allow-list ONLY

```text
.github/workflows/scratch-ci.yml              # EDIT — env: (AC-10/OC-6); preflight wrapper (AC-12/OC-1)
.github/workflows/ci.yml                      # EDIT — one ubuntu net10 step after :52-58 (AC-9/OC-3)
scripts/agent/validate-scratch-ci.py          # EDIT — strict allow-list (AC-1..AC-7/OC-4)
scripts/agent/test_validate_scratch_ci.py     # NEW — unittest subprocess fixtures (AC-8/OC-5)
.cursor/rules/scratch-ci.mdc                  # EDIT — ~5 min + scratch≠CI (AC-11/OC-8)
specs/044-scratch-ci-hardening/**             # Specs / follow-ups
```

**Forbidden**: PR #134 files; all `src/**`; all `tests/**`; `installer/**`; `scripts/ci/**`; `scripts/windows/**`; `.github/CODEOWNERS`; other workflow jobs/steps beyond the one `ci.yml` addition; committed scratch RED fixtures on the feature branch.

**Structure decision**: Keep validator as a single script (no package split). Tests live beside it as `test_validate_scratch_ci.py` and invoke the **real** CLI via subprocess on temp repo trees (copy of YAML fixtures), not a re-implementation. CI step is additive after existing PyYAML pin so `import yaml` works.

---

## Detailed design

### 1. Strict allow-list validator (OC-4, AC-1..AC-7, I-1a..I-1d)

**Today (gaps)**: deny-list triggers; weak perms; substring tip check; fails when `ci.yml` has no diff vs `origin/main`; parse errors traceback.

**Implement**:

| Check | Accept | Reject (exit 1, `SCRATCH_CI_VALIDATE FAIL:` …) |
| --- | --- | --- |
| `on:` keys | Exactly `{push, workflow_dispatch}` | Any other key (`pull_request_target`, `workflow_run`, `release`, `pull_request`, `schedule`, `workflow_call`, …) — **AC-1** |
| `on.push` | Keys exactly `{branches}` = `['agent/scratch/**']` | Extra keys or wrong branches — **AC-1** / **OC-4** |
| Jobs | Exactly `{fast, cleanup}` | Extra/missing jobs — **OC-4** |
| Top-level `permissions` | Exactly `{contents: read}` | Anything else — **AC-3** |
| `cleanup.permissions` | Exactly `{contents: write}` | Anything else — **AC-3** |
| Other job `permissions` | Absent **or** exactly `{contents: read}` | Extra keys (`id-token`, `actions`, …), string `read-all`/`write-all` — **AC-3** |
| `continue-on-error` | None anywhere (workflow/job/step) | Any presence — **AC-2** |
| Secrets | No `secrets.` anywhere except implicit `github.token` usage already in cleanup `GH_TOKEN: ${{ github.token }}` — treat `secrets.` identifier as forbidden; allow `github.token` only | `secrets.DEPLOY_TOKEN` etc. — **AC-4** |
| Swallow patterns in any `run` | None of: `\|\| true`, `\|\| exit 0`, `set +e` (mandatory set locked here per AC-2) | Any match; message names job/step — **AC-2** |
| `cleanup.needs` | Exactly `fast` | Removed / changed — **AC-5** |
| `cleanup.if` | Exactly `always() && !cancelled()` | e.g. `always()` alone — **AC-5** |
| `fast.if` | Absent | Any `if` — **AC-5** |
| Tip==SHA | Non-comment line with real comparison guarding `SCRATCH_CLEANUP_SKIP tip_mismatch` + `exit 0` **before** `gh api -X DELETE`; ref guard `^refs/heads/agent/scratch/` on non-comment line before delete | `if false; then`, removed, commented, delete before guard — **AC-5** / **OC-4** |
| `ci.yml` absolute | `on.push.branches-ignore == ['agent/scratch/**']`; `on.pull_request` present; no `pull_request_target` | Drop ignore / add PR branch filter / add `pull_request_target` — **AC-6** |
| Post-merge | No requirement that `ci.yml` differs from `origin/main`; works without `origin/main` | — **AC-6** / **OC-4** / **R-1** |
| Parse / missing | Catch YAML errors / missing files | Exit 1, one FAIL line, **no** traceback — **AC-7** |

**Keep** (non-weakening): existing useful checks that do not conflict — workflow `name: scratch-ci`, concurrency group, `runs-on` / timeouts, filter parity vs `ci.yml` windows filter step — unless they block the absolute post-merge path; filter parity may still require reading HEAD `ci.yml` (local file), not `origin/main` diff.

**Remove / replace**: `assert_ci_yml_push_branches_ignore_only` empty-diff fail (:193); weak `assert_no_forbidden_triggers`; weak `assert_cleanup_guards` substring logic; contents-write-only permission probe.

### 2. Unit tests (OC-5, AC-8)

**File**: `scripts/agent/test_validate_scratch_ci.py`

- Use `unittest` only (no pytest).
- Each test builds a **temp directory** with minimal git-ish layout or chdir-safe copies of `scratch-ci.yml` + `ci.yml` as the validator expects (`ROOT` derived from script path — tests should either patch `ROOT` via running the script after copying into a temp tree that mirrors repo layout, or invoke helpers; **preferred**: copy validator into temp tree OR set up temp repo rooted such that `Path(__file__).parents[2]` still works when running from real `scripts/agent/` against fixtures under `tempfile` by passing paths — if current CLI has no args, Stage 3 may add optional env `SCRATCH_CI_VALIDATE_ROOT` **only if needed**; prefer subprocess with cwd=repo and mutating **copies** under a fixture dir that the test points the validator at via minimal CLI flag `--root` **only if** required. **Lock for Stage 3**: prefer adding optional `--root <dir>` defaulting to repo root so fixtures never mutate the working tree; if that is judged scope-creep, use tempfile + monkeypatch via importing modules — but AC-8 requires **subprocess** of the **real** validator. Therefore: **add `--root`** (default `Path(__file__).resolve().parents[2]`) as the Stage 3 interface; tests pass `--root` to a temp tree containing `.github/workflows/{scratch-ci,ci}.yml` (and stubs only if filter-parity needs `ci.yml` windows step).
- Cases (minimum):
  - Control → exit 0, stdout contains `SCRATCH_CI_VALIDATE OK`
  - Per AC-1: each of `pull_request_target`, `workflow_run`, `release` → exit 1
  - Per AC-2/3/4: `continue-on-error: true` on `fast`; `id-token: write` on `fast`; `secrets.DEPLOY_TOKEN` in cleanup env; `|| true` in a `run` → exit 1 each
  - Per AC-5: `cleanup.if: always()`; `needs` removed; tip → `if false; then`; tip commented out → exit 1 each
  - Per AC-6: clean tree without origin/main → exit 0; `ci.yml` missing branches-ignore → exit 1
  - Per AC-7: malformed YAML → exit 1, stderr has `SCRATCH_CI_VALIDATE FAIL:`, stderr has no `Traceback`
- Assert exit code **and** FAIL message substring.

### 3. CI wiring (OC-3, AC-9, R-7)

In `.github/workflows/ci.yml` `linux` (`ubuntu net10`) job, **after** step `"pin python3 PyYAML for harness workflow parse"` (:52–58), add **one** step, e.g.:

```yaml
- name: validate scratch-ci allow-list
  run: |
    set -euo pipefail
    python3 scripts/agent/validate-scratch-ci.py
    python3 -m unittest scripts.agent.test_validate_scratch_ci -v
```

(Exact module path must match file layout; if `scripts/agent` is not a package, use `python3 -m unittest discover -s scripts/agent -p 'test_validate_scratch_ci.py' -v` instead — **lock discover form** to avoid needing `__init__.py`.)

**Locked**: use discover form — no `__init__.py` required:

```bash
python3 scripts/agent/validate-scratch-ci.py
python3 -m unittest discover -s scripts/agent -p 'test_validate_scratch_ci.py' -v
```

No `continue-on-error`; no `|| true`. Failure fails the job. Do not change triggers, other jobs, or unrelated steps.

**R-7 proof**: run the exact two commands locally on a mutated `scratch-ci.yml` copy (via `--root`) → exit ≠ 0; on clean tree → exit 0.

### 4. Job summary env (OC-6, AC-10, R-8)

In `scratch-ci.yml` job summary step (:77–94):

```yaml
- name: job summary
  if: always()
  shell: bash
  env:
    SCRATCH_REF: ${{ github.ref }}
    SCRATCH_SHA: ${{ github.sha }}
    SCRATCH_JOB_STATUS: ${{ job.status }}
  run: |
    set -euo pipefail
    ...
    result="${SCRATCH_JOB_STATUS}"
    ...
    echo "- sha: \`${SCRATCH_SHA}\`"
    echo "- ref: \`${SCRATCH_REF}\`"
    ...
```

No `${{ ... }}` inside that step's `run:` block. Summary line **content** unchanged (`- ref: \`<ref>\`` etc.).

### 5. Preflight wrapper (OC-1, AC-12, R-9)

**Exact locked rule** for `guarded preflight` when suite path exists:

1. `$ErrorActionPreference = 'Stop'` (keep).
2. `$LASTEXITCODE = 0` **before** `& … -PreflightOnly`.
3. Capture output (or tee) from the suite invocation.
4. Pass only if **both**:
   - `$LASTEXITCODE -eq 0`
   - Output contains the success needle `NEEDLE PREFLIGHT PASS`
5. Else throw `SCRATCH_PREFLIGHT failed …` (include exit code and/or missing needle).
6. Missing suite path → keep existing `SCRATCH_PREFLIGHT_NA` branch.

This passes on main's `return` (null exit → reset to 0 + needle present) and on PR #134's `exit 0`, and fails when needle missing/duplicated-fail or `$LASTEXITCODE = 1`. Must not treat empty exit as success **without** the needle.

Do **not** edit `scripts/windows/shell-close-abort-mutant-suite.ps1` (Lane 2).

### 6. Rules text (OC-8, AC-11)

Edit `.cursor/rules/scratch-ci.mdc`:

- Replace `(~10 min)` with `(~5 min)`.
- Add explicit rule: a scratch-ci green **never** replaces real CI on the PR SHA; scratch skips: **ubuntu**, **kiosk integration**, **installer**, **shell integration**, **ps-parse-check**, **drift gate**.
- Keep: scratch pushes only to `agent/scratch/*`; never merged; never opened as PRs; `cursor/*` needs GO; evidence list for GO requests.

### 7. Follow-ups (OC-2, OC-7, AC-14)

See [follow-ups.md](./follow-ups.md): S-2a / S-2b admin rulesets (proposed text); I-5b N/A; no CODEOWNERS commit.

---

## RED demos R-1..R-9 (concrete; Stage 3)

Each RED: run on **base** `e7b06c0d` (or head with hardening reverted) **and** on head. Paste real exit codes + messages in the verification report. No app mutants; no 20× loops. Scratch branches `agent/scratch/*` only when a workflow push is needed; delete after; capture `SCRATCH_BRANCH_DELETED`.

| ID | Criterion | Concrete procedure | Base expect | Head expect |
| --- | --- | --- | --- | --- |
| **R-1** | AC-6 | `python3 scripts/agent/validate-scratch-ci.py` on clean main; also clone/worktree without `origin/main` | exit **1**, `ci.yml has no diff vs origin/main` (or current fail text) | exit **0**, `SCRATCH_CI_VALIDATE OK` |
| **R-2** | AC-1 | Fixture copies adding each of `pull_request_target`, `workflow_run`, `release` | With ci-scope disabled → exit **0** each (Stage 1 reproduced) | exit **1** each, FAIL names key |
| **R-3** | AC-2/3/4 | Fixtures: `continue-on-error: true` on `fast`; `id-token: write` on `fast`; `secrets.DEPLOY_TOKEN` in cleanup; `\|\| true` in a `run` | exit **0** each (base) | exit **1** each |
| **R-4** | AC-5 | Fixtures: `cleanup.if: always()`; `needs` removed; tip → `if false; then`; tip commented out | exit **0** for if/needs/if false (base) | exit **1** each |
| **R-5** | AC-7 | Malformed YAML fixture | may traceback today | exit **1**, one FAIL line, **no** `Traceback` |
| **R-6** | control | Unmodified `scratch-ci.yml` + current `ci.yml` on head | n/a | exit **0** |
| **R-7** | AC-9 | Run exact CI step commands on mutated copy vs clean | n/a | mutated exit ≠ 0; clean exit 0; step present (supporting) |
| **R-8** | AC-10 | Render job-summary bash with `SCRATCH_REF=refs/heads/agent/scratch/x`; show env used; base shows inline `${{ github.ref }}` | inline expression present | env vars used; summary line matches |
| **R-9** | AC-12 | Extract real guarded-preflight body; run in pwsh: (a) main suite `return` (b) PR #134 `exit 0` (c) needle fail (d) suite missing | (a) fail `SCRATCH_PREFLIGHT failed exit=`; (c) fail; (d) NA | (a)(b) pass; (c) fail; (d) `SCRATCH_PREFLIGHT_NA` |

### Scratch-workflow hard rule (when R-* needs a push)

1. Logic in a separate `.ps1` / `.py` / `.sh` — **no** code embedded only in workflow `run: |` for demo mutations beyond intentional YAML mutants under test.
2. Local `yaml.safe_load` / validator before push.
3. Push only `agent/scratch/<name>`; never merge; never PR from scratch.
4. After evidence: delete all `agent/scratch/*`; capture `SCRATCH_BRANCH_DELETED` + empty `git ls-remote --heads origin 'agent/scratch/*'`.
5. Feature branch must not retain committed scratch RED demo trees.

---

## Risks / rollback

| Risk | Mitigation |
| --- | --- |
| Filter-parity check still needs `origin/main` | Read HEAD `ci.yml` only; keep parity vs local file |
| `--root` flag surprises callers | Default = current repo root; document in script help |
| Wrapper false-green without needle | Require `NEEDLE PREFLIGHT PASS` explicitly |
| Wrapper false-red if needle text changes | Needle is suite contract already on main; do not edit suite (Lane 2) |
| Overlap with PR #134 | Never touch `scripts/windows/**` / Shell / 043 specs |
| CODEOWNERS temptation | Forbidden by OC-2 |
| CI step flakes on missing PyYAML | Place **after** existing pin step |

---

## Stage 3 verification plan (after implement approval)

1. `python3 scripts/agent/validate-scratch-ci.py` → exit 0
2. `python3 -m unittest discover -s scripts/agent -p 'test_validate_scratch_ci.py' -v` → exit 0
3. RED demos R-1..R-9 with pasted exits/messages
4. Exact-SHA CI green including new ubuntu net10 step
5. Fence: `git diff --name-only e7b06c0d...HEAD` ⊆ allow-list; `git diff e7b06c0d...HEAD -- src` empty

**STOP**: This Stage 2 commit contains **only** `specs/044-scratch-ci-hardening/**`. No implement. **NO PR**. No `APPROVED: implement 044-scratch-ci-hardening`.
