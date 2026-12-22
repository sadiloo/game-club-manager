# Feature Specification: scratch-ci hardening (Issue #77)

**Feature Branch**: `cursor/scratch-ci-hardening` (git); SpecKit dir `specs/044-scratch-ci-hardening`

**Created**: 2026-12-22

**Status**: Stage 3 — implement under Stage 2 **PLAN GO WITH ADJUSTMENTS (`ADJ-1..ADJ-7` + `FU-1`)**. Single push; **no PR** (develop opens PR).

**Input**: Locked Pre-Spec Criteria (`/cursor/stores/bot/briefs/scratch-ci-hardening/criteria.md`, sha256 `b8195303d56c8fe4049f06871d3a957866227a74d0b6bad069403e730b2d1465`) — Issue **#77** Lane 1; **`t1566` lean gate** (zero `src/**` app code, zero UI). Stage 3 will require exact-SHA CI green + verified RED-first demos **R-1..R-9**; no app mutants; no 20× loops.

**Base commit (Stage 2 branch root)**: `e7b06c0d770873abeda2022628e7c4a651da1433` (`main`, Merge PR #132).

**Classification (Stage 3)**: **`t1566` lean gate (test/CI/docs-only)**. Every in-repo item touches only workflow YAML, the validator script, its unit tests, and `.cursor/rules/scratch-ci.mdc`. **Zero `src/**`**, **zero `tests/**` app/test projects**, **zero UI**. Lean bar: exact-SHA CI green on the PR head + verified RED-first demos **R-1..R-9** (validator / workflow step actually run; real exit codes and messages). No app mutants; no 20× loops. **`@Ui/Ux` not needed.**

**Parallel Lane 2**: PR #134 / Issue #85 (`043-sb-71-followups`) — **zero** file overlap. Script-side `-PreflightOnly` `exit 0` is owned by PR #134; this lane hardens the **wrapper** in `scratch-ci.yml` only (**OC-1**).

**Scope fence**:

### Stage 2 (this push) — ONLY

- `specs/044-scratch-ci-hardening/**`

### Stage 3 allow-list (planned; document here / plan / tasks)

- `.github/workflows/scratch-ci.yml`
- `.github/workflows/ci.yml` — **one** added step in existing `ubuntu net10` job after `"pin python3 PyYAML for harness workflow parse"` (:52–58); no other change to triggers, jobs, or unrelated steps
- `scripts/agent/validate-scratch-ci.py`
- `scripts/agent/test_validate_scratch_ci.py` (new; `python3 -m unittest`)
- `.cursor/rules/scratch-ci.mdc`
- `specs/044-scratch-ci-hardening/**`

### Strictly forbidden

- Every PR #134 file: `src/GameClub.Shell/**`, `tests/GameClub.Shell.Windows.IntegrationTests/**`, `scripts/windows/shell-*`, `.github/workflows/shell-blank-race-checks.yml`, `specs/043-sb-71-followups/**`
- All `src/**`, all `tests/**`, `installer/**`, `scripts/ci/**`, `scripts/windows/**`
- `.github/CODEOWNERS` (**OC-2**)
- GitHub settings / ruleset mutations by the PR (S-2a / S-2b → `follow-ups.md` only)

---

## Goal

Close Issue #77 follow-ups from review/QA of PR #74: replace the scratch-ci validator's deny-list / weak guards with a **strict allow-list** (triggers, jobs, permissions, no error-swallowing, real tip==SHA logic, post-merge no-diff), add **validator unit tests** run via **stdlib unittest**, wire them into **`ci.yml` ubuntu net10**, pass `github.ref` / `github.sha` / `job.status` through **`env:`** in the job summary, harden the **guarded preflight** wrapper so `-PreflightOnly` success does not depend on `$LASTEXITCODE` alone, and update `.cursor/rules/scratch-ci.mdc` (~5 min + "scratch green never replaces real CI"). Record admin ruleset items and PR #74 description N/A outside the PR.

---

## Preflight (P0)

| Check | Result |
| --- | --- |
| Base SHA | **PASS** — `e7b06c0d770873abeda2022628e7c4a651da1433` |
| Criteria hash | **PASS** — sha256 `b8195303d56c8fe4049f06871d3a957866227a74d0b6bad069403e730b2d1465` |
| Feature dir | **PASS** — `specs/044-scratch-ci-hardening` |
| Git branch | **PASS** — `cursor/scratch-ci-hardening` |
| Goal already met on base? | **NO** — I-1a..I-1f, I-3, I-4, I-5a, C-1 wrapper open on main (see Gaps) |
| Lane 2 / PR #134 overlap | **PASS** — Stage 3 allow-list has **0** PR #134 paths; wrapper-only C-1 |
| Business / UI clarify | **PASS** — **0** open (`OC-1..OC-8` locked; zero UI copy) |

### Observed `main` (`e7b06c0d`) ground truth (read-only)

| Claim | Confirmed on `e7b06c0d` |
| --- | --- |
| Validator path | `scripts/agent/validate-scratch-ci.py` |
| Deny-list triggers | `assert_no_forbidden_triggers` (:75–79) denies only `pull_request`, `schedule`, `workflow_call` — accepts `pull_request_target` / `workflow_run` / `release` |
| Permissions | Top-level `{contents: read}` (:83); cleanup `{contents: write}` (:91); other jobs only reject `contents: write` (:95–96) — `id-token: write` on `fast` accepted |
| Cleanup tip check | Substring / loose regex (:99–112); `if false; then` with `GITHUB_SHA` text elsewhere → exit 0 |
| Post-merge | `assert_ci_yml_push_branches_ignore_only` (:186–193) fails when `ci.yml` has no diff vs `origin/main` |
| Validator tests | **None** |
| Validator in CI | **Not** referenced by any workflow |
| Rules file | `.cursor/rules/scratch-ci.mdc:12` says `(~10 min)`; no "scratch green ≠ real CI" sentence |
| Job summary inline | `scratch-ci.yml:85` `job.status`, `:88` `github.sha`, `:89` `github.ref` inlined in `run:` |
| Preflight wrapper | `scratch-ci.yml:41–44` — `& … -PreflightOnly; if ($LASTEXITCODE -ne 0) { throw … }`; suite on main `return`s → `$LASTEXITCODE` null |
| Workflow itself | Triggers `push` + `workflow_dispatch`; permissions clean; cleanup `needs: fast` / `if: always() && !cancelled()`; tip==sha present — checker gaps, not present workflow defects |
| `ci.yml` PyYAML pin | `"pin python3 PyYAML for harness workflow parse"` **:52–58**; next step is win harness pester (:60+) |
| I-5b | Stale "only scratch-ci fired…" lives **only** in closed PR #74 description — **N/A** for repo |

---

## Clarifications

### Locked technical decisions (`OC-1..OC-8`) — verbatim

Recorded here as the locked answers for Issue #77 open choices (criteria §6). Locked by بن (`2026-12-22 09:02 Tehran`, `ask-cgmizw`). **Do not re-open** in Stage 3.

- **OC-1:** Harden `.github/workflows/scratch-ci.yml:41-44` preflight wrapper here (defense in depth alongside PR #134's script-side fix; zero overlap with PR #134).
- **OC-2:** Record Item 2 branch rulesets (protecting `.github/workflows/**` and blocking `agent/scratch/**` merges) as GitHub admin follow-ups only — do **NOT** commit `.github/CODEOWNERS`.
- **OC-3:** Run the validator + its unit tests in `.github/workflows/ci.yml` (`ubuntu net10` job).
- **OC-4:** Strict allow-list in `scripts/agent/validate-scratch-ci.py`: allowed triggers (`push` on `agent/scratch/**` only), allowed jobs (`fast`, `cleanup` only), allowed permissions (`fast`: `contents: read` only; `cleanup`: `contents: write` only), reject `continue-on-error`, `${{ secrets.* }}`, `|| true`, any change to `cleanup` `if`/`needs`, verify real `tip==SHA` comparison logic, and handle the post-merge no-diff case cleanly.
- **OC-5:** Use standard-library `python3 -m unittest` (zero pip installs needed in CI beyond PyYAML already pinned in `ci.yml`).
- **OC-6:** Pass `github.ref`, `github.sha`, and `job.status` through `env:` in `scratch-ci.yml` (no `${{ ... }}` inlined in `run:`).
- **OC-7:** Confirmed: PR #74's stale description line needs no repo change (record as N/A in `spec.md`).
- **OC-8:** Replace `"~10 min"` with `"~5 min"` in `.cursor/rules/scratch-ci.mdc:12` (and add the explicit rule that a scratch green never replaces real CI on the PR SHA, listing what scratch skips).

### `/speckit.clarify` — 2026-12-22

**0 open clarify questions.**

Rationale: `OC-1..OC-8` are pre-locked by بن (`2026-12-22 09:02 Tehran`, `ask-cgmizw`) and recorded verbatim above. Criteria **AC-1..AC-14**, inventory **I-1a..I-5b** / **C-1**, RED intents **R-1..R-9**, file fence, and zero UI copy are fully specified. No new business / product / Persian UI / pricing ambiguity surfaced during specify. No `[NEEDS CLARIFICATION]` markers remain. No `clarify-questions.md` produced.

Proceed through `plan` → `tasks` → `analyze`. **STOP before implement.** Do **not** write `APPROVED: implement 044-scratch-ci-hardening`.

### Stage 2 binding adjustments (`ADJ-1..ADJ-7` + `FU-1`) — 2026-12-22

From `/cursor/stores/bot/briefs/scratch-ci-hardening/stage2/REPORT.md` (sha256 `c523e69e4b6e0d8b1c456955e3f8837650e0740b692e2919e3c994c3f9a2c9da`). Locked by بن (`ask-dpxt5m`, `2026-12-22 09:10 Tehran`) with `APPROVED: implement 044-scratch-ci-hardening`.

- **ADJ-1:** CI unittest step must fail if fewer than the planned minimum tests run (`Ran N` with `N >= min`, no `NO TESTS RAN`).
- **ADJ-2:** Read `on:` via `doc.get("on", doc.get(True))`; treat `pull_request: None` as present.
- **ADJ-3:** Check `continue-on-error` on every job **and** every step (incl. expressions); match swallow variants (`|| :`, spacing, quoting).
- **ADJ-4:** Reject `secrets['X']`, `secrets["X"]`, `toJSON(secrets)` (not only `secrets.X`).
- **ADJ-5:** Tip==SHA as exact ordered non-comment block before `gh api -X DELETE` (reject inverted `==`, missing mismatch `exit 0`, `sha` reassigned from tip).
- **ADJ-6:** Missing PyYAML / missing `--root` / wrong YAML type → exit 1, one FAIL line, no traceback.
- **ADJ-7:** Preflight wrapper must capture all streams (`*>&1` / `6>&1` / `*>` file); R-9 includes stub PASS+exit1 and exit0-without-needle.
- **FU-1:** R-8 runs extracted job-summary bash with env set and compares output lines to base (not just grep for `env:`).

---

## Gaps addressed

| ID | Defect (criteria) | Spec response |
| --- | --- | --- |
| **I-1a** | Deny-list misses `pull_request_target` / `workflow_run` / `release`; no `continue-on-error` / `\|\| true` / secrets / cleanup `if`/`needs` checks | **AC-1**, **AC-2**, **AC-4**, **AC-5**, **OC-4** |
| **I-1b** | Non-cleanup jobs only reject `contents: write`; other permission keys accepted | **AC-3**, **OC-4** |
| **I-1c** | Tip==SHA is substring/regex, not real comparison logic | **AC-5**, **OC-4** |
| **I-1d** | Post-merge empty `ci.yml` diff → exit 1 | **AC-6**, **OC-4** |
| **I-1e** | No validator tests | **AC-8**, **OC-5** |
| **I-1f** | Validator not run in CI | **AC-9**, **OC-3** |
| **I-3** | Rules lack "scratch ≠ real CI" + skip list | **AC-11**, **OC-8** |
| **I-4** | `github.ref` (and sha/status) inlined in `run:` | **AC-10**, **OC-6** |
| **I-5a** | Rules say ~10 min | **AC-11**, **OC-8** |
| **I-5b** | Stale PR #74 description line | **OC-7** — **N/A** (no repo change); **AC-14** |
| **C-1** | Preflight wrapper treats null `$LASTEXITCODE` as failure | **AC-12**, **OC-1** |
| **S-2a/S-2b** | No rulesets protecting workflows / blocking scratch merges | **AC-14**, **OC-2** → `follow-ups.md` only |

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Strict allow-list validator (Priority: P1)

As CI / a reviewer, `python3 scripts/agent/validate-scratch-ci.py` MUST accept only the locked allow-list shape of `scratch-ci.yml` and an absolute `ci.yml` scratch-ignore contract, and MUST exit **1** with one `SCRATCH_CI_VALIDATE FAIL:` line (no traceback) for every forbidden trigger, permission, secret, error-swallow, cleanup-structure drift, or broken tip==SHA guard.

**Why this priority**: Core of Issue #77 I-1a..I-1d; without it the checker lies green on dangerous YAML.

**Independent Test**: Control + negative fixture copies per **AC-1..AC-7** / **R-1..R-6**.

**Acceptance Scenarios**:

1. **Given** clean head `scratch-ci.yml` + absolute `ci.yml` contract, **When** validator runs (with or without `origin/main`), **Then** exit **0** `SCRATCH_CI_VALIDATE OK` (**AC-6**, **R-1**, **R-6**).
2. **Given** added `pull_request_target` / `workflow_run` / `release` (or any non-allow-listed `on:` key), **When** validator runs, **Then** exit **1** naming the key (**AC-1**, **R-2**).
3. **Given** `continue-on-error`, `\|\| true` / locked swallow patterns, `secrets.*`, or bad permissions, **When** validator runs, **Then** exit **1** each (**AC-2..AC-4**, **R-3**).
4. **Given** cleanup `if`/`needs` drift or tip comparison replaced / commented / removed, **When** validator runs, **Then** exit **1** (**AC-5**, **R-4**).
5. **Given** malformed YAML, **When** validator runs, **Then** exit **1**, one FAIL line, **no** traceback (**AC-7**, **R-5**).

---

### User Story 2 — Validator tests + CI wiring (Priority: P1)

As CI on every `pull_request`, the **real** validator MUST run as a subprocess against fixture trees (unittest), and both validator + tests MUST run in `ci.yml` `ubuntu net10` after the PyYAML pin, failing the job on non-zero exit (no `continue-on-error`, no `\|\| true`).

**Why this priority**: I-1e / I-1f; without CI the allow-list can regress silently.

**Independent Test**: `python3 -m unittest` locally (**AC-8**); exact CI step commands on mutated vs clean tree (**AC-9**, **R-7**).

**Acceptance Scenarios**:

1. **Given** `scripts/agent/test_validate_scratch_ci.py`, **When** `python3 -m unittest` runs, **Then** exit **0** with one clean control + ≥1 negative per AC-1..AC-7 and R-2..R-6 (**AC-8**, **OC-5**).
2. **Given** the new `ci.yml` ubuntu net10 step, **When** PR CI runs on exact SHA, **Then** step prints `SCRATCH_CI_VALIDATE OK` + test summary and fails the job if either fails (**AC-9**, **OC-3**, **R-7**).

---

### User Story 3 — Workflow env + preflight wrapper + rules (Priority: P1)

As an agent using scratch-ci, the job summary MUST read `github.ref` / `github.sha` / `job.status` from `env:` (not inlined `${{ }}` in `run:`); the guarded preflight MUST pass when `-PreflightOnly` succeeds whether or not `$LASTEXITCODE` is set, and still fail on real preflight failure; rules MUST say ~5 min and that a scratch green never replaces real CI (listing skips).

**Why this priority**: I-4, C-1/OC-1, I-3/I-5a/OC-8.

**Independent Test**: **R-8** (env summary), **R-9** (wrapper pwsh), rules text review (**AC-11**).

**Acceptance Scenarios**:

1. **Given** job summary step, **When** rendered with a scratch ref, **Then** bash uses `SCRATCH_REF` / env vars; summary line content unchanged (**AC-10**, **OC-6**, **R-8**).
2. **Given** main suite (`return`) or PR #134 suite (`exit 0`), **When** hardened wrapper runs `-PreflightOnly`, **Then** pass; needle-fail → fail; missing suite → `SCRATCH_PREFLIGHT_NA` (**AC-12**, **OC-1**, **R-9**).
3. **Given** `.cursor/rules/scratch-ci.mdc`, **When** read, **Then** `~5 min` + scratch≠real-CI sentence listing ubuntu, kiosk integration, installer, shell integration, ps-parse-check, drift gate; existing scratch-branch rules remain (**AC-11**, **OC-8**).

---

### User Story 4 — Fence + admin follow-ups (Priority: P2)

As a reviewer, the PR diff MUST stay inside the allow-list; S-2a/S-2b and I-5b MUST be recorded as admin / N/A follow-ups, not as repo CODEOWNERS.

**Why this priority**: AC-13 / AC-14 / OC-2 / OC-7; prevents Lane 2 collision and fake enforcement.

**Independent Test**: `git diff --name-only` fence; `follow-ups.md` content.

**Acceptance Scenarios**:

1. **Given** Stage 3 HEAD, **When** `git diff --name-only main...HEAD`, **Then** only allow-listed paths (**AC-13**).
2. **Given** `follow-ups.md`, **When** read, **Then** S-2a/S-2b are admin-only with proposed ruleset text; I-5b = N/A; no `.github/CODEOWNERS` (**AC-14**, **OC-2**, **OC-7**).

---

### Edge Cases

- Post-merge: HEAD == `origin/main` **and** clone with **no** `origin/main` ref → validator still exit 0 (**AC-6**).
- `permissions: write-all` (string) anywhere → exit 1 (**AC-3**).
- Tip comparison present but **after** `gh api -X DELETE`, or only in a comment → exit 1 (**AC-5**).
- Missing suite script → `SCRATCH_PREFLIGHT_NA` (existing); must not silently pass a present suite that failed without exit code **unless** success needle printed (**AC-12**).
- Malformed YAML / missing file → one FAIL line, no Python traceback (**AC-7**).

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Validator MUST enforce allow-listed `on:` keys exactly `{push, workflow_dispatch}` with `on.push.branches == ['agent/scratch/**']` (**AC-1**, **OC-4**; `workflow_dispatch` retained per AC-1).
- **FR-002**: Validator MUST allow only jobs `{fast, cleanup}` (**OC-4**).
- **FR-003**: Top-level permissions exactly `{contents: read}`; `cleanup` exactly `{contents: write}`; every other job: absent or exactly `{contents: read}`; reject any other key/value or `write-all`/`read-all` (**AC-3**, **OC-4**).
- **FR-004**: Reject any `continue-on-error`, any `secrets.` reference other than implicit `github.token`, and locked swallow patterns in `run` (`\|\| true` mandatory; also `\|\| exit 0`, `set +e`) (**AC-2**, **AC-4**, **OC-4**).
- **FR-005**: `cleanup.needs` exactly `fast`; `cleanup.if` exactly `always() && !cancelled()`; `fast` has no `if`; tip comparison and ref guard enforced as shell logic on non-comment lines before delete (**AC-5**).
- **FR-006**: `ci.yml` check is absolute: `on.push.branches-ignore == ['agent/scratch/**']`, `on.pull_request` present, no `pull_request_target`; no "must differ from main" rule (**AC-6**).
- **FR-007**: Clean failures: exit 1 + one `SCRATCH_CI_VALIDATE FAIL:` on stderr; no traceback (**AC-7**).
- **FR-008**: Unittest file runs real validator as subprocess on temp fixtures; covers AC-1..AC-7 / R-2..R-6 (**AC-8**, **OC-5**).
- **FR-009**: `ci.yml` ubuntu net10 step after PyYAML pin runs validator + unittest; failure fails job (**AC-9**, **OC-3**).
- **FR-010**: Job summary passes `github.ref`, `github.sha`, `job.status` via `env:`; no `${{ }}` inlined in that step's `run:` (**AC-10**, **OC-6**).
- **FR-011**: Rules: `~5 min`; scratch green never replaces real CI; list skips (**AC-11**, **OC-8**).
- **FR-012**: Preflight wrapper hardened per **AC-12** / **OC-1** (exact rule in plan).
- **FR-013**: Diff fence = Stage 3 allow-list only (**AC-13**).
- **FR-014**: `follow-ups.md` records S-2a/S-2b admin-only + I-5b N/A; no CODEOWNERS (**AC-14**, **OC-2**, **OC-7**).

### Key Entities

- **scratch-ci.yml**: Fast Windows scratch workflow (allow-listed shape).
- **validate-scratch-ci.py**: Allow-list checker (security-relevant).
- **test_validate_scratch_ci.py**: Stdlib unittest driving the real validator.
- **ci.yml ubuntu net10**: Host job for validator + tests.
- **scratch-ci.mdc**: Agent rule text for scratch usage / GO evidence.

---

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: On head, clean validator exit **0**; each R-2..R-5 mutation exit **1** with FAIL substring; R-1 post-merge exit **0**.
- **SC-002**: `python3 -m unittest discover -s scripts/agent -p 'test_validate_scratch_ci.py' -v` (or equivalent) exit **0**.
- **SC-003**: Exact-SHA CI green including the new ubuntu net10 validator step; R-7 proves mutation fails the step commands.
- **SC-004**: R-8 / R-9 demos pass with real pwsh/bash evidence.
- **SC-005**: `git diff --name-only e7b06c0d...HEAD` ⊆ Stage 3 allow-list; **0** `src/**`; **0** PR #134 paths.
- **SC-006**: Zero open clarify questions; OC-1..OC-8 recorded; Stage 2 stops before implement.

---

## Assumptions

- Current `scratch-ci.yml` on `e7b06c0d` remains the clean target shape; Stage 3 edits are additive (env:, wrapper, optional self-check) without widening triggers/permissions.
- PyYAML remains available in ubuntu net10 via existing pin step (:52–58); no new pip packages (**OC-5**).
- Lane 2 PR #134 may merge independently; wrapper hardening must work with both main's `return` and PR #134's `exit 0`.
- Admin rulesets (S-2a/S-2b) are out of band; صادق applies them outside this PR.
- Stage 2 commits **only** `specs/044-scratch-ci-hardening/**`; no workflow/script/rule edits until Stage 3 implement approval.
